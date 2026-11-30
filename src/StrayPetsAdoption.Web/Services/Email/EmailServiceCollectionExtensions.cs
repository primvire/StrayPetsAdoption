namespace StrayPetsAdoption.Web.Services.Email;

public static class EmailServiceCollectionExtensions
{
    /// <summary>Logs emails in Development or when SMTP is not configured; otherwise sends through SMTP.</summary>
    public static IServiceCollection AddEmail(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection(SmtpOptions.SectionName);
        services.Configure<SmtpOptions>(section);

        var smtp = section.Get<SmtpOptions>() ?? new SmtpOptions();
        if (environment.IsDevelopment() || !smtp.IsConfigured)
        {
            services.AddTransient<IEmailSender, LoggingEmailSender>();
        }
        else
        {
            services.AddTransient<IEmailSender, SmtpEmailSender>();
        }

        return services;
    }
}
