using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;

namespace Trynet.Api.Api;

public static class VocabularyMerge
{

    public static async Task<List<CandidateSkillEntity>> RemoveAndCollectMovedLinksAsync(TrynetDbContext db,
        IReadOnlyCollection<(VocabularyTermEntity Source, Guid TargetId)> merges, IReadOnlyCollection<VocabularyTermEntity> removals,
        CancellationToken ct)
    {
        var mergedIds = merges.Select(m => m.Source.Id).ToList();
        var goneIds = mergedIds.Concat(removals.Select(t => t.Id)).ToList();
        var goneLinks = await db.Set<CandidateSkillEntity>().Where(s => goneIds.Contains(s.TermId)).ToListAsync(ct);
        var targetIds = merges.Select(m => m.TargetId).Distinct().ToList();
        var linked = (await db.Set<CandidateSkillEntity>().Where(s => targetIds.Contains(s.TermId))
                .Select(s => new { s.CandidateId, s.TermId }).ToListAsync(ct))
            .Select(s => (s.CandidateId, s.TermId)).ToHashSet();

        var targetBySource = merges.ToDictionary(m => m.Source.Id, m => m.TargetId);
        var movedLinks = new List<CandidateSkillEntity>();
        foreach (var link in goneLinks)
        {
            if (targetBySource.TryGetValue(link.TermId, out var targetId) && linked.Add((link.CandidateId, targetId)))
            {
                movedLinks.Add(new CandidateSkillEntity(link.CandidateId, targetId));
            }
        }

        db.RemoveRange(goneLinks);
        foreach (var term in merges.Select(m => m.Source).Concat(removals))
        {
            db.VocabularySynonyms.RemoveRange(term.Synonyms);
            db.VocabularyTerms.Remove(term);
        }

        return movedLinks;
    }

    public static VocabularyTermEntity NewTermFromSynonym(VocabularySynonymEntity synonym, VocabularyTermEntity from,
        string updatedBy, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), Name = synonym.Name, NormalizedName = synonym.NormalizedName, CaseSensitive = from.CaseSensitive,
        UpdatedBy = updatedBy, UpdatedAt = now,
    };

    public static void Promote(TrynetDbContext db, VocabularyTermEntity term, VocabularySynonymEntity synonym, VocabularyTermEntity from)
    {
        db.VocabularyTerms.Add(term);
        db.VocabularySynonyms.Remove(synonym);
        from.UpdatedBy = term.UpdatedBy;
        from.UpdatedAt = term.UpdatedAt;
    }
}
