namespace StrayPetsAdoption.Web.Services.Email;

public static class EmailServiceCollectionExtensions
{
    // A slow provider must not hang the visitor for HttpClient's default of 100 seconds.
    private static readonly TimeSpan ResendTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Registers the sender chosen by <see cref="EmailSelection"/>.</summary>
    public static IServiceCollection AddEmail(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var email = configuration.GetSection(EmailOptions.SectionName);
        var resend = configuration.GetSection(ResendOptions.SectionName);
        var smtp = configuration.GetSection(SmtpOptions.SectionName);
        services.Configure<EmailOptions>(email);
        services.Configure<ResendOptions>(resend);
        services.Configure<SmtpOptions>(smtp);

        var selection = EmailSelection.Choose(
            email.Get<EmailOptions>() ?? new EmailOptions(),
            resend.Get<ResendOptions>() ?? new ResendOptions(),
            smtp.Get<SmtpOptions>() ?? new SmtpOptions(),
            environment);
        services.AddSingleton(selection);

        switch (selection.Provider)
        {
            case EmailProvider.Resend:
                services.AddHttpClient<IEmailSender, ResendEmailSender>(client => client.Timeout = ResendTimeout);
                break;
            case EmailProvider.Smtp:
                services.AddTransient<IEmailSender, SmtpEmailSender>();
                break;
            case EmailProvider.Log:
                services.AddTransient<IEmailSender, LoggingEmailSender>();
                break;
            default:
                services.AddTransient<IEmailSender, UnavailableEmailSender>();
                break;
        }

        return services;
    }

    /// <summary>Writes the provider in use, and any problem with the settings, to the startup log.</summary>
    public static void LogEmailProvider(this WebApplication app)
    {
        var selection = app.Services.GetRequiredService<EmailSelection>();
        if (selection.Provider == EmailProvider.None)
        {
            app.Logger.LogError("Email is off: {Problem} Verification codes cannot be delivered.", selection.Problem);
        }
        else if (selection.Provider == EmailProvider.Log)
        {
            app.Logger.LogWarning(
                "Emails are not sent: codes are written to this log. {Problem}", selection.Problem ?? "Email:Provider is Log.");
        }
        else
        {
            app.Logger.LogInformation("Emails are sent through {Provider}.", selection.Provider);
        }
    }
}
