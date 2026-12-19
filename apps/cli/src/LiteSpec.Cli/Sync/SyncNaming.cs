using System.Text;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The names and escapes every sync renderer shares: the written header, the
///     PascalCase form of record names, the module placeholders of a target path, and the
///     string and documentation escapes of the written languages.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class SyncNaming
{
    /// <summary>The header text every synced file opens with, inside the comment syntax of its language.</summary>
    public const string HeaderText = "Written by litespec sync from the records. Edit the records, then run litespec sync.";

    /// <summary>The header line every synced C# and TypeScript file opens with.</summary>
    public const string HeaderLine = "// " + HeaderText;

    /// <summary>The C# reserved keywords that must be escaped with an at sign when used as identifiers.</summary>
    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
        "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw",
        "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
        "virtual", "void", "volatile", "while",
    };

    /// <summary>The PascalCase form of a record module name, such as Spending for spending.</summary>
    /// <param name="module">The record module name.</param>
    /// <returns>The module name in PascalCase.</returns>
    public static string ModulePascal(string module) => Naming.Pascal(module);

    /// <summary>The constant name of a kebab-case record key, such as ReceiptMissing for receipt-missing.</summary>
    /// <param name="key">The kebab-case key.</param>
    /// <returns>The key in PascalCase.</returns>
    public static string ConstName(string key) => Naming.Pascal(key);

    /// <summary>The PascalCase form of a kebab-case or snake_case name, delegated to the shared naming rules.</summary>
    /// <param name="name">The name to convert.</param>
    /// <returns>The name in PascalCase.</returns>
    public static string Pascal(string name) => Naming.Pascal(name);

    /// <summary>The camelCase form of a name, delegated to the shared naming rules.</summary>
    /// <param name="name">The name to convert.</param>
    /// <returns>The name in camelCase.</returns>
    public static string Camel(string name) => Naming.Camel(name);

    /// <summary>The kebab-case form of a name, delegated to the shared naming rules.</summary>
    /// <param name="name">The name to convert.</param>
    /// <returns>The name in kebab-case.</returns>
    public static string Kebab(string name) => Naming.Kebab(name);

    /// <summary>
    ///     The identifier with an at sign prefix when it is a C# reserved keyword,
    ///     such as an aggregate named event rendering as an escaped local variable,
    ///     and the identifier unchanged otherwise. An identifier that already opens
    ///     with an at sign is returned unchanged.
    /// </summary>
    /// <param name="identifier">The identifier to escape.</param>
    /// <returns>The escaped identifier, or the identifier unchanged.</returns>
    public static string EscapeIdentifier(string identifier)
    {
        if (identifier.Length == 0 || identifier.StartsWith('@'))
        {
            return identifier;
        }

        return CSharpKeywords.Contains(identifier) ? "@" + identifier : identifier;
    }

    /// <summary>The snake_case form of a name, delegated to the shared naming rules.</summary>
    /// <param name="name">The name to convert.</param>
    /// <returns>The name in snake_case.</returns>
    public static string Snake(string name) => Naming.Snake(name);

    /// <summary>The singular kebab-case form of a plural name, delegated to the shared naming rules.</summary>
    /// <param name="name">The plural name to convert.</param>
    /// <returns>The name in singular kebab-case.</returns>
    public static string Singular(string name) => Naming.Singular(name);

    /// <summary>The plural kebab-case form of a name, delegated to the shared naming rules.</summary>
    /// <param name="name">The singular name to convert.</param>
    /// <returns>The name in plural kebab-case.</returns>
    public static string Plural(string name) => Naming.Plural(name);

    /// <summary>The plural PascalCase form of a name, delegated to the shared naming rules.</summary>
    /// <param name="name">The singular name to convert.</param>
    /// <returns>The name in plural PascalCase.</returns>
    public static string PluralPascal(string name) => Naming.PluralPascal(name);

    /// <summary>The name with any trailing fragment suffix removed, delegated to the shared naming rules.</summary>
    /// <param name="value">The identifier or reference string.</param>
    /// <returns>The portion before any fragment suffix.</returns>
    public static string StripFragment(string value) => Naming.StripFragment(value);

    /// <summary>Splits an <c>aggregate/&lt;module&gt;.&lt;name&gt;</c> (or fragment-suffixed) identifies value into its module and aggregate name.</summary>
    /// <param name="identifies">The raw identifies target.</param>
    /// <param name="module">The owning module name when present, or null.</param>
    /// <param name="aggregateName">The bare aggregate name without any fragment suffix.</param>
    /// <returns>True when the target names an aggregate with a non-empty aggregate name.</returns>
    public static bool TrySplitAggregateIdentifies(string? identifies, out string? module, out string aggregateName)
    {
        module = null;
        aggregateName = "";

        if (string.IsNullOrWhiteSpace(identifies))
        {
            return false;
        }

        var bare = StripFragment(identifies);

        if (!bare.StartsWith("aggregate/", StringComparison.Ordinal)
            || !Identifiers.TrySplit(bare, out _, out var home, out var name)
            || name.Length == 0)
        {
            return false;
        }

        module = home is { Length: > 0 } ? home : null;
        aggregateName = name;
        return true;
    }

    /// <summary>Formats a documentation implements mark line, with an optional facet suffix.</summary>
    /// <param name="recordId">The bare record identifier.</param>
    /// <param name="facet">The optional facet name without leading hash.</param>
    /// <returns>The formatted XML documentation implements tag.</returns>
    internal static string ImplementsLine(string recordId, string? facet = null) =>
        facet is { Length: > 0 }
            ? $"/// <implements>{recordId}#{facet}</implements>"
            : $"/// <implements>{recordId}</implements>";

    /// <summary>The full kebab-case stem of a record identifier, delegated to the shared naming rules.</summary>
    /// <param name="recordId">The record identifier, such as use-case/health.record-check-in.</param>
    /// <returns>The kebab-case stem, such as record-check-in.</returns>
    public static string UseCaseStem(string recordId) => Naming.UseCaseStem(recordId);

    /// <summary>
    ///     Resolves the module placeholders of a target pattern: {Module} reads the
    ///     PascalCase module name and {module} the record module name.
    /// </summary>
    /// <param name="pattern">The path or namespace pattern holding the placeholders.</param>
    /// <param name="module">The record module name.</param>
    /// <returns>The pattern with every placeholder replaced.</returns>
    public static string ResolveModule(string pattern, string module) =>
        pattern.Replace("{Module}", ModulePascal(module), StringComparison.Ordinal)
            .Replace("{module}", module, StringComparison.Ordinal);

    /// <summary>Whether the pattern holds a module placeholder.</summary>
    /// <param name="pattern">The path or namespace pattern.</param>
    /// <returns>True when the pattern holds {Module} or {module}.</returns>
    public static bool HasModulePlaceholder(string pattern) =>
        pattern.Contains("{Module}", StringComparison.Ordinal)
        || pattern.Contains("{module}", StringComparison.Ordinal);

    /// <summary>
    ///     The constant name of an arbitrary closed-set value: the alphanumeric words in
    ///     PascalCase, Value when no word survives, and an underscore prefix when the name
    ///     would open with a digit.
    /// </summary>
    /// <param name="text">The closed-set value text.</param>
    /// <returns>The sanitized constant name.</returns>
    public static string SanitizeConstName(string text)
    {
        var cleaned = new StringBuilder(text.Length);

        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character) || character is '-' or '_')
            {
                cleaned.Append(character);
            }
            else if (character is ' ' or '.' or '/' or ':')
            {
                cleaned.Append('-');
            }
        }

        var name = Naming.Pascal(cleaned.ToString());

        if (name.Length == 0)
        {
            return "Value";
        }

        return char.IsDigit(name[0]) ? "_" + name : name;
    }

    /// <summary>
    ///     A constant name unused in the set: the candidate, or the candidate with a
    ///     numeric suffix, recording the returned name in the set.
    /// </summary>
    /// <param name="candidate">The preferred constant name.</param>
    /// <param name="taken">The constant names already used, appended in place.</param>
    /// <returns>The candidate, or the candidate with the lowest free numeric suffix.</returns>
    public static string UniqueName(string candidate, HashSet<string> taken)
    {
        if (taken.Add(candidate))
        {
            return candidate;
        }

        for (var suffix = 2; ; suffix++)
        {
            var named = candidate + suffix;

            if (taken.Add(named))
            {
                return named;
            }
        }
    }

    /// <summary>Escapes a value for a C# or TypeScript double-quoted string literal.</summary>
    /// <param name="text">The value text.</param>
    /// <returns>The escaped literal body.</returns>
    public static string EscapeLiteral(string text)
    {
        var built = new StringBuilder(text.Length);

        foreach (var character in text)
        {
            switch (character)
            {
                case '\\':
                    built.Append("\\\\");
                    break;
                case '"':
                    built.Append("\\\"");
                    break;
                case '\r':
                    built.Append("\\r");
                    break;
                case '\n':
                    built.Append("\\n");
                    break;
                case '\t':
                    built.Append("\\t");
                    break;
                default:
                    if (char.IsControl(character))
                    {
                        built.Append("\\u");
                        built.Append(((int)character).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        built.Append(character);
                    }

                    break;
            }
        }

        return built.ToString();
    }

    /// <summary>Escapes a text for an XML documentation element body.</summary>
    /// <param name="text">The documentation text.</param>
    /// <returns>The escaped documentation body.</returns>
    public static string EscapeXml(string text) =>
        text.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    /// <summary>
    ///     The documentation lines of a meaning: one summary line, or one line per
    ///     meaning line, each escaped and prefixed.
    /// </summary>
    /// <param name="meaning">The meaning text.</param>
    /// <param name="indent">The indentation before each documentation line.</param>
    /// <returns>The documentation lines.</returns>
    public static List<string> XmlDocLines(string meaning, string indent)
    {
        var lines = meaning.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        if (lines.Length == 1)
        {
            return [$"{indent}/// <summary>{EscapeXml(lines[0])}</summary>"];
        }

        var doc = new List<string> { $"{indent}/// <summary>{EscapeXml(lines[0])}" };

        for (var index = 1; index < lines.Length; index++)
        {
            doc.Add($"{indent}/// {EscapeXml(lines[index])}");
        }

        doc.Add($"{indent}/// </summary>");

        return doc;
    }
}
