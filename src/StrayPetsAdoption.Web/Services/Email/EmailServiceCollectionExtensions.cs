using Microsoft.Extensions.Options;

namespace StrayPetsAdoption.Web.Services.Email;

public static class EmailServiceCollectionExtensions
{
    /// <summary>
    /// Chooses how email is sent. Everything else depends only on <see cref="IEmailSender"/>.
    /// <list type="number">
    /// <item>Resend over HTTPS whenever RESEND_API_KEY and Resend:FromAddress are set, in any environment.</item>
    /// <item>Production without Resend: startup stops. SMTP ports are blocked on Railway, and logging the
    /// messages would put sign-in codes in the server logs.</item>
    /// <item>Elsewhere: SMTP when fully configured (local QA with Gmail), otherwise the codes are logged.</item>
    /// </list>
    /// </summary>
    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var smtpSection = configuration.GetSection(SmtpOptions.SectionName);
        services.Configure<SmtpOptions>(smtpSection);

        var resend = ResendOptions.From(configuration);
        if (resend.HasApiKey && !resend.IsConfigured)
        {
            throw new InvalidOperationException(
                $"{ResendOptions.ApiKeyVariable} is set but Resend:FromAddress is not. Set Resend__FromAddress to an address on a domain verified in Resend.");
        }

        if (resend.IsConfigured)
        {
            services.AddSingleton(Options.Create(resend));
            services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
            {
                client.BaseAddress = ResendEmailSender.ApiBase;
                client.Timeout = ResendEmailSender.Timeout;
            });
            return services;
        }

        if (environment.IsProduction())
        {
            throw new InvalidOperationException(
                $"Email is not configured. In Production set {ResendOptions.ApiKeyVariable} and Resend__FromAddress; SMTP and the logging fallback are not used.");
        }

        var smtp = smtpSection.Get<SmtpOptions>() ?? new SmtpOptions();
        if (smtp.IsConfigured)
        {
            services.AddTransient<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.AddTransient<IEmailSender, LoggingEmailSender>();
        }

        return services;
    }
}
