using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Ui;

/// <summary>
///     The copy casing checks of the UI validator: every locale dictionary entry whose dotted key
///     names a label role fits the role casing, skipping sentences and non-label entries.
/// </summary>
/// <follows>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</follows>
sealed class CopyCasingChecks
{
    /// <summary>The state of the run.</summary>
    readonly UiSession session;

    /// <summary>Matches a BCP 47 locale file stem or folder name such as en, nl, or en-US.</summary>
    static readonly Regex LocaleTagPattern = new(@"^[a-z]{2,3}(?:-[A-Za-z0-9]{2,8})*$", RegexOptions.Compiled);

    /// <summary>Non-locale helper stems that live beside locale files inside the i18n folder.</summary>
    static readonly HashSet<string> HelperStems = new(StringComparer.OrdinalIgnoreCase)
    {
        "index", "types", "helpers", "translator", "format", "config", "constants", "schema", "words", "dictionary", "messages", "translations", "app", "lib", "src", "api",
    };

    /// <summary>Matches an exported object literal in a TypeScript or JavaScript dictionary file.</summary>
    static readonly Regex ExportPattern = new(
        @"(?:^|\n)\s*export\s+(?:default\s*\{|(?:const|let|var)\s+([A-Za-z_$][\w$]*)\s*(?::[^={]+)?=\s*\{)",
        RegexOptions.Compiled);

    /// <summary>
    ///     Initializes a new instance of the <see cref="CopyCasingChecks"/> class.
    /// </summary>
    /// <param name="session">The state of the run.</param>
    public CopyCasingChecks(UiSession session)
    {
        this.session = session;
    }

    /// <summary>
    ///     Validates the casing of label entries in the locale dictionaries of one frontend.
    ///     Skips quietly when the policy checks nothing or when the dictionaries are absent.
    /// </summary>
    /// <param name="label">The frontend label for finding messages.</param>
    /// <param name="frontendRoot">The frontend root directory.</param>
    /// <param name="entryPointId">The declared entry point id on the frontend, or null.</param>
    public void ValidateCasing(string label, string frontendRoot, string? entryPointId)
    {
        var (config, read) = session.GetModelData();

        if (config is null || read is null)
        {
            return;
        }

        var copy = config.UiCopy;

        if (copy is null || string.Equals(copy.Casing, "none", StringComparison.Ordinal))
        {
            return;
        }

        var declaredLanguages = DeclaredLanguages(config, read.Records, entryPointId);

        if (declaredLanguages.Count == 0)
        {
            return;
        }

        var projectFile = ConsumerRoot.ProjectFile(config.Root);

        foreach (var language in declaredLanguages)
        {
            if (!CopyCasing.IsSentenceCaseOnlyLocale(language))
            {
                continue;
            }

            var localeCasing = copy.LocaleCasingFor(language);
            var effectiveLocaleCasing = localeCasing ?? copy.Casing;

            if (string.Equals(effectiveLocaleCasing, "title-case", StringComparison.Ordinal))
            {
                session.Add(
                    "copy-casing-locale-invalid",
                    $"[litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing] {label}: locale '{language}' cannot use title-case; configure sentence-case globally or under ui.copy.locales.{language}.casing.",
                    projectFile,
                    1);
            }
        }

        var (_, localeFiles) = DiscoverDictionaries(frontendRoot, declaredLanguages);

        if (localeFiles.Count == 0)
        {
            return;
        }

        var keptWords = copy.KeptWords;

        foreach (var (locale, files) in localeFiles.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            var localeOverride = copy.LocaleCasingFor(locale);
            var sentenceCaseOnly = CopyCasing.IsSentenceCaseOnlyLocale(locale);

            foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
            {
                foreach (var entry in ParseEntries(file, locale, files.Count > 1))
                {
                    var role = RoleForKey(entry.Key);

                    if (role is null)
                    {
                        continue;
                    }

                    var casing = localeOverride ?? copy.CasingFor(role);

                    if (string.Equals(casing, "none", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (sentenceCaseOnly && string.Equals(casing, "title-case", StringComparison.Ordinal))
                    {
                        casing = "sentence-case";
                    }

                    if (!CopyCasing.Fits(entry.Value, casing, entry.Locale, keptWords, out var offending))
                    {
                        session.Add(
                            "copy-casing-invalid",
                            $"[litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing] {label}: copy key '{entry.Key}' breaks {casing} with '{offending}'",
                            file,
                            entry.Line);
                    }
                }
            }
        }
    }

    /// <summary>Reads the declared languages from the frontend browser entry-point records.</summary>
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

    /// <summary>Discovers the frontend i18n directory and maps each locale tag to its dictionary files.</summary>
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

    /// <summary>The label role one dotted key names, or null when no segment marks a label role.</summary>
    /// <param name="key">The dotted translation key.</param>
    /// <returns>The role buttons, headings, tabs or breadcrumbs, or null.</returns>
    static string? RoleForKey(string key)
    {
        foreach (var segment in key.Split('.'))
        {
            var lower = segment.ToLowerInvariant();

            if (lower is "title" or "heading")
            {
                return "headings";
            }

            if (lower is "tab" or "tabs")
            {
                return "tabs";
            }

            if (lower is "nav" or "breadcrumb")
            {
                return "breadcrumbs";
            }

            if (lower is "button" or "action" or "cta")
            {
                return "buttons";
            }
        }

        return null;
    }

    /// <summary>Parses one dictionary file for label entries with their values, locales and lines.</summary>
    /// <param name="file">The dictionary file path.</param>
    /// <param name="locale">The locale tag.</param>
    /// <param name="multiFileLocale">Whether the locale splits across multiple files in a locale folder.</param>
    /// <returns>The collected entries.</returns>
    static List<DictionaryEntry> ParseEntries(string file, string locale, bool multiFileLocale)
    {
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var rawEntries = string.Equals(Path.GetExtension(file), ".json", StringComparison.OrdinalIgnoreCase)
            ? ParseJsonEntries(file, text)
            : ParseScriptEntries(text);

        var stem = Path.GetFileNameWithoutExtension(file);
        var shouldPrefix = multiFileLocale
            && !HelperStems.Contains(stem)
            && !string.Equals(stem, locale, StringComparison.OrdinalIgnoreCase);
        var entries = new List<DictionaryEntry>();

        foreach (var (key, value, line) in rawEntries)
        {
            var dotted = shouldPrefix && !key.Contains('.', StringComparison.Ordinal) ? stem + "." + key : key;

            if (value.Length > 0)
            {
                entries.Add(new DictionaryEntry(dotted, value, file, locale, line));
            }
        }

        return entries;
    }

    /// <summary>Parses a JSON locale dictionary for string entries with line numbers.</summary>
    /// <param name="file">The JSON file path.</param>
    /// <param name="text">The JSON text.</param>
    /// <returns>The key, value and line triples found in the file.</returns>
    static List<(string Key, string Value, int Line)> ParseJsonEntries(string file, string text)
    {
        _ = file;
        var found = new List<(string Key, string Value, int Line)>();
        var bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var pathStack = new Stack<string>();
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

                        break;

                    case JsonTokenType.EndObject:
                        if (pathStack.Count > 0)
                        {
                            pathStack.Pop();
                        }

                        pendingProperty = null;
                        break;

                    case JsonTokenType.PropertyName:
                        pendingProperty = reader.GetString() ?? string.Empty;
                        break;

                    case JsonTokenType.String:
                        if (pendingProperty is not null)
                        {
                            var fullKey = pathStack.Count == 0
                                ? pendingProperty
                                : string.Join('.', pathStack.Reverse()) + "." + pendingProperty;
                            found.Add((fullKey, reader.GetString() ?? string.Empty, LineOf(bytes, (int)reader.TokenStartIndex)));
                            pendingProperty = null;
                        }

                        break;

                    case JsonTokenType.Number:
                    case JsonTokenType.True:
                    case JsonTokenType.False:
                    case JsonTokenType.Null:
                        pendingProperty = null;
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
        }

        return found;
    }

    /// <summary>Parses exported object literals in a TypeScript or JavaScript dictionary file for string entries.</summary>
    /// <param name="text">The source text.</param>
    /// <returns>The key, value and line triples found in the file.</returns>
    static List<(string Key, string Value, int Line)> ParseScriptEntries(string text)
    {
        var found = new List<(string Key, string Value, int Line)>();
        var cleaned = StripCommentsPreservingLines(text);

        foreach (Match match in ExportPattern.Matches(cleaned))
        {
            var openBrace = cleaned.IndexOf('{', match.Index);

            if (openBrace < 0)
            {
                continue;
            }

            var exportName = match.Groups[1].Success ? match.Groups[1].Value : "default";

            if (string.Equals(exportName, "refusalSentences", StringComparison.Ordinal))
            {
                continue;
            }

            var scanner = new ObjectValueScanner(cleaned, openBrace);
            scanner.Scan((key, value, line) => found.Add((key, value, line)));
        }

        return found;
    }

    /// <summary>Replaces comments with spaces while keeping newline characters so 1-based line numbers remain exact.</summary>
    /// <param name="text">The source text.</param>
    /// <returns>The stripped source text.</returns>
    static string StripCommentsPreservingLines(string text)
    {
        var builder = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];

            if (ch is '"' or '\'' or '`')
            {
                var quote = ch;
                builder.Append(ch);
                i++;

                while (i < text.Length)
                {
                    var inner = text[i];

                    if (inner == '\\' && i + 1 < text.Length)
                    {
                        builder.Append(inner);
                        i++;
                        builder.Append(text[i] == '\n' ? '\n' : text[i]);
                        i++;
                        continue;
                    }

                    builder.Append(inner == '\n' ? '\n' : inner);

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

    /// <summary>One label entry: its dotted key, value, file, locale and 1-based line.</summary>
    /// <param name="Key">The dotted translation key.</param>
    /// <param name="Value">The label value.</param>
    /// <param name="File">The dictionary file.</param>
    /// <param name="Locale">The locale tag.</param>
    /// <param name="Line">The 1-based line.</param>
    sealed record DictionaryEntry(string Key, string Value, string File, string Locale, int Line);

    /// <summary>Scans a TypeScript or JavaScript object literal to collect string entries with line numbers.</summary>
    sealed class ObjectValueScanner
    {
        /// <summary>The comment-stripped source text.</summary>
        readonly string text;

        /// <summary>The current 0-based character cursor.</summary>
        int index;

        /// <summary>The current 1-based line number.</summary>
        int line = 1;

        /// <summary>Initializes a new instance of the <see cref="ObjectValueScanner"/> class.</summary>
        /// <param name="text">The comment-stripped source text.</param>
        /// <param name="openBraceIndex">The index of the opening brace of the object literal.</param>
        public ObjectValueScanner(string text, int openBraceIndex)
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

        /// <summary>Scans the root object literal and invokes the callback for every string leaf.</summary>
        /// <param name="onEntry">Invoked for each string leaf with its dotted key, value and 1-based line.</param>
        public void Scan(Action<string, string, int> onEntry)
        {
            if (index >= text.Length || text[index] != '{')
            {
                return;
            }

            ScanObject([], onEntry);
        }

        /// <summary>Recursively scans one braced object literal at the current cursor position.</summary>
        /// <param name="prefix">The outer key segments leading to this object.</param>
        /// <param name="onEntry">Invoked for each string leaf.</param>
        void ScanObject(List<string> prefix, Action<string, string, int> onEntry)
        {
            Advance();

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

                    if (index < text.Length && text[index] == '{')
                    {
                        prefix.Add(key);
                        ScanObject(prefix, onEntry);
                        prefix.RemoveAt(prefix.Count - 1);
                    }
                    else if (index < text.Length && text[index] is '"' or '\'' or '`')
                    {
                        var value = ReadStringLiteral(text[index]);
                        onEntry(fullKey, value, keyLine);
                    }
                    else
                    {
                        SkipValueExpression();
                    }
                }
                else
                {
                    SkipValueExpression();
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
