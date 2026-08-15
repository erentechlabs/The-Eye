using System.Text.RegularExpressions;

namespace TheEye.Services;

public static partial class PlainTextFormatter
{
    public static string FromMarkdown(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;

        var text = value.Replace("\r\n", "\n", StringComparison.Ordinal);
        text = FencedCodeRegex().Replace(text, "$1");
        text = MarkdownImageRegex().Replace(text, "$1");
        text = MarkdownLinkRegex().Replace(text, "$1");
        text = HeadingRegex().Replace(text, string.Empty);
        text = QuoteRegex().Replace(text, string.Empty);
        text = UnorderedListRegex().Replace(text, "• ");
        text = text
            .Replace("**", string.Empty, StringComparison.Ordinal)
            .Replace("__", string.Empty, StringComparison.Ordinal)
            .Replace("~~", string.Empty, StringComparison.Ordinal)
            .Replace("`", string.Empty, StringComparison.Ordinal)
            .Replace("*", string.Empty, StringComparison.Ordinal);
        text = ExcessBlankLinesRegex().Replace(text, "\n\n");
        return text.Trim();
    }

    [GeneratedRegex("```(?:[A-Za-z0-9_+.-]+)?[ \\t]*\\n?([\\s\\S]*?)```", RegexOptions.CultureInvariant)]
    private static partial Regex FencedCodeRegex();

    [GeneratedRegex("!\\[([^]]*)\\]\\([^)]+\\)", RegexOptions.CultureInvariant)]
    private static partial Regex MarkdownImageRegex();

    [GeneratedRegex("\\[([^]]+)\\]\\([^)]+\\)", RegexOptions.CultureInvariant)]
    private static partial Regex MarkdownLinkRegex();

    [GeneratedRegex("(?m)^[ \\t]{0,3}#{1,6}[ \\t]+", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex("(?m)^[ \\t]{0,3}>[ \\t]?", RegexOptions.CultureInvariant)]
    private static partial Regex QuoteRegex();

    [GeneratedRegex("(?m)^[ \\t]*[-+*][ \\t]+", RegexOptions.CultureInvariant)]
    private static partial Regex UnorderedListRegex();

    [GeneratedRegex("\\n{3,}", RegexOptions.CultureInvariant)]
    private static partial Regex ExcessBlankLinesRegex();
}
