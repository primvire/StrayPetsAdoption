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
}

public static class AuthRateLimiting
{
    /// <summary>For the login, email code and password reset forms.</summary>
    public const string PolicyName = "auth";

    /// <summary>For sending chat messages; counted per signed-in member.</summary>
    public const string ChatPolicyName = "chat";

    /// <summary>
    /// Limits guessing of passwords and 6-digit codes. Each address and form has its own fixed window; identity
    /// lockout and the per-code attempt limit still apply. Rejected requests get 429 and the friendly status page.
    /// </summary>
    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var limits = configuration.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>() ?? new();
        if (limits.PermitLimit < 1 || limits.WindowSeconds < 1 || limits.ChatMessagesPerMinute < 1)
        {
            throw new InvalidOperationException(
                "RateLimiting:PermitLimit, RateLimiting:WindowSeconds and RateLimiting:ChatMessagesPerMinute must be at least 1.");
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
        });
    }
}
