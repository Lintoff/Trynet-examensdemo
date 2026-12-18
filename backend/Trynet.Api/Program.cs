using Trynet.Api.Ai.Price;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using Azure.Core;
using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Trynet.Api.Ai;
using Trynet.Api.Ai.CvImport;
using Trynet.Api.Api;
using Trynet.Api.Candidates;

using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Graph;
using Trynet.Api.Identity;
using Trynet.Api.Mail;
using Trynet.Api.Mail.Parsers;
using Trynet.Api.Matching;
using Trynet.Api.Sources;
using Trynet.Api.Sources.Manual;
using Trynet.Api.Sync;
using Trynet.Api.Telemetry;
using Trynet.Api.Events;

var builder = WebApplication.CreateBuilder(args);

var databaseAuthentication = DatabaseRegistration.AddTrynetDatabase(builder.Services, builder.Configuration);

var telemetryEnabled = TelemetryRegistration.AddTrynetTelemetry(builder);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddScoped<IAssignmentFetcher, DemoAssignmentFetcher>();
builder.Services.AddScoped<AssignmentIngestService>();

builder.Services.AddHttpClient<AdPageReader>(client =>
{
    client.Timeout = AdPageReader.Timeout + TimeSpan.FromSeconds(1);
    client.DefaultRequestHeaders.UserAgent.Add(
        new ProductInfoHeaderValue("Trynet", "1.0"));
    client.DefaultRequestHeaders.UserAgent.Add(
        new ProductInfoHeaderValue("(intern uppdragsbevakning, Exempelbolaget)"));
})
    .ConfigurePrimaryHttpMessageHandler(PublicUrlGuard.CreateHandler)
    .RemoveAllLoggers();
builder.Services.AddScoped<ManualAssignmentHandler>();

builder.Services.AddOptions<AssignmentFetchOptions>()
    .Bind(builder.Configuration.GetSection(AssignmentFetchOptions.SectionName))
    .Validate(o => o.Interval > TimeSpan.Zero, "AssignmentFetch:Interval måste vara större än noll.")
    .Validate(o => o.FailureAlertThreshold > 0, "AssignmentFetch:FailureAlertThreshold måste vara större än noll.")
    .ValidateOnStart();

AssignmentVisibilityOptions.AddAssignmentVisibilityOptions(builder.Services, builder.Configuration);
builder.Services.AddScoped<AssignmentVisibility>();
builder.Services.AddScoped<AssignmentListHandler>();
builder.Services.AddScoped<SavedAssignmentsHandler>();
builder.Services.AddScoped<SavedSearchesHandler>();

builder.Services.AddSingleton<AssignmentFetchLocks>();
builder.Services.AddSingleton<AssignmentFetchFailureTracker>();
builder.Services.AddScoped<AssignmentFetchJob>();
builder.Services.AddScoped<ManualAssignmentFetchHandler>();
builder.Services.AddHostedService<AssignmentFetchBackgroundService>();

var useStubCurrentUser = CurrentUserStartupValidator.ShouldUseStub(builder.Environment.EnvironmentName);
if (useStubCurrentUser)
{
    builder.Services.AddScoped<ICurrentUser>(_ => new StubCurrentUser(isAdmin: true, isSuperAdmin: true));
}
else
{
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, EasyAuthCurrentUser>();
}

MailOptions.AddMailOptions(builder.Services, builder.Configuration);
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddScoped<IMailboxReader>(sp => new LocalEmlMailboxReader(
        Path.GetFullPath(Path.Combine(
            builder.Environment.ContentRootPath,
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MailOptions>>().Value.LocalFolder)),
        sp.GetRequiredService<ILogger<LocalEmlMailboxReader>>()));
}
else
{
    builder.Services.AddScoped<IGraphUserToken, EasyAuthGraphUserToken>();
    builder.Services.AddHttpClient<IMailboxReader, GraphMailboxReader>(client =>
    {
        client.BaseAddress = new Uri("https://graph.microsoft.com/v1.0/");
        client.Timeout = TimeSpan.FromSeconds(30);
    });
}
builder.Services.AddSingleton<IMailAssignmentParser, DemoSourceJMailParser>();
builder.Services.AddSingleton<IMailAssignmentParser, DemoSourceKMailParser>();
builder.Services.AddScoped<MailImportService>();
builder.Services.AddSingleton<MailImportLock>();
builder.Services.AddScoped<MailImportHandler>();

builder.Services.AddOptions<AuthOptions>()
    .Bind(builder.Configuration.GetSection(AuthOptions.SectionName))
    .Validate(o => o.IsValid(), "Auth:AdminObjectIds och Auth:SuperAdminObjectIds får bara innehålla Entra-objekt-ID:n (Guid).")
    .ValidateOnStart();

CurrentUserStartupValidator.ValidateStubIsOnlyUsedInDevelopment(
    registeringStubCurrentUser: useStubCurrentUser, builder.Environment.EnvironmentName);

var aiFoundryOptions = builder.Configuration.GetSection(AiFoundryOptions.SectionName).Get<AiFoundryOptions>()
    ?? new AiFoundryOptions();
var resolvedAiClientKind = AiClientRegistration.Resolve(aiFoundryOptions);

AiClientRegistration.ValidateEnvironment(resolvedAiClientKind, builder.Environment.EnvironmentName);

switch (resolvedAiClientKind)
{
    case ResolvedAiClientKind.Foundry:
        builder.Services.AddHttpClient<IProfileAdditionsClient, FoundryProfileAdditionsClient>(client =>
        {
            client.BaseAddress = new Uri(aiFoundryOptions.Endpoint!);
            client.Timeout = aiFoundryOptions.Timeout;
        });
        builder.Services.AddHttpClient<IMailExtractionClient, FoundryMailExtractionClient>(client =>
        {
            client.BaseAddress = new Uri(aiFoundryOptions.Endpoint!);
            client.Timeout = TimeSpan.FromSeconds(90);
        });

        builder.Services.AddHttpClient<IPriceExtractionClient, FoundryPriceExtractionClient>(client =>
        {
            client.BaseAddress = new Uri(aiFoundryOptions.Endpoint!);
            client.Timeout = aiFoundryOptions.Timeout;
        });
        builder.Services.AddSingleton(aiFoundryOptions);
        builder.Services.AddSingleton(MatchPromptBuilder.Current);
        builder.Services.AddSingleton(AiAnalysisIdentity.ForFoundry(aiFoundryOptions));
        builder.Services.AddSingleton<TokenCredential>(new DefaultAzureCredential());
        builder.Services.AddHttpClient<IAiClient, FoundryAiClient>(client =>
        {
            client.BaseAddress = new Uri(aiFoundryOptions.Endpoint!);
            client.Timeout = aiFoundryOptions.Timeout;
        });

        builder.Services.AddHttpClient<ICvExtractionClient, FoundryCvExtractionClient>(client =>
        {
            client.BaseAddress = new Uri(aiFoundryOptions.Endpoint!);
            client.Timeout = aiFoundryOptions.Timeout;
        });
        break;
    case ResolvedAiClientKind.Fake:
    default:
        builder.Services.AddSingleton<IAiClient, FakeAiClient>();
        builder.Services.AddSingleton(AiAnalysisIdentity.Fake);
        builder.Services.AddSingleton<ICvExtractionClient, FakeCvExtractionClient>();
        builder.Services.AddSingleton<IProfileAdditionsClient, UnavailableProfileAdditionsClient>();
        builder.Services.AddSingleton<IMailExtractionClient, UnavailableMailExtractionClient>();

        builder.Services.AddSingleton<IPriceExtractionClient, UnavailablePriceExtractionClient>();
        break;
}

AiAnalysisOptions.AddAiAnalysisOptions(builder.Services, builder.Configuration);

builder.Services.AddSingleton(typeof(ResolvedAiClientKind), resolvedAiClientKind);

builder.Services.AddSingleton<ICandidateMasker, CandidateMasker>();

builder.Services.AddScoped<ICandidateReader, DatabaseCandidateReader>();

builder.Services.AddSingleton<DatabaseCompetenceVocabulary>();
builder.Services.AddSingleton<ICompetenceVocabulary>(sp => sp.GetRequiredService<DatabaseCompetenceVocabulary>());

builder.Services.AddSingleton<AssignmentTermMatcher>();

builder.Services.AddSingleton<AssignmentSnapshotCache>();
builder.Services.AddScoped<AssignmentMatchesHandler>();
builder.Services.AddScoped<AssignmentTopScoresHandler>();

builder.Services.AddScoped<TopAssignmentsSelector>();
builder.Services.AddScoped<CandidateTopAssignmentsHandler>();

builder.Services.AddScoped<IndividualAiAnalysisService>();

TopAnalysisJobOptions.AddTopAnalysisJobOptions(builder.Services, builder.Configuration);
builder.Services.AddScoped<DailyTopAnalysisJob>();

builder.Services.AddScoped<AssignmentFunnel>();
builder.Services.AddHostedService<DailyTopAnalysisBackgroundService>();

builder.Services.AddSingleton<DatabaseRoleList>();

builder.Services.AddSingleton<DatabaseLocationList>();

builder.Services.AddScoped<AssignmentPriceReader>();
builder.Services.AddScoped<AssignmentLocationsHandler>();
builder.Services.AddScoped<LocationAdminHandler>();
builder.Services.AddScoped<MarketRadarHandler>();
builder.Services.AddScoped<AssignmentAiAnalysisHandler>();

builder.Services.AddScoped<VocabularyAdminHandler>();
builder.Services.AddScoped<VocabularyImportHandler>();
builder.Services.AddScoped<VocabularyMergeHandler>();
builder.Services.AddScoped<RoleAdminHandler>();
builder.Services.AddScoped<IConsultantIdAllocator, PostgresConsultantIdAllocator>();
builder.Services.AddScoped<CandidateAdminHandler>();
builder.Services.AddScoped<CandidateReadHandler>();
builder.Services.AddScoped<CandidateOwnProfileHandler>();
builder.Services.AddScoped<CandidateCvImportHandler>();
builder.Services.AddScoped<CandidateSuggestionsHandler>();
builder.Services.AddScoped<AiAnalysisFeedbackHandler>();
builder.Services.AddScoped<AiFeedbackOverviewHandler>();
builder.Services.AddScoped<NoticeHandler>();
builder.Services.AddScoped<NoticeAdminHandler>();
builder.Services.AddScoped<TrynetFeedbackHandler>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LocalAlertSink>();
builder.Services.AddSingleton<IAlertSink>(sp => sp.GetRequiredService<LocalAlertSink>());

builder.Services.AddSingleton<TrynetEventRecorder>();
builder.Services.AddScoped<TrynetEventsHandler>();

var app = builder.Build();

if (telemetryEnabled)
{
    app.Logger.LogInformation("Telemetri till Grafana Cloud är påslagen (tvättad mot TelemetryAllowlist).");
}
else
{
    app.Logger.LogInformation("Telemetri till Grafana Cloud är avstängd (OTEL_EXPORTER_OTLP_ENDPOINT saknas).");
}

if (resolvedAiClientKind == ResolvedAiClientKind.Fake)
{

    app.Logger.LogEvent(null, new TrynetEvent(TrynetEventCodes.AiNotConfigured), null,
        "Ingen Foundry-konfiguration (Ai:Foundry:Endpoint/ModelVersion saknas) — kör mot den " +
        "fejkade AI-klienten. Riktiga AI-svar kräver att båda sätts, se README.md i examensdemons rot.");
}

bool migrated;
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<TrynetDbContext>();
    migrated = DatabaseMigrationStartup.TryMigrate(
        () => db.Database.Migrate(), app.Logger, databaseAuthentication);
}

if (!migrated)
{

    Environment.ExitCode = 1;
    await app.DisposeAsync();
    return;
}

await app.Services.GetRequiredService<DatabaseCompetenceVocabulary>().LoadAsync(CancellationToken.None);
await app.Services.GetRequiredService<DatabaseRoleList>().LoadAsync(CancellationToken.None);
await app.Services.GetRequiredService<DatabaseLocationList>().LoadAsync(CancellationToken.None);

var frontendPath = Path.GetFullPath(Path.Combine(
    app.Environment.ContentRootPath, builder.Configuration["Frontend:Path"] ?? "../../frontend"));

{
    using var scope = app.Services.CreateScope();
    await VersionNoticeSync.SyncAsync(scope.ServiceProvider.GetRequiredService<TrynetDbContext>(),
        Path.Combine(frontendPath, "version.json"), app.Services.GetRequiredService<TimeProvider>().GetUtcNow(), app.Logger, CancellationToken.None,
        app.Services.GetRequiredService<TrynetEventRecorder>());
}

if (resolvedAiClientKind == ResolvedAiClientKind.Fake && !app.Environment.IsDevelopment())
{
    await app.Services.GetRequiredService<TrynetEventRecorder>().RecordAsync(new TrynetEvent(TrynetEventCodes.AiNotConfigured));
}
var frontendFiles = new PhysicalFileProvider(frontendPath);

app.UseRouting();
app.UseMiddleware<UnhandledExceptionEventMiddleware>();

if (!useStubCurrentUser)
{
    app.UseMiddleware<EasyAuthRequiredMiddleware>();
}

app.UseMiddleware<CsrfHeaderMiddleware>();

app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = frontendFiles });

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = frontendFiles,
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
});

app.MapGet("/health", async (TrynetDbContext db, LocalAlertSink alertSink, CancellationToken ct) =>
{
    if (!await db.Database.CanConnectAsync(ct))
    {
        return Results.StatusCode(503);
    }

    if (alertSink.HasActiveAlerts)
    {

        return Results.Json(
            new { status = "degraded", alerts = alertSink.ActiveAlerts.Keys },
            statusCode: 503);
    }

    return Results.Ok("OK");
});

app.MapGet("/assignments", (AssignmentListHandler handler, HttpContext http, CancellationToken ct) => handler.HandleAsync(http, ct));

app.MapGet("/saved-assignments", (SavedAssignmentsHandler handler, CancellationToken ct) => handler.ListAsync(ct));
app.MapPut("/saved-assignments/{id:guid}", (Guid id, SavedAssignmentsHandler handler, CancellationToken ct) => handler.SaveAsync(id, ct));
app.MapDelete("/saved-assignments/{id:guid}", (Guid id, SavedAssignmentsHandler handler, CancellationToken ct) => handler.RemoveAsync(id, ct));

app.MapGet("/saved-searches", (SavedSearchesHandler handler, CancellationToken ct) => handler.ListAsync(ct));
app.MapPost("/saved-searches", (SaveSearchRequest request, SavedSearchesHandler handler, CancellationToken ct) => handler.CreateAsync(request, ct));
app.MapDelete("/saved-searches/{id:guid}", (Guid id, SavedSearchesHandler handler, CancellationToken ct) => handler.DeleteAsync(id, ct));

app.MapGet("/session", async (
    ICurrentUser currentUser, IWebHostEnvironment environment,
    TrynetDbContext db, TimeProvider timeProvider, CancellationToken ct) =>
{
    await UserDisplayNames.RecordAsync(db, currentUser, timeProvider.GetUtcNow(), ct);
    return SessionDto.Create(currentUser, environment.EnvironmentName);
});

app.MapGet("/vocabulary", (ICompetenceVocabulary vocabulary) =>
    vocabulary.Entries
        .Select(e => e.Term)
        .OrderBy(t => t, StringComparer.Create(CultureInfo.GetCultureInfo("sv-SE"), ignoreCase: false))
        .ToList());

app.MapGet("/market-radar", (MarketRadarHandler handler, CancellationToken ct) => handler.HandleAsync(ct));

app.MapGet("/assignments/locations", (AssignmentLocationsHandler handler, CancellationToken ct) => handler.HandleAsync(ct));
app.MapGet("/assignments/top-scores", (string? candidate, AssignmentTopScoresHandler handler, CancellationToken ct, bool? includeSubcontractors) =>
    handler.HandleAsync(candidate, ct, includeSubcontractors ?? false));

app.MapGet("/assignments/{id:guid}/matches", (Guid id, AssignmentMatchesHandler handler, CancellationToken ct, bool? includeSubcontractors) =>
    handler.HandleAsync(id, ct, includeSubcontractors ?? false));

app.MapPost("/assignments/{id:guid}/ai-analysis", (Guid id, AssignmentAiAnalysisHandler handler, CancellationToken ct, bool? includeSubcontractors) =>
    handler.HandleAsync(id, ct, includeSubcontractors ?? false));

app.MapPut("/ai-analyses/{analysisId:guid}/ratings/{consultantId}",
    (Guid analysisId, string consultantId, AiRatingRequest request, AiAnalysisFeedbackHandler handler, CancellationToken ct) =>
        handler.SetRatingAsync(analysisId, consultantId, request, ct));
app.MapDelete("/ai-analyses/{analysisId:guid}/ratings/{consultantId}",
    (Guid analysisId, string consultantId, AiAnalysisFeedbackHandler handler, CancellationToken ct) =>
        handler.RemoveRatingAsync(analysisId, consultantId, ct));
app.MapPut("/ai-analyses/{analysisId:guid}/comment",
    (Guid analysisId, AiCommentRequest request, AiAnalysisFeedbackHandler handler, CancellationToken ct) =>
        handler.SaveCommentAsync(analysisId, request, ct));

app.MapGet("/candidates", (CandidateReadHandler handler, CancellationToken ct) => handler.ListAsync(ct));
app.MapGet("/candidates/{id:guid}", (Guid id, CandidateReadHandler handler, CancellationToken ct) => handler.GetAsync(id, ct));

app.MapGet("/candidates/{id:guid}/top-assignments", (Guid id, CandidateTopAssignmentsHandler handler, CancellationToken ct) =>
    handler.GetAsync(id, ct));

app.MapPost("/candidates/{id:guid}/top-assignments/{assignmentId:guid}/ai-analysis",
    (Guid id, Guid assignmentId, CandidateTopAssignmentsHandler handler, CancellationToken ct) =>
        handler.AnalyzeAsync(id, assignmentId, ct));

app.MapGet("/candidates/me", (CandidateOwnProfileHandler handler, CancellationToken ct) => handler.GetAsync(ct));
app.MapPost("/candidates/me", (SaveCandidateRequest request, CandidateOwnProfileHandler handler, CancellationToken ct) => handler.CreateAsync(request, ct));
app.MapPut("/candidates/me", (SaveCandidateRequest request, CandidateOwnProfileHandler handler, CancellationToken ct) => handler.UpdateAsync(request, ct));
app.MapGet("/candidates/me/vocabulary", (CandidateOwnProfileHandler handler, CancellationToken ct) => handler.VocabularyAsync(ct));
app.MapPost("/candidates/me/suggestions", (HttpRequest request, CandidateSuggestionsHandler handler, CancellationToken ct) => handler.OwnAsync(request, ct))
    .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CvTextExtractor.MaxFileBytes + 1024 * 1024));
app.MapPost("/admin/candidates/{id:guid}/suggestions", (Guid id, HttpRequest request, CandidateSuggestionsHandler handler, CancellationToken ct) => handler.AdminAsync(id, request, ct))
    .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CvTextExtractor.MaxFileBytes + 1024 * 1024));
app.MapPost("/candidates/me/from-cv", (HttpRequest request, CandidateCvImportHandler handler, CandidateOwnProfileHandler ownProfile, CancellationToken ct) =>
        handler.HandleOwnAsync(request, ownProfile, ct))
    .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CvTextExtractor.MaxFileBytes + 1024 * 1024));

app.MapGet("/admin/candidates", (CandidateAdminHandler handler, CancellationToken ct) => handler.ListAsync(ct));
app.MapGet("/admin/candidates/{id:guid}", (Guid id, CandidateAdminHandler handler, CancellationToken ct) => handler.GetAsync(id, ct));
app.MapPost("/admin/candidates", (SaveCandidateRequest request, CandidateAdminHandler handler, CancellationToken ct) => handler.CreateAsync(request, ct));
app.MapPut("/admin/candidates/{id:guid}", (Guid id, SaveCandidateRequest request, CandidateAdminHandler handler, CancellationToken ct) => handler.UpdateAsync(id, request, ct));

app.MapGet("/admin/accounts", (CandidateAdminHandler handler, CancellationToken ct) => handler.ListAccountsAsync(ct));
app.MapPut("/admin/candidates/{id:guid}/account", (Guid id, SetCandidateAccountRequest request, CandidateAdminHandler handler, CancellationToken ct) =>
    handler.SetAccountAsync(id, request, ct));

app.MapPost("/admin/candidates/from-cv", (HttpRequest request, CandidateCvImportHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct))
    .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CvTextExtractor.MaxFileBytes + 1024 * 1024));
app.MapGet("/admin/vocabulary", (VocabularyAdminHandler handler, CancellationToken ct) =>
    handler.ListAsync(ct));

app.MapPost("/admin/vocabulary/terms", (
    CreateVocabularyTermRequest request, VocabularyAdminHandler handler, CancellationToken ct) =>
    handler.CreateTermAsync(request, ct));

app.MapPut("/admin/vocabulary/terms/{id:guid}", (
    Guid id, UpdateVocabularyTermRequest request, VocabularyAdminHandler handler, CancellationToken ct) =>
    handler.RenameTermAsync(id, request, ct));

app.MapDelete("/admin/vocabulary/terms/{id:guid}", (Guid id, VocabularyAdminHandler handler, CancellationToken ct) =>
    handler.DeleteTermAsync(id, ct));

app.MapGet("/admin/vocabulary/terms/{id:guid}/usage", (Guid id, VocabularyAdminHandler handler, CancellationToken ct) =>
    handler.GetUsageAsync(id, ct));

app.MapPost("/admin/vocabulary/terms/{id:guid}/synonyms", (
    Guid id, AddVocabularySynonymRequest request, VocabularyAdminHandler handler, CancellationToken ct) =>
    handler.AddSynonymAsync(id, request, ct));

app.MapDelete("/admin/vocabulary/terms/{id:guid}/synonyms/{synonymId:guid}", (
    Guid id, Guid synonymId, VocabularyAdminHandler handler, CancellationToken ct) =>
    handler.RemoveSynonymAsync(id, synonymId, ct));

app.MapGet("/admin/vocabulary/export", (VocabularyAdminHandler handler, CancellationToken ct) => handler.ExportAsync(ct));

app.MapGet("/admin/events", (string? type, string? state, TrynetEventsHandler handler, CancellationToken ct) =>
    handler.ListAsync(type, state, ct));
app.MapPost("/admin/events/{id:guid}/state", (
    Guid id, TrynetEventStateRequest request, TrynetEventsHandler handler, CancellationToken ct) =>
    handler.SetStateAsync(id, request, ct));

app.MapPost("/admin/vocabulary/terms/{id:guid}/merge/preview", (
    Guid id, VocabularyMergeRequest request, VocabularyMergeHandler handler, CancellationToken ct) =>
    handler.PreviewAsync(id, request, ct));
app.MapPost("/admin/vocabulary/terms/{id:guid}/merge", (
    Guid id, VocabularyMergeRequest request, VocabularyMergeHandler handler, CancellationToken ct) =>
    handler.MergeAsync(id, request, ct));
app.MapPost("/admin/vocabulary/terms/{id:guid}/synonyms/move-here", (
    Guid id, MoveVocabularySynonymRequest request, VocabularyMergeHandler handler, CancellationToken ct) =>
    handler.MoveSynonymHereAsync(id, request, ct));
app.MapPost("/admin/vocabulary/terms/{id:guid}/synonyms/{synonymId:guid}/promote", (
    Guid id, Guid synonymId, VocabularyMergeHandler handler, CancellationToken ct) =>
    handler.PromoteSynonymAsync(id, synonymId, ct));

app.MapPost("/admin/vocabulary/import/preview", (
    [Microsoft.AspNetCore.Mvc.FromBody] System.Text.Json.JsonElement file, VocabularyImportHandler handler, CancellationToken ct) =>
    handler.PreviewAsync(file, ct));
app.MapPost("/admin/vocabulary/import", (
    VocabularyImportApplyRequest request, VocabularyImportHandler handler, CancellationToken ct) =>
    handler.ApplyAsync(request, ct));
app.MapGet("/admin/vocabulary/import/latest", (VocabularyImportHandler handler, CancellationToken ct) => handler.LatestAsync(ct));

app.MapGet("/admin/ai-feedback", (AiFeedbackOverviewHandler handler, CancellationToken ct) => handler.ListAsync(ct));

app.MapGet("/notices", (NoticeHandler handler, CancellationToken ct) => handler.ListAsync(ct));
app.MapPost("/notices/read", (NoticeHandler handler, CancellationToken ct) => handler.MarkReadAsync(ct));

app.MapPost("/trynet-feedback", (TrynetFeedbackRequest request, TrynetFeedbackHandler handler, CancellationToken ct) => handler.SendAsync(request, ct));
app.MapGet("/admin/trynet-feedback", (TrynetFeedbackHandler handler, CancellationToken ct) => handler.ListAsync(ct));

app.MapGet("/admin/notices", (NoticeAdminHandler handler, CancellationToken ct) => handler.ListAsync(ct));
app.MapPost("/admin/notices", (SaveNoticeRequest request, NoticeAdminHandler handler, CancellationToken ct) => handler.CreateAsync(request, ct));
app.MapPut("/admin/notices/{id:guid}", (Guid id, SaveNoticeRequest request, NoticeAdminHandler handler, CancellationToken ct) =>
    handler.UpdateAsync(id, request, ct));
app.MapDelete("/admin/notices/{id:guid}", (Guid id, NoticeAdminHandler handler, CancellationToken ct) => handler.DeleteAsync(id, ct));

app.MapGet("/admin/roles", (RoleAdminHandler handler, CancellationToken ct) => handler.ListAsync(ct));
app.MapPost("/admin/roles", (CreateRoleRequest request, RoleAdminHandler handler, CancellationToken ct) =>
    handler.CreateAsync(request, ct));
app.MapPut("/admin/roles/{id:guid}", (Guid id, UpdateRoleRequest request, RoleAdminHandler handler, CancellationToken ct) =>
    handler.UpdateAsync(id, request, ct));
app.MapDelete("/admin/roles/{id:guid}", (Guid id, RoleAdminHandler handler, CancellationToken ct) =>
    handler.DeleteAsync(id, ct));
app.MapPost("/admin/roles/{id:guid}/synonyms", (
    Guid id, AddRoleSynonymRequest request, RoleAdminHandler handler, CancellationToken ct) =>
    handler.AddSynonymAsync(id, request, ct));
app.MapDelete("/admin/roles/{id:guid}/synonyms/{synonymId:guid}", (
    Guid id, Guid synonymId, RoleAdminHandler handler, CancellationToken ct) =>
    handler.RemoveSynonymAsync(id, synonymId, ct));
app.MapGet("/admin/roles/export", (RoleAdminHandler handler) => handler.Export());

app.MapGet("/admin/locations", (LocationAdminHandler handler, CancellationToken ct) => handler.ListAsync(ct));
app.MapPost("/admin/locations", (CreateLocationRequest request, LocationAdminHandler handler, CancellationToken ct) =>
    handler.CreateAsync(request, ct));
app.MapPut("/admin/locations/{id:guid}", (Guid id, UpdateLocationRequest request, LocationAdminHandler handler, CancellationToken ct) =>
    handler.UpdateAsync(id, request, ct));
app.MapDelete("/admin/locations/{id:guid}", (Guid id, LocationAdminHandler handler, CancellationToken ct) =>
    handler.DeleteAsync(id, ct));
app.MapPost("/admin/locations/{id:guid}/synonyms", (
    Guid id, AddLocationSynonymRequest request, LocationAdminHandler handler, CancellationToken ct) =>
    handler.AddSynonymAsync(id, request, ct));
app.MapDelete("/admin/locations/{id:guid}/synonyms/{synonymId:guid}", (
    Guid id, Guid synonymId, LocationAdminHandler handler, CancellationToken ct) =>
    handler.RemoveSynonymAsync(id, synonymId, ct));
app.MapGet("/admin/locations/export", (LocationAdminHandler handler, CancellationToken ct) => handler.ExportAsync(ct));
app.MapGet("/admin/locations/unrecognized", (LocationAdminHandler handler, CancellationToken ct) => handler.UnrecognizedAsync(ct));

app.MapPost("/fetch/{source}", (AssignmentSource source, ManualAssignmentFetchHandler handler, CancellationToken ct) =>
    handler.HandleAsync(source, ct));

app.MapPost("/assignments/manual", (AddAssignmentRequest request, ManualAssignmentHandler handler, CancellationToken ct) =>
    handler.HandleAsync(request, ct));

app.MapPost("/mail/import", (MailImportHandler handler, CancellationToken ct) => handler.HandleAsync(ct));

app.MapGet("/telemetry/frontend-config", (ICurrentUser currentUser, IConfiguration configuration, IWebHostEnvironment environment) =>
    FrontendTelemetryConfig.Handle(currentUser, configuration, environment));

app.Run();
