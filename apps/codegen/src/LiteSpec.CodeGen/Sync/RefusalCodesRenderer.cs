using LiteSpec.Cli.Model.Refusals;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the refusal codes the records declare: per module a C# constant class, and
///     for a TypeScript client one file with the codes as a const array, their union type,
///     their record meanings, and optional per-use-case localized refusal dictionary skeletons.
///     The C# file lands at <c>{Module}/Application/Refusals/{Module}RefusalCodes.generated.cs</c>
///     in namespace <c>{Module}</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class RefusalCodesRenderer
{
    /// <summary>One refusal result declared by a use case, with its default-language message and optional translations.</summary>
    /// <param name="Code">The refusal code, <c>&lt;module&gt;.&lt;name&gt;</c>.</param>
    /// <param name="Message">The default-language message (<c>results[].message</c>), or null when omitted.</param>
    /// <param name="Translations">Localized messages keyed by BCP 47 language tag (<c>results[].translations</c>), or null when omitted.</param>
    public sealed record UseCaseRefusalResult(
        string Code,
        string? Message,
        IReadOnlyDictionary<string, string>? Translations = null);

    /// <summary>The refusal results of one use case for localized refusal dictionary generation.</summary>
    /// <param name="UseCaseId">The use-case record identifier, such as <c>use-case/lending.borrow-copy</c>.</param>
    /// <param name="Results">The refusal results declared by the use case.</param>
    public sealed record UseCaseRefusalDictionary(
        string UseCaseId,
        IReadOnlyList<UseCaseRefusalResult> Results);

    /// <summary>
    ///     Renders one module's refusal codes as C#: a public static class with one
    ///     public const string per refusal, named from the refusal key in PascalCase
    ///     and documented with the refusal's meaning.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="entries">The module's declared refusals.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string module, IReadOnlyList<RefusalEntry> entries, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.Add($"/// <summary>The refusal codes the {module} module declares.</summary>");
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(module)}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"public static class {name}RefusalCodes");
        lines.Add("{");

        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in entries.OrderBy(entry => entry.Code, StringComparer.Ordinal))
        {
            var key = entry.Code.Contains('.', StringComparison.Ordinal)
                ? entry.Code[(entry.Code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : entry.Code;

            var constName = SyncNaming.UniqueName(SyncNaming.ConstName(key), taken);

            lines.AddRange(SyncNaming.XmlDocLines(entry.Meaning, "    "));
            lines.Add($"    public const string {constName} = \"{SyncNaming.EscapeLiteral(entry.Code)}\";");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     The constant name of every declared refusal code, by code: the PascalCase
    ///     key of the code, deduplicated in code order with a numeric suffix, so two
    ///     codes that map to one identifier never share a constant name. This is the
    ///     one naming every other renderer that cites a refusal code constant reads.
    /// </summary>
    /// <param name="entries">The declared refusals of one module.</param>
    /// <returns>The constant name of each refusal code, keyed by the code.</returns>
    public static IReadOnlyDictionary<string, string> ConstNamesOf(IReadOnlyList<RefusalEntry> entries)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var entry in entries.OrderBy(entry => entry.Code, StringComparer.Ordinal))
        {
            var key = entry.Code.Contains('.', StringComparison.Ordinal)
                ? entry.Code[(entry.Code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : entry.Code;

            names[entry.Code] = SyncNaming.UniqueName(SyncNaming.ConstName(key), taken);
        }

        return names;
    }

    /// <summary>
    ///     Renders every declared refusal code as TypeScript: a const array of codes,
    ///     their union type, a <c>Record&lt;RefusalCode, string&gt;</c> of record meanings,
    ///     and optional per-use-case localized refusal dictionary skeletons.
    /// </summary>
    /// <param name="entries">Every declared refusal.</param>
    /// <param name="useCases">Optional per-use-case refusal results and translations.</param>
    /// <param name="defaultLocale">The default locale tag whose messages read from <c>results[].message</c>; defaults to <c>en</c>.</param>
    /// <param name="secondaryLocales">Optional secondary locale tags to emit compile-checked key maps for, in addition to locales present in <c>translations</c>.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTypeScript(
        IReadOnlyList<RefusalEntry> entries,
        IReadOnlyList<UseCaseRefusalDictionary>? useCases = null,
        string defaultLocale = "en",
        IReadOnlyList<string>? secondaryLocales = null)
    {
        var ordered = new List<RefusalEntry>();
        var seenCodes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in entries.OrderBy(entry => entry.Code, StringComparer.Ordinal))
        {
            if (seenCodes.Add(entry.Code))
            {
                ordered.Add(entry);
            }
        }
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "export const refusals = [",
        };

        foreach (var entry in ordered)
        {
            lines.Add($"  \"{SyncNaming.EscapeLiteral(entry.Code)}\",");
        }

        lines.Add("] as const;");
        lines.Add("export type RefusalCode = (typeof refusals)[number];");

        if (ordered.Count == 0)
        {
            lines.Add("export const refusalMeanings: Record<RefusalCode, string> = {};");
        }
        else
        {
            lines.Add("export const refusalMeanings: Record<RefusalCode, string> = {");

            foreach (var entry in ordered)
            {
                lines.Add($"  \"{SyncNaming.EscapeLiteral(entry.Code)}\": \"{SyncNaming.EscapeLiteral(entry.Meaning)}\",");
            }

            lines.Add("};");
        }

        if (useCases is { Count: > 0 })
        {
            var meaningByCode = ordered.ToDictionary(entry => entry.Code, entry => entry.Meaning, StringComparer.Ordinal);
            AppendUseCaseDictionaries(lines, useCases, meaningByCode, defaultLocale, secondaryLocales);
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Appends per-use-case refusal code unions and compile-checked localized refusal dictionary skeletons.</summary>
    /// <param name="lines">The output line buffer.</param>
    /// <param name="useCases">The use cases with their refusal results.</param>
    /// <param name="meaningByCode">Declared refusal meanings by code, used as fallback when a result message is omitted.</param>
    /// <param name="defaultLocale">The default locale tag.</param>
    /// <param name="secondaryLocales">Explicit secondary locale tags.</param>
    private static void AppendUseCaseDictionaries(
        List<string> lines,
        IReadOnlyList<UseCaseRefusalDictionary> useCases,
        Dictionary<string, string> meaningByCode,
        string defaultLocale,
        IReadOnlyList<string>? secondaryLocales)
    {
        var primary = string.IsNullOrWhiteSpace(defaultLocale) ? "en" : defaultLocale.Trim();
        var secondarySet = new SortedSet<string>(StringComparer.Ordinal);

        if (secondaryLocales is not null)
        {
            foreach (var locale in secondaryLocales)
            {
                if (!string.IsNullOrWhiteSpace(locale))
                {
                    var trimmed = locale.Trim();

                    if (!string.Equals(trimmed, primary, StringComparison.Ordinal))
                    {
                        secondarySet.Add(trimmed);
                    }
                }
            }
        }

        foreach (var useCase in useCases)
        {
            foreach (var result in useCase.Results)
            {
                if (result.Translations is null)
                {
                    continue;
                }

                foreach (var locale in result.Translations.Keys)
                {
                    if (!string.IsNullOrWhiteSpace(locale))
                    {
                        var trimmed = locale.Trim();

                        if (!string.Equals(trimmed, primary, StringComparison.Ordinal))
                        {
                            secondarySet.Add(trimmed);
                        }
                    }
                }
            }
        }

        var locales = new List<string> { primary };
        locales.AddRange(secondarySet);
        var localeUnion = string.Join(" | ", locales.Select(locale => $"\"{SyncNaming.EscapeLiteral(locale)}\""));

        var takenPascal = new HashSet<string>(StringComparer.Ordinal);
        var takenCamel = new HashSet<string>(StringComparer.Ordinal) { "useCase" };
        var mapEntries = new List<(string UseCaseId, string ConstName)>();

        foreach (var useCase in useCases.OrderBy(entry => entry.UseCaseId, StringComparer.Ordinal))
        {
            var stem = UseCaseStemOf(useCase.UseCaseId);
            var pascal = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(stem), takenPascal);
            var camel = SyncNaming.UniqueName(CamelName(stem), takenCamel);
            var constName = $"{camel}Refusals";
            mapEntries.Add((useCase.UseCaseId, constName));

            var results = DeduplicateResults(useCase.Results);
            var codeUnion = results.Count == 0
                ? "never"
                : string.Join(" | ", results.Select(result => $"\"{SyncNaming.EscapeLiteral(result.Code)}\""));

            lines.Add($"export type {pascal}RefusalCode = {codeUnion};");
            lines.Add($"export type {pascal}RefusalMessages = Record<{pascal}RefusalCode, string>;");
            lines.Add($"export const {constName} = {{");

            foreach (var locale in locales)
            {
                if (results.Count == 0)
                {
                    lines.Add($"  \"{SyncNaming.EscapeLiteral(locale)}\": {{}},");
                    continue;
                }

                lines.Add($"  \"{SyncNaming.EscapeLiteral(locale)}\": {{");

                foreach (var result in results)
                {
                    var text = string.Equals(locale, primary, StringComparison.Ordinal)
                        ? (result.Message is { Length: > 0 } msg ? msg : meaningByCode.GetValueOrDefault(result.Code, ""))
                        : (result.Translations is not null && result.Translations.TryGetValue(locale, out var translated) ? translated : "");

                    lines.Add($"    \"{SyncNaming.EscapeLiteral(result.Code)}\": \"{SyncNaming.EscapeLiteral(text)}\",");
                }

                lines.Add("  },");
            }

            lines.Add($"}} as const satisfies Record<{localeUnion}, {pascal}RefusalMessages>;");
        }

        lines.Add("export const useCaseRefusals = {");

        foreach (var (useCaseId, constName) in mapEntries)
        {
            lines.Add($"  \"{SyncNaming.EscapeLiteral(useCaseId)}\": {constName},");
        }

        lines.Add("} as const;");
    }

    /// <summary>Deduplicates refusal results by code in ordinal code order, keeping the first non-empty message and merging translations.</summary>
    /// <param name="results">The raw refusal results of one use case.</param>
    /// <returns>The deduplicated results ordered by code.</returns>
    private static List<UseCaseRefusalResult> DeduplicateResults(IReadOnlyList<UseCaseRefusalResult> results)
    {
        var byCode = new Dictionary<string, UseCaseRefusalResult>(StringComparer.Ordinal);

        foreach (var result in results)
        {
            if (string.IsNullOrWhiteSpace(result.Code))
            {
                continue;
            }

            if (!byCode.TryGetValue(result.Code, out var existing))
            {
                var translations = MergeTranslations(null, result.Translations);
                byCode[result.Code] = new UseCaseRefusalResult(result.Code, result.Message, translations);
                continue;
            }

            var message = existing.Message is { Length: > 0 } ? existing.Message : result.Message;
            var existingMap = existing.Translations is null
                ? null
                : new Dictionary<string, string>(existing.Translations, StringComparer.Ordinal);
            var merged = MergeTranslations(existingMap, result.Translations);

            byCode[result.Code] = new UseCaseRefusalResult(result.Code, message, merged);
        }

        return byCode.Values.OrderBy(entry => entry.Code, StringComparer.Ordinal).ToList();
    }

    /// <summary>Merges trimmed locale translations into a target dictionary, preserving earlier non-empty values.</summary>
    /// <param name="target">The destination map, or null to allocate on demand.</param>
    /// <param name="source">The source translations to merge, or null.</param>
    /// <returns>The updated dictionary, or null when no non-empty locale key was present.</returns>
    private static Dictionary<string, string>? MergeTranslations(
        Dictionary<string, string>? target,
        IReadOnlyDictionary<string, string>? source)
    {
        if (source is null)
        {
            return target;
        }

        foreach (var (rawLocale, text) in source)
        {
            var locale = rawLocale.Trim();

            if (locale.Length == 0)
            {
                continue;
            }

            target ??= new Dictionary<string, string>(StringComparer.Ordinal);

            if (!target.TryGetValue(locale, out var existingText) || string.IsNullOrEmpty(existingText))
            {
                target[locale] = text;
            }
        }

        return target;
    }

    /// <summary>Extracts the kebab-case stem from a use-case id such as <c>use-case/lending.borrow-copy</c>.</summary>
    /// <param name="useCaseId">The use-case identifier.</param>
    /// <returns>The use-case stem.</returns>
    private static string UseCaseStemOf(string useCaseId)
    {
        if (LiteSpec.Model.Identifiers.TrySplit(useCaseId, out _, out _, out var name) && name.Length > 0)
        {
            return name;
        }

        var slash = useCaseId.LastIndexOf('/');
        var tail = slash >= 0 ? useCaseId[(slash + 1)..] : useCaseId;
        var dot = tail.IndexOf('.');
        return dot > 0 ? tail[(dot + 1)..] : tail;
    }

    /// <summary>Converts a kebab-case stem into a camelCase TypeScript identifier prefix.</summary>
    /// <param name="stem">The kebab-case stem.</param>
    /// <returns>The camelCase identifier.</returns>
    private static string CamelName(string stem)
    {
        var pascal = SyncNaming.SanitizeConstName(stem);
        return pascal.Length > 0 && pascal[0] != '_'
            ? char.ToLowerInvariant(pascal[0]) + pascal[1..]
            : pascal;
    }
}
