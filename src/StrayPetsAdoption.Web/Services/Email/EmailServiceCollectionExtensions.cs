namespace StrayPetsAdoption.Web.Services.Email;

public static class EmailServiceCollectionExtensions
{
    /// <summary>Sends through SMTP in every environment when it is fully configured; otherwise logs emails.</summary>
    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(SmtpOptions.SectionName);
        services.Configure<SmtpOptions>(section);

        var smtp = section.Get<SmtpOptions>() ?? new SmtpOptions();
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
