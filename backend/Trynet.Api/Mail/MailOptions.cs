namespace Trynet.Api.Mail;

public sealed class MailOptions
{
    public const string SectionName = "Mail";

    public string Mailbox { get; set; } = "";

    public string LocalFolder { get; set; } = "../../demo-mail";

    public static IServiceCollection AddMailOptions(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MailOptions>()
            .Bind(configuration.GetSection(SectionName))
            .Validate(o => o.Mailbox.Contains('@'), "Mail:Mailbox måste vara brevlådans adress.")
            .ValidateOnStart();
        return services;
    }
}
