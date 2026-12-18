namespace Trynet.Api.Mail;

public sealed class MailboxAccessDeniedException(string mailbox)
    : Exception($"Du har inte åtkomst till brevlådan {mailbox}.")
{
    public const string Code = "mailbox-access-denied";
}

public enum MailboxFailure { Unknown, Http, Timeout, Network, InvalidNextLink, RepeatedPage }

public sealed class MailboxUnavailableException(MailboxFailure reason = MailboxFailure.Unknown, int? httpStatus = null)
    : Exception(reason switch
    {
        MailboxFailure.InvalidNextLink or MailboxFailure.RepeatedPage => "Mejlhämtningen stoppades vid nästa sida från Microsoft. Kontakta administratören.",
        MailboxFailure.Timeout => "Microsofts mejltjänst svarade inte inom tidsgränsen. Försök igen om en stund.",
        MailboxFailure.Network => "Trynet kunde inte ansluta till Microsofts mejltjänst. Försök igen om en stund.",
        MailboxFailure.Http when httpStatus == 429 => "Microsoft begränsar mejlhämtningen just nu. Försök igen om en stund.",
        MailboxFailure.Http => "Microsoft kunde inte genomföra mejlhämtningen. Kontakta administratören om felet kvarstår.",
        _ => "Brevlådan svarar inte just nu. Försök igen om en stund."
    })
{
    public const string Code = "mailbox-unavailable";
    public MailboxFailure Reason { get; } = reason;
    public int? HttpStatus { get; } = httpStatus;
}
