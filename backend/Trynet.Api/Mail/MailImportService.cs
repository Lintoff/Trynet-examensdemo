using Trynet.Api.Telemetry;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Sources;

namespace Trynet.Api.Mail;

public sealed class MailImportService(
    TrynetDbContext db,
    AssignmentIngestService ingest,
    IEnumerable<IMailAssignmentParser> parsers,
    ILogger<MailImportService> logger, IMailExtractionClient? ai = null,
    Trynet.Api.Events.TrynetEventRecorder? events = null, ILogger<MailAiImportService>? aiLogger = null)
{
    public bool UsesAi => ai is not null;

    public async Task<MailImportResult> ImportAsync(IReadOnlyList<MailboxMessage> messages, CancellationToken ct)
    {
        if (ai is not null) return await new MailAiImportService(db, ingest, ai, parsers, aiLogger, events).ImportAsync(messages, ct);

        var hashes = messages.Select(MailMessageEntity.HashMessageId).ToList();
        var earlierRows = await db.MailMessages
            .Where(m => hashes.Contains(m.MessageIdHash))
            .ToDictionaryAsync(m => m.MessageIdHash, ct);
        var handled = new HashSet<string>();

        var now = DateTimeOffset.UtcNow;
        int alreadyImported = 0, interpreted = 0, notInterpreted = 0, created = 0, updated = 0;
        var notInterpretedSubjects = new List<string>();

        for (var i = 0; i < messages.Count; i++)
        {
            earlierRows.TryGetValue(hashes[i], out var earlier);
            if (!handled.Add(hashes[i]) || earlier is { Status: not MailInterpretationStatus.NotInterpreted })
            {
                alreadyImported++;
                continue;
            }

            var message = messages[i];
            var forwarded = ForwardedMail.Find(message.TextBody);
            var senderAddress = forwarded?.SenderAddress ?? message.FromAddress;
            var senderDomain = MailMessageEntity.SenderDomainOf(senderAddress);
            var parser = forwarded is null || senderDomain is null
                ? null
                : parsers.FirstOrDefault(p => p.Handles(senderDomain));
            var fetched = parser is null ? [] : parser.Parse(forwarded!, message.ReceivedAt);

            List<Guid> assignmentIds = [];
            if (fetched.Count > 0)
            {
                var result = await ingest.IngestAsync(parser!.Source, fetched, ct);
                created += result.Created;
                updated += result.Updated;
                assignmentIds = await AssignmentIdsAsync(parser.Source, fetched, ct);
            }

            var status = assignmentIds.Count > 0
                ? MailInterpretationStatus.Interpreted
                : MailInterpretationStatus.NotInterpreted;
            if (earlier is not null)
            {
                if (status != MailInterpretationStatus.Interpreted)
                {
                    alreadyImported++;
                    continue;
                }

                earlier.MarkInterpreted(parser!.Name, assignmentIds.Count, senderAddress, now);
                interpreted++;
                db.AssignmentMailRefs.AddRange(assignmentIds.Select(id =>
                    new AssignmentMailRefEntity { AssignmentId = id, MailMessageId = earlier.Id }));
                await db.SaveChangesAsync(ct);
                continue;
            }

            var entity = MailMessageEntity.Create(message, status, parser?.Name, assignmentIds.Count, now, senderAddress);
            if (status == MailInterpretationStatus.Interpreted)
            {
                interpreted++;
            }
            else
            {
                notInterpreted++;
                notInterpretedSubjects.Add(entity.Subject ?? "(utan ämne)");
            }

            db.MailMessages.Add(entity);
            db.AssignmentMailRefs.AddRange(assignmentIds.Select(id =>
                new AssignmentMailRefEntity { AssignmentId = id, MailMessageId = entity.Id }));
            await db.SaveChangesAsync(ct);
        }

        logger.LogInformation(
            "Mejlinläsning: {Interpreted} tolkade, {NotInterpreted} kunde inte tolkas, {AlreadyImported} redan inlästa; {Created} nya och {Updated} uppdaterade uppdrag",
            interpreted, notInterpreted, alreadyImported, created, updated);
        TrynetTelemetry.Count(TrynetTelemetry.MailMessages, interpreted, "tolkade");
        TrynetTelemetry.Count(TrynetTelemetry.MailMessages, notInterpreted, "kunde_inte_tolkas");
        TrynetTelemetry.Count(TrynetTelemetry.MailMessages, alreadyImported, "redan_inlasta");
        return new MailImportResult(interpreted, notInterpreted, alreadyImported, created, updated, notInterpretedSubjects);
    }

    private async Task<List<Guid>> AssignmentIdsAsync(
        AssignmentSource source, IReadOnlyList<FetchedAssignment> fetched, CancellationToken ct)
    {
        var refs = fetched
            .Select(f => Assignment.ComputeSourceRef(source, f.NativeId, f.Url, f.Title, f.Location).Value)
            .Distinct()
            .ToList();
        return await db.Assignments
            .Where(a => a.Source == source && refs.Contains(a.SourceRef))
            .Select(a => a.Id)
            .ToListAsync(ct);
    }
}

public sealed record MailImportResult(
    int Interpreted,
    int NotInterpreted,
    int AlreadyImported,
    int AssignmentsCreated,
    int AssignmentsUpdated,
    IReadOnlyList<string> NotInterpretedSubjects, int Ignored = 0, int Partial = 0,
    IReadOnlyList<string>? PartialSubjects = null, int AiErrors = 0, bool HasMore = false,
    IReadOnlyList<string>? NotInterpretedReasons = null, IReadOnlyList<string>? PartialReasons = null);
