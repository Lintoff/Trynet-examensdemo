using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Trynet.Api.Sources;

internal static class HtmlText
{
    private static readonly HtmlParser Parser = new();

    public static string? ExtractPlainText(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var document = Parser.ParseDocument(html);
        var blocks = document.QuerySelectorAll("p, li, h1, h2, h3, h4")
            .Select(e => e.TextContent.Trim())
            .Where(text => text.Length > 0)
            .ToList();

        var text = blocks.Count > 0
            ? string.Join("\n\n", blocks)
            : document.Body?.TextContent.Trim();

        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "ul", "ol", "h1", "h2", "h3", "h4", "h5", "h6",
        "table", "tr", "section", "article", "blockquote", "pre", "header", "footer",
    };

    public static string? ExtractBlockText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var document = Parser.ParseDocument(html);
        var builder = new StringBuilder();
        if (document.Body is { } body)
        {
            AppendBlockText(body, builder);
        }

        var lines = builder.ToString()
            .Split('\n')
            .Select(line => Regex.Replace(line, @"[ \t]+", " ").Trim());
        var text = Regex.Replace(string.Join('\n', lines), @"\n{3,}", "\n\n").Trim();
        return text.Length == 0 ? null : text;
    }

    private static void AppendBlockText(INode node, StringBuilder builder)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child is IText text)
            {

                builder.Append(Regex.Replace(text.Data, @"\s+", " "));
            }
            else if (child is IElement element)
            {
                var tag = element.LocalName;
                if (tag is "script" or "style" or "noscript")
                {
                    continue;
                }

                if (tag == "br")
                {
                    builder.Append('\n');
                    continue;
                }

                if (tag == "li")
                {
                    builder.Append('\n');
                    AppendBlockText(element, builder);
                    continue;
                }

                var block = BlockTags.Contains(tag);
                if (block)
                {
                    builder.Append("\n\n");
                }

                AppendBlockText(element, builder);
                if (block)
                {
                    builder.Append("\n\n");
                }
            }
        }
    }
}
