using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>
/// Sends through Resend's HTTPS API (port 443), for hosts such as Railway that block outbound SMTP.
/// The HttpClient is configured by <see cref="EmailServiceCollectionExtensions.AddEmail"/>.
/// </summary>
public class ResendEmailSender(HttpClient http, IOptions<ResendOptions> options, ILogger<ResendEmailSender> logger) : IEmailSender
{
    public static readonly Uri ApiBase = new("https://api.resend.com/");

    /// <summary>A slow API must not hold the visitor for HttpClient's default of 100 seconds.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task SendAsync(EmailMessage message)
    {
        var settings = options.Value;
        var payload = new ResendEmail(
            From: $"{settings.FromName} <{settings.FromAddress}>",
            To: [message.To],
            Subject: message.Subject,
            Text: message.Body,
            Html: message.HtmlBody);

        using var request = new HttpRequestMessage(HttpMethod.Post, "emails") { Content = JsonContent.Create(payload) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new EmailDeliveryException("The email could not be sent: Resend could not be reached.", ex);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            // Resend explains the problem (unverified domain, invalid key, rate limit) in the body; it never echoes the key.
            var detail = await response.Content.ReadAsStringAsync();
            logger.LogError("Resend refused an email with {Status}: {Detail}", (int)response.StatusCode, detail);
            throw new EmailDeliveryException($"The email could not be sent: Resend answered {(int)response.StatusCode}.");
        }
    }

    /// <summary>The body of POST /emails.</summary>
    private sealed record ResendEmail(
        [property: JsonPropertyName("from")] string From,
        [property: JsonPropertyName("to")] string[] To,
        [property: JsonPropertyName("subject")] string Subject,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("html"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Html);
}
