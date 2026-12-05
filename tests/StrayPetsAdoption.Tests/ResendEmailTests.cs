using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Web.Services.Email;

namespace StrayPetsAdoption.Tests;

/// <summary>Sending through Resend's HTTPS API, and choosing the sender for each environment.</summary>
public class ResendEmailTests
{
    private static readonly ResendOptions Settings = new() { ApiKey = "re_test_key", FromAddress = "no-reply@example.com" };

    [Fact]
    public async Task Posts_the_message_to_the_emails_endpoint_with_the_key_as_a_bearer_token()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, """{"id":"abc"}""");

        await Sender(handler).SendAsync(new EmailMessage("adopter@example.com", "Your code", "Code: 123456", "<p>Code: 123456</p>"));

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://api.resend.com/emails", handler.Uri?.ToString());
        Assert.Equal("Bearer re_test_key", handler.Authorization);
        using var body = JsonDocument.Parse(handler.Body!);
        var root = body.RootElement;
        Assert.Equal("Stray Pets Adoption Platform <no-reply@example.com>", root.GetProperty("from").GetString());
        Assert.Equal(["adopter@example.com"], root.GetProperty("to").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("Your code", root.GetProperty("subject").GetString());
        Assert.Equal("Code: 123456", root.GetProperty("text").GetString());
        Assert.Equal("<p>Code: 123456</p>", root.GetProperty("html").GetString());
    }

    [Fact]
    public async Task A_plain_text_message_sends_no_html()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, """{"id":"abc"}""");

        await Sender(handler).SendAsync(new EmailMessage("adopter@example.com", "Subject", "Body"));

        using var body = JsonDocument.Parse(handler.Body!);
        Assert.False(body.RootElement.TryGetProperty("html", out _));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData((HttpStatusCode)429)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_refusal_becomes_an_email_delivery_exception(HttpStatusCode status)
    {
        var handler = new RecordingHandler(status, """{"statusCode":403,"message":"The domain is not verified.","name":"validation_error"}""");

        var ex = await Assert.ThrowsAsync<EmailDeliveryException>(() => Sender(handler).SendAsync(new EmailMessage("a@example.com", "S", "B")));
        Assert.Contains(((int)status).ToString(), ex.Message);
        Assert.DoesNotContain("re_test_key", ex.Message);
    }

    [Fact]
    public async Task An_unreachable_api_becomes_an_email_delivery_exception()
    {
        var handler = new RecordingHandler(new HttpRequestException("No route to host"));

        var ex = await Assert.ThrowsAsync<EmailDeliveryException>(() => Sender(handler).SendAsync(new EmailMessage("a@example.com", "S", "B")));
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Resend_is_used_whenever_the_key_and_sender_are_set(string environment)
    {
        var sender = ResolveSender(environment, new()
        {
            ["RESEND_API_KEY"] = "re_test_key",
            ["Resend:FromAddress"] = "no-reply@example.com",
            ["Smtp:Host"] = "smtp.gmail.com",
            ["Smtp:Username"] = "user",
            ["Smtp:Password"] = "password",
            ["Smtp:FromAddress"] = "user@example.com",
        });

        Assert.IsType<ResendEmailSender>(sender);
    }

    [Fact]
    public void Resend_ApiKey_setting_takes_precedence_over_the_environment_variable()
    {
        var options = ResendOptions.From(Configuration(new() { ["RESEND_API_KEY"] = "from-variable", ["Resend:ApiKey"] = "from-section" }));

        Assert.Equal("from-section", options.ApiKey);
    }

    [Fact]
    public void Development_without_Resend_logs_emails()
    {
        Assert.IsType<LoggingEmailSender>(ResolveSender("Development", []));
    }

    [Fact]
    public void Local_QA_without_Resend_can_still_use_SMTP()
    {
        var sender = ResolveSender("Staging", new()
        {
            ["Smtp:Host"] = "smtp.gmail.com",
            ["Smtp:Username"] = "user",
            ["Smtp:Password"] = "password",
            ["Smtp:FromAddress"] = "user@example.com",
        });

        Assert.IsType<SmtpEmailSender>(sender);
    }

    [Fact]
    public void Production_without_Resend_refuses_to_start_even_with_SMTP()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ResolveSender("Production", new()
        {
            ["Smtp:Host"] = "smtp.gmail.com",
            ["Smtp:Username"] = "user",
            ["Smtp:Password"] = "password",
            ["Smtp:FromAddress"] = "user@example.com",
        }));

        Assert.Contains("RESEND_API_KEY", ex.Message);
    }

    [Fact]
    public void A_key_without_a_sender_address_is_a_configuration_error()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ResolveSender("Development", new() { ["RESEND_API_KEY"] = "re_test_key" }));

        Assert.Contains("Resend__FromAddress", ex.Message);
        Assert.DoesNotContain("re_test_key", ex.Message);
    }

    private static ResendEmailSender Sender(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = ResendEmailSender.ApiBase }, Options.Create(Settings), NullLogger<ResendEmailSender>.Instance);

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static IEmailSender ResolveSender(string environment, Dictionary<string, string?> values)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddEmail(Configuration(values), new TestEnvironment(environment));
        return services.BuildServiceProvider().GetRequiredService<IEmailSender>();
    }

    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "StrayPetsAdoption.Web";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _response = string.Empty;
        private readonly Exception? _failure;

        public RecordingHandler(HttpStatusCode status, string response) => (_status, _response) = (status, response);

        public RecordingHandler(Exception failure) => _failure = failure;

        public HttpMethod? Method { get; private set; }

        public Uri? Uri { get; private set; }

        public string? Authorization { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Uri = request.RequestUri;
            Authorization = request.Headers.Authorization?.ToString();
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            if (_failure is not null)
            {
                throw _failure;
            }

            return new HttpResponseMessage(_status) { Content = new StringContent(_response) };
        }
    }
}
