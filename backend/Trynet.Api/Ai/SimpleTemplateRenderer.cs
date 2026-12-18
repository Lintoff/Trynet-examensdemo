namespace Trynet.Api.Ai;

internal static class SimpleTemplateRenderer
{
    public static string Render(string template, IReadOnlyDictionary<string, string> values)
    {
        foreach (var (key, value) in values)
        {
            template = template.Replace("{{" + key + "}}", value);
        }

        return template;
    }
}
