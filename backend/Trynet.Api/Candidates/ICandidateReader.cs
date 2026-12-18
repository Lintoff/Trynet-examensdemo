namespace Trynet.Api.Candidates;

public interface ICandidateReader
{
    Task<IReadOnlyList<Candidate>> ListAsync(CancellationToken ct);

    Task<Candidate?> GetAsync(string id, CancellationToken ct);
}
