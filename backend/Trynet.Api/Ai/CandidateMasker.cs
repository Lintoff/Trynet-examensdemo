using System.Text;
using System.Text.RegularExpressions;
using Trynet.Api.Candidates;

namespace Trynet.Api.Ai;

public sealed class CandidateMasker : ICandidateMasker
{
    private const string EmailPlaceholder = "[e-postadress]";
    private const string PhonePlaceholder = "[telefonnummer]";
    private const string PersonnummerPlaceholder = "[personnummer]";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    private const string EmailPattern = @"[\p{L}0-9._%+-]+@[\p{L}0-9.-]+\.[\p{L}]{2,}";

    private const string PersonnummerPattern =
        @"(?<!\d)(?:\d{2})?\d{6}[\s\-+–—]{0,3}\d{4}(?!\d)";

    private const string PhonePattern =
        @"\+46\s?(?:\(0\))?[-\s]?\d[\d\s-]{5,12}\d" +
        @"|(?<!\d{4}-)\b0\d{1,3}-\d{6,8}\b" +
        @"|(?<!\d{4}-)\b0\d{1,3}(?:[-\s]\d{2,4}){1,3}\b" +
        @"|(?<!\d{4}-)\b0\d{6,10}\b";

    public CandidateMaskingResult Mask(IReadOnlyList<Candidate> candidates)
    {
        try
        {
            var maskedCandidates = new List<MaskedCandidate>(candidates.Count);
            var aliasToCandidateId = new Dictionary<string, string>();

            foreach (var candidate in candidates)
            {

                aliasToCandidateId[candidate.Id] = candidate.Id;

                maskedCandidates.Add(new MaskedCandidate(
                    Alias: candidate.Id,
                    MaskedProfile: MaskFreeText(candidate.Profile),
                    MaskedCvText: MaskFreeText(candidate.CvText),
                    Skills: candidate.Skills,

                    Location: MaskFreeText(candidate.Location),
                    LocationFlexible: candidate.LocationFlexible,

                    MaskedWorkExperiences: candidate.WorkExperiences?.Select(w => new CandidateWorkExperience(
                        MaskFreeText(w.Title)!,
                        MaskFreeText(w.Company),
                        w.Period)).ToList(),
                    MaskedEducations: candidate.Educations?.Select(t => MaskFreeText(t)!).ToList(),
                    MaskedCertificates: candidate.Certificates?.Select(t => MaskFreeText(t)!).ToList(),
                    Name: candidate.Name));
            }

            return new CandidateMaskingResult(maskedCandidates, aliasToCandidateId);
        }
        catch (RegexMatchTimeoutException)
        {

            throw new CandidateMaskingTimeoutException();
        }
    }

    public static string MaskContactDetails(string text)
    {
        try
        {
            var masked = Regex.Replace(NormalizeForMatching(text), EmailPattern, EmailPlaceholder, RegexOptions.IgnoreCase, RegexTimeout);
            masked = Regex.Replace(masked, PersonnummerPattern, PersonnummerPlaceholder, RegexOptions.None, RegexTimeout);
            return Regex.Replace(masked, PhonePattern, PhonePlaceholder, RegexOptions.None, RegexTimeout);
        }
        catch (RegexMatchTimeoutException)
        {

            throw new CandidateMaskingTimeoutException();
        }
    }

    private static string? MaskFreeText(string? text) =>
        string.IsNullOrEmpty(text) ? text : MaskContactDetails(text);

    private static string NormalizeForMatching(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormC);
        normalized = Regex.Replace(normalized, @"\p{Cf}", string.Empty, RegexOptions.None, RegexTimeout);
        normalized = Regex.Replace(normalized, @"(\p{L})-\r?\n(\p{L})", "$1$2", RegexOptions.None, RegexTimeout);
        return normalized;
    }
}
