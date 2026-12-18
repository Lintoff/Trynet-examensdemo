using Trynet.Api.Data;

namespace Trynet.Api.Events;

public static class TrynetEventTexts
{

    public static string Title(TrynetEventEntity e, string? mailDomain = null)
    {
        var source = SourceLabel(e.Source);
        var reason = ReasonText(e.HttpStatus, e.Reason);
        var from = string.IsNullOrEmpty(mailDomain) ? "" : " från " + mailDomain;
        return e.Code switch
        {
            TrynetEventCodes.SourceFetchFailed => $"Hämtningen från {source} misslyckades: {reason}.",
            TrynetEventCodes.SourceManualFetchFailed => $"Läs in nya uppdrag från {source} misslyckades: {reason}.",
            TrynetEventCodes.SourceZeroResults => $"{source} gav inga uppdrag. Sajten kan ha ändrat utseende eller ha inga uppdrag just nu.",
            TrynetEventCodes.SourceFailedRepeatedly => $"{source} har misslyckats {(e.Number is { } n ? n.ToString() : "flera")} gånger i rad. Senaste orsak: {reason}.",
            TrynetEventCodes.SourcePageUnreadable => $"En annonssida hos {source} gick inte att läsa: {reason}.",
            TrynetEventCodes.SourceFetchCrashed => $"Den schemalagda hämtningen stoppades av ett fel: {reason}. Den görs igen vid nästa intervall.",
            TrynetEventCodes.ManualAdPageUnreadable => $"Annonssidan hos {e.Host} gick inte att läsa när ett uppdrag lades till: {reason}.",

            TrynetEventCodes.MailStopped => $"Läs in mejl stoppades: {reason}.",
            TrynetEventCodes.MailCrashed => $"Läs in mejl misslyckades: {reason}.",
            TrynetEventCodes.MailAccessDenied => "Den som läste in mejl fick inte läsa brevlådan (403). Behörigheten till brevlådan behöver kontrolleras.",
            TrynetEventCodes.MailNotInterpreted => $"Ett mejl{from} kunde inte tolkas: {reason}.",
            TrynetEventCodes.MailPartial => $"Ett mejl{from} hade inte hela annonsen. Uppdragen är sparade.",

            TrynetEventCodes.AiDenied => $"Foundry nekade AI-anropet för {e.Function} ({reason}). Webbappens behörighet i Azure behöver kontrolleras.",
            TrynetEventCodes.AiAnalysisFailed => $"AI-analysen av ett uppdrag misslyckades: {reason}.",
            TrynetEventCodes.AiAnalysisUnknownCandidate => "AI-analysen nämnde en konsult som inte fanns med och sparades inte.",
            TrynetEventCodes.AiAnalysisNotSaved => e.Function == TrynetEventFunctions.Individual
                ? $"Den enskilda AI-analysen gjordes men kunde inte sparas: {reason}."
                : $"AI-analysen gjordes men kunde inte sparas: {reason}.",
            TrynetEventCodes.AiIndividualFailed => $"Den enskilda AI-analysen misslyckades: {reason}.",
            TrynetEventCodes.AiCvFailed => $"AI:n kunde inte läsa ett CV: {reason}. CV:t sparas aldrig, så det kan inte visas.",
            TrynetEventCodes.AiNotConfigured => "AI är inte inställt: Trynet använder den fejkade AI-klienten.",
            TrynetEventCodes.PriceStopped => $"Prisläsningen stoppades av ett AI-fel: {reason}. {(e.Number is { } waiting ? waiting + " uppdrag väntar" : "Resten väntar")} till nästa hämtning.",
            TrynetEventCodes.PriceCrashed => $"Prisläsningen efter hämtningen stoppades av ett fel: {reason}.",

            TrynetEventCodes.DailyCrashed => $"De dagliga topp 10-analyserna stoppades av ett fel: {reason}.",
            TrynetEventCodes.DailyFunnelFailed => $"Tratten till Grafana kunde inte räknas: {reason}.",
            TrynetEventCodes.DailyTopFailed => $"Topp 10 kunde inte räknas för en profil: {reason}.",
            TrynetEventCodes.DailyAnalysisFailed => $"Den dagliga analysen misslyckades för ett uppdrag: {reason}.",
            TrynetEventCodes.DailyNoticeFailed => "Notisen om rekommenderade uppdrag kunde inte sparas för en profil.",

            TrynetEventCodes.VocabularyEmpty => "Kompetenslistan är tom, så ingen matchning fungerar.",
            TrynetEventCodes.RolesEmpty => "Rollistan är tom, så Marknadsradarn räknar inga roller.",
            TrynetEventCodes.ProfileUnresolvedCompetences =>
                $"{(e.Number is { } count ? count + (count == 1 ? " kompetens" : " kompetenser") : "Några kompetenser")} i en profil finns inte i kompetenslistan och räknas inte i matchningen.",
            TrynetEventCodes.VersionUnreadable => "version.json kunde inte läsas, så ingen versionsnotis skapades.",
            TrynetEventCodes.VersionIncomplete => "version.json saknar version eller text, så ingen versionsnotis skapades.",

            TrynetEventCodes.RequestCrashed => $"Oväntat fel i {e.Route}: {reason}.",
            _ => $"Okänd händelse ({e.Code}).",
        };
    }

    public static string SourceLabel(string? source) => source switch
    {
        null or "" => "källan",
        "DemoSourceB" => "DemoSourceB",
        "DemoSourceC" => "DemoSourceC",
        "DemoSourceJ" => "DemoSourceJ",
        "DemoSourceK" => "DemoSourceK",
        "DemoSourceE" => "DemoSourceE",
        "DemoSourceF" => "DemoSourceF",
        "DemoSourceH" => "DemoSourceH",
        "DemoSourceI" => "DemoSourceI",
        "Graph" => "Microsoft Graph",
        _ => source,
    };

    public static string ReasonText(int? httpStatus, string? reason)
    {
        if (httpStatus is { } status)
        {
            return status switch
            {
                404 or 410 => $"sidan finns inte ({status})",
                401 or 403 => $"åtkomst nekad ({status})",
                429 => "för många anrop just nu (429)",
                >= 500 => $"fel hos motparten ({status})",
                _ => $"HTTP {status}",
            };
        }

        if (reason is not null && reason.StartsWith("HTTP ", StringComparison.Ordinal)
            && int.TryParse(reason.AsSpan(5), out var parsed))
        {
            return ReasonText(parsed, null);
        }

        return reason switch
        {
            null or "" => "okänd orsak",
            TrynetEventReasons.ZeroResults => "gav inga uppdrag",
            TrynetEventReasons.Timeout or "Timeout" => "svarade inte i tid",
            TrynetEventReasons.Network or "HttpRequestException" => "kunde inte ansluta",
            "InvalidNextLink" or "RepeatedPage" => "fel i sidlänken från Microsoft",
            "Unknown" => "okänd orsak",
            TrynetEventReasons.Blocked => "spärrad adress",
            TrynetEventReasons.TooManyRedirects => "för många omdirigeringar eller en spärrad adress",
            TrynetEventReasons.NotHtml => "sidan är inte en webbsida",
            TrynetEventReasons.TooLarge => "sidan är större än 2 MB",
            TrynetEventReasons.AiError => "AI:n svarade inte, mejlet provas igen vid nästa inläsning",
            TrynetEventReasons.Unreadable => "mejlet är tomt eller för långt",
            TrynetEventReasons.InvalidAssignment => "ett uppdrag i mejlet kunde inte sparas",
            TrynetEventReasons.NoAssignment => "inget uppdrag hittades",
            "JsonException" or "FormatException" or "NullReferenceException" or "InvalidOperationException"
                => $"svaret gick inte att läsa ({reason})",
            "DbUpdateException" or "PostgresException" or "NpgsqlException" => $"databasfel ({reason})",
            "AiClientException" => "AI-anropet misslyckades",
            "AiResponseInvalidException" => "AI:ns svar gick inte att tolka",
            "CandidateMaskingTimeoutException" => "maskeringen av kontaktuppgifter tog för lång tid",
            _ => $"oväntat fel ({reason})",
        };
    }
}
