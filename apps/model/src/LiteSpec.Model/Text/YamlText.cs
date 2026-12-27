using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace LiteSpec.Model;

/// <summary>
///     Reads YAML into the same values <see cref="JsonText"/> holds, with the 1-based
///     line of every value. The reader accepts the YAML YamlDotNet reads, except it
///     refuses an empty document, a document that does not start at the first column,
///     document markers, tabs in indentation and duplicate keys,
///     each with the line it sits on. Scalars resolve by the YAML 1.2 core schema; a
///     scalar the core schema reads as a number that JSON cannot hold is refused.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
public static class YamlText
{
    /// <summary>A number JSON can hold.</summary>
    private static readonly Regex JsonNumber = new Regex("^-?(0|[1-9][0-9]*)(\\.[0-9]+)?([eE][-+]?[0-9]+)?$", RegexOptions.CultureInvariant);

    /// <summary>Any number the YAML 1.2 core schema resolves.</summary>
    private static readonly Regex CoreNumber = new Regex(
        "^([-+]?[0-9]+|0o[0-7]+|0x[0-9a-fA-F]+|[-+]?(\\.[0-9]+|[0-9]+(\\.[0-9]*)?)([eE][-+]?[0-9]+)?|[-+]?\\.(inf|Inf|INF)|\\.(nan|NaN|NAN))$",
        RegexOptions.CultureInvariant);

    /// <summary>
    ///     Parses the text as one YAML document.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>The parsed value.</returns>
    /// <exception cref="JsonTextException">The text is no YAML; the message names the line.</exception>
    public static JsonText Parse(string text)
    {
        var start = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;
        var end = text.Length;

        // A block cut from a longer file (document frontmatter) can end on the
        // carriage return of its last line; that one carriage return is not part
        // of the document. A CRLF line end keeps both characters in the text:
        // line slices end before the carriage return, and the YAML reader reads
        // CRLF line ends itself. Lines are index ranges into the text, so no
        // per-line string is built.
        if (end > start && text[end - 1] == '\r')
        {
            end--;
        }

        var carriageLine = 0;

        for (var scan = start; scan < end; scan++)
        {
            if (text[scan] == '\n')
            {
                carriageLine++;
            }
            else if (text[scan] == '\r' && (scan + 1 >= end || text[scan + 1] != '\n'))
            {
                throw Fail(carriageLine, "no carriage return inside a line");
            }
        }

        var first = -1;
        var firstSpaces = 0;
        var index = 0;
        var pos = start;

        while (true)
        {
            var breakAt = text.IndexOf('\n', pos, end - pos);
            var lineEnd = breakAt < 0 ? end : breakAt;
            var contentEnd = ContentEnd(text, pos, lineEnd);

            var trimmedStart = pos;

            while (trimmedStart < contentEnd && char.IsWhiteSpace(text[trimmedStart]))
            {
                trimmedStart++;
            }

            var trimmedEnd = contentEnd;

            while (trimmedEnd > trimmedStart && char.IsWhiteSpace(text[trimmedEnd - 1]))
            {
                trimmedEnd--;
            }

            if (trimmedStart < trimmedEnd)
            {
                var spaces = 0;

                while (pos + spaces < contentEnd && text[pos + spaces] == ' ')
                {
                    spaces++;
                }

                if (pos + spaces < contentEnd && text[pos + spaces] == '\t')
                {
                    throw Fail(index, "spaces, not tabs, for indentation");
                }

                if (first < 0)
                {
                    first = index;
                    firstSpaces = spaces;
                }

                if (spaces == 0)
                {
                    var markerEnd = contentEnd;

                    while (markerEnd > pos && text[markerEnd - 1] == ' ')
                    {
                        markerEnd--;
                    }

                    if (markerEnd - pos >= 3
                        && ((text[pos] == '-' && text[pos + 1] == '-' && text[pos + 2] == '-')
                            || (text[pos] == '.' && text[pos + 1] == '.' && text[pos + 2] == '.')))
                    {
                        throw Fail(index, "one document with no --- or ... markers");
                    }
                }
            }

            if (breakAt < 0)
            {
                break;
            }

            pos = lineEnd + 1;
            index++;
        }

        if (first < 0)
        {
            throw Fail(0, "a value; the document is empty");
        }

        if (firstSpaces != 0)
        {
            throw Fail(first, "the document to start at the first column");
        }

        var unchanged = start == 0 && end == text.Length ? text : text.Substring(start, end - start);
        var parseText = QuoteReservedIndicators(text, start, end, unchanged);

        YamlDocument document;

        try
        {
            using var reader = new StringReader(parseText);
            var stream = new YamlStream();
            stream.Load(reader);

            if (stream.Documents.Count == 0)
            {
                throw Fail(0, "a value; the document is empty");
            }

            if (stream.Documents.Count > 1)
            {
                var second = (int)(stream.Documents[1].RootNode?.Start.Line ?? 1);

                throw Fail(second - 1, "one document with no --- or ... markers");
            }

            document = stream.Documents[0];
        }
        catch (YamlException exception)
        {
            if (DuplicateKeyOf(exception) is string duplicate)
            {
                throw Fail(YamlLine(exception), $"no second '{duplicate}' key in one mapping");
            }

            throw Fail(YamlLine(exception), "valid YAML");
        }

        if (document.RootNode is null)
        {
            throw Fail(0, "a value; the document is empty");
        }

        return ToValue(document.RootNode);
    }

    /// <summary>The end of a line, before the carriage return of a CRLF line end.</summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The offset of the line.</param>
    /// <param name="end">The offset of the line end, at the line feed or the end of the text.</param>
    /// <returns>The offset where the line content ends.</returns>
    private static int ContentEnd(string text, int start, int end)
    {
        if (end > start && text[end - 1] == '\r')
        {
            end--;
        }

        return end;
    }

    /// <summary>Whether the plain text would resolve to anything but a string.</summary>
    /// <param name="text">The scalar text.</param>
    /// <returns>True when the core schema reads it as null, a boolean or a number.</returns>
    public static bool ResolvesToNonString(string text) =>
        text.Length == 0
        || text == "~"
        || text == "null" || text == "Null" || text == "NULL"
        || text == "true" || text == "True" || text == "TRUE"
        || text == "false" || text == "False" || text == "FALSE"
        || CoreNumber.IsMatch(text);

    /// <summary>The 0-based line a YAML error sits on.</summary>
    /// <param name="exception">The YAML error.</param>
    /// <returns>The 0-based line, or 0 when the error names none.</returns>
    private static int YamlLine(YamlException exception)
    {
        var line = (int)exception.Start.Line - 1;

        return line < 0 ? 0 : line;
    }

    /// <summary>The hint for a parse failure on a line whose plain value holds ': ', or null when the line holds no such value.</summary>
    /// <param name="text">The YAML text that failed to parse.</param>
    /// <param name="line">The 1-based failing line.</param>
    /// <returns>The hint naming the field, or null when the line holds no plain value with ': '.</returns>
    public static string? ColonHint(string text, int line)
    {
        if (line < 1)
        {
            return null;
        }

        var pos = 0;
        var current = 1;

        while (current < line)
        {
            var breakAt = text.IndexOf('\n', pos);

            if (breakAt < 0)
            {
                return null;
            }

            pos = breakAt + 1;
            current++;
        }

        var lineBreak = text.IndexOf('\n', pos);
        var lineEnd = lineBreak < 0 ? text.Length : lineBreak;

        while (lineEnd > pos && text[lineEnd - 1] == '\r')
        {
            lineEnd--;
        }

        var trimmed = text.Substring(pos, lineEnd - pos).TrimStart(' ');

        if (trimmed.StartsWith("- ", StringComparison.Ordinal))
        {
            trimmed = trimmed.Substring(2).TrimStart(' ');
        }

        var separator = trimmed.IndexOf(": ", StringComparison.Ordinal);

        if (separator <= 0)
        {
            return null;
        }

        var key = trimmed.Substring(0, separator).TrimEnd(' ');

        if (key.Length == 0 || !IsPlainKey(key))
        {
            return null;
        }

        var value = trimmed.Substring(separator + 2);

        // A quoted or block value may hold ': ' legally, so the failure sits elsewhere.
        if (value.Length > 0 && value[0] is '"' or '\'' or '|' or '>')
        {
            return null;
        }

        var comment = value.IndexOf(" #", StringComparison.Ordinal);

        if (comment >= 0)
        {
            value = value.Substring(0, comment);
        }

        if (value.IndexOf(": ", StringComparison.Ordinal) < 0)
        {
            return null;
        }

        return $" The '{key}' value contains ': ', which YAML reads as a new key. Quote the value or rephrase it without the colon.";
    }

    /// <summary>Whether the text reads as one plain mapping key: no spaces, quotes, or comment marks.</summary>
    /// <param name="text">The key text.</param>
    /// <returns>True when the text reads as one plain key.</returns>
    private static bool IsPlainKey(string text)
    {
        foreach (var character in text)
        {
            if (character is ' ' or '\t' or '#' or ':' or '"' or '\'')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The duplicate key a YAML error reports, or null when the error reports none.</summary>
    /// <param name="exception">The YAML error.</param>
    /// <returns>The duplicate key, or null.</returns>
    private static string? DuplicateKeyOf(YamlException exception)
    {
        const string prefix = "Duplicate key ";
        var message = exception.Message ?? string.Empty;
        var at = message.IndexOf(prefix, StringComparison.Ordinal);

        if (at < 0)
        {
            return null;
        }

        var key = message.Substring(at + prefix.Length).Trim();

        return key.Length > 0 ? key : null;
    }

    /// <summary>Quotes every block value opening with a reserved indicator, so it reads as a string.</summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="start">The offset where the document starts.</param>
    /// <param name="end">The offset where the document ends.</param>
    /// <param name="unchanged">The document text itself, returned when no value needs quoting.</param>
    /// <returns>The text with reserved values quoted, on the same lines.</returns>
    private static string QuoteReservedIndicators(string text, int start, int end, string unchanged)
    {
        var pos = start;
        var blockIndent = -1;
        var needsQuoting = false;

        while (true)
        {
            var breakAt = text.IndexOf('\n', pos, end - pos);
            var lineEnd = breakAt < 0 ? end : breakAt;
            var contentEnd = ContentEnd(text, pos, lineEnd);

            if (!IsInsideBlockScalar(text, pos, contentEnd, ref blockIndent)
                && !TryStartBlockScalar(text, pos, contentEnd, ref blockIndent)
                && ReservedValueOf(text, pos, contentEnd, out _, out _, out _))
            {
                needsQuoting = true;
                break;
            }

            if (breakAt < 0)
            {
                break;
            }

            pos = lineEnd + 1;
        }

        if (!needsQuoting)
        {
            return unchanged;
        }

        var builder = new StringBuilder(end - start + 16);
        pos = start;
        blockIndent = -1;

        while (true)
        {
            var breakAt = text.IndexOf('\n', pos, end - pos);
            var lineEnd = breakAt < 0 ? end : breakAt;
            var contentEnd = ContentEnd(text, pos, lineEnd);

            if (!IsInsideBlockScalar(text, pos, contentEnd, ref blockIndent)
                && !TryStartBlockScalar(text, pos, contentEnd, ref blockIndent)
                && ReservedValueOf(text, pos, contentEnd, out var valueStart, out var valueEnd, out var commentStart))
            {
                builder.Append(text, pos, valueStart - pos);
                builder.Append('"');

                for (var at = valueStart; at < valueEnd; at++)
                {
                    var character = text[at];

                    if (character is '\\' or '"')
                    {
                        builder.Append('\\');
                    }

                    builder.Append(character);
                }

                builder.Append('"');
                builder.Append(text, commentStart, contentEnd - commentStart);
            }
            else
            {
                builder.Append(text, pos, contentEnd - pos);
            }

            if (breakAt < 0)
            {
                break;
            }

            // Keep the line end exactly as written, CRLF included.
            builder.Append(text, contentEnd, lineEnd + 1 - contentEnd);
            pos = lineEnd + 1;
        }

        return builder.ToString();
    }

    /// <summary>Checks whether a line belongs to an active block scalar and resets <paramref name="blockIndent"/> when it ends.</summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="lineStart">The line start offset.</param>
    /// <param name="contentEnd">The line content end offset.</param>
    /// <param name="blockIndent">The owning key/item indentation, or -1 outside a block scalar.</param>
    /// <returns>True when the line is content inside the active block scalar.</returns>
    private static bool IsInsideBlockScalar(string text, int lineStart, int contentEnd, ref int blockIndent)
    {
        if (blockIndent < 0)
        {
            return false;
        }

        var indent = 0;
        var index = lineStart;

        while (index < contentEnd && text[index] == ' ')
        {
            indent++;
            index++;
        }

        if (index >= contentEnd)
        {
            return true;
        }

        if (indent > blockIndent)
        {
            return true;
        }

        blockIndent = -1;
        return false;
    }

    /// <summary>Detects whether a line opens a literal (<c>|</c>) or folded (<c>&gt;</c>) block scalar.</summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="lineStart">The line start offset.</param>
    /// <param name="contentEnd">The line content end offset.</param>
    /// <param name="blockIndent">Receives the owning indentation when a block scalar opens.</param>
    /// <returns>True when the line opens a block scalar.</returns>
    private static bool TryStartBlockScalar(string text, int lineStart, int contentEnd, ref int blockIndent)
    {
        var valueStart = ValueStart(text, lineStart, contentEnd);

        if (valueStart < 0 || valueStart >= contentEnd)
        {
            return false;
        }

        // For sequence-entry mappings (`- key: >-`), ValueStart stops at `key`; advance to the mapping value.
        if (text[valueStart] != '|' && text[valueStart] != '>')
        {
            var nestedValueStart = ValueStart(text, valueStart, contentEnd);
            if (nestedValueStart < 0 || nestedValueStart >= contentEnd)
            {
                return false;
            }

            valueStart = nestedValueStart;
        }

        var ch = text[valueStart];
        if (ch != '|' && ch != '>')
        {
            return false;
        }

        var scan = valueStart + 1;
        while (scan < contentEnd && text[scan] is '+' or '-' || (scan < contentEnd && text[scan] is >= '1' and <= '9'))
        {
            scan++;
        }

        while (scan < contentEnd && text[scan] == ' ')
        {
            scan++;
        }

        if (scan < contentEnd && text[scan] != '#')
        {
            return false;
        }

        var leading = 0;
        var i = lineStart;
        while (i < contentEnd && text[i] == ' ')
        {
            leading++;
            i++;
        }

        // For sequence-entry mappings (`- key: >-`), the block content indents past the key.
        if (i < contentEnd && text[i] == '-' && i + 1 < contentEnd && text[i + 1] == ' ')
        {
            leading += 2;
        }

        blockIndent = leading;
        return true;
    }

    /// <summary>The reserved value a line opens with, when one needs quoting.</summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="lineStart">The offset of the line.</param>
    /// <param name="lineEnd">The offset where the line content ends.</param>
    /// <param name="valueStart">The offset where the value starts.</param>
    /// <param name="valueEnd">The offset where the value ends, before trailing spaces or tabs.</param>
    /// <param name="commentStart">The offset where the comment after the value starts, or the line end when there is none.</param>
    /// <returns>True when the value opens with @ or a backtick and holds a character.</returns>
    private static bool ReservedValueOf(string text, int lineStart, int lineEnd, out int valueStart, out int valueEnd, out int commentStart)
    {
        valueStart = ValueStart(text, lineStart, lineEnd);
        valueEnd = valueStart;
        commentStart = lineEnd;

        if (valueStart < 0 || valueStart >= lineEnd)
        {
            return false;
        }

        var opener = text[valueStart];

        if (opener != '@' && opener != '`')
        {
            return false;
        }

        var commentAt = text.IndexOf(" #", valueStart, lineEnd - valueStart, StringComparison.Ordinal);

        if (commentAt >= 0)
        {
            valueEnd = commentAt;

            while (valueEnd > valueStart && text[valueEnd - 1] == ' ')
            {
                valueEnd--;
            }

            commentStart = commentAt;
        }
        else
        {
            valueEnd = lineEnd;

            while (valueEnd > valueStart && text[valueEnd - 1] is ' ' or '\t')
            {
                valueEnd--;
            }
        }

        return valueEnd > valueStart;
    }

    /// <summary>The offset where a block mapping or sequence value starts, or -1 when the line holds none.</summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="lineStart">The offset of the line.</param>
    /// <param name="lineEnd">The offset where the line content ends.</param>
    /// <returns>The value offset, or -1.</returns>
    private static int ValueStart(string text, int lineStart, int lineEnd)
    {
        var index = lineStart;

        while (index < lineEnd && text[index] == ' ')
        {
            index++;
        }

        if (index < lineEnd && text[index] == '-' && index + 1 < lineEnd && text[index + 1] == ' ')
        {
            var entry = index + 2;

            while (entry < lineEnd && text[entry] == ' ')
            {
                entry++;
            }

            return entry < lineEnd ? entry : -1;
        }

        var inDouble = false;
        var inSingle = false;

        for (var scan = index; scan < lineEnd; scan++)
        {
            var character = text[scan];

            if (inDouble)
            {
                if (character == '\\' && scan + 1 < lineEnd)
                {
                    scan++;
                }
                else if (character == '"')
                {
                    inDouble = false;
                }

                continue;
            }

            if (inSingle)
            {
                if (character == '\'' && scan + 1 < lineEnd && text[scan + 1] == '\'')
                {
                    scan++;
                }
                else if (character == '\'')
                {
                    inSingle = false;
                }

                continue;
            }

            if (character == '"')
            {
                inDouble = true;
            }
            else if (character == '\'')
            {
                inSingle = true;
            }
            else if (character == ':' && scan + 1 < lineEnd && text[scan + 1] == ' ')
            {
                var value = scan + 2;

                while (value < lineEnd && text[value] == ' ')
                {
                    value++;
                }

                return value < lineEnd ? value : -1;
            }
            else if (character == '#')
            {
                return -1;
            }
        }

        return -1;
    }

    /// <summary>Reads one YAML node as a JSON value with its line.</summary>
    /// <param name="node">The YAML node.</param>
    /// <returns>The JSON value.</returns>
    private static JsonText ToValue(YamlNode node)
    {
        switch (node.NodeType)
        {
            case YamlNodeType.Mapping:
                return ToObject((YamlMappingNode)node);
            case YamlNodeType.Sequence:
                return ToArray((YamlSequenceNode)node);
            case YamlNodeType.Scalar:
                return ToScalar((YamlScalarNode)node);
            default:
                throw Fail((int)node.Start.Line - 1, "valid YAML");
        }
    }

    /// <summary>Reads one YAML mapping as an object, refusing a second key.</summary>
    /// <param name="mapping">The YAML mapping.</param>
    /// <returns>The object.</returns>
    private static JsonText ToObject(YamlMappingNode mapping)
    {
        var properties = new List<KeyValuePair<string, JsonText>>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var pair in mapping.Children)
        {
            if (pair.Key.NodeType != YamlNodeType.Scalar)
            {
                throw Fail((int)pair.Key.Start.Line - 1, "a 'key: value' line");
            }

            var keyNode = (YamlScalarNode)pair.Key;

            if (keyNode.Style == ScalarStyle.SingleQuoted)
            {
                throw Fail((int)keyNode.Start.Line - 1, "a 'key: value' line");
            }

            var key = keyNode.Value ?? string.Empty;

            if (!seen.Add(key))
            {
                throw Fail((int)keyNode.Start.Line - 1, $"no second '{key}' key in one mapping");
            }

            properties.Add(new KeyValuePair<string, JsonText>(key, ToValue(pair.Value)));
        }

        return JsonText.Of(JsonKind.Object, (int)mapping.Start.Line, string.Empty, properties);
    }

    /// <summary>Reads one YAML sequence as an array.</summary>
    /// <param name="sequence">The YAML sequence.</param>
    /// <returns>The array.</returns>
    private static JsonText ToArray(YamlSequenceNode sequence)
    {
        var items = new List<JsonText>();

        foreach (var item in sequence.Children)
        {
            items.Add(ToValue(item));
        }

        return JsonText.Of(JsonKind.Array, (int)sequence.Start.Line, string.Empty, null, items);
    }

    /// <summary>Reads one YAML scalar by the core schema, refusing a non-JSON number.</summary>
    /// <param name="scalar">The YAML scalar.</param>
    /// <returns>The scalar value.</returns>
    private static JsonText ToScalar(YamlScalarNode scalar)
    {
        var line = (int)scalar.Start.Line;
        var value = scalar.Value ?? string.Empty;

        if (scalar.Style == ScalarStyle.SingleQuoted
            || scalar.Style == ScalarStyle.DoubleQuoted
            || scalar.Style == ScalarStyle.Literal
            || scalar.Style == ScalarStyle.Folded)
        {
            return JsonText.Of(JsonKind.String, line, value);
        }

        switch (value)
        {
            case "":
            case "~":
            case "null":
            case "Null":
            case "NULL":
                return JsonText.Of(JsonKind.Null, line, string.Empty);
            case "true":
            case "True":
            case "TRUE":
                return JsonText.Of(JsonKind.True, line, string.Empty);
            case "false":
            case "False":
            case "FALSE":
                return JsonText.Of(JsonKind.False, line, string.Empty);
        }

        if (CoreNumber.IsMatch(value))
        {
            if (!JsonNumber.IsMatch(value))
            {
                throw Fail(line - 1, $"a JSON number or a quoted string, not '{value}'");
            }

            return JsonText.Of(JsonKind.Number, line, value);
        }

        return JsonText.Of(JsonKind.String, line, value);
    }

    /// <summary>Builds the error for the line.</summary>
    /// <param name="line">The line index.</param>
    /// <param name="want">What was wanted.</param>
    /// <returns>The error.</returns>
    private static JsonTextException Fail(int line, string want) =>
        new JsonTextException($"Expected {want} at line {line + 1}.", line + 1);
}
