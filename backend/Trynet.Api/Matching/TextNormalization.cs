using System.Globalization;
using System.Text;

namespace Trynet.Api.Matching;

internal static class TextNormalization
{

    public static string FoldDiacritics(string? s)
    {
        var normalized = (s ?? string.Empty).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }
        return builder.ToString();
    }

    public static string Norm(string? s) => FoldDiacritics(s).ToLowerInvariant();
}
