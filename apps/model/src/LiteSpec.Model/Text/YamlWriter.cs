using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LiteSpec.Model;

/// <summary>
///     Writes a value as human-first canonical YAML: block style, 88-column folded
///     block scalars (<c>&gt;-</c>) for long prose, literal blocks (<c>|</c>/<c>|-</c>)
///     for multi-line text, blank lines between top-level sections and multi-property
///     list objects, and double quotes where plain scalars would be ambiguous. Reading
///     the output back with <see cref="YamlText.Parse"/> always yields the exact same value.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
public static class YamlWriter
{
    /// <summary>Target maximum column width for wrapped prose scalars.</summary>
    public const int MaxLineWidth = 88;

    /// <summary>Minimum string length before considering folded-block wrapping.</summary>
    private const int MinFoldLength = 40;

    /// <summary>A key that needs no quotes.</summary>
    private static readonly Regex PlainKey = new Regex("^[A-Za-z0-9_$][A-Za-z0-9_$.\\-/]*$", RegexOptions.CultureInvariant);

    /// <summary>
    ///     Writes the value as a canonical YAML document ending in one line feed.
    /// </summary>
    /// <param name="root">The value to write.</param>
    /// <param name="keyOrder">
    ///     The key order for each object, or null to keep written order. Keys the
    ///     function leaves out follow in written order.
    /// </param>
    /// <returns>The canonical YAML text.</returns>
    public static string Write(JsonText root, Func<JsonText, IReadOnlyList<string>>? keyOrder = null)
    {
        var sb = new StringBuilder();

        switch (root.Kind)
        {
            case JsonKind.Object:
                if (root.Properties.Count == 0)
                {
                    sb.AppendLine("{}");
                }
                else
                {
                    WriteMapping(sb, root, keyOrder, indent: 0, skipFirstIndent: false, isTopLevel: true);
                }

                break;

            case JsonKind.Array:
                if (root.Items.Count == 0)
                {
                    sb.AppendLine("[]");
                }
                else
                {
                    WriteSequence(sb, root, keyOrder, indent: 0);
                }

                break;

            case JsonKind.String:
                sb.Append(FormatDoubleQuoted(root.GetString() ?? string.Empty)).Append('\n');
                break;

            default:
                WriteScalar(sb, root, indent: 0, linePrefixWidth: 0);
                sb.Append('\n');
                break;
        }

        return sb.ToString();
    }

    /// <summary>Whether a string can be written plain and read back as the same string.</summary>
    /// <param name="text">The string.</param>
    /// <returns>True when no quotes are needed.</returns>
    public static bool IsPlainSafe(string text)
    {
        if (text.Length == 0 || text[0] == ' ' || text[text.Length - 1] == ' ' || YamlText.ResolvesToNonString(text))
        {
            return false;
        }

        if ("-?:,[]{}#&*!|>'\"%@`".IndexOf(text[0]) >= 0)
        {
            return false;
        }

        if (text.IndexOf(": ", StringComparison.Ordinal) >= 0
            || text.IndexOf(" #", StringComparison.Ordinal) >= 0
            || text.EndsWith(":", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in text)
        {
            if (character < ' ' || character == '\u007f' || character == '\uFEFF')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Writes all entries of a YAML mapping node.</summary>
    /// <param name="sb">The destination string builder.</param>
    /// <param name="obj">The JSON object node.</param>
    /// <param name="keyOrder">Optional property ordering callback.</param>
    /// <param name="indent">Current indentation in spaces.</param>
    /// <param name="skipFirstIndent">Whether the caller already wrote indentation (for example after <c>- </c>).</param>
    /// <param name="isTopLevel">Whether this mapping is the document root.</param>
    private static void WriteMapping(
        StringBuilder sb,
        JsonText obj,
        Func<JsonText, IReadOnlyList<string>>? keyOrder,
        int indent,
        bool skipFirstIndent,
        bool isTopLevel)
    {
        var properties = Ordered(obj, keyOrder);
        var previousWasSection = false;

        for (var i = 0; i < properties.Count; i++)
        {
            var property = properties[i];
            var currentIsSection = isTopLevel && IsSectionValue(property.Value);

            if (isTopLevel && i > 0 && (previousWasSection || currentIsSection))
            {
                sb.Append('\n');
            }

            if (!(skipFirstIndent && i == 0))
            {
                AppendIndent(sb, indent);
            }

            var formattedKey = FormatKey(property.Key);
            sb.Append(formattedKey).Append(':');

            var val = property.Value;
            if (val.Kind == JsonKind.Object)
            {
                if (val.Properties.Count == 0)
                {
                    sb.Append(" {}\n");
                }
                else
                {
                    sb.Append('\n');
                    WriteMapping(sb, val, keyOrder, indent + 2, skipFirstIndent: false, isTopLevel: false);
                }
            }
            else if (val.Kind == JsonKind.Array)
            {
                if (val.Items.Count == 0)
                {
                    sb.Append(" []\n");
                }
                else
                {
                    sb.Append('\n');
                    WriteSequence(sb, val, keyOrder, indent);
                }
            }
            else
            {
                sb.Append(' ');
                WriteScalar(sb, val, indent, indent + formattedKey.Length + 2);
                sb.Append('\n');
            }

            previousWasSection = currentIsSection;
        }
    }

    /// <summary>Writes all items of a YAML block sequence.</summary>
    /// <param name="sb">The destination string builder.</param>
    /// <param name="array">The JSON array node.</param>
    /// <param name="keyOrder">Optional property ordering callback.</param>
    /// <param name="indent">Current indentation in spaces.</param>
    private static void WriteSequence(
        StringBuilder sb,
        JsonText array,
        Func<JsonText, IReadOnlyList<string>>? keyOrder,
        int indent)
    {
        for (var i = 0; i < array.Items.Count; i++)
        {
            var item = array.Items[i];

            if (i > 0 && NeedsBlankLineBetweenItems(array.Items[i - 1], item))
            {
                sb.Append('\n');
            }

            AppendIndent(sb, indent);

            if (item.Kind == JsonKind.Object)
            {
                if (item.Properties.Count == 0)
                {
                    sb.Append("- {}\n");
                }
                else
                {
                    sb.Append("- ");
                    WriteMapping(sb, item, keyOrder, indent + 2, skipFirstIndent: true, isTopLevel: false);
                }
            }
            else if (item.Kind == JsonKind.Array)
            {
                if (item.Items.Count == 0)
                {
                    sb.Append("- []\n");
                }
                else
                {
                    sb.Append("-\n");
                    WriteSequence(sb, item, keyOrder, indent + 2);
                }
            }
            else
            {
                sb.Append("- ");
                WriteScalar(sb, item, indent + 2, indent + 2);
                sb.Append('\n');
            }
        }
    }

    /// <summary>Writes a scalar JSON value as plain, folded, literal, or double-quoted YAML.</summary>
    /// <param name="sb">The destination string builder.</param>
    /// <param name="value">The scalar JSON value.</param>
    /// <param name="indent">Owning entry indentation in spaces.</param>
    /// <param name="linePrefixWidth">Column width already occupied on the current line.</param>
    private static void WriteScalar(StringBuilder sb, JsonText value, int indent, int linePrefixWidth)
    {
        switch (value.Kind)
        {
            case JsonKind.True:
                sb.Append("true");
                return;

            case JsonKind.False:
                sb.Append("false");
                return;

            case JsonKind.Null:
                sb.Append("null");
                return;

            case JsonKind.Number:
                sb.Append(value.ToJson());
                return;

            case JsonKind.String:
                WriteString(sb, value.GetString() ?? string.Empty, indent, linePrefixWidth);
                return;

            default:
                sb.Append(value.ToJson());
                return;
        }
    }

    /// <summary>Writes a YAML string scalar using literal, 88-column folded, plain, or double-quoted style.</summary>
    /// <param name="sb">The destination string builder.</param>
    /// <param name="text">The string value.</param>
    /// <param name="indent">Owning entry indentation in spaces.</param>
    /// <param name="linePrefixWidth">Column width already occupied on the current line.</param>
    private static void WriteString(StringBuilder sb, string text, int indent, int linePrefixWidth)
    {
        var contentIndent = indent + 2;

        if (text.IndexOf('\n') >= 0)
        {
            if (IsLiteralBlockSafe(text))
            {
                var hasTrailingNewline = text.EndsWith("\n", StringComparison.Ordinal);
                sb.Append(hasTrailingNewline ? "|\n" : "|-\n");
                var body = hasTrailingNewline ? text.Substring(0, text.Length - 1) : text;
                var lines = body.Split('\n');

                for (var i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Length > 0)
                    {
                        AppendIndent(sb, contentIndent);
                        sb.Append(lines[i]);
                    }

                    if (i < lines.Length - 1)
                    {
                        sb.Append('\n');
                    }
                }

                return;
            }

            sb.Append(FormatDoubleQuoted(text));
            return;
        }

        if (text.Length >= MinFoldLength
            && linePrefixWidth + text.Length > MaxLineWidth
            && IsFoldSafe(text))
        {
            var wrapped = WrapWords(text, Math.Max(40, MaxLineWidth - contentIndent));
            if (wrapped.Count >= 2)
            {
                sb.Append(">-\n");
                for (var i = 0; i < wrapped.Count; i++)
                {
                    AppendIndent(sb, contentIndent);
                    sb.Append(wrapped[i]);
                    if (i < wrapped.Count - 1)
                    {
                        sb.Append('\n');
                    }
                }

                return;
            }
        }

        sb.Append(IsPlainSafe(text) ? text : FormatDoubleQuoted(text));
    }

    /// <summary>Decides whether a top-level property value merits surrounding blank-line separation.</summary>
    /// <param name="value">The property value.</param>
    /// <returns>True for non-empty objects, object sequences, or sequences with four or more items.</returns>
    private static bool IsSectionValue(JsonText value)
    {
        if (value.Kind == JsonKind.Object)
        {
            return value.Properties.Count > 0;
        }

        if (value.Kind == JsonKind.Array)
        {
            if (value.Items.Count >= 4)
            {
                return true;
            }

            for (var i = 0; i < value.Items.Count; i++)
            {
                if (value.Items[i].Kind == JsonKind.Object || value.Items[i].Kind == JsonKind.Array)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Decides whether a blank line should separate two adjacent sequence items.</summary>
    /// <param name="previous">The preceding item.</param>
    /// <param name="current">The current item.</param>
    /// <returns>True when either item is a multi-property or nested object.</returns>
    private static bool NeedsBlankLineBetweenItems(JsonText previous, JsonText current) =>
        IsRichObject(previous) || IsRichObject(current);

    /// <summary>Whether a JSON value is an object with more than one property or a nested container.</summary>
    /// <param name="value">The candidate value.</param>
    /// <returns>True for multi-property or nested objects.</returns>
    private static bool IsRichObject(JsonText value)
    {
        if (value.Kind != JsonKind.Object)
        {
            return false;
        }

        if (value.Properties.Count > 1)
        {
            return true;
        }

        return value.Properties.Count == 1
            && (value.Properties[0].Value.Kind == JsonKind.Object || value.Properties[0].Value.Kind == JsonKind.Array);
    }

    /// <summary>Formats a YAML mapping key as plain when safe, or double-quoted otherwise.</summary>
    /// <param name="key">The object key.</param>
    /// <returns>The formatted YAML key token.</returns>
    private static string FormatKey(string key) =>
        PlainKey.IsMatch(key) && !YamlText.ResolvesToNonString(key) ? key : FormatDoubleQuoted(key);

    /// <summary>Whether single-line text can safely be wrapped as a <c>&gt;-</c> folded scalar and parsed back identically.</summary>
    /// <param name="text">The single-line text.</param>
    /// <returns>True when folded wrapping is guaranteed lossless.</returns>
    private static bool IsFoldSafe(string text)
    {
        if (text.Length == 0 || text[0] == ' ' || text[text.Length - 1] == ' ')
        {
            return false;
        }

        if (text.IndexOf("  ", StringComparison.Ordinal) >= 0 || text.IndexOf(' ') < 0)
        {
            return false;
        }

        foreach (var character in text)
        {
            if (character < ' ' || character == '\u007f' || character == '\uFEFF')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Wraps single-space-delimited text at word boundaries within <paramref name="maxWidth"/> columns.</summary>
    /// <param name="text">The single-line text to wrap.</param>
    /// <param name="maxWidth">Maximum target characters per line.</param>
    /// <returns>The wrapped non-empty lines.</returns>
    private static List<string> WrapWords(string text, int maxWidth)
    {
        var words = text.Split(' ');
        var lines = new List<string>();
        var current = new StringBuilder();

        foreach (var word in words)
        {
            if (current.Length == 0)
            {
                current.Append(word);
                continue;
            }

            if (current.Length + 1 + word.Length <= maxWidth)
            {
                current.Append(' ').Append(word);
            }
            else
            {
                lines.Add(current.ToString());
                current.Clear();
                current.Append(word);
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current.ToString());
        }

        return lines;
    }

    /// <summary>Whether multi-line text reads back unchanged from a literal block (<c>|</c> or <c>|-</c>).</summary>
    /// <param name="text">The multi-line text.</param>
    /// <returns>True when a literal block preserves the exact string.</returns>
    private static bool IsLiteralBlockSafe(string text)
    {
        if (text.EndsWith("\n\n", StringComparison.Ordinal))
        {
            return false;
        }

        var content = text.EndsWith("\n", StringComparison.Ordinal) ? text.Substring(0, text.Length - 1) : text;

        if (content.Length == 0 || content[0] == ' ' || content[0] == '\n')
        {
            return false;
        }

        foreach (var line in content.Split('\n'))
        {
            if (line.Length > 0 && line.Trim().Length == 0)
            {
                return false;
            }

            if (line.EndsWith(" ", StringComparison.Ordinal) || line.EndsWith("\t", StringComparison.Ordinal))
            {
                return false;
            }

            foreach (var character in line)
            {
                if (character < ' ' || character == '\u007f' || character == '\uFEFF')
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Escapes a string into a valid YAML double-quoted scalar.</summary>
    /// <param name="text">The raw string value.</param>
    /// <returns>The double-quoted YAML scalar.</returns>
    private static string FormatDoubleQuoted(string text)
    {
        var sb = new StringBuilder(text.Length + 2);
        sb.Append('"');

        foreach (var ch in text)
        {
            switch (ch)
            {
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                case '\0':
                    sb.Append("\\0");
                    break;
                default:
                    if (ch < ' ' || ch == '\u007f' || ch == '\uFEFF')
                    {
                        sb.Append("\\u").Append(((int)ch).ToString("X4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(ch);
                    }

                    break;
            }
        }

        sb.Append('"');
        return sb.ToString();
    }

    /// <summary>Appends <paramref name="count"/> ASCII space characters to <paramref name="sb"/>.</summary>
    /// <param name="sb">The destination string builder.</param>
    /// <param name="count">Number of leading spaces.</param>
    private static void AppendIndent(StringBuilder sb, int count)
    {
        for (var i = 0; i < count; i++)
        {
            sb.Append(' ');
        }
    }

    /// <summary>The properties in the key order, then the rest in written order.</summary>
    /// <param name="value">The object.</param>
    /// <param name="keyOrder">The key order function.</param>
    /// <returns>The ordered properties.</returns>
    private static List<KeyValuePair<string, JsonText>> Ordered(JsonText value, Func<JsonText, IReadOnlyList<string>>? keyOrder)
    {
        if (keyOrder is null)
        {
            return new List<KeyValuePair<string, JsonText>>(value.Properties);
        }

        var ordered = new List<KeyValuePair<string, JsonText>>(value.Properties.Count);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var key in keyOrder(value))
        {
            if (taken.Contains(key))
            {
                continue;
            }

            foreach (var property in value.Properties)
            {
                if (property.Key == key)
                {
                    ordered.Add(property);
                    taken.Add(key);
                    break;
                }
            }
        }

        foreach (var property in value.Properties)
        {
            if (taken.Add(property.Key))
            {
                ordered.Add(property);
            }
        }

        return ordered;
    }
}
