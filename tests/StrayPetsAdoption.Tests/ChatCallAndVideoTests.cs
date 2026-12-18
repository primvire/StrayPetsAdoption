using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Storage;

namespace StrayPetsAdoption.Tests;

/// <summary>Tests for chat video sharing (storage, magic-byte validation, access control) and WebRTC call signaling.</summary>
public class ChatCallAndVideoTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"spap-video-{Guid.NewGuid():N}");

    [Fact]
    public void Video_signature_validation_checks_mp4_and_webm_magic_bytes()
    {
        byte[] validMp4 = [0x00, 0x00, 0x00, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'m', (byte)'p', (byte)'4', (byte)'2', 0, 0, 0, 0];
        byte[] validWebm = [0x1A, 0x45, 0xDF, 0xA3, 0x9F, 0x42, 0x86, 0x81, 0x01, 0x42, 0xF7, 0x81, 0, 0, 0, 0];
        byte[] fakeText = "not a real video file"u8.ToArray();

        Assert.True(LocalChatVideoStorage.HasValidVideoSignature(validMp4, validMp4.Length, ".mp4"));
        Assert.True(LocalChatVideoStorage.HasValidVideoSignature(validWebm, validWebm.Length, ".webm"));
        Assert.False(LocalChatVideoStorage.HasValidVideoSignature(fakeText, fakeText.Length, ".mp4"));
        Assert.False(LocalChatVideoStorage.HasValidVideoSignature(fakeText, fakeText.Length, ".webm"));
    }

    [Fact]
    public async Task Chat_video_sharing_stores_valid_videos_rejects_fakes_and_enforces_participant_access()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var stranger = await _database.AddUserAsync(UserRole.Adopter);
        var pet = await _database.AddPetAsync(rescuer, "Maxwell");

        int conversationId;
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application);
            conversationId = (await db.AdoptionConversations.SingleAsync()).Id;
        }

        var videoStorage = CreateVideoStorage();
        byte[] mp4Bytes = [0x00, 0x00, 0x00, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'m', (byte)'p', (byte)'4', (byte)'2', 0, 0, 0, 0];
        var validVideo = new FakeVideoFile(mp4Bytes, "maxwell.mp4", "video/mp4");
        var fakeVideo = new FakeVideoFile("hello world"u8.ToArray(), "fake.mp4", "video/mp4");

        string videoUrl;
        await using (var db = _database.CreateContext())
        {
            var chat = new ChatService(db, new NoPhotoStorage(), _database.Notifier, _database.Clock, videoStorage);

            var bad = await chat.SendAsync(conversationId, adopter.Id, null, null, "v-bad", fakeVideo);
            Assert.Equal(ChatSendStatus.Invalid, bad.Status);

            var sent = await chat.SendAsync(conversationId, adopter.Id, null, null, "v-ok", validVideo);
            Assert.Equal(ChatSendStatus.Sent, sent.Status);
            Assert.NotNull(sent.Message?.VideoUrl);
            Assert.StartsWith(LocalChatVideoStorage.ChatVideoPath, sent.Message!.VideoUrl);
            videoUrl = sent.Message.VideoUrl!;

            var fileName = Path.GetFileName(videoUrl);
            Assert.NotNull(await chat.FindVideoFileAsync(fileName, adopter.Id, viewerIsAdmin: false));
            Assert.NotNull(await chat.FindVideoFileAsync(fileName, rescuer.Id, viewerIsAdmin: false));
            Assert.NotNull(await chat.FindVideoFileAsync(fileName, _database.Admin.Id, viewerIsAdmin: true));
            Assert.Null(await chat.FindVideoFileAsync(fileName, stranger.Id, viewerIsAdmin: false));

            var inbox = await chat.InboxAsync(rescuer.Id, null, unreadOnly: false, pageNumber: 1);
            Assert.Equal("Video", Assert.Single(inbox.Items).LastMessagePreview);
        }
    }

    [Fact]
    public async Task Call_signaling_broker_relays_signals_to_counterpart_and_rejects_invalid_types()
    {
        var broker = new CallSignalingBroker(_database.Clock);

        Assert.Null(await broker.PublishAsync(10, "u1", "Maria", "u2", "bogus-signal", "voice", null));
        Assert.Null(await broker.PublishAsync(10, "u1", "Maria", "u2", "webrtc-offer", "video", new string('x', CallSignalingBroker.MaxPayloadLength + 1)));

        var invite = await broker.PublishAsync(10, "u1", "Maria", "u2", "call-invite", "video", null);
        Assert.NotNull(invite);

        // Sender never receives their own invite; only the counterpart u2 does.
        Assert.Empty(broker.DrainSignals(10, "u1", 0));
        var receivedByU2 = broker.DrainSignals(10, "u2", 0);
        var signal = Assert.Single(receivedByU2);
        Assert.Equal("call-invite", signal.Type);
        Assert.Equal("video", signal.CallType);
        Assert.Equal("Maria", signal.SenderName);

        // Draining again returns empty (each signal delivered once).
        Assert.Empty(broker.DrainSignals(10, "u2", signal.Sequence));

        // Counterpart accepts and caller receives call-accept.
        var accept = await broker.PublishAsync(10, "u2", "Jose", "u1", "call-accept", "video", null);
        Assert.NotNull(accept);
        var receivedByU1 = broker.DrainSignals(10, "u1", 0);
        Assert.Equal("call-accept", Assert.Single(receivedByU1).Type);
    }

    private LocalChatVideoStorage CreateVideoStorage()
    {
        Directory.CreateDirectory(_tempRoot);
        var env = new StubWebHostEnvironment();
        var paths = new StoragePaths(Options.Create(new StorageOptions { Root = _tempRoot }), env);
        return new LocalChatVideoStorage(paths, NullLogger<LocalChatVideoStorage>.Instance);
    }

    public void Dispose()
    {
        _database.Dispose();
        if (Directory.Exists(_tempRoot))
        {
            try { Directory.Delete(_tempRoot, recursive: true); } catch { }
        }
    }

    private sealed class FakeVideoFile(byte[] content, string fileName, string contentType) : IFormFile
    {
        public string ContentType => contentType;
        public string ContentDisposition => string.Empty;
        public IHeaderDictionary Headers => new HeaderDictionary();
        public long Length => content.Length;
        public string Name => "Video";
        public string FileName => fileName;
        public void CopyTo(Stream target) => target.Write(content);
        public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default) => target.WriteAsync(content, cancellationToken).AsTask();
        public Stream OpenReadStream() => new MemoryStream(content);
    }

    private sealed class StubWebHostEnvironment : Microsoft.AspNetCore.Hosting.IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "spap-fake-wwwroot");
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
        public string ApplicationName { get; set; } = "Tests";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
        public string ContentRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "spap-fake-content");
        public string EnvironmentName { get; set; } = "Development";
    }
}
