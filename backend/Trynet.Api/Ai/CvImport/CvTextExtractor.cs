using System.Text;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Trynet.Api.Ai.CvImport;

public sealed class CvFileException(string message) : Exception(message);

public static class CvTextExtractor
{
    public const long MaxFileBytes = 10 * 1024 * 1024;

    public const int MaxTextLength = 40_000;

    public static string Extract(Stream file, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        string text;
        try
        {
            text = extension switch
            {
                ".pdf" => ReadPdf(file),
                ".docx" => ReadDocx(file),
                _ => throw new CvFileException("Bara PDF och Word (.docx) går att läsa."),
            };
        }
        catch (CvFileException)
        {
            throw;
        }
        catch (Exception)
        {

            throw new CvFileException("Filen gick inte att läsa. Kontrollera att det är en PDF eller ett Word-dokument som inte är skadat eller lösenordsskyddat.");
        }

        text = Normalize(text);
        if (text.Length == 0)
        {
            throw new CvFileException("Hittade ingen text i filen. Ett inskannat CV (bild) går inte att läsa.");
        }

        return text.Length > MaxTextLength ? text[..MaxTextLength] : text;
    }

    private static string ReadPdf(Stream file)
    {
        using var buffer = new MemoryStream();
        file.CopyTo(buffer);
        using var document = PdfDocument.Open(buffer.ToArray());
        var text = new StringBuilder();
        foreach (var page in document.GetPages())
        {

            var lines = page.GetWords()
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom, 0))
                .OrderByDescending(g => g.Key)
                .Select(g => string.Join(' ', g.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text)));
            foreach (var line in lines)
            {
                text.AppendLine(line);
            }
            text.AppendLine();
        }
        return text.ToString();
    }

    private static string ReadDocx(Stream file)
    {
        using var buffer = new MemoryStream();
        file.CopyTo(buffer);
        buffer.Position = 0;
        using var document = WordprocessingDocument.Open(buffer, false);
        var body = document.MainDocumentPart?.Document?.Body;
        if (body is null)
        {
            return "";
        }

        var text = new StringBuilder();
        foreach (var paragraph in body.Descendants<W.Paragraph>())
        {
            text.AppendLine(string.Concat(paragraph.Descendants<W.Text>().Select(t => t.Text)));
        }
        return text.ToString();
    }

    private static string Normalize(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd());
        var result = new StringBuilder();
        var blank = 0;
        foreach (var line in lines)
        {
            if (line.Trim().Length == 0)
            {
                if (++blank > 1) continue;
            }
            else
            {
                blank = 0;
            }
            result.Append(line).Append('\n');
        }
        return result.ToString().Trim();
    }
}
