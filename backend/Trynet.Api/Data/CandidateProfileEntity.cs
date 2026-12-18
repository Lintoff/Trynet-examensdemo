using Microsoft.EntityFrameworkCore;
using Trynet.Api.Candidates;

namespace Trynet.Api.Data;

public class CandidateProfileEntity
{
    private readonly List<CandidateSkillEntity> _skills = [];
    private CandidateProfileEntity() { }

    public Guid Id { get; private set; }
    public string ConsultantId { get; private set; } = "";
    public string Name { get; private set; } = "";

    public string Description { get; private set; } = "";

    public string HomeLocation { get; private set; } = "";

    public const int HomeLocationMaxLength = 100;
    public IReadOnlyList<WorkExperienceEntry> WorkExperiences { get; private set; } = [];
    public IReadOnlyList<string> Educations { get; private set; } = [];
    public IReadOnlyList<string> Certificates { get; private set; } = [];
    public bool IsActive { get; private set; } = true;
    public bool IsSubcontractor { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = "";
    public Guid Version { get; private set; }

    public string? OwnerUserId { get; private set; }
    public IReadOnlyCollection<CandidateSkillEntity> Skills => _skills.AsReadOnly();

    public const long FirstConsultantNumber = 10;

    public static string FormatConsultantId(long consultantNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(consultantNumber, FirstConsultantNumber);
        return consultantNumber.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static CandidateProfileEntity Create(long consultantNumber, string name, string description,
        IEnumerable<Guid> termIds, string updatedBy, DateTimeOffset now, CandidateProfileListsInput? lists = null,
        string? ownerUserId = null, string? homeLocation = null)
    {
        var profile = new CandidateProfileEntity
        {
            Id = Guid.NewGuid(), ConsultantId = FormatConsultantId(consultantNumber), CreatedAt = now.ToUniversalTime()
        };
        profile.SetOwner(ownerUserId);
        profile.Update(profile.Version, name, description, termIds, true, updatedBy, now, lists, homeLocation);
        return profile;
    }

    public void Update(Guid expectedVersion, string name, string description,
        IEnumerable<Guid> termIds, bool isActive, string updatedBy, DateTimeOffset now, CandidateProfileListsInput? lists = null,
        string? homeLocation = null)
    {
        if (expectedVersion != Version)
            throw new DbUpdateConcurrencyException("Kandidatprofilen har ändrats. Läs in den igen.");
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(updatedBy);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(termIds);
        var ids = termIds.ToHashSet();
        if (ids.Contains(Guid.Empty)) throw new ArgumentException("Kompetens-ID får inte vara tomt.", nameof(termIds));
        if (name.Trim().Length > 200 || updatedBy.Trim().Length > 200)
            throw new ArgumentException("Namn och ändringsaktör får vara högst 200 tecken.");
        var location = homeLocation?.Trim() ?? "";
        if (location.Length > HomeLocationMaxLength)
            throw new ArgumentException($"Bostadsorten får vara högst {HomeLocationMaxLength} tecken.", nameof(homeLocation));

        Name = name.Trim();
        Description = description;
        HomeLocation = location;
        WorkExperiences = lists?.WorkExperiences.ToList() ?? [];
        Educations = lists?.Educations.ToList() ?? [];
        Certificates = lists?.Certificates.ToList() ?? [];
        IsActive = isActive;
        UpdatedBy = updatedBy.Trim();
        UpdatedAt = now.ToUniversalTime();
        _skills.RemoveAll(s => !ids.Contains(s.TermId));
        foreach (var termId in ids.Except(_skills.Select(s => s.TermId)))
            _skills.Add(new CandidateSkillEntity(Id, termId));
        Version = Guid.NewGuid();
    }

    public void SetSubcontractor(bool value)
    {
        if (value && OwnerUserId is not null)
            throw new InvalidOperationException("Ta bort kontokopplingen innan profilen blir underkonsult.");
        if (IsSubcontractor == value) return;
        IsSubcontractor = value;
        Version = Guid.NewGuid();
    }

    public void SetOwner(string? ownerUserId)
    {
        if (IsSubcontractor && ownerUserId is not null)
            throw new InvalidOperationException("Underkonsulter kan inte kopplas till inloggningskonton.");
        if (ownerUserId is not null && (string.IsNullOrWhiteSpace(ownerUserId) || ownerUserId.Length > SavedAssignmentEntity.UserIdMaxLength))
            throw new ArgumentException("Kontots ID är ogiltigt.", nameof(ownerUserId));
        OwnerUserId = ownerUserId;
    }

    public override string ToString() => ConsultantId;
}

public sealed record CandidateProfileListsInput(
    IReadOnlyList<WorkExperienceEntry> WorkExperiences, IReadOnlyList<string> Educations, IReadOnlyList<string> Certificates);

public class CandidateSkillEntity
{
    private CandidateSkillEntity() { }
    internal CandidateSkillEntity(Guid candidateId, Guid termId)
    {
        CandidateId = candidateId;
        TermId = termId;
    }
    public Guid CandidateId { get; private set; }
    public Guid TermId { get; private set; }
    public VocabularyTermEntity Term { get; private set; } = null!;
}
