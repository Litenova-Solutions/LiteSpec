using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Ui;

/// <summary>
///     The i18n dictionary checks of the UI validator: when an entry point declares
///     <c>languages</c> and the frontend holds dictionary files, verifies locale coverage,
///     key parity across locales, duplicate keys within a file, unknown call-site translation keys,
///     and bans widened template-literal key types such as <c>`${string}.${string}`</c>.
/// </summary>
/// <follows>litespec/packs/svelte/structure#group-the-web-frame-by-capability</follows>
/// <follows>litespec/core/edges#write-the-sentence-a-person-reads-on-each-refusal</follows>
sealed class I18nDictionaryChecks
{
    /// <summary>The state of the run.</summary>
    readonly UiSession session;

    /// <summary>Matches a BCP 47 locale file stem or folder name such as <c>en</c>, <c>nl</c>, or <c>en-US</c>.</summary>
    static readonly Regex LocaleTagPattern = new(@"^[a-z]{2,3}(?:-[A-Za-z0-9]{2,8})*$", RegexOptions.Compiled);

    /// <summary>Non-locale helper stems that live beside locale files inside the i18n folder.</summary>
    static readonly HashSet<string> HelperStems = new(StringComparer.OrdinalIgnoreCase)
    {
        "index", "types", "helpers", "translator", "format", "config", "constants", "schema", "words", "dictionary", "messages", "translations", "app", "lib", "src", "api",
    };

    /// <summary>Exported refusal map names that hold problem URLs rather than UI translation keys.</summary>
    static readonly HashSet<string> RefusalMapExports = new(StringComparer.Ordinal)
    {
        "refusalSentences",
    };

    /// <summary>Matches a widened template-literal key type such as <c>`${string}.${string}`</c>.</summary>
    static readonly Regex WidenedKeyType = new(@"`\$\{\s*string\s*\}(?:\.\$\{\s*string\s*\})+`", RegexOptions.Compiled);

    /// <summary>Matches a translation helper call with a static string literal key.</summary>
    static readonly Regex ExplicitTranslationCall = new(@"(?<![A-Za-z0-9_$.])(?:\$t|translate|i18n\.t|language\.text|words\.text)\s*\(\s*(['""])([^'""`\r\n]+)\1", RegexOptions.Compiled);

    /// <summary>Matches a short <c>t(...)</c> translation call with a static string literal key.</summary>
    static readonly Regex ShortTranslationCall = new(@"(?<![A-Za-z0-9_$.])t\s*\(\s*(['""])([^'""`\r\n]+)\1", RegexOptions.Compiled);

    /// <summary>The member of the reader's words that holds the dictionary of the reader's language.</summary>
    const string ReaderWordsRoot = "current";

    /// <summary>Matches dotted property access on an imported <c>words</c> dictionary object, skipping method calls and string paths.</summary>
    static readonly Regex WordsMemberAccess = new(@"(?<![A-Za-z0-9_$./'""`])words((?:\.[A-Za-z_$][\w$]*)+)(?![A-Za-z0-9_$]|\s*\()", RegexOptions.Compiled);

    /// <summary>
    ///     Initializes a new instance of the <see cref="I18nDictionaryChecks"/> class.
    /// </summary>
    /// <param name="session">The state of the run.</param>
    public I18nDictionaryChecks(UiSession session)
    {
        this.session = session;
    }

    /// <summary>
    ///     Validates locale dictionary files, parity, duplicate keys, call sites, and key types for one frontend.
    /// </summary>
    /// <param name="label">The frontend label for finding messages.</param>
    /// <param name="frontendRoot">The frontend root directory.</param>
    /// <param name="entryPointId">The declared entry point id on the frontend, or null.</param>
    public void ValidateDictionaries(string label, string frontendRoot, string? entryPointId)
    {
        var (config, read) = session.GetModelData();

        if (config is null || read is null)
        {
            return;
        }

        var declaredLanguages = DeclaredLanguages(config, read.Records, entryPointId);

        if (declaredLanguages.Count == 0)
        {
            return;
        }

        var (i18nRoot, localeFiles) = DiscoverDictionaries(frontendRoot, declaredLanguages);

        if (i18nRoot is null || localeFiles.Count == 0)
        {
            return;
        }

        CheckLocaleCoverage(label, i18nRoot, declaredLanguages, localeFiles);

        var parsedByLocale = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var allDictionaryFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (locale, files) in localeFiles.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);

            foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
            {
                allDictionaryFiles.Add(Path.GetFullPath(file));
                var parsed = ParseDictionaryFile(label, locale, file, files.Count > 1);

                foreach (var key in parsed)
                {
                    keys.Add(key);
                }
            }

            parsedByLocale[locale] = keys;
        }

        var allKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var keys in parsedByLocale.Values)
        {
            allKeys.UnionWith(keys);
        }

        CheckKeyParity(label, declaredLanguages, localeFiles, parsedByLocale, allKeys);
        CheckScreenMetricsKeys(label, config, read.Records, entryPointId, declaredLanguages, localeFiles, parsedByLocale, allKeys);
        CheckWidenedKeyTypes(label, frontendRoot, i18nRoot);

        if (allKeys.Count > 0)
        {
            CheckCallSites(label, frontendRoot, allDictionaryFiles, allKeys);
        }
    }

    /// <summary>Reads the declared languages from the frontend's browser entry-point records.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="records">Every loaded record.</param>
    /// <param name="entryPointId">The declared entry point on the frontend, or null.</param>
    /// <returns>The distinct declared language tags in declaration order.</returns>
    static List<string> DeclaredLanguages(ConsumerConfig config, IReadOnlyList<Record> records, string? entryPointId)
    {
        IEnumerable<Record> points;

        if (entryPointId is { Length: > 0 })
        {
            points = records.Where(record => record.Type == RecordTypes.EntryPoint && string.Equals(record.Id, entryPointId, StringComparison.Ordinal));
        }
        else
        {
            var claimedElsewhere = new HashSet<string>(
                config.Frontends
                    .Select(candidate => candidate.EntryPoint)
                    .OfType<string>()
                    .Where(id => id.Length > 0),
                StringComparer.Ordinal);

            points = records.Where(record =>
                record.Type == RecordTypes.EntryPoint
                && string.Equals(record.Field(RecordFields.Kind), "browser", StringComparison.Ordinal)
                && !claimedElsewhere.Contains(record.Id));
        }

        var languages = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var point in points)
        {
            foreach (var raw in point.Strings(RecordFields.Languages))
            {
                var tag = raw.Trim();

                if (tag.Length > 0 && seen.Add(tag))
                {
                    languages.Add(tag);
                }
            }
        }

        return languages;
    }

    /// <summary>Discovers the frontend's i18n directory and maps each locale tag to its dictionary files.</summary>
    /// <param name="frontendRoot">The frontend root directory.</param>
    /// <param name="declaredLanguages">The languages declared on the entry point.</param>
    /// <returns>The i18n root folder and the locale-to-files map.</returns>
    static (string? I18nRoot, Dictionary<string, List<string>> LocaleFiles) DiscoverDictionaries(
        string frontendRoot,
        IReadOnlyList<string> declaredLanguages)
    {
        var declaredSet = new HashSet<string>(declaredLanguages, StringComparer.OrdinalIgnoreCase);
        var candidateRoots = new[]
        {
            Path.Combine(frontendRoot, "src", "lib", "app", "i18n"),
            Path.Combine(frontendRoot, "src", "lib", "i18n"),
            Path.Combine(frontendRoot, "src", "i18n"),
            Path.Combine(frontendRoot, "src", "locales"),
        };

        foreach (var root in candidateRoots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            var map = CollectLocaleFiles(root, declaredSet);

            if (map.Count > 0)
            {
                return (root, map);
            }
        }

        return (null, new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Collects locale folders and locale files under one i18n directory.</summary>
    /// <param name="root">The i18n directory.</param>
    /// <param name="declaredSet">The declared entry-point language tags.</param>
    /// <returns>A dictionary mapping each discovered locale tag to its files.</returns>
    static Dictionary<string, List<string>> CollectLocaleFiles(string root, HashSet<string> declaredSet)
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        void AddFile(string locale, string file)
        {
            if (SourceFiles.TestDir.IsMatch(file) || SourceFiles.TestFile.IsMatch(file))
            {
                return;
            }

            if (!map.TryGetValue(locale, out var list))
            {
                list = [];
                map[locale] = list;
            }

            list.Add(file);
        }

        foreach (var dir in Directory.GetDirectories(root).OrderBy(path => path, StringComparer.Ordinal))
        {
            var folderName = Path.GetFileName(dir);

            if (folderName is "dictionaries" or "locales")
            {
                foreach (var nested in CollectLocaleFiles(dir, declaredSet))
                {
                    foreach (var file in nested.Value)
                    {
                        AddFile(nested.Key, file);
                    }
                }

                continue;
            }

            if (!IsLocaleIdentifier(folderName, declaredSet))
            {
                continue;
            }

            foreach (var file in FileWalk.Walk(dir, IsDictionaryExtension))
            {
                AddFile(folderName, file);
            }
        }

        foreach (var file in Directory.GetFiles(root).OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!IsDictionaryExtension(file))
            {
                continue;
            }

            var stem = Path.GetFileNameWithoutExtension(file);

            if (IsLocaleIdentifier(stem, declaredSet))
            {
                AddFile(stem, file);
            }
        }

        return map;
    }

    /// <summary>Whether a file extension is a supported dictionary source format.</summary>
    /// <param name="file">The file path.</param>
    /// <returns>True for <c>.ts</c>, <c>.js</c>, or <c>.json</c> files.</returns>
    static bool IsDictionaryExtension(string file)
    {
        var ext = Path.GetExtension(file);
        return string.Equals(ext, ".ts", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ext, ".js", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ext, ".json", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether a file stem or directory name identifies a locale rather than a helper module.</summary>
    /// <param name="name">The file stem or directory name.</param>
    /// <param name="declaredSet">The declared entry-point language tags.</param>
    /// <returns>True when the name is a declared language or matches a BCP 47 locale tag outside helper stems.</returns>
    static bool IsLocaleIdentifier(string name, HashSet<string> declaredSet) =>
        declaredSet.Contains(name)
        || (!HelperStems.Contains(name) && LocaleTagPattern.IsMatch(name));

    /// <summary>Reports any declared language missing a locale file or folder.</summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="i18nRoot">The discovered i18n root directory.</param>
    /// <param name="declaredLanguages">The declared languages.</param>
    /// <param name="localeFiles">The discovered locale files.</param>
    void CheckLocaleCoverage(
        string label,
        string i18nRoot,
        IReadOnlyList<string> declaredLanguages,
        Dictionary<string, List<string>> localeFiles)
    {
        var relativeDir = PathText.Relative(session.Root, i18nRoot);

        foreach (var language in declaredLanguages)
        {
            if (!localeFiles.ContainsKey(language))
            {
                session.Add(
                    "ui-i18n-locale-missing",
                    $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: entry point declares language '{language}' with no locale dictionary in '{relativeDir}'",
                    i18nRoot);
            }
        }
    }

    /// <summary>Reports translation keys missing from any discovered locale dictionary.</summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="declaredLanguages">The declared entry-point languages.</param>
    /// <param name="localeFiles">The discovered locale files.</param>
    /// <param name="parsedByLocale">The parsed keys per locale.</param>
    /// <param name="allKeys">The union of keys across all locales.</param>
    void CheckKeyParity(
        string label,
        IReadOnlyList<string> declaredLanguages,
        Dictionary<string, List<string>> localeFiles,
        Dictionary<string, HashSet<string>> parsedByLocale,
        HashSet<string> allKeys)
    {
        if (allKeys.Count == 0)
        {
            return;
        }

        var orderedKeys = allKeys.OrderBy(key => key, StringComparer.Ordinal).ToList();

        foreach (var locale in declaredLanguages)
        {
            if (!parsedByLocale.TryGetValue(locale, out var keys) || !localeFiles.TryGetValue(locale, out var files) || files.Count == 0)
            {
                continue;
            }

            var targetFile = files[0];

            foreach (var key in orderedKeys)
            {
                if (!keys.Contains(key))
                {
                    session.Add(
                        "ui-i18n-key-missing",
                        $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: locale '{locale}' is missing translation key '{key}'",
                        targetFile);
                }
            }
        }
    }

    /// <summary>Reports screen metric labels the dictionaries miss: every <c>screens.&lt;name&gt;.metrics.&lt;field&gt;</c> key a frontend screen declares in its slots.</summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="records">Every loaded record.</param>
    /// <param name="entryPointId">The declared entry point on the frontend, or null.</param>
    /// <param name="declaredLanguages">The declared entry-point languages.</param>
    /// <param name="localeFiles">The discovered locale files.</param>
    /// <param name="parsedByLocale">The parsed keys per locale.</param>
    /// <param name="allKeys">The union of keys across all locales.</param>
    void CheckScreenMetricsKeys(
        string label,
        ConsumerConfig config,
        IReadOnlyList<Record> records,
        string? entryPointId,
        IReadOnlyList<string> declaredLanguages,
        Dictionary<string, List<string>> localeFiles,
        Dictionary<string, HashSet<string>> parsedByLocale,
        HashSet<string> allKeys)
    {
        // A generated home route reads each metric label from screen.metrics.<field>,
        // which the dictionaries carry as screens.<name>.metrics.<field>. A key one
        // locale already holds is parity's to report, so this check reports only the
        // keys no locale holds, before a new route fails the type check instead.
        foreach (var screen in ScreensOf(config, records, entryPointId))
        {
            var name = ScreenNameOf(screen.Id);

            foreach (var field in MetricsFieldsOf(screen).OrderBy(value => value, StringComparer.Ordinal))
            {
                var key = $"screens.{name}.metrics.{field}";

                if (allKeys.Contains(key))
                {
                    continue;
                }

                foreach (var locale in declaredLanguages)
                {
                    if (!parsedByLocale.ContainsKey(locale) || !localeFiles.TryGetValue(locale, out var files) || files.Count == 0)
                    {
                        continue;
                    }

                    session.Add(
                        "ui-i18n-key-missing",
                        $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: locale '{locale}' is missing translation key '{key}' for screen '{screen.Id}'",
                        files[0]);
                }
            }
        }
    }

    /// <summary>Collects all written screen records belonging to the frontend.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="records">Every loaded record.</param>
    /// <param name="entryPointId">The declared entry point on the frontend, or null.</param>
    /// <returns>The frontend's screen records in identifier order.</returns>
    static List<Record> ScreensOf(ConsumerConfig config, IReadOnlyList<Record> records, string? entryPointId)
    {
        HashSet<string> entryPoints;

        if (entryPointId is { Length: > 0 })
        {
            entryPoints = new HashSet<string>(StringComparer.Ordinal) { entryPointId };
        }
        else
        {
            var claimedElsewhere = new HashSet<string>(
                config.Frontends
                    .Select(candidate => candidate.EntryPoint)
                    .OfType<string>()
                    .Where(id => id.Length > 0),
                StringComparer.Ordinal);

            entryPoints = records
                .Where(record => record.Type == RecordTypes.EntryPoint
                    && string.Equals(record.Field(RecordFields.Kind), "browser", StringComparison.Ordinal)
                    && !claimedElsewhere.Contains(record.Id))
                .Select(record => record.Id)
                .ToHashSet(StringComparer.Ordinal);
        }

        return
        [
            .. records
                .Where(record => !record.Derived
                    && !record.IsEntry
                    && record.Type == RecordTypes.Screen
                    && FrontendRecords.EntryPointOf(record) is { } owner
                    && entryPoints.Contains(owner))
                .OrderBy(record => record.Id, StringComparer.Ordinal),
        ];
    }

    /// <summary>The screen name: the part of the screen id after the last dot, which the dictionary keys carry.</summary>
    /// <param name="id">The screen record id, such as screen/library-app.home.</param>
    /// <returns>The name part, such as home.</returns>
    static string ScreenNameOf(string id) =>
        id.LastIndexOf('.') >= 0 ? id[(id.LastIndexOf('.') + 1)..] : id;

    /// <summary>The metric fields one screen declares in its slots.</summary>
    /// <param name="screen">The screen record holding the slots.</param>
    /// <returns>The metric field names in declaration order, each once.</returns>
    static List<string> MetricsFieldsOf(Record screen)
    {
        var fields = new List<string>();

        if (screen.Raw.ValueKind != JsonValueKind.Object
            || !screen.Raw.TryGetProperty(RecordFields.Slots, out var slots)
            || slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("metrics", out var metrics)
            || metrics.ValueKind != JsonValueKind.Array)
        {
            return fields;
        }

        foreach (var entry in metrics.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(RecordFields.Field, out var field)
                && field.ValueKind == JsonValueKind.String
                && field.GetString() is { Length: > 0 } name
                && !fields.Contains(name, StringComparer.Ordinal))
            {
                fields.Add(name);
            }
        }

        return fields;
    }

    /// <summary>Parses a single JSON, TypeScript, or JavaScript dictionary file for leaf keys and duplicate keys.</summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="locale">The locale tag.</param>
    /// <param name="file">The dictionary file path.</param>
    /// <param name="multiFileLocale">Whether the locale splits across multiple files in a locale folder.</param>
    /// <returns>The collected dotted translation keys.</returns>
    HashSet<string> ParseDictionaryFile(string label, string locale, string file, bool multiFileLocale)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return keys;
        }

        var rawKeys = string.Equals(Path.GetExtension(file), ".json", StringComparison.OrdinalIgnoreCase)
            ? ParseJsonDictionary(label, locale, file, text)
            : ParseScriptDictionary(label, locale, file, text);

        var stem = Path.GetFileNameWithoutExtension(file);
        var shouldPrefix = multiFileLocale
            && !HelperStems.Contains(stem)
            && !string.Equals(stem, locale, StringComparison.OrdinalIgnoreCase);

        foreach (var rawKey in rawKeys)
        {
            if (shouldPrefix && !rawKey.Contains('.', StringComparison.Ordinal))
            {
                keys.Add($"{stem}.{rawKey}");
            }
            else
            {
                keys.Add(rawKey);
            }
        }

        return keys;
    }

    /// <summary>Parses a JSON locale dictionary using <see cref="Utf8JsonReader"/>, reporting duplicate keys with line numbers.</summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="locale">The locale tag.</param>
    /// <param name="file">The JSON file path.</param>
    /// <param name="text">The JSON text.</param>
    /// <returns>The dotted translation keys found in the JSON file.</returns>
    HashSet<string> ParseJsonDictionary(string label, string locale, string file, string text)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var pathStack = new Stack<string>();
        var scopeSeen = new Stack<HashSet<string>>();
        string? pendingProperty = null;

        try
        {
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        if (pendingProperty is not null)
                        {
                            pathStack.Push(pendingProperty);
                            pendingProperty = null;
                        }

                        scopeSeen.Push(new HashSet<string>(StringComparer.Ordinal));
                        break;

                    case JsonTokenType.EndObject:
                        if (scopeSeen.Count > 0)
                        {
                            scopeSeen.Pop();
                        }

                        if (pathStack.Count > 0)
                        {
                            pathStack.Pop();
                        }

                        pendingProperty = null;
                        break;

                    case JsonTokenType.PropertyName:
                        pendingProperty = reader.GetString() ?? string.Empty;
                        var line = LineOf(bytes, (int)reader.TokenStartIndex);
                        var dotted = pathStack.Count == 0
                            ? pendingProperty
                            : string.Join('.', pathStack.Reverse()) + "." + pendingProperty;

                        if (scopeSeen.Count > 0 && !scopeSeen.Peek().Add(pendingProperty))
                        {
                            session.Add(
                                "ui-i18n-key-duplicate",
                                $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: duplicate translation key '{dotted}' in locale '{locale}'",
                                file,
                                line);
                        }

                        break;

                    case JsonTokenType.String:
                    case JsonTokenType.Number:
                    case JsonTokenType.True:
                    case JsonTokenType.False:
                    case JsonTokenType.Null:
                        if (pendingProperty is not null)
                        {
                            var fullKey = pathStack.Count == 0
                                ? pendingProperty
                                : string.Join('.', pathStack.Reverse()) + "." + pendingProperty;
                            keys.Add(fullKey);
                            pendingProperty = null;
                        }

                        break;

                    case JsonTokenType.StartArray:
                        pendingProperty = null;
                        reader.Skip();
                        break;
                }
            }
        }
        catch (JsonException)
        {
            // Malformed JSON is skipped here so schema/lint gates report the syntax failure once.
        }

        return keys;
    }

    /// <summary>
    /// Parses the top-level object literals of a TypeScript or JavaScript dictionary file, collecting leaf keys and
    /// reporting duplicates. A table counts whether it is exported itself or kept local and exported through an alias
    /// such as <c>export const words = frameEn</c>.
    /// </summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="locale">The locale tag.</param>
    /// <param name="file">The source file path.</param>
    /// <param name="text">The source text.</param>
    /// <returns>The dotted translation keys found in the file.</returns>
    HashSet<string> ParseScriptDictionary(string label, string locale, string file, string text)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var exportPattern = new Regex(
            @"(?:^|\n)(?:export\s+default\s*\{|(?:export\s+)?(?:const|let|var)\s+([A-Za-z_$][\w$]*)\s*(?::[^={]+)?=\s*\{)",
            RegexOptions.Compiled);

        var cleaned = StripCommentsPreservingLines(text);

        foreach (Match match in exportPattern.Matches(cleaned))
        {
            var exportName = match.Groups[1].Success ? match.Groups[1].Value : "default";
            var openBrace = cleaned.IndexOf('{', match.Index);

            if (openBrace < 0 || RefusalMapExports.Contains(exportName))
            {
                continue;
            }

            var parser = new ObjectLiteralScanner(cleaned, openBrace);
            parser.Scan(
                key =>
                {
                    if (!key.Contains("://", StringComparison.Ordinal))
                    {
                        keys.Add(key);
                    }
                },
                (duplicateKey, line) =>
                {
                    session.Add(
                        "ui-i18n-key-duplicate",
                        $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: duplicate translation key '{duplicateKey}' in locale '{locale}'",
                        file,
                        line);
                });
        }

        return keys;
    }

    /// <summary>Scans call sites across non-dictionary frontend files for unknown translation keys.</summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="frontendRoot">The frontend root directory.</param>
    /// <param name="dictionaryFiles">The set of known locale dictionary file paths.</param>
    /// <param name="knownKeys">All known dictionary keys.</param>
    void CheckCallSites(
        string label,
        string frontendRoot,
        HashSet<string> dictionaryFiles,
        HashSet<string> knownKeys)
    {
        var namespacePrefixes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var key in knownKeys)
        {
            var dot = key.IndexOf('.');

            while (dot > 0)
            {
                namespacePrefixes.Add(key[..dot]);
                dot = key.IndexOf('.', dot + 1);
            }
        }

        foreach (var file in FileWalk.Walk(frontendRoot, candidate => SourceFiles.SourceFile.IsMatch(candidate)))
        {
            if (SourceFiles.TestDir.IsMatch(file) || SourceFiles.TestFile.IsMatch(file))
            {
                continue;
            }

            if (dictionaryFiles.Contains(Path.GetFullPath(file)))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var stripped = StripCommentsPreservingLines(text);
            var importsI18n = stripped.Contains("/i18n", StringComparison.Ordinal) || stripped.Contains("i18n/", StringComparison.Ordinal);

            foreach (Match match in ExplicitTranslationCall.Matches(stripped))
            {
                var key = match.Groups[2].Value;

                if (!knownKeys.Contains(key))
                {
                    session.Add(
                        "ui-i18n-key-unknown",
                        $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: unknown translation key '{key}'",
                        file,
                        LineOf(stripped, match.Index));
                }
            }

            foreach (Match match in ShortTranslationCall.Matches(stripped))
            {
                var key = match.Groups[2].Value;

                if (!importsI18n && !key.Contains('.', StringComparison.Ordinal))
                {
                    continue;
                }

                if (!knownKeys.Contains(key))
                {
                    session.Add(
                        "ui-i18n-key-unknown",
                        $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: unknown translation key '{key}'",
                        file,
                        LineOf(stripped, match.Index));
                }
            }

            if (importsI18n)
            {
                var withoutStrings = StripCommentsPreservingLines(text, stripStrings: true);

                // A route that reads the reader's words holds the dictionary under `words.current`.
                var readsReaderWords = text.Contains("i18n/reader-words.svelte.ts", StringComparison.Ordinal);

                foreach (Match match in WordsMemberAccess.Matches(withoutStrings))
                {
                    var key = match.Groups[1].Value.TrimStart('.');

                    if (readsReaderWords && (key == ReaderWordsRoot || key.StartsWith(ReaderWordsRoot + ".", StringComparison.Ordinal)))
                    {
                        key = key.Length == ReaderWordsRoot.Length ? "" : key[(ReaderWordsRoot.Length + 1)..];

                        if (key.Length == 0)
                        {
                            continue;
                        }
                    }

                    if (!knownKeys.Contains(key) && !namespacePrefixes.Contains(key))
                    {
                        session.Add(
                            "ui-i18n-key-unknown",
                            $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: unknown translation key '{key}'",
                            file,
                            LineOf(withoutStrings, match.Index));
                    }
                }
            }
        }
    }

    /// <summary>Bans widened <c>`${string}.${string}`</c> key types in i18n dictionary and translation helper files.</summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="frontendRoot">The frontend root directory.</param>
    /// <param name="i18nRoot">The discovered i18n root directory.</param>
    void CheckWidenedKeyTypes(string label, string frontendRoot, string i18nRoot)
    {
        var scanFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in FileWalk.Walk(i18nRoot, candidate => SourceFiles.SourceFile.IsMatch(candidate)))
        {
            if (!SourceFiles.TestDir.IsMatch(file) && !SourceFiles.TestFile.IsMatch(file))
            {
                scanFiles.Add(file);
            }
        }

        foreach (var file in FileWalk.Walk(frontendRoot, candidate => SourceFiles.SourceFile.IsMatch(candidate)))
        {
            if (SourceFiles.TestDir.IsMatch(file) || SourceFiles.TestFile.IsMatch(file))
            {
                continue;
            }

            if (file.Contains("i18n", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileNameWithoutExtension(file).Contains("translat", StringComparison.OrdinalIgnoreCase))
            {
                scanFiles.Add(file);
            }
        }

        foreach (var file in scanFiles.OrderBy(path => path, StringComparer.Ordinal))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var stripped = StripCommentsPreservingLines(text);

            foreach (Match match in WidenedKeyType.Matches(stripped))
            {
                session.Add(
                    "ui-i18n-key-wide",
                    $"[litespec/packs/svelte/structure#group-the-web-frame-by-capability] {label}: widened template key type '{match.Value}' is forbidden; type translation keys against the dictionary",
                    file,
                    LineOf(stripped, match.Index));
            }
        }
    }

    /// <summary>Replaces comments (and optionally string literals) with spaces while keeping newline characters so 1-based line numbers remain exact.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="stripStrings">True to blank string-literal contents so regex scans skip module paths such as <c>'#lib/app/i18n/words.ts'</c>.</param>
    /// <returns>The stripped source text.</returns>
    static string StripCommentsPreservingLines(string text, bool stripStrings = false)
    {
        var builder = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];

            if (ch is '"' or '\'' or '`')
            {
                var quote = ch;
                builder.Append(stripStrings ? ' ' : ch);
                i++;

                while (i < text.Length)
                {
                    var inner = text[i];

                    if (inner == '\\' && i + 1 < text.Length)
                    {
                        builder.Append(stripStrings ? ' ' : inner);
                        i++;
                        builder.Append(stripStrings ? (text[i] == '\n' ? '\n' : ' ') : text[i]);
                        i++;
                        continue;
                    }

                    builder.Append(stripStrings ? (inner == '\n' ? '\n' : ' ') : inner);

                    if (inner == quote)
                    {
                        break;
                    }

                    i++;
                }

                continue;
            }

            if (ch == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    builder.Append(' ');
                    i++;
                }

                if (i < text.Length && text[i] == '\n')
                {
                    builder.Append('\n');
                }

                continue;
            }

            if (ch == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                builder.Append("  ");
                i += 2;

                while (i < text.Length)
                {
                    if (text[i] == '*' && i + 1 < text.Length && text[i + 1] == '/')
                    {
                        builder.Append("  ");
                        i++;
                        break;
                    }

                    builder.Append(text[i] == '\n' ? '\n' : ' ');
                    i++;
                }

                continue;
            }

            if (ch == '<' && i + 3 < text.Length && text[i + 1] == '!' && text[i + 2] == '-' && text[i + 3] == '-')
            {
                builder.Append("    ");
                i += 4;

                while (i < text.Length)
                {
                    if (text[i] == '-' && i + 2 < text.Length && text[i + 1] == '-' && text[i + 2] == '>')
                    {
                        builder.Append("   ");
                        i += 2;
                        break;
                    }

                    builder.Append(text[i] == '\n' ? '\n' : ' ');
                    i++;
                }

                continue;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }

    /// <summary>Computes the 1-based line number for a UTF-8 byte offset.</summary>
    /// <param name="bytes">The UTF-8 bytes.</param>
    /// <param name="byteIndex">The 0-based byte offset.</param>
    /// <returns>The 1-based line number.</returns>
    static int LineOf(byte[] bytes, int byteIndex)
    {
        var line = 1;

        for (var i = 0; i < byteIndex && i < bytes.Length; i++)
        {
            if (bytes[i] == (byte)'\n')
            {
                line++;
            }
        }

        return line;
    }

    /// <summary>Computes the 1-based line number for a character index.</summary>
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

    /// <summary>Scans a TypeScript or JavaScript object literal to collect dotted keys and duplicate property keys.</summary>
    sealed class ObjectLiteralScanner
    {
        /// <summary>The TypeScript operators that put a type after a value.</summary>
        static readonly string[] TypeOperators = ["satisfies", "as"];

        /// <summary>The comment-stripped source text.</summary>
        readonly string text;

        /// <summary>The current 0-based character cursor.</summary>
        int index;

        /// <summary>The current 1-based line number.</summary>
        int line = 1;

        /// <summary>Initializes a new instance of the <see cref="ObjectLiteralScanner"/> class.</summary>
        /// <param name="text">The comment-stripped source text.</param>
        /// <param name="openBraceIndex">The index of the opening brace of the object literal.</param>
        public ObjectLiteralScanner(string text, int openBraceIndex)
        {
            this.text = text;
            index = openBraceIndex;

            for (var i = 0; i < openBraceIndex && i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    line++;
                }
            }
        }

        /// <summary>Scans the root object literal and invokes callbacks for leaf keys and duplicate keys.</summary>
        /// <param name="onKey">Invoked for each leaf key with its dotted path.</param>
        /// <param name="onDuplicate">Invoked for each duplicate property key with its dotted path and 1-based line.</param>
        public void Scan(Action<string> onKey, Action<string, int> onDuplicate)
        {
            if (index >= text.Length || text[index] != '{')
            {
                return;
            }

            ScanObject([], onKey, onDuplicate);
        }

        /// <summary>Recursively scans one braced object literal at the current cursor position.</summary>
        /// <param name="prefix">The outer key segments leading to this object.</param>
        /// <param name="onKey">Invoked for each leaf key.</param>
        /// <param name="onDuplicate">Invoked for each duplicate key.</param>
        void ScanObject(List<string> prefix, Action<string> onKey, Action<string, int> onDuplicate)
        {
            Advance();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            while (index < text.Length)
            {
                SkipWhitespace();

                if (index >= text.Length)
                {
                    return;
                }

                if (text[index] == '}')
                {
                    Advance();
                    return;
                }

                if (text[index] == ',')
                {
                    Advance();
                    continue;
                }

                if (text[index] == '.' && index + 2 < text.Length && text[index + 1] == '.' && text[index + 2] == '.')
                {
                    SkipValueExpression();
                    continue;
                }

                var keyLine = line;
                var key = ReadPropertyName();

                if (key is null)
                {
                    SkipValueExpression();
                    continue;
                }

                SkipWhitespace();

                if (index < text.Length && text[index] == ':')
                {
                    Advance();
                    SkipWhitespace();

                    var fullKey = prefix.Count == 0 ? key : string.Join('.', prefix) + "." + key;

                    if (!seen.Add(key))
                    {
                        onDuplicate(fullKey, keyLine);
                    }

                    if (index < text.Length && text[index] == '{')
                    {
                        prefix.Add(key);
                        ScanObject(prefix, onKey, onDuplicate);
                        prefix.RemoveAt(prefix.Count - 1);
                        SkipTypeOperators();
                    }
                    else
                    {
                        SkipValueExpression();
                        onKey(fullKey);
                    }
                }
                else if (index < text.Length && text[index] == '(')
                {
                    SkipBalanced('(', ')');
                    SkipWhitespace();

                    if (index < text.Length && text[index] == '{')
                    {
                        SkipBalanced('{', '}');
                    }
                }
                else
                {
                    var fullKey = prefix.Count == 0 ? key : string.Join('.', prefix) + "." + key;

                    if (!seen.Add(key))
                    {
                        onDuplicate(fullKey, keyLine);
                    }

                    onKey(fullKey);
                }
            }
        }

        /// <summary>Reads an identifier or quoted string property name at the current cursor.</summary>
        /// <returns>The property name, or null when no property name starts at the cursor.</returns>
        string? ReadPropertyName()
        {
            if (index >= text.Length)
            {
                return null;
            }

            var current = text[index];

            if (current is '"' or '\'' or '`')
            {
                return ReadStringLiteral(current);
            }

            if (char.IsLetter(current) || current is '_' or '$')
            {
                var start = index;

                while (index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] is '_' or '$'))
                {
                    Advance();
                }

                return text[start..index];
            }

            return null;
        }

        /// <summary>Reads a single-, double-, or backtick-quoted literal starting at the opening quote.</summary>
        /// <param name="quote">The opening quote character.</param>
        /// <returns>The unescaped literal text.</returns>
        string ReadStringLiteral(char quote)
        {
            Advance();
            var builder = new StringBuilder();

            while (index < text.Length)
            {
                var ch = text[index];

                if (ch == '\\')
                {
                    Advance();

                    if (index < text.Length)
                    {
                        builder.Append(text[index]);
                        Advance();
                    }

                    continue;
                }

                if (ch == quote)
                {
                    Advance();
                    return builder.ToString();
                }

                if (quote == '`' && ch == '$' && index + 1 < text.Length && text[index + 1] == '{')
                {
                    builder.Append("${");
                    Advance();
                    SkipBalanced('{', '}');
                    builder.Append('}');
                    continue;
                }

                builder.Append(ch);
                Advance();
            }

            return builder.ToString();
        }

        /// <summary>Skips an object property value expression up to the separating comma or closing brace.</summary>
        void SkipValueExpression()
        {
            var paren = 0;
            var bracket = 0;
            var brace = 0;

            while (index < text.Length)
            {
                var ch = text[index];

                if (ch is '"' or '\'' or '`')
                {
                    _ = ReadStringLiteral(ch);
                    continue;
                }

                if (paren == 0 && bracket == 0 && brace == 0 && StartsTypeOperator())
                {
                    SkipTypeOperators();
                    continue;
                }

                if (ch == '(')
                {
                    paren++;
                }
                else if (ch == ')')
                {
                    paren = Math.Max(0, paren - 1);
                }
                else if (ch == '[')
                {
                    bracket++;
                }
                else if (ch == ']')
                {
                    bracket = Math.Max(0, bracket - 1);
                }
                else if (ch == '{')
                {
                    brace++;
                }
                else if (ch == '}')
                {
                    if (paren == 0 && bracket == 0 && brace == 0)
                    {
                        return;
                    }

                    brace = Math.Max(0, brace - 1);
                }
                else if (ch == ',' && paren == 0 && bracket == 0 && brace == 0)
                {
                    return;
                }

                Advance();
            }
        }

        /// <summary>
        /// Skips each <c>satisfies</c> or <c>as</c> operator and the type after it, so a type such as
        /// <c>Record&lt;string, Words&gt;</c> after a value is never read as a key.
        /// </summary>
        void SkipTypeOperators()
        {
            SkipWhitespace();

            while (StartsTypeOperator())
            {
                while (index < text.Length && char.IsLetter(text[index]))
                {
                    Advance();
                }

                SkipTypeExpression();
                SkipWhitespace();
            }
        }

        /// <summary>Tells whether a <c>satisfies</c> or <c>as</c> operator starts at the cursor.</summary>
        /// <returns>True when the cursor sits on the operator word, standing alone.</returns>
        bool StartsTypeOperator()
        {
            if (index > 0 && IsIdentifierPart(text[index - 1]))
            {
                return false;
            }

            foreach (var word in TypeOperators)
            {
                var end = index + word.Length;

                if (string.CompareOrdinal(text, index, word, 0, word.Length) == 0
                    && end < text.Length
                    && char.IsWhiteSpace(text[end]))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Skips one type expression up to the comma, semicolon, or closing delimiter that ends it, counting angle
        /// brackets so a comma between type arguments does not end it.
        /// </summary>
        void SkipTypeExpression()
        {
            var depth = 0;

            while (index < text.Length)
            {
                var ch = text[index];

                if (ch is '"' or '\'' or '`')
                {
                    _ = ReadStringLiteral(ch);
                    continue;
                }

                if (ch == '=' && index + 1 < text.Length && text[index + 1] == '>')
                {
                    Advance();
                    Advance();
                    continue;
                }

                if (ch is '(' or '[' or '{' or '<')
                {
                    depth++;
                }
                else if (ch is ')' or ']' or '}' or '>')
                {
                    if (depth == 0)
                    {
                        return;
                    }

                    depth--;
                }
                else if (ch is ',' or ';' && depth == 0)
                {
                    return;
                }

                Advance();
            }
        }

        /// <summary>Tells whether a character continues an identifier.</summary>
        /// <param name="ch">The character to test.</param>
        /// <returns>True for a letter, a digit, an underscore, or a dollar sign.</returns>
        static bool IsIdentifierPart(char ch) => char.IsLetterOrDigit(ch) || ch is '_' or '$';

        /// <summary>Skips a balanced pair of delimiters starting at <paramref name="open"/>.</summary>
        /// <param name="open">The opening delimiter.</param>
        /// <param name="close">The closing delimiter.</param>
        void SkipBalanced(char open, char close)
        {
            var depth = 0;

            while (index < text.Length)
            {
                var ch = text[index];

                if (ch is '"' or '\'' or '`')
                {
                    _ = ReadStringLiteral(ch);
                    continue;
                }

                if (ch == open)
                {
                    depth++;
                }
                else if (ch == close)
                {
                    depth--;
                    Advance();

                    if (depth <= 0)
                    {
                        return;
                    }

                    continue;
                }

                Advance();
            }
        }

        /// <summary>Advances the cursor past any whitespace characters.</summary>
        void SkipWhitespace()
        {
            while (index < text.Length && char.IsWhiteSpace(text[index]))
            {
                Advance();
            }
        }

        /// <summary>Advances the cursor by one character and tracks line breaks.</summary>
        void Advance()
        {
            if (index < text.Length && text[index] == '\n')
            {
                line++;
            }

            index++;
        }
    }
}
