using System.Globalization;
using System.Text.RegularExpressions;

namespace LiteSpec.Maintain.Validate;

/// <summary>How the validators read page text: line splitting, line numbers, and non-ASCII diagnostics.</summary>
internal static class PageText
{
    /// <summary>Gets the ASCII replacement wording for each common non-ASCII codepoint, keyed by codepoint.</summary>
    private static readonly Dictionary<string, string> AsciiReplacements = new(StringComparer.Ordinal)
    {
        ["00A0"] = "a plain space",
        ["00B7"] = "a hyphen",
        ["00D7"] = "the letter x",
        ["2013"] = "a hyphen",
        ["2014"] = "a hyphen",
        ["2018"] = "a straight apostrophe",
        ["2019"] = "a straight apostrophe",
        ["201C"] = "a straight quotation mark",
        ["201D"] = "a straight quotation mark",
        ["2022"] = "a Markdown list marker",
        ["2026"] = "three full stops",
        ["2192"] = "the word to",
    };

    /// <summary>The compiled pattern that splits text into lines.</summary>
    private static readonly Regex NewlineRegex = new(@"\r?\n", RegexOptions.Compiled);

    /// <summary>Splits text into lines on a carriage-return or line-feed boundary.</summary>
    /// <param name="text">The text to split.</param>
    /// <returns>The lines of the text.</returns>
    public static string[] SplitLines(string text) => NewlineRegex.Split(text);

    /// <summary>Counts the 1-based line number of a character offset in text.</summary>
    /// <param name="text">The text to scan.</param>
    /// <param name="offset">The character offset.</param>
    /// <returns>The 1-based line number.</returns>
    public static int LineNumber(string text, int offset)
    {
        var line = 1;
        for (var index = 0; index < offset && index < text.Length; index++)
        {
            if (text[index] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    /// <summary>Finds the offset of the first non-ASCII character in text, or -1 when there is none.</summary>
    /// <param name="text">The text to scan.</param>
    /// <returns>The first non-ASCII offset, or -1.</returns>
    public static int NonAsciiOffset(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] > 0x7F)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Builds the message that names a non-ASCII character and its ASCII replacement.</summary>
    /// <param name="character">The non-ASCII character.</param>
    /// <param name="prefix">The message prefix.</param>
    /// <returns>The diagnostic message.</returns>
    public static string NonAsciiMessage(char character, string prefix)
    {
        var codepoint = ((int)character).ToString("X", CultureInfo.InvariantCulture).PadLeft(4, '0');
        return AsciiReplacements.TryGetValue(codepoint, out var replacement)
            ? $"{prefix}U+{codepoint}; write {replacement}"
            : $"{prefix}U+{codepoint}";
    }
}
