using System.Collections.Frozen;

namespace Trynet.Api.Events;

public static class TrynetEventCategories
{
    public const string Sources = "sources";
    public const string Mail = "mail";
    public const string Ai = "ai";
    public const string Daily = "daily";
    public const string Lists = "lists";
    public const string Other = "other";

    public static readonly IReadOnlyList<string> All = [Sources, Mail, Ai, Daily, Lists, Other];
}

public sealed record TrynetEventDefinition(string Category, LogLevel Level);

public static class TrynetEventCodes
{

    public const string SourceFetchFailed = "source.fetch-failed";
    public const string SourceManualFetchFailed = "source.manual-fetch-failed";
    public const string SourceZeroResults = "source.zero-results";
    public const string SourceFailedRepeatedly = "source.failed-repeatedly";
    public const string SourcePageUnreadable = "source.page-unreadable";
    public const string SourceFetchCrashed = "source.fetch-crashed";
    public const string ManualAdPageUnreadable = "source.manual-ad-page";

    public const string MailStopped = "mail.stopped";
    public const string MailCrashed = "mail.crashed";
    public const string MailAccessDenied = "mail.access-denied";
    public const string MailNotInterpreted = "mail.not-interpreted";
    public const string MailPartial = "mail.partial";

    public const string AiDenied = "ai.denied";
    public const string AiAnalysisFailed = "ai.analysis-failed";
    public const string AiAnalysisUnknownCandidate = "ai.analysis-unknown-candidate";
    public const string AiAnalysisNotSaved = "ai.analysis-not-saved";
    public const string AiIndividualFailed = "ai.individual-failed";
    public const string AiCvFailed = "ai.cv-failed";
    public const string AiNotConfigured = "ai.not-configured";
    public const string PriceStopped = "price.stopped";
    public const string PriceCrashed = "price.crashed";

    public const string DailyCrashed = "daily.crashed";
    public const string DailyFunnelFailed = "daily.funnel-failed";
    public const string DailyTopFailed = "daily.top-failed";
    public const string DailyAnalysisFailed = "daily.analysis-failed";
    public const string DailyNoticeFailed = "daily.notice-failed";

    public const string VocabularyEmpty = "lists.vocabulary-empty";
    public const string RolesEmpty = "lists.roles-empty";
    public const string ProfileUnresolvedCompetences = "lists.unresolved-competences";
    public const string VersionUnreadable = "lists.version-unreadable";
    public const string VersionIncomplete = "lists.version-incomplete";

    public const string RequestCrashed = "other.request-crashed";

    public static readonly FrozenDictionary<string, TrynetEventDefinition> Definitions = new Dictionary<string, TrynetEventDefinition>
    {
        [SourceFetchFailed] = new(TrynetEventCategories.Sources, LogLevel.Error),
        [SourceManualFetchFailed] = new(TrynetEventCategories.Sources, LogLevel.Error),
        [SourceZeroResults] = new(TrynetEventCategories.Sources, LogLevel.Warning),
        [SourceFailedRepeatedly] = new(TrynetEventCategories.Sources, LogLevel.Error),
        [SourcePageUnreadable] = new(TrynetEventCategories.Sources, LogLevel.Warning),
        [SourceFetchCrashed] = new(TrynetEventCategories.Sources, LogLevel.Error),
        [ManualAdPageUnreadable] = new(TrynetEventCategories.Sources, LogLevel.Warning),

        [MailStopped] = new(TrynetEventCategories.Mail, LogLevel.Warning),
        [MailCrashed] = new(TrynetEventCategories.Mail, LogLevel.Error),
        [MailAccessDenied] = new(TrynetEventCategories.Mail, LogLevel.Warning),
        [MailNotInterpreted] = new(TrynetEventCategories.Mail, LogLevel.Warning),
        [MailPartial] = new(TrynetEventCategories.Mail, LogLevel.Warning),

        [AiDenied] = new(TrynetEventCategories.Ai, LogLevel.Error),
        [AiAnalysisFailed] = new(TrynetEventCategories.Ai, LogLevel.Error),
        [AiAnalysisUnknownCandidate] = new(TrynetEventCategories.Ai, LogLevel.Error),
        [AiAnalysisNotSaved] = new(TrynetEventCategories.Ai, LogLevel.Error),
        [AiIndividualFailed] = new(TrynetEventCategories.Ai, LogLevel.Error),
        [AiCvFailed] = new(TrynetEventCategories.Ai, LogLevel.Warning),
        [AiNotConfigured] = new(TrynetEventCategories.Ai, LogLevel.Warning),
        [PriceStopped] = new(TrynetEventCategories.Ai, LogLevel.Warning),
        [PriceCrashed] = new(TrynetEventCategories.Ai, LogLevel.Error),

        [DailyCrashed] = new(TrynetEventCategories.Daily, LogLevel.Error),
        [DailyFunnelFailed] = new(TrynetEventCategories.Daily, LogLevel.Warning),
        [DailyTopFailed] = new(TrynetEventCategories.Daily, LogLevel.Warning),
        [DailyAnalysisFailed] = new(TrynetEventCategories.Daily, LogLevel.Warning),
        [DailyNoticeFailed] = new(TrynetEventCategories.Daily, LogLevel.Warning),

        [VocabularyEmpty] = new(TrynetEventCategories.Lists, LogLevel.Error),
        [RolesEmpty] = new(TrynetEventCategories.Lists, LogLevel.Error),
        [ProfileUnresolvedCompetences] = new(TrynetEventCategories.Lists, LogLevel.Warning),
        [VersionUnreadable] = new(TrynetEventCategories.Lists, LogLevel.Warning),
        [VersionIncomplete] = new(TrynetEventCategories.Lists, LogLevel.Warning),

        [RequestCrashed] = new(TrynetEventCategories.Other, LogLevel.Error),
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
