using System.Text;
using System.Text.RegularExpressions;

namespace LiteSpec.Cli.Model.Ui;

/// <summary>
///     The class-string checks of the UI validator: extracts Tailwind class
///     strings from class attributes and class-merge helper calls, holds
///     each token to the utility rules, and enforces visual file drawing boundaries.
/// </summary>
/// <follows>litespec/packs/svelte/ui-primitives#refuse-raw-layout-utilities-in-routes</follows>
/// <follows>litespec/packs/svelte/components#name-visual-files-with-the-stack-suffix</follows>
static class ClassStringChecks
{
    // Tailwind class strings are extracted from class attributes and class-merge
    // helper calls before any utility rule runs. Scanning a whole file with a
    // utility pattern reports ordinary code (`= !loading`) and prose in
    // comments, so the utility rules only see strings that reach a class attribute.
    /// <summary>The class-merge helper calls class strings are read from.</summary>
    static readonly HashSet<string> ClassHelpers = new(StringComparer.Ordinal)
    {
        "cn", "clsx", "cva", "tv", "twMerge", "twJoin",
    };

    // The patterns below use RegexOptions.ECMAScript, so word boundaries and
    // word characters stay ASCII-only and match class attributes the same way on every runtime.
    /// <summary>A class attribute.</summary>
    static readonly Regex ClassAttribute = new(@"\b(?:className|class)\s*=\s*", RegexOptions.Compiled | RegexOptions.ECMAScript);

    /// <summary>A Svelte class directive.</summary>
    static readonly Regex ClassDirective = new(@"\bclass:([^\s=/>]+)", RegexOptions.Compiled | RegexOptions.ECMAScript);

    /// <summary>A helper call.</summary>
    static readonly Regex HelperCall = new(@"\b([A-Za-z_$][\w$]*)\s*\(", RegexOptions.Compiled | RegexOptions.ECMAScript);

    /// <summary>The whitespace class tokens split on.</summary>
    static readonly Regex ClassTokenSplit = new(@"\s+", RegexOptions.Compiled);

    /// <summary>Matches an HTML comment block.</summary>
    static readonly Regex HtmlComment = new(@"<!--.*?-->", RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>Matches a script or style block in a Svelte component.</summary>
    static readonly Regex ScriptOrStyleBlock = new(@"<(script|style)\b[^>]*>.*?</\1>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    /// <summary>Matches a required drawing element inside a visual component.</summary>
    static readonly Regex DrawingElement = new(@"<(?:svg|canvas)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Matches form or layout HTML tags forbidden inside visual components.</summary>
    static readonly Regex ForbiddenVisualTag = new(@"<\s*(form|input|select|textarea|table|main)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Matches layout utility tokens forbidden inside visual components.</summary>
    static readonly Regex VisualLayoutUtility = new(@"^(?:flex|inline-flex|grid|inline-grid)(?:-.+)?$|^(?:col|row)-span-.+$|^(?:gap|space-[xy]|place|items|justify)-.+$", RegexOptions.Compiled);

    // A bracket in a variant segment is Tailwind variant syntax, which the
    // convention allows. A bracket in the final utility segment is an arbitrary
    // value, which it does not.
    //
    // The names below are the functional variants of the Tailwind release that
    // `litespec.manifest.yaml` pins under `packages.npm.tailwindcss`. They compose,
    // so `group-data-[open]` and `not-has-[a]` are one variant each. A Tailwind
    // release that adds a functional variant needs this list and a fixture case;
    // until it has both, the new variant reports as an arbitrary selector rather
    // than passing unread.
    /// <summary>The functional variant names.</summary>
    const string BracketVariant = "(?:aria|data|group|has|in|max|min|not|nth|nth-last|nth-of-type|nth-last-of-type|peer|supports)";

    /// <summary>An allowed bracket variant.</summary>
    static readonly Regex AllowedBracketVariant = new("^" + BracketVariant + "(?:-" + BracketVariant + ")*-\\[", RegexOptions.Compiled);

    /// <summary>The raw palette names.</summary>
    const string Palette = "(?:red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose|slate|gray|zinc|neutral|stone)";

    /// <summary>A raw palette utility.</summary>
    static readonly Regex RawPalette = new("^-?(?:text|bg|border|ring|ring-offset|outline|fill|stroke|from|via|to|divide|decoration|accent|caret|shadow|placeholder)-" + Palette + "-[0-9]{2,3}(?:/[0-9]{1,3})?$", RegexOptions.Compiled);

    /// <summary>The finding text per utility rule kind.</summary>
    public static readonly Dictionary<string, string> UtilityMessages = new(StringComparer.Ordinal)
    {
        ["arbitrary"] = "arbitrary Tailwind value requires a semantic token or declared variant",
        ["important"] = "important modifier requires a declared variant",
        ["palette"] = "raw Tailwind palette value requires a semantic token",
        ["selector"] = "arbitrary selector variant requires a declared variant",
    };

    /// <summary>
    ///     The text inside a balanced pair, or null when it never closes.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <param name="start">The opening character index.</param>
    /// <param name="open">The opening character.</param>
    /// <param name="close">The closing character.</param>
    /// <returns>The text inside the pair, or null.</returns>
    static string? Balanced(string text, int start, char open, char close)
    {
        var depth = 0;
        for (var index = start; index < text.Length; index++)
        {
            if (text[index] == open)
            {
                depth++;
            }
            else if (text[index] == close)
            {
                depth--;
                if (depth == 0)
                {
                    return text.Substring(start + 1, index - start - 1);
                }
            }
        }

        return null;
    }

    // A character class cannot see an escaped delimiter, so `"px-2 \" px-3"` ends at
    // the middle quote and every later token in the file parses against the wrong
    // boundary. The scanner honors the backslash escape the language defines, and
    // treats an unterminated quote as no literal rather than as one that runs to the
    // end of the file. A single quote inside a comment is therefore skipped instead
    // of swallowing the next real class string.
    /// <summary>
    ///     Reads one string literal, honoring its backslash escapes.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <param name="start">The opening quote index.</param>
    /// <param name="value">The literal text.</param>
    /// <param name="end">The closing quote index.</param>
    /// <returns>True when a literal was read.</returns>
    static bool TryReadLiteral(string text, int start, out string value, out int end)
    {
        value = "";
        end = -1;
        var quote = text[start];
        var built = new StringBuilder();
        for (var index = start + 1; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '\\')
            {
                if (index + 1 < text.Length)
                {
                    built.Append(text[index + 1]);
                }

                index++;
                continue;
            }

            if (character == quote)
            {
                value = built.ToString();
                end = index;
                return true;
            }

            if (character == '\n' && quote != '`')
            {
                return false;
            }

            built.Append(character);
        }

        return false;
    }

    /// <summary>
    ///     Every string literal in a region.
    /// </summary>
    /// <param name="region">The source region.</param>
    /// <returns>The literal texts.</returns>
    static List<string> Literals(string region)
    {
        var found = new List<string>();
        for (var index = 0; index < region.Length; index++)
        {
            var character = region[index];
            if (character != '"' && character != '\'' && character != '`')
            {
                continue;
            }

            if (!TryReadLiteral(region, index, out var value, out var end))
            {
                continue;
            }

            found.Add(value);
            index = end;
        }

        return found;
    }

    /// <summary>
    ///     Every class string a source file carries.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <returns>The class strings.</returns>
    public static List<string> ClassStrings(string text)
    {
        var found = new List<string>();
        foreach (Match match in ClassAttribute.Matches(text))
        {
            var start = match.Index + match.Length;
            if (start >= text.Length)
            {
                continue;
            }

            var opener = text[start];
            if (opener == '"' || opener == '\'' || opener == '`')
            {
                if (TryReadLiteral(text, start, out var literal, out _))
                {
                    found.Add(literal);
                }

                continue;
            }

            if (opener == '{')
            {
                var region = Balanced(text, start, '{', '}');
                if (region is not null)
                {
                    found.AddRange(Literals(region));
                }
            }
        }

        // A Svelte class directive toggles one class by name, so the name is read as
        // a single token. A name the compiler rejects never reaches this check,
        // because no committed file carries code that does not compile.
        foreach (Match match in ClassDirective.Matches(text))
        {
            found.Add(match.Groups[1].Value);
        }

        // Every call expression matches first and the helper set filters the rest. A
        // call the set does not name contributes no class string.
        foreach (Match match in HelperCall.Matches(text))
        {
            if (!ClassHelpers.Contains(match.Groups[1].Value))
            {
                continue;
            }

            var region = Balanced(text, match.Index + match.Length - 1, '(', ')');
            if (region is not null)
            {
                found.AddRange(Literals(region));
            }
        }

        return found;
    }

    /// <summary>
    ///     Splits one class token into its variant segments and its utility.
    /// </summary>
    /// <param name="token">The class token.</param>
    /// <returns>The segments, utility last.</returns>
    static List<string> SplitVariants(string token)
    {
        var segments = new List<string>();
        var depth = 0;
        var current = new StringBuilder();
        foreach (var character in token)
        {
            if (character == '[')
            {
                depth++;
            }

            if (character == ']')
            {
                depth--;
            }

            if (character == ':' && depth == 0)
            {
                segments.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(character);
        }

        segments.Add(current.ToString());
        return segments;
    }

    /// <summary>
    ///     Holds every token of one class string to the utility rules.
    /// </summary>
    /// <param name="value">The class string.</param>
    /// <param name="report">Collects one finding, by rule kind and token.</param>
    /// <param name="variants">Whether arbitrary variant selectors are refused.</param>
    public static void InspectClassString(string value, Action<string, string> report, bool variants = true)
    {
        // An arbitrary variant declares context rather than a value, so it is a drift
        // in authored feature code and an ordinary declaration inside a shared
        // composite. Only the caller knows which it is reading.
        foreach (var token in ClassTokenSplit.Split(value))
        {
            if (token.Length == 0 || token.Contains("${", StringComparison.Ordinal))
            {
                continue;
            }

            if (token.StartsWith('!') || token.EndsWith('!'))
            {
                report("important", token);
            }

            var stripped = token.StartsWith('!') ? token[1..] : token;
            stripped = stripped.EndsWith('!') ? stripped[..^1] : stripped;
            var segments = SplitVariants(stripped);
            var utility = segments[^1];
            segments.RemoveAt(segments.Count - 1);
            if (variants)
            {
                foreach (var variant in segments)
                {
                    if (variant.Contains('[') && !AllowedBracketVariant.IsMatch(variant))
                    {
                        report("selector", token);
                    }
                }
            }

            if (utility.Contains('['))
            {
                report("arbitrary", token);
            }

            if (RawPalette.IsMatch(utility))
            {
                report("palette", token);
            }
        }
    }

    /// <summary>
    ///     Validates a <c>*.visual.svelte</c> file so visual slots cannot smuggle layout containers or forms
    ///     past route checks: requires <c>&lt;svg&gt;</c> or <c>&lt;canvas&gt;</c> and refuses form/layout tags and layout utilities.
    /// </summary>
    /// <param name="file">The visual file path.</param>
    /// <param name="text">The file contents.</param>
    /// <param name="report">Collects one finding by code, message and 1-based line.</param>
    public static void InspectVisualFile(string file, string text, Action<string, string, int> report)
    {
        if (!file.EndsWith(".visual.svelte", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var markup = StripNonMarkup(text);

        if (!DrawingElement.IsMatch(markup))
        {
            report(
                "ui-visual-invalid",
                "[litespec/packs/svelte/components#name-visual-files-with-the-stack-suffix] visual file must contain an <svg> or <canvas> drawing element",
                1);
        }

        var reportedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in ForbiddenVisualTag.Matches(markup))
        {
            var tag = match.Groups[1].Value.ToLowerInvariant();

            if (!reportedTags.Add(tag))
            {
                continue;
            }

            report(
                "ui-visual-invalid",
                $"[litespec/packs/svelte/components#name-visual-files-with-the-stack-suffix] visual file cannot contain form or layout element '<{tag}>'",
                LineOf(markup, match.Index));
        }

        var reportedClasses = new HashSet<string>(StringComparer.Ordinal);

        foreach (var value in ClassStrings(markup))
        {
            foreach (var token in ClassTokenSplit.Split(value))
            {
                if (token.Length == 0 || token.Contains("${", StringComparison.Ordinal))
                {
                    continue;
                }

                var stripped = token.Trim('!');
                var segments = SplitVariants(stripped);
                var utility = segments[^1];

                if (VisualLayoutUtility.IsMatch(utility) && reportedClasses.Add(token))
                {
                    report(
                        "ui-class-invalid",
                        $"[litespec/packs/svelte/ui-primitives#refuse-raw-layout-utilities-in-routes] visual file cannot use layout utility '{token}'",
                        1);
                }
            }
        }
    }

    /// <summary>Strips HTML comments and script/style blocks while preserving newlines for accurate line numbers.</summary>
    /// <param name="text">The Svelte source text.</param>
    /// <returns>The template markup with non-markup spans replaced by spaces and newlines.</returns>
    static string StripNonMarkup(string text)
    {
        var withoutComments = HtmlComment.Replace(text, PreserveNewlines);
        return ScriptOrStyleBlock.Replace(withoutComments, PreserveNewlines);
    }

    /// <summary>Replaces a matched span with spaces and its original newline characters so line offsets remain intact.</summary>
    /// <param name="match">The regex match to blank out.</param>
    /// <returns>The blanked replacement preserving line breaks.</returns>
    static string PreserveNewlines(Match match)
    {
        var builder = new StringBuilder(match.Length);

        foreach (var ch in match.Value)
        {
            builder.Append(ch == '\n' ? '\n' : ' ');
        }

        return builder.ToString();
    }

    /// <summary>Computes the 1-based line number of an index in source text.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="index">The 0-based character index.</param>
    /// <returns>The 1-based line number.</returns>
    static int LineOf(string text, int index)
    {
        var line = 1;

        for (var i = 0; i < index && i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }
}
