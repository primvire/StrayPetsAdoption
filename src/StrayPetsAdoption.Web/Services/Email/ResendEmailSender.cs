using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>Sends through Resend's HTTPS API, for hosts that block outbound SMTP.</summary>
public partial class ResendEmailSender(
    HttpClient client,
    IOptions<EmailOptions> emailOptions,
    IOptions<ResendOptions> resendOptions) : IEmailSender
{
    private const int MaxErrorLength = 300;

    private static readonly Uri Endpoint = new("https://api.resend.com/emails");

    public async Task SendAsync(EmailMessage message)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", resendOptions.Value.ApiKey);
            // Resend rejects requests without a User-Agent.
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("StrayPetsAdoption", "1.0"));
            request.Content = JsonContent.Create(new
            {
                from = emailOptions.Value.FormatFrom(),
                to = new[] { message.To },
                subject = message.Subject,
                text = message.Body,
            });

            using var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var detail = Describe(await response.Content.ReadAsStringAsync());
                throw new EmailDeliveryException($"Resend refused the email ({(int)response.StatusCode}). {detail}".TrimEnd());
            }
        }
        catch (Exception ex) when (ex is not EmailDeliveryException)
        {
            throw new EmailDeliveryException("The email could not be sent through Resend.", ex);
        }
    }

    /// <summary>Resend's explanation on one line, without email addresses; any other content is ignored.</summary>
    private static string Describe(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.ValueKind != JsonValueKind.Object)
            {
                return string.Empty;
            }

            var parts = new[] { "name", "message" }
                .Select(key => json.RootElement.TryGetProperty(key, out var value)
                    && value.ValueKind == JsonValueKind.String ? value.GetString() : null)
                .Where(text => !string.IsNullOrWhiteSpace(text));
            var line = Whitespace().Replace(string.Join(": ", parts), " ");
            var detail = EmailAddress().Replace(line, "[email]");
            return detail.Length > MaxErrorLength ? detail[..MaxErrorLength] : detail;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    [GeneratedRegex(@"[^\s@<>(),:`]+@[^\s@<>(),:`]+")]
    private static partial Regex EmailAddress();

    [GeneratedRegex(@"[\s\p{Cc}]+")]
    private static partial Regex Whitespace();
}
