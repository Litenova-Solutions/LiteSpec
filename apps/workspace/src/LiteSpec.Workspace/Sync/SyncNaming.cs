using System.Text;
using System.Text.RegularExpressions;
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

    /// <summary>The consumer-relative path of the generated Roslyn analyzer model bridge JSON file.</summary>
    public const string ModelBridgeRelativePath = ".litespec/generated/litespec-model.json";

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

    /// <summary>The vowel-initial acronyms pronounced with a leading vowel sound, such as "an ID" or "an ICP".</summary>
    private static readonly HashSet<string> VowelSoundAcronyms = new(StringComparer.OrdinalIgnoreCase)
    {
        "API", "ERP", "FX", "HTML", "HTTP", "HTTPS", "IBAN", "ICP", "ID", "IDS", "LED",
        "MCP", "MFA", "NFC", "NLP", "NPU", "RSA", "SLA", "SMTP", "SQL", "SSL", "SSO",
        "XLS", "XLSX", "XML",
    };

    /// <summary>The consonant-sound prefixes that open with a vowel letter, such as "a URL" or "a user".</summary>
    private static readonly string[] ConsonantSoundVowelPrefixes =
    [
        "uni", "use", "usu", "eur", "one", "once", "url", "uri", "uuid",
    ];

    /// <summary>The silent-h prefixes that open with a vowel sound, such as "an hour".</summary>
    private static readonly string[] SilentHPrefixes = ["hour", "honest", "honor", "honour", "heir"];

    /// <summary>Regex splitting PascalCase names into word and acronym segments.</summary>
    private static readonly Regex PascalWordRegex = new(
        @"[A-Z]+(?=[A-Z][a-z]|\d|$)|[A-Z]?[a-z]+|\d+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Maps known BCL namespaces to representative identifiers used to prune clearly unused usings safely.</summary>
    private static readonly Dictionary<string, Regex> BclNamespaceUsage = new(StringComparer.Ordinal)
    {
        ["System"] = new(@"\b(Action|Argument\w*Exception|Array|Attribute|Boolean|Byte|Char|Convert|DateOnly|DateTime|DateTimeOffset|Decimal|Double|Enum|Environment|Exception|FormatException|Func|Guid|IAsyncDisposable|IComparable|IDisposable|IEquatable|IFormatProvider|IParsable|IServiceProvider|Int16|Int32|Int64|InvalidOperationException|Lazy|Math|Memory|NotImplementedException|NotSupportedException|Nullable|Object|Random|ReadOnlyMemory|ReadOnlySpan|Single|Span|String|StringComparer|StringComparison|TimeOnly|TimeProvider|TimeSpan|Tuple|Type|Uri|ValueTuple|Version)\b", RegexOptions.Compiled),
        ["System.Collections.Generic"] = new(@"\b(Dictionary|EqualityComparer|HashSet|ICollection|IDictionary|IEnumerable|IEnumerator|IEqualityComparer|IList|IReadOnlyCollection|IReadOnlyDictionary|IReadOnlyList|IReadOnlySet|ISet|KeyValuePair|List|Queue|SortedDictionary|SortedList|SortedSet|Stack)\b", RegexOptions.Compiled),
        ["System.Linq"] = new(@"\b(Aggregate|All|Any|AsEnumerable|Average|Cast|Chunk|Concat|Contains|Count|DefaultIfEmpty|Distinct|DistinctBy|ElementAt|Empty|Except|First|FirstOrDefault|GroupBy|GroupJoin|Intersect|Join|Last|LastOrDefault|Max|MaxBy|Min|MinBy|OfType|Order|OrderBy|OrderByDescending|OrderDescending|Prepend|Range|Repeat|Reverse|Select|SelectMany|SequenceEqual|Single|SingleOrDefault|Skip|SkipWhile|Sum|Take|TakeWhile|ThenBy|ThenByDescending|ToArray|ToDictionary|ToHashSet|ToList|Union|Where|Zip)\b", RegexOptions.Compiled),
        ["System.Globalization"] = new(@"\b(CultureInfo|DateTimeStyles|Globalization|NumberStyles)\b", RegexOptions.Compiled),
        ["System.Text"] = new(@"\b(Encoding|Rune|StringBuilder)\b", RegexOptions.Compiled),
        ["System.Text.Json"] = new(@"\b(JsonDocument|JsonElement|JsonException|JsonNamingPolicy|JsonSerializer|JsonSerializerOptions|Utf8JsonReader|Utf8JsonWriter)\b", RegexOptions.Compiled),
        ["System.Text.Json.Serialization"] = new(@"\b(JsonConverter|JsonIgnore|JsonInclude|JsonPolymorphic|JsonPropertyName|JsonDerivedType|JsonStringEnumConverter)\b", RegexOptions.Compiled),
        ["System.Threading"] = new(@"\b(CancellationToken|CancellationTokenSource|Interlocked|SemaphoreSlim)\b", RegexOptions.Compiled),
        ["System.Threading.Tasks"] = new(@"\b(Task|ValueTask)\b", RegexOptions.Compiled),
        ["Microsoft.AspNetCore.Mvc"] = new(@"\b(FromBody|FromForm|FromHeader|FromQuery|FromRoute|FromServices)\b", RegexOptions.Compiled),
        ["Microsoft.AspNetCore.Http"] = new(@"\b(HttpContext|IResult|Results|StatusCodes|TypedResults)\b", RegexOptions.Compiled),
        ["Microsoft.AspNetCore.Http.HttpResults"] = new(@"\b(Accepted|BadRequest|Conflict|Created|ForbidHttpResult|NoContent|NotFound|Ok|ProblemHttpResult|Results<|UnauthorizedHttpResult|UnprocessableEntity)\b", RegexOptions.Compiled),
        ["Microsoft.AspNetCore.Routing"] = new(@"\b(IEndpointRouteBuilder|RouteGroupBuilder)\b", RegexOptions.Compiled),
        ["Microsoft.AspNetCore.Builder"] = new(@"\b(MapDelete|MapGet|MapGroup|MapPatch|MapPost|MapPut|RequireAuthorization|AllowAnonymous|Produces|ProducesProblem|WithDescription|WithMetadata|WithName|WithOpenApi|WithSummary|WithTags)\b", RegexOptions.Compiled),
    };

    /// <summary>The unified 3-line C# file header followed by a blank line.</summary>
    /// <returns>The header lines ending with an empty separator line.</returns>
    public static IReadOnlyList<string> FileHeaderLines() =>
    [
        HeaderLine,
        "// <auto-generated/>",
        "#nullable enable",
        "",
    ];

    /// <summary>Returns the PascalCase tenant identifier name (for example <c>OrganizerId</c> from <c>term/organizer</c> or <c>WorkspaceId</c> from <c>workspace</c>), or null when empty.</summary>
    /// <param name="tenancyTenantTerm">The configured <c>tenancy.tenant</c> value, which may carry a <c>term/</c> prefix.</param>
    /// <returns>The PascalCase identifier property/type name, or null.</returns>
    public static string? TenantIdentifierNameOf(string? tenancyTenantTerm)
    {
        if (string.IsNullOrWhiteSpace(tenancyTenantTerm))
        {
            return null;
        }

        var raw = Identifiers.TrySplit(tenancyTenantTerm, out _, out _, out var termName) && termName.Length > 0
            ? termName
            : tenancyTenantTerm.Trim();
        return ModulePascal(raw) + "Id";
    }

    /// <summary>Splits a PascalCase identifier into word and acronym segments.</summary>
    /// <param name="name">The PascalCase identifier.</param>
    /// <returns>The word segments in order.</returns>
    public static IReadOnlyList<string> SplitPascalWords(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return [];
        }

        var matches = PascalWordRegex.Matches(name);
        if (matches.Count == 0)
        {
            return [name];
        }

        var words = new string[matches.Count];
        for (var i = 0; i < matches.Count; i++)
        {
            words[i] = matches[i].Value;
        }

        return words;
    }

    /// <summary>
    ///     Joins two PascalCase names while deduplicating overlapping word seams
    ///     (for example, <c>BankStatement</c> + <c>StatementAlreadyImported</c> becomes
    ///     <c>BankStatementAlreadyImported</c>) and repeated leading acronyms
    ///     (for example, <c>IcpDeclaration</c> + <c>IcpRecorded</c> becomes
    ///     <c>IcpDeclarationRecorded</c>).
    /// </summary>
    /// <param name="left">The left PascalCase name.</param>
    /// <param name="right">The right PascalCase name.</param>
    /// <returns>The joined PascalCase name without a duplicated seam.</returns>
    public static string JoinPascalNames(string left, string right)
    {
        if (string.IsNullOrEmpty(left))
        {
            return right ?? "";
        }

        if (string.IsNullOrEmpty(right))
        {
            return left;
        }

        var leftWords = SplitPascalWords(left);
        var rightWords = SplitPascalWords(right);
        var maxOverlap = Math.Min(leftWords.Count, rightWords.Count);

        for (var overlap = maxOverlap; overlap >= 1; overlap--)
        {
            var matched = true;
            for (var index = 0; index < overlap; index++)
            {
                if (!string.Equals(
                    leftWords[leftWords.Count - overlap + index],
                    rightWords[index],
                    StringComparison.OrdinalIgnoreCase))
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                var builder = new StringBuilder(left);
                for (var index = overlap; index < rightWords.Count; index++)
                {
                    builder.Append(rightWords[index]);
                }

                return builder.ToString();
            }
        }

        if (leftWords.Count >= 2
            && rightWords.Count >= 2
            && string.Equals(leftWords[0], rightWords[0], StringComparison.OrdinalIgnoreCase))
        {
            var sharedPrefix = 1;
            while (sharedPrefix < maxOverlap
                && sharedPrefix < rightWords.Count - 1
                && string.Equals(leftWords[sharedPrefix], rightWords[sharedPrefix], StringComparison.OrdinalIgnoreCase))
            {
                sharedPrefix++;
            }

            var builder = new StringBuilder(left);
            for (var index = sharedPrefix; index < rightWords.Count; index++)
            {
                builder.Append(rightWords[index]);
            }

            return builder.ToString();
        }

        return left + right;
    }

    /// <summary>Appends a PascalCase suffix only when the name does not already end with that suffix.</summary>
    /// <param name="name">The base name.</param>
    /// <param name="suffix">The suffix to append once.</param>
    /// <returns>The name ending with the suffix exactly once.</returns>
    public static string AppendSuffixOnce(string name, string suffix)
    {
        if (string.IsNullOrEmpty(name))
        {
            return suffix ?? "";
        }

        if (string.IsNullOrEmpty(suffix) || name.EndsWith(suffix, StringComparison.Ordinal))
        {
            return name;
        }

        return name + suffix;
    }

    /// <summary>Returns the English indefinite article (<c>a</c> or <c>an</c>) matching the opening sound of a phrase.</summary>
    /// <param name="phrase">The noun phrase following the article.</param>
    /// <returns><c>an</c> for vowel-sound openings, otherwise <c>a</c>.</returns>
    public static string IndefiniteArticle(string phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase))
        {
            return "a";
        }

        var trimmed = phrase.TrimStart(' ', '\t', '"', '\'', '`', '(', '[', '<');
        if (trimmed.Length == 0)
        {
            return "a";
        }

        var wordEnd = 0;
        while (wordEnd < trimmed.Length && char.IsLetterOrDigit(trimmed[wordEnd]))
        {
            wordEnd++;
        }

        var firstWord = wordEnd > 0 ? trimmed[..wordEnd] : trimmed;
        if (VowelSoundAcronyms.Contains(firstWord))
        {
            return "an";
        }

        var lower = firstWord.ToLowerInvariant();
        if (lower is "url" or "uri" or "uuid" or "json" or "jwt" or "vat")
        {
            return "a";
        }

        foreach (var prefix in SilentHPrefixes)
        {
            if (lower.StartsWith(prefix, StringComparison.Ordinal))
            {
                return "an";
            }
        }

        foreach (var prefix in ConsonantSoundVowelPrefixes)
        {
            if (lower.StartsWith(prefix, StringComparison.Ordinal))
            {
                return "a";
            }
        }

        var first = char.ToLowerInvariant(firstWord[0]);
        return first is 'a' or 'e' or 'i' or 'o' or 'u' ? "an" : "a";
    }

    /// <summary>
    ///     Deduplicates, sorts, removes the current namespace, and prunes known BCL namespaces
    ///     whose members do not appear in the rendered body. Non-BCL project namespaces are
    ///     retained unless the symbol-aware overload is used, keeping trimming compile-safe.
    /// </summary>
    /// <param name="candidates">Candidate using namespace names.</param>
    /// <param name="renderedBody">The rendered C# body text after the using block.</param>
    /// <param name="currentNamespace">The namespace declared by the file.</param>
    /// <returns>The trimmed, sorted using namespaces.</returns>
    public static IReadOnlyList<string> TrimUsings(
        IEnumerable<string> candidates,
        string renderedBody,
        string currentNamespace)
    {
        var kept = new SortedSet<string>(StringComparer.Ordinal);
        var body = renderedBody ?? "";

        foreach (var raw in candidates)
        {
            var ns = raw?.Trim() ?? "";
            if (ns.Length == 0 || string.Equals(ns, currentNamespace, StringComparison.Ordinal))
            {
                continue;
            }

            if (BclNamespaceUsage.TryGetValue(ns, out var pattern) && !pattern.IsMatch(body))
            {
                continue;
            }

            kept.Add(ns);
        }

        return [.. kept];
    }

    /// <summary>One property emitted inside a canonical <c>sealed class</c> data carrier.</summary>
    /// <param name="Name">The PascalCase C# property name.</param>
    /// <param name="ParameterName">The camelCase constructor parameter name.</param>
    /// <param name="CSharpType">The C# type expression.</param>
    /// <param name="Meaning">The XML documentation summary for both property and constructor parameter.</param>
    /// <param name="Attributes">Optional attribute lines placed above the property.</param>
    /// <param name="DefaultValue">Optional constructor parameter default value expression.</param>
    public sealed record DataClassProperty(
        string Name,
        string ParameterName,
        string CSharpType,
        string Meaning,
        IReadOnlyList<string>? Attributes = null,
        string? DefaultValue = null);

    /// <summary>Specification for rendering a canonical explicit-constructor <c>sealed class</c> data carrier.</summary>
    /// <param name="Accessibility">The class accessibility keyword, such as <c>internal</c> or <c>public</c>.</param>
    /// <param name="Name">The class type name.</param>
    /// <param name="Summary">The class XML documentation summary.</param>
    /// <param name="TraceMarkLines">The XML trace mark lines (<c>&lt;implements&gt;</c>, <c>&lt;follows&gt;</c>, or <c>&lt;proves&gt;</c>).</param>
    /// <param name="Properties">The properties in constructor order.</param>
    /// <param name="BaseTypes">Optional base types or interfaces.</param>
    /// <param name="TypeAttributes">Optional attribute lines placed above the class.</param>
    /// <param name="Remarks">Optional XML remarks text.</param>
    /// <param name="EmitParameterlessConstructor">Whether to also emit a parameterless constructor (for example, ASP.NET model binding).</param>
    public sealed record DataClassSpec(
        string Accessibility,
        string Name,
        string Summary,
        IReadOnlyList<string> TraceMarkLines,
        IReadOnlyList<DataClassProperty> Properties,
        IReadOnlyList<string>? BaseTypes = null,
        IReadOnlyList<string>? TypeAttributes = null,
        string? Remarks = null,
        bool EmitParameterlessConstructor = false);

    /// <summary>Renders a canonical explicit-constructor <c>sealed class</c> with documented <c>{ get; init; }</c> properties.</summary>
    /// <param name="spec">The data class specification.</param>
    /// <param name="indent">The base indentation string (empty for top-level types).</param>
    /// <returns>The rendered C# lines for the class declaration.</returns>
    public static IReadOnlyList<string> RenderDataClass(DataClassSpec spec, string indent = "")
    {
        var lines = new List<string>();
        lines.AddRange(XmlDocLines(spec.Summary, indent));

        if (!string.IsNullOrWhiteSpace(spec.Remarks))
        {
            lines.Add($"{indent}/// <remarks>{EscapeXml(spec.Remarks)}</remarks>");
        }

        foreach (var mark in spec.TraceMarkLines)
        {
            lines.Add(mark.StartsWith(indent, StringComparison.Ordinal) ? mark : indent + mark);
        }

        if (spec.TypeAttributes is not null)
        {
            foreach (var attribute in spec.TypeAttributes)
            {
                lines.Add(indent + attribute);
            }
        }

        var baseClause = spec.BaseTypes is { Count: > 0 }
            ? " : " + string.Join(", ", spec.BaseTypes)
            : "";
        lines.Add($"{indent}{spec.Accessibility} sealed class {spec.Name}{baseClause}");
        lines.Add($"{indent}{{");

        var memberIndent = indent + "    ";

        if (spec.Properties.Count == 0)
        {
            lines.Add($"{memberIndent}/// <summary>Creates a new <see cref=\"{spec.Name}\"/>.</summary>");
            lines.Add($"{memberIndent}public {spec.Name}()");
            lines.Add($"{memberIndent}{{");
            lines.Add($"{memberIndent}}}");
            lines.Add($"{indent}}}");
            return lines;
        }

        if (spec.EmitParameterlessConstructor)
        {
            lines.Add($"{memberIndent}/// <summary>Creates an empty <see cref=\"{spec.Name}\"/> for binding.</summary>");
            lines.Add($"{memberIndent}public {spec.Name}()");
            lines.Add($"{memberIndent}{{");
            foreach (var property in spec.Properties)
            {
                if (DefaultBindingInitializerOf(property.CSharpType) is { } initializer)
                {
                    lines.Add($"{memberIndent}    {property.Name} = {initializer};");
                }
            }

            lines.Add($"{memberIndent}}}");
            lines.Add("");
        }

        lines.Add($"{memberIndent}/// <summary>Creates a new <see cref=\"{spec.Name}\"/>.</summary>");
        foreach (var property in spec.Properties)
        {
            var paramName = property.ParameterName.TrimStart('@');
            lines.Add($"{memberIndent}/// <param name=\"{EscapeXml(paramName)}\">{EscapeXml(property.Meaning)}</param>");
        }

        if (spec.Properties.Count == 1)
        {
            var only = spec.Properties[0];
            var def = only.DefaultValue is not null ? $" = {only.DefaultValue}" : "";
            lines.Add($"{memberIndent}public {spec.Name}({only.CSharpType} {only.ParameterName}{def})");
        }
        else
        {
            lines.Add($"{memberIndent}public {spec.Name}(");
            for (var index = 0; index < spec.Properties.Count; index++)
            {
                var property = spec.Properties[index];
                var def = property.DefaultValue is not null ? $" = {property.DefaultValue}" : "";
                var comma = index < spec.Properties.Count - 1 ? "," : ")";
                lines.Add($"{memberIndent}    {property.CSharpType} {property.ParameterName}{def}{comma}");
            }
        }

        lines.Add($"{memberIndent}{{");
        foreach (var property in spec.Properties)
        {
            var target = string.Equals(property.Name, property.ParameterName, StringComparison.Ordinal)
                ? "this." + property.Name
                : property.Name;
            lines.Add($"{memberIndent}    {target} = {property.ParameterName};");
        }

        lines.Add($"{memberIndent}}}");

        foreach (var property in spec.Properties)
        {
            lines.Add("");
            lines.AddRange(XmlDocLines(property.Meaning, memberIndent));
            if (property.Attributes is not null)
            {
                foreach (var attribute in property.Attributes)
                {
                    lines.Add(memberIndent + attribute);
                }
            }

            lines.Add($"{memberIndent}public {property.CSharpType} {property.Name} {{ get; init; }}");
        }

        lines.Add($"{indent}}}");
        return lines;
    }

    /// <summary>Returns a CS8618-safe default initializer for non-nullable reference types in a parameterless binding constructor, or null for nullable and known value types.</summary>
    /// <param name="csharpType">The declared C# property type.</param>
    /// <returns>The initializer expression, or null when no assignment is needed.</returns>
    private static string? DefaultBindingInitializerOf(string csharpType)
    {
        var type = csharpType.Trim();

        if (type.Length == 0 || type.EndsWith('?'))
        {
            return null;
        }

        if (string.Equals(type, "string", StringComparison.Ordinal))
        {
            return "string.Empty";
        }

        if (type.EndsWith("[]", StringComparison.Ordinal)
            || type.StartsWith("IReadOnlyList<", StringComparison.Ordinal)
            || type.StartsWith("IReadOnlyCollection<", StringComparison.Ordinal)
            || type.StartsWith("List<", StringComparison.Ordinal))
        {
            return "[]";
        }

        return type is "bool" or "byte" or "sbyte" or "short" or "ushort" or "int" or "uint"
            or "long" or "ulong" or "float" or "double" or "decimal" or "char"
            or "Guid" or "DateOnly" or "DateTime" or "DateTimeOffset" or "TimeOnly" or "TimeSpan"
            or "Money"
            || type.EndsWith("Id", StringComparison.Ordinal)
            ? null
            : "default!";
    }

    /// <summary>Wraps a call's argument list across lines when the single-line form exceeds <paramref name="maxWidth" />.</summary>
    /// <param name="prefix">Text before the argument list, including opening parenthesis.</param>
    /// <param name="arguments">The rendered argument expressions.</param>
    /// <param name="suffix">Text after the argument list, including closing parenthesis.</param>
    /// <param name="indent">Indentation of the opening line.</param>
    /// <param name="maxWidth">Maximum preferred line length.</param>
    /// <returns>The single-line or wrapped lines.</returns>
    public static IReadOnlyList<string> WrapArguments(
        string prefix,
        IReadOnlyList<string> arguments,
        string suffix,
        string indent,
        int maxWidth = 140)
    {
        var single = indent + prefix + string.Join(", ", arguments) + suffix;
        if (arguments.Count <= 1 || single.Length <= maxWidth)
        {
            return [single];
        }

        var lines = new List<string> { indent + prefix };
        for (var index = 0; index < arguments.Count; index++)
        {
            var end = index < arguments.Count - 1 ? "," : suffix;
            lines.Add(indent + "    " + arguments[index] + end);
        }

        return lines;
    }

    /// <summary>Wraps a fluent call chain across lines when the single-line form exceeds <paramref name="maxWidth" />.</summary>
    /// <param name="head">The receiver expression before the first chained dot.</param>
    /// <param name="calls">The chained call segments, each starting with a dot.</param>
    /// <param name="indent">Indentation of the opening line.</param>
    /// <param name="suffix">Trailing terminator such as <c>;</c>.</param>
    /// <param name="maxWidth">Maximum preferred line length.</param>
    /// <returns>The single-line or wrapped lines.</returns>
    public static IReadOnlyList<string> WrapFluentChain(
        string head,
        IReadOnlyList<string> calls,
        string indent,
        string suffix = ";",
        int maxWidth = 140)
    {
        var single = indent + head + string.Concat(calls) + suffix;
        if (calls.Count == 0 || single.Length <= maxWidth)
        {
            return [single];
        }

        var lines = new List<string> { indent + head };
        for (var index = 0; index < calls.Count; index++)
        {
            var end = index == calls.Count - 1 ? suffix : "";
            lines.Add(indent + "    " + calls[index] + end);
        }

        return lines;
    }

    /// <summary>Joins lines with LF endings and a single trailing newline.</summary>
    /// <param name="lines">The lines to join.</param>
    /// <returns>The LF-terminated file content.</returns>
    public static string JoinLines(IEnumerable<string> lines) => string.Join("\n", lines) + "\n";
}
