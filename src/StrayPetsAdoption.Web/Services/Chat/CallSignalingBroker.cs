using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace StrayPetsAdoption.Web.Services.Chat;

public record CallSignalEnvelope(
    long Sequence,
    int ConversationId,
    string SenderId,
    string SenderName,
    string Type,
    string? CallType,
    string? Payload,
    DateTimeOffset SentAt);

public interface ICallSignalingBroker
{
    bool IsAllowedType(string? type);

    Task<CallSignalEnvelope?> PublishAsync(
        int conversationId,
        string senderId,
        string senderName,
        string recipientId,
        string type,
        string? callType,
        string? payload,
        CancellationToken cancellationToken = default);

    IReadOnlyList<CallSignalEnvelope> DrainSignals(int conversationId, string userId, long afterSequence);

    Task HandleWebSocketAsync(
        int conversationId,
        string userId,
        string userName,
        string counterpartId,
        WebSocket socket,
        CancellationToken cancellationToken);
}

/// <summary>
/// Real-time WebRTC signaling broker supporting both WebSocket push (primary) and HTTP polling (fallback)
/// so voice and video calls work reliably on localhost and Azure App Service.
/// </summary>
public sealed class CallSignalingBroker(TimeProvider timeProvider) : ICallSignalingBroker
{
    public const int MaxPayloadLength = 64 * 1024;
    private const int MaxQueuedPerUser = 100;
    private static readonly TimeSpan SignalTtl = TimeSpan.FromMinutes(2);

    private static readonly HashSet<string> AllowedTypes = new(StringComparer.Ordinal)
    {
        "call-invite",
        "call-accept",
        "call-reject",
        "call-end",
        "webrtc-offer",
        "webrtc-answer",
        "webrtc-ice",
    };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private long _sequence;
    private readonly ConcurrentDictionary<(int ConversationId, string UserId), ConcurrentQueue<CallSignalEnvelope>> _queues = new();
    private readonly ConcurrentDictionary<(int ConversationId, string UserId), WebSocket> _sockets = new();
    private readonly ConcurrentDictionary<int, bool> _activeCalls = new();

    public bool IsAllowedType(string? type) => type is not null && AllowedTypes.Contains(type);

    public async Task<CallSignalEnvelope?> PublishAsync(
        int conversationId,
        string senderId,
        string senderName,
        string recipientId,
        string type,
        string? callType,
        string? payload,
        CancellationToken cancellationToken = default)
    {
        if (!IsAllowedType(type) || payload is { Length: > MaxPayloadLength })
        {
            return null;
        }

        if (type is "call-invite")
        {
            // Clear any leftover signals from an earlier call so a fresh call starts cleanly.
            _queues.TryRemove((conversationId, senderId), out _);
            _queues.TryRemove((conversationId, recipientId), out _);
            _activeCalls[conversationId] = true;
        }
        else if (type is "call-accept")
        {
            _activeCalls[conversationId] = true;
        }
        else if (type is "call-reject" or "call-end")
        {
            _activeCalls.TryRemove(conversationId, out _);
            _queues.TryRemove((conversationId, senderId), out _);
        }

        var normalizedCallType = callType is "voice" or "video" ? callType : null;
        var envelope = new CallSignalEnvelope(
            Interlocked.Increment(ref _sequence),
            conversationId,
            senderId,
            senderName,
            type,
            normalizedCallType,
            payload,
            timeProvider.GetUtcNow());

        var targetKey = (conversationId, recipientId);
        // Always enqueue so HTTP polling fallback and reconnecting tabs never miss a signal
        // even if a mobile WebSocket is half-open or closed mid-handshake.
        Enqueue(targetKey, envelope);

        if (_sockets.TryGetValue(targetKey, out var socket) && socket.State == WebSocketState.Open)
        {
            try
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
            }
            catch
            {
                // Already enqueued for HTTP poll / reconnect delivery.
            }
        }

        return envelope;
    }

    public IReadOnlyList<CallSignalEnvelope> DrainSignals(int conversationId, string userId, long afterSequence)
    {
        // On fresh page load (afterSequence == 0), don't replay signals from an already-ended call.
        if (afterSequence == 0 && !_activeCalls.ContainsKey(conversationId))
        {
            return [];
        }

        var key = (conversationId, userId);
        if (!_queues.TryGetValue(key, out var queue))
        {
            return [];
        }

        var cutoff = timeProvider.GetUtcNow() - SignalTtl;
        while (queue.TryPeek(out var head) && head.SentAt < cutoff)
        {
            queue.TryDequeue(out _);
        }

        var results = new List<CallSignalEnvelope>();
        foreach (var item in queue)
        {
            if (item.SentAt >= cutoff && item.Sequence > afterSequence)
            {
                results.Add(item);
            }
        }

        return results;
    }

    public async Task HandleWebSocketAsync(
        int conversationId,
        string userId,
        string userName,
        string counterpartId,
        WebSocket socket,
        CancellationToken cancellationToken)
    {
        var key = (conversationId, userId);
        _sockets[key] = socket;

        try
        {
            // Flush any signals queued while connecting.
            foreach (var pending in DrainSignals(conversationId, userId, 0))
            {
                if (socket.State != WebSocketState.Open)
                {
                    break;
                }

                var bytes = JsonSerializer.SerializeToUtf8Bytes(pending, JsonOptions);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
            }

            var buffer = new byte[8192];
            using var ms = new MemoryStream();
            while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                ms.SetLength(0);
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer, cancellationToken);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed", cancellationToken);
                        return;
                    }

                    if (ms.Length + result.Count > MaxPayloadLength + 4096)
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Signal too large", cancellationToken);
                        return;
                    }

                    ms.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);

                if (result.MessageType != WebSocketMessageType.Text)
                {
                    continue;
                }

                var incoming = JsonSerializer.Deserialize<ClientCallSignal>(
                    Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length),
                    JsonOptions);
                if (incoming is null || string.Equals(incoming.Type, "ping", StringComparison.Ordinal))
                {
                    continue;
                }

                await PublishAsync(
                    conversationId,
                    userId,
                    userName,
                    counterpartId,
                    incoming.Type,
                    incoming.CallType,
                    incoming.Payload,
                    cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            _sockets.TryRemove(new KeyValuePair<(int, string), WebSocket>(key, socket));
        }
    }

    private void Enqueue((int ConversationId, string UserId) key, CallSignalEnvelope envelope)
    {
        var queue = _queues.GetOrAdd(key, _ => new ConcurrentQueue<CallSignalEnvelope>());
        queue.Enqueue(envelope);
        while (queue.Count > MaxQueuedPerUser)
        {
            queue.TryDequeue(out _);
        }
    }

    private sealed record ClientCallSignal(string Type, string? CallType, string? Payload);
}
