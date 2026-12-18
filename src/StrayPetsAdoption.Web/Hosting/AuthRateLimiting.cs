using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace StrayPetsAdoption.Web.Hosting;

/// <summary>Bound from "RateLimiting".</summary>
public class AuthRateLimitOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Requests allowed per client address, per form, in each window.</summary>
    public int PermitLimit { get; set; } = 20;

    public int WindowSeconds { get; set; } = 60;

    /// <summary>Chat messages one member may send per minute, across all conversations.</summary>
    public int ChatMessagesPerMinute { get; set; } = 30;

    /// <summary>Saved-pet changes (hearts, tags, notes, removals) one member may make per minute.</summary>
    public int SavesPerMinute { get; set; } = 60;

    /// <summary>WebRTC call signaling posts (offer/answer/ICE candidates) one member may send per minute.</summary>
    public int CallSignalsPerMinute { get; set; } = 300;
}

public static class AuthRateLimiting
{
    /// <summary>For the login, email code and password reset forms.</summary>
    public const string PolicyName = "auth";

    /// <summary>For sending chat messages; counted per signed-in member.</summary>
    public const string ChatPolicyName = "chat";

    /// <summary>For saved-pet changes; counted per signed-in member.</summary>
    public const string SavesPolicyName = "saves";

    /// <summary>For WebRTC call signaling over HTTP fallback; allows bursts of ICE candidates.</summary>
    public const string CallSignalPolicyName = "call-signal";

    /// <summary>
    /// Limits guessing of passwords and 6-digit codes. Each address and form has its own fixed window; identity
    /// lockout and the per-code attempt limit still apply. Rejected requests get 429 and the friendly status page.
    /// </summary>
    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var limits = configuration.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>() ?? new();
        if (limits.PermitLimit < 1 || limits.WindowSeconds < 1 || limits.ChatMessagesPerMinute < 1 || limits.SavesPerMinute < 1)
        {
            throw new InvalidOperationException(
                "RateLimiting:PermitLimit, WindowSeconds, ChatMessagesPerMinute and SavesPerMinute must be at least 1.");
        }

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                }

                return ValueTask.CompletedTask;
            };

            // The address is the visitor's own once forwarded headers have been applied.
            options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                $"{context.Connection.RemoteIpAddress}|{context.Request.Path.Value?.ToLowerInvariant()}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.PermitLimit,
                    Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                    QueueLimit = 0,
                }));

            options.AddPolicy(ChatPolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? $"ip|{context.Connection.RemoteIpAddress}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.ChatMessagesPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));

            options.AddPolicy(SavesPolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? $"ip|{context.Connection.RemoteIpAddress}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.SavesPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));

            options.AddPolicy(CallSignalPolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? $"ip|{context.Connection.RemoteIpAddress}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, limits.CallSignalsPerMinute),
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });
    }
}
