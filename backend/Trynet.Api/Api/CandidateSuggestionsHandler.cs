using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Ai;
using Trynet.Api.Ai.CvImport;
using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record CandidateSuggestionsDto(Guid ProfileVersion, IReadOnlyList<ProfileAddition> Suggestions,
    IReadOnlyList<string> ReviewNotes);

public sealed class CandidateSuggestionsHandler(TrynetDbContext db, ICurrentUser currentUser,
    IProfileAdditionsClient client, TimeProvider timeProvider)
{
    public async Task<IResult> OwnAsync(HttpRequest request, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var profile = await db.CandidateProfiles.AsNoTracking().Include(p => p.Skills)
            .SingleOrDefaultAsync(p => p.OwnerUserId == currentUser.UserId && !p.IsSubcontractor, ct);
        if (profile is null) return Results.NotFound();
        if (!profile.IsActive) return Results.Conflict("Din profil är inaktiv och kan inte ändras. Kontakta admin.");
        return await SuggestAsync(profile, request, ct);
    }
    public async Task<IResult> AdminAsync(Guid id, HttpRequest request, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var profile = await db.CandidateProfiles.AsNoTracking().Include(p => p.Skills).SingleOrDefaultAsync(p => p.Id == id, ct);
        return profile is null ? Results.NotFound() : await SuggestAsync(profile, request, ct);
    }
    private async Task<IResult> SuggestAsync(CandidateProfileEntity profile, HttpRequest request, CancellationToken ct)
    {
        if (!request.HasFormContentType) return Results.BadRequest("Välj CV eller skriv ett underlag.");
        var form = await request.ReadFormAsync(ct);
        if (!Guid.TryParse(form["version"], out var version) || version != profile.Version)
            return Results.Conflict("Profilen har ändrats. Läs in den igen innan du hämtar nya förslag.");
        var mode = form["mode"].ToString();
        if (mode is not ("skills" or "augment")) return Results.BadRequest("Välj hur profilen ska kompletteras.");
        string text = form["text"].ToString().Trim();
        if (text.Length > CvTextExtractor.MaxTextLength) return Results.BadRequest("Texten är för lång. Högst 40 000 tecken.");
        if (mode == "skills" && (text.Length > 0 || form.Files.Count > 0)) return Results.BadRequest("Kompetensförslag utgår från profilen.");
        if (mode == "augment")
        {
            if (form.Files.Count > 1 || form.Files.Count > 0 && text.Length > 0) return Results.BadRequest("Välj antingen en fil eller fritext.");
            if (form.Files.Count == 1)
            {
                var file = form.Files[0];
                if (file.Length == 0 || file.Length > CvTextExtractor.MaxFileBytes) return Results.BadRequest("Välj en PDF eller Word-fil, högst 10 MB.");
                try { await using var stream = file.OpenReadStream(); text = CvTextExtractor.Extract(stream, file.FileName); }
                catch (CvFileException ex) { return Results.BadRequest(ex.Message); }
            }
            if (text.Length == 0) return Results.BadRequest("Välj ett CV eller klistra in text först.");
        }
        var terms = await db.VocabularyTerms.AsNoTracking().Include(t => t.Synonyms).ToListAsync(ct);
        var input = JsonSerializer.Serialize(new
        {
            mode = mode == "skills" ? "Föreslå kompetenser" : "Komplettera från CV eller text",
            profile = new { Name = CandidateMasker.MaskContactDetails(profile.Name),
                Description = CandidateMasker.MaskContactDetails(profile.Description),
                WorkExperiences = profile.WorkExperiences.Select(w => w with {
                    Title = CandidateMasker.MaskContactDetails(w.Title),
                    Company = w.Company is null ? null : CandidateMasker.MaskContactDetails(w.Company) }),
                Educations = profile.Educations.Select(CandidateMasker.MaskContactDetails),
                Certificates = profile.Certificates.Select(CandidateMasker.MaskContactDetails),
                competences = terms.Where(t => profile.Skills.Any(s => s.TermId == t.Id)).Select(t => new { t.Id, t.Name }) },
            vocabulary = terms.Select(t => new { t.Id, t.Name, synonyms = t.Synonyms.Select(s => s.Name) }),
            material = CandidateMasker.MaskContactDetails(text),
        });
        ProfileAdditionsResponse result;
        try { result = await client.SuggestAsync(input, ct); }
        catch (Exception ex) when (ex is AiClientException or HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        { return Results.Json(new { message = "AI:n kunde inte ta fram förslag just nu. Profilen är oförändrad. Försök igen om en stund." }, statusCode: 502); }
        return Results.Ok(Filter(profile, terms, result, mode, text, DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime)));
    }

    internal static CandidateSuggestionsDto Filter(CandidateProfileEntity profile, IReadOnlyList<VocabularyTermEntity> terms,
        ProfileAdditionsResponse result, string mode, string material, DateOnly today)
    {
        var accepted = new List<ProfileAddition>();
        var notes = result.ReviewNotes.Select(CandidateMasker.MaskContactDetails).ToList();
        var seen = new HashSet<string>();
        var known = profile.Skills.Select(s => s.TermId).ToHashSet();
        foreach (var raw in result.Suggestions)
        {
            if (mode == "skills" && raw.Kind != "competence") continue;
            var s = raw with { Value = CandidateMasker.MaskContactDetails(raw.Value.Trim()), Reason = CandidateMasker.MaskContactDetails(raw.Reason) };
            string key;
            if (s.Kind == "competence")
            {
                var byName = terms.FirstOrDefault(t => Same(t.Name, s.Value) || t.Synonyms.Any(x => Same(x.Name, s.Value)));
                var byId = Guid.TryParse(s.TermId, out var id) ? terms.FirstOrDefault(t => t.Id == id) : null;

                if (byId is not null && byName is not null && byId.Id != byName.Id) continue;
                var term = byName ?? (string.IsNullOrWhiteSpace(s.Value) ? byId : null);
                if (term is not null)
                {
                    if (known.Contains(term.Id)) continue;
                    s = s with { TermId = term.Id.ToString(), Value = term.Name, Work = null }; key = "competence:" + term.Id;
                }
                else
                {
                    if (mode == "skills" || !string.IsNullOrWhiteSpace(s.TermId)
                        || VocabularyNameRules.Validate(s.Value, out var typed, out _) is not null
                        || !Normalize(material).Contains(Normalize(typed), StringComparison.Ordinal)) continue;
                    s = s with { TermId = "", Value = VocabularyNameRules.CapitalizeFirst(typed), Work = null }; key = "new:" + Normalize(s.Value);
                }
            }
            else if (s.Kind == "work" && s.Work is { } work)
            {
                work = work with { Title = CandidateMasker.MaskContactDetails(work.Title ?? ""), Company = work.Company is null ? null : CandidateMasker.MaskContactDetails(work.Company) };
                if (CandidateProfileLists.Normalize([work], [], [], today, out var clean, out _, out _) is not null || clean.Count != 1) continue;
                work = clean[0];

                if (profile.WorkExperiences.Any(w => SameWork(w, work)))
                { notes.Add("En erfarenhet verkar redan finnas. Kontrollera eventuella nya detaljer manuellt; den befintliga raden behålls."); continue; }
                s = s with { Work = work, Value = "", TermId = "" }; key = "work:" + WorkKey(work);
            }
            else if (s.Kind is "education" or "certificate")
            {
                var existing = s.Kind == "education" ? profile.Educations : profile.Certificates;
                if (s.Value.Length is 0 or > CandidateProfileLists.MaxTextLength || existing.Any(x => Same(x, s.Value))) continue;
                key = s.Kind + ":" + Normalize(s.Value);
            }
            else if (s.Kind == "text")
            {
                if (s.Value.Length == 0 || Normalize(profile.Description).Contains(Normalize(s.Value), StringComparison.Ordinal)) continue;
                key = "text:" + Normalize(s.Value);
            }
            else continue;
            if (seen.Add(key)) accepted.Add(s);
        }
        return new(profile.Version, accepted, notes.Distinct().ToList());
    }
    private static string Normalize(string? s) => Regex.Replace(s ?? "", @"\s+", " ").Trim().ToUpperInvariant();
    private static bool Same(string? a, string? b) => Normalize(a) == Normalize(b);
    private static string WorkKey(WorkExperienceEntry w) => $"{Normalize(w.Title)}|{Normalize(w.Company)}|{w.FromYear}|{w.FromMonth}";
    private static bool SameWork(WorkExperienceEntry a, WorkExperienceEntry b) => WorkKey(a) == WorkKey(b);
}
