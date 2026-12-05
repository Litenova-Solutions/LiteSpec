using System.Text.Json.Nodes;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.Repository.ManifestValidator;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The contextual field-naming contract: a field name reads in its record type,
///     one concept keeps one name across types, and the catalog registers each name
///     where it is read. Six mechanical checks hold it: strict camelCase with no
///     abbreviations and American spelling; no is or has prefix on booleans;
///     suffix-to-type invariants; the record-type noun guard; the link-verb guard;
///     and the contextual catalog with the retired-synonym blocklist.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed class FieldValidator
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="FieldValidator"/> class.
    /// </summary>
    /// <param name="context">The shared validation context.</param>
    public FieldValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    // A field name reads in its record type, so the same name may hold
    // different shapes on different record types. Only three guards stay.
    // (litespec/core/language#read-each-field-name-in-its-record-type)
    /// <summary>Gets the fields excepted from the ISO date name rule.</summary>
    private static readonly HashSet<string> IsoDateNameExceptions = new(["effectiveFrom", "expiresOn", "today"], StringComparer.Ordinal);

    // The word-class names the schemas carry: a link verb holds links, a
    // closed-set noun holds an enum, and a prose noun holds text. A name
    // outside every set faces no class rule.
    // (litespec/core/language#name-each-field-by-its-word-class)
    /// <summary>Gets the field names that read as link verbs.</summary>
    private static readonly HashSet<string> LinkVerbFields = new(
        ["serves", "fulfills", "advances", "solves", "governs", "raises", "reads", "writes", "offers",
            "leadsTo", "calls", "sends", "runs", "translates", "compensates", "waives", "supersedes",
            "dependsOn", "identifies", "exercises", "affects", "holds", "allows", "requires",
            "cites", "represents"],
        StringComparer.Ordinal);

    /// <summary>Gets the field names that name a closed set.</summary>
    private static readonly HashSet<string> ClosedSetNouns = new(
        ["kind", "mode", "trust", "reach", "level", "pageType", "status"],
        StringComparer.Ordinal);

    /// <summary>Gets the field names that name prose.</summary>
    private static readonly HashSet<string> ProseNouns = new(
        ["statement", "meaning", "rationale", "summary", "conclusion", "failure"],
        StringComparer.Ordinal);

    // The participle stems a suffix test cannot see: irregular verbs whose
    // past form spells nothing like the base.
    /// <summary>Gets the irregular participle stems.</summary>
    private static readonly HashSet<string> IrregularParticiples = new(["set", "read"], StringComparer.Ordinal);

    // The entry records a typed child list carries. Steps carry their own
    // citations, so the use-case step joins the entries in scope.
    /// <summary>Gets the entry definition names in field-naming scope.</summary>
    private static readonly HashSet<string> FieldNamingEntries = new(
        ["permissionEntry", "resultEntry", "scenarioEntry", "refusalEntry", "entryPointEntry", "useCaseStep"],
        StringComparer.Ordinal);

    /// <summary>Gets the schemas whose fields face the naming rules.</summary>
    private static readonly string[] FieldNamingSchemas = ["schemas/record.schema.yaml", "schemas/glossary.schema.yaml"];

    /// <summary>Gets the names that read as ISO 8601 durations.</summary>
    private static readonly HashSet<string> DurationNames = new(
        ["duration", "within", "every", "after", "lifetime", "timeout", "idleTimeout", "initialDelay", "maxDelay"],
        StringComparer.Ordinal);

    /// <summary>Checks the field names of every field-naming schema.</summary>
    internal void CheckFieldNaming()
    {
        var root = Context.Root;
        foreach (var relative in FieldNamingSchemas)
        {
            var file = JoinRoot(root, relative);
            if (!File.Exists(file))
            {
                continue;
            }

            JsonNode? schema;
            try
            {
                schema = RecordText.Read(file);
            }
            catch (LiteSpec.Model.JsonTextException)
            {
                continue;
            }
            catch (System.Text.Json.JsonException)
            {
                continue;
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            if ((schema as JsonObject)?["$defs"] is JsonObject defs)
            {
                CheckFieldNamingFile(relative, defs);
            }
        }
    }

    /// <summary>Checks every record schema field against the contextual catalog: retired synonyms, scoped names, and registered shapes.</summary>
    internal void CheckFieldCatalog()
    {
        const string relative = "schemas/record.schema.yaml";
        var file = JoinRoot(Context.Root, relative);
        if (!File.Exists(file))
        {
            return;
        }

        JsonNode? schema;
        try
        {
            schema = RecordText.Read(file);
        }
        catch (LiteSpec.Model.JsonTextException)
        {
            return;
        }
        catch (System.Text.Json.JsonException)
        {
            return;
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        if ((schema as JsonObject)?["$defs"] is not JsonObject defs)
        {
            return;
        }

        var add = Context.Add;
        foreach (var entry in defs.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (entry.Value is not JsonObject definition)
            {
                continue;
            }

            foreach (var (field, node) in CollectedProperties(definition).OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (FieldCatalog.Retired.Contains(field))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {entry.Key} is a retired v6 name; use {FieldCatalog.ReplacedBy[field]} instead");
                    continue;
                }

                if (field == "cites" && !FieldCatalog.CitesHosts.Contains(entry.Key))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `cites` in {entry.Key} reads outside its record type; cites reads only on {string.Join(", ", FieldCatalog.CitesHosts)}");
                }

                if (field == "carries" && !FieldCatalog.CarriesHosts.Contains(entry.Key))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `carries` in {entry.Key} reads outside its record type; carries reads only on {string.Join(", ", FieldCatalog.CarriesHosts)}");
                }

                if (field == "action" && !FieldCatalog.ActionHosts.Contains(entry.Key))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `action` in {entry.Key} reads outside its record type; action reads only on {string.Join(", ", FieldCatalog.ActionHosts)}");
                }

                if (field == "date" && !FieldCatalog.DateHosts.Contains(entry.Key))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `date` in {entry.Key} reads outside its record type; date reads only on {string.Join(", ", FieldCatalog.DateHosts)}");
                }

                if (!IsCamelCase(field))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {entry.Key} is not strict American camelCase; start lowercase and use no underscores, hyphens, or spaces");
                    continue;
                }

                foreach (var token in CamelTokens(field))
                {
                    if (FieldCatalog.Abbreviations.Contains(token))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {entry.Key} abbreviates `{token}`; write the word out");
                        break;
                    }
                }

                foreach (var token in CamelTokens(field))
                {
                    if (FieldCatalog.BritishSpellings.Contains(token))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {entry.Key} uses a British spelling; the vocabulary is American");
                        break;
                    }
                }

                if (FieldCatalog.ByKey.TryGetValue((entry.Key, field), out var row) && row.Shape != "any")
                {
                    var shape = FieldShape(node, defs, []);
                    if (shape is not null && shape != row.Shape)
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {entry.Key} holds {shape} but the catalog declares {row.Shape}; one name holds one shape in its record type");
                    }
                }
            }
        }

        CheckPageTypeSlots(defs);
    }

    /// <summary>Checks that every page type region has a screen slots property, and that one region name holds the same thing on every page type.</summary>
    /// <param name="defs">The record schema definitions.</param>
    internal void CheckPageTypeSlots(JsonObject defs)
    {
        var add = Context.Add;
        var pageTypesFile = JoinRoot(Context.Root, "schemas/page-types.yaml");
        if (!File.Exists(pageTypesFile))
        {
            return;
        }

        JsonNode? pageTypesRoot;
        try
        {
            pageTypesRoot = RecordText.Read(pageTypesFile);
        }
        catch (LiteSpec.Model.JsonTextException)
        {
            return;
        }
        catch (System.Text.Json.JsonException)
        {
            return;
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        var slots = ((defs["screenPage"] as JsonObject)?["properties"] as JsonObject)?["slots"] as JsonObject;
        var slotProperties = (slots?["properties"] as JsonObject)?.Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal)
            ?? new HashSet<string>(StringComparer.Ordinal);
        var holdsByRegion = new Dictionary<string, (string Holds, string PageType)>(StringComparer.Ordinal);
        if ((pageTypesRoot as JsonObject)?["pageTypes"] is JsonObject listed)
        {
            foreach (var (pageType, node) in listed.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (node is not JsonObject entry || entry["regions"] is not JsonObject regions)
                {
                    continue;
                }

                foreach (var (region, regionNode) in regions.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    var holds = NormaliseHolds((regionNode as JsonObject)?["holds"] is JsonValue holdsValue
                        && holdsValue.TryGetValue<string>(out var holdsText)
                        ? holdsText
                        : "");
                    if (!slotProperties.Contains(region))
                    {
                        add("schemas/page-types.yaml", 1, MaintainerDiagnostics.Codes.FieldNameShape, $"region `{region}` in {pageType} has no `slots` property in screenPage; every region name holds the same slots property");
                        continue;
                    }

                    if (holdsByRegion.TryGetValue(region, out var seen))
                    {
                        if (!string.Equals(seen.Holds, holds, StringComparison.Ordinal))
                        {
                            add("schemas/page-types.yaml", 1, MaintainerDiagnostics.Codes.FieldNameShape, $"region `{region}` in {pageType} holds `{holds}` but holds `{seen.Holds}` in {seen.PageType}; one region name holds one thing on every page type");
                        }
                    }
                    else
                    {
                        holdsByRegion[region] = (holds, pageType);
                    }
                }
            }
        }
    }

    /// <summary>Normalises a holds value for comparison: the query family shares one slot shape, a use case id.</summary>
    /// <param name="holds">The holds value a page type states.</param>
    /// <returns>The value to compare across page types.</returns>
    private static string NormaliseHolds(string holds) =>
        holds is "listQuery" or "detailQuery" or "query" ? "query" : holds;

    /// <summary>Checks the field names of one schema file.</summary>
    /// <param name="relative">The repository-relative path.</param>
    /// <param name="defs">The schema definitions.</param>
    private void CheckFieldNamingFile(string relative, JsonObject defs)
    {
        var add = Context.Add;
        var scope = defs
            .Select(entry => entry.Key)
            .Where(name => IsFieldNamingScope(relative, name))
            .OrderBy(name => name, StringComparer.Ordinal)
            .Select(name => (Def: name, Properties: (defs[name] as JsonObject)?["properties"] as JsonObject))
            .Where(entry => entry.Properties is not null)
            .ToList();

        // The record-type nouns come from the schema's own identifier defs, so
        // the set follows the schema instead of a copied list.
        var idDefs = defs
            .Select(entry => entry.Key)
            .Where(name => name.Length > 2 && name.EndsWith("Id", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
        var nouns = idDefs.Select(name => name[..^2]).ToHashSet(StringComparer.Ordinal);

        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (def, properties) in scope)
        {
            foreach (var (field, node) in properties!.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                if (FieldRefTarget(node) == "isoDate"
                    && !IsoDateNameExceptions.Contains(field)
                    && !EndsByOrOn(field)
                    && reported.Add("date:" + field))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` holds a date but its name ends in neither By nor On");
                }

                if (ResolvesToDef(node, "nonEmptyString", defs, [])
                    && EndsByOrOn(field)
                    && reported.Add("string:" + field))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` reads as a deadline or a recorded date but holds a plain string; make it an ISO date");
                }

                if (FieldCatalog.ProseFields.Contains((def, field)))
                {
                    continue;
                }

                if (nouns.Contains(field))
                {
                    if (FieldCatalog.CollectiveNames.Contains(field))
                    {
                        continue;
                    }

                    var shape = FieldShape(node, defs, []);
                    if (shape == "array")
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names a record type but holds an array under a singular name; use the plural name for a list and another name for prose");
                    }
                    else if (shape == "string" && !HoldsEnum(node, defs, []) && !ReachesTypeId(node, TypeIdsFor(field, idDefs), defs, []))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names a record type but holds prose; use the plural name for a list and another name for prose");
                    }
                }

                // A plural type noun holds links to that type, like the singular; a list of entries
                // of that type, such as a cast's occasions, holds the entries themselves.
                // (litespec/core/language#read-each-field-name-in-its-record-type)
                if (field.Length > 1 && field.EndsWith('s') && nouns.Contains(field[..^1])
                    && !FieldCatalog.CollectiveNames.Contains(field))
                {
                    var pluralNoun = field[..^1];
                    if (!ReachesTypeId(node, TypeIdsFor(pluralNoun, idDefs), defs, []) && !HoldsEntriesOf(node, pluralNoun, defs))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names a record type but holds no links to `{pluralNoun}`; use another name for prose");
                    }
                }

                // A link verb holds one link or a list of links: an identifier
                // reference or an array. A verb holding prose or a flag names
                // the wrong class.
                if (LinkVerbFields.Contains(field))
                {
                    var shape = FieldShape(node, defs, []);
                    if (shape is not null && shape != "array" && !ReachesAnyId(node, idDefs, defs, []))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} reads as a link verb but holds {shape}; a link verb holds one link or a list of links");
                    }
                }

                // A name ending in By either marks a deadline or reads as
                // <participle>By: the target acts on this record. A deadline
                // holds a date; anything else carries a participle stem.
                if (field.Length > 2
                    && field.EndsWith("By", StringComparison.Ordinal)
                    && !ResolvesToIsoDate(node, defs, []))
                {
                    var stem = field[..^2];
                    if (!IsParticipleStem(stem) && !FieldCatalog.NonParticipleByNames.Contains(field))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} ends in By but `{stem}` is no participle; name it `<participle>By` or hold a date under a deadline name");
                    }
                }

                // A closed-set noun holds an enum: the dimension it names takes
                // one of fixed values.
                if (ClosedSetNouns.Contains(field) && !HoldsEnum(node, defs, []))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names a closed set but holds no enum; a closed-set noun holds one of its values");
                }

                // A prose noun holds text, or a list of sentences under a plural
                // name. Anything else names the wrong class.
                if (ProseNouns.Contains(field))
                {
                    var shape = FieldShape(node, defs, []);
                    if (shape is not null && shape != "string" && !(shape == "array" && ArrayItemsAreStrings(node, defs)))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names prose but holds {shape}; a prose noun holds text or a list of sentences");
                    }
                }

                // A condition holds one clause completing "when ...": text under
                // a *When name, `condition` inside an entry, or a list of such
                // clauses where the record states alternatives.
                if ((field.Length > 4 && field.EndsWith("When", StringComparison.Ordinal)) || field == "condition")
                {
                    var shape = FieldShape(node, defs, []);
                    if (shape is not null && shape != "string" && !(shape == "array" && ArrayItemsAreStrings(node, defs)))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names a condition but holds {shape}; a condition holds one clause or a list of clauses");
                    }
                }

                // A reason holds one clause completing "because ...": text under
                // a *Because name, or `reason` alone, or a list of such clauses.
                if ((field.Length > 7 && field.EndsWith("Because", StringComparison.Ordinal)) || field == "reason" || field == "rationale")
                {
                    var shape = FieldShape(node, defs, []);
                    if (shape is not null && shape != "string" && !(shape == "array" && ArrayItemsAreStrings(node, defs)))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names a reason but holds {shape}; a reason holds one clause or a list of clauses");
                    }
                }

                // A recorded date reads as <verb>edOn: the past verb says what
                // happened, and On says when it was recorded. A name beside the
                // provision states what its date does instead: `effectiveFrom`
                // opens a validity span, and `expiresOn` is the date the
                // exception lapses.
                // (litespec/core/language#name-each-date-by-what-it-marks)
                if (field.Length > 2
                    && field.EndsWith("On", StringComparison.Ordinal)
                    && ResolvesToIsoDate(node, defs, [])
                    && !IsoDateNameExceptions.Contains(field))
                {
                    var stem = field[..^2];
                    if (!IsPastVerbStem(stem))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names a recorded date but `{stem}` is no past verb; name it `<verb>edOn`");
                    }
                }

                // A boolean reads as a present-tense predicate that is true
                // about the record when true, with no `is` or `has` prefix.
                // (litespec/core/language#name-a-boolean-as-a-predicate)
                if (FieldShape(node, defs, []) == "boolean" && HasIsHasPrefix(field))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} is a boolean with an `is` or `has` prefix; name it a present-tense predicate");
                }

                // A duration name holds a duration: an ISO 8601 value, a setting
                // that resolves to one, or a list of such values. A flag or a
                // count under a duration name measures the wrong thing.
                if (IsDurationName(field))
                {
                    var shape = FieldShape(node, defs, []);
                    if (shape is "boolean" or "integer"
                        || (shape == "array" && !ArrayItemsAreStrings(node, defs)))
                    {
                        add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` in {def} names a duration but holds {shape}; a duration holds an ISO 8601 value or a setting");
                    }
                }

                // An ISO 8601 duration reads under a duration name. A bare date
                // name or an unrelated noun hides what the value measures.
                if (ResolvesToIsoDuration(node, defs, [])
                    && !IsDurationName(field)
                    && reported.Add("duration:" + field))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.FieldNameShape, $"field `{field}` holds a duration but its name reads as neither a duration nor a setting; name it after what it measures");
                }
            }
        }
    }

    /// <summary>Reports whether a definition name is in field-naming scope.</summary>
    /// <param name="relative">The repository-relative path.</param>
    /// <param name="name">The definition name.</param>
    /// <returns>True when the definition is in scope.</returns>
    private static bool IsFieldNamingScope(string relative, string name) =>
        name.EndsWith("Page", StringComparison.Ordinal)
        || FieldNamingEntries.Contains(name)
        || (relative == "schemas/glossary.schema.yaml" && name == "term");

    /// <summary>Reports whether a field name is strict American camelCase.</summary>
    /// <param name="field">The field name.</param>
    /// <returns>True when the name starts lowercase and holds only letters and digits.</returns>
    private static bool IsCamelCase(string field) =>
        field.Length > 0
        && char.IsLower(field[0])
        && field.All(character => char.IsAsciiLetterOrDigit(character));

    /// <summary>Splits a camelCase field name into its lowercase words.</summary>
    /// <param name="field">The field name.</param>
    /// <returns>The lowercase words.</returns>
    private static List<string> CamelTokens(string field)
    {
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (var character in field)
        {
            if (char.IsUpper(character) && current.Length > 0)
            {
                tokens.Add(current.ToString().ToLowerInvariant());
                current.Clear();
            }

            current.Append(char.ToLowerInvariant(character));
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString().ToLowerInvariant());
        }

        return tokens;
    }

    /// <summary>Lists the properties a definition declares, including those its conditional and combined parts declare.</summary>
    /// <param name="definition">The definition.</param>
    /// <returns>Each property name with its schema, the first declaration winning.</returns>
    private static Dictionary<string, JsonNode?> CollectedProperties(JsonObject definition)
    {
        var found = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        CollectProperties(definition, found, 0);
        return found;
    }

    /// <summary>Adds the properties of one definition and of its combined and conditional parts.</summary>
    /// <param name="definition">The definition.</param>
    /// <param name="found">The properties found so far.</param>
    /// <param name="depth">The nesting depth.</param>
    private static void CollectProperties(JsonObject definition, Dictionary<string, JsonNode?> found, int depth)
    {
        if (depth > 6)
        {
            return;
        }

        if (definition["properties"] is JsonObject properties)
        {
            foreach (var pair in properties)
            {
                found.TryAdd(pair.Key, pair.Value);
            }
        }

        foreach (var key in new[] { "allOf", "then", "else" })
        {
            if (definition[key] is JsonArray parts)
            {
                foreach (var part in parts)
                {
                    if (part is JsonObject partObject)
                    {
                        CollectProperties(partObject, found, depth + 1);
                    }
                }
            }
            else if (definition[key] is JsonObject single)
            {
                CollectProperties(single, found, depth + 1);
            }
        }
    }

    /// <summary>Reports whether a field name reads as an ISO 8601 duration name.</summary>
    /// <param name="field">The field name.</param>
    /// <returns>True when the name carries a duration suffix or names a duration.</returns>
    private static bool IsDurationName(string field) =>
        DurationNames.Contains(field)
        || (field.Length > 6 && field.EndsWith("Window", StringComparison.Ordinal))
        || (field.Length > 7 && field.EndsWith("Timeout", StringComparison.Ordinal))
        || (field.Length > 5 && field.EndsWith("Delay", StringComparison.Ordinal));

    /// <summary>Reports whether a field name ends in By or On.</summary>
    /// <param name="field">The field name.</param>
    /// <returns>True when the name ends in By or On.</returns>
    private static bool EndsByOrOn(string field) =>
        field.EndsWith("By", StringComparison.Ordinal) || field.EndsWith("On", StringComparison.Ordinal);

    /// <summary>Reads the definition name a field schema references, or null when it references none.</summary>
    /// <param name="node">The field schema.</param>
    /// <returns>The referenced definition name, or null.</returns>
    private static string? FieldRefTarget(JsonNode? node)
    {
        const string prefix = "#/$defs/";
        var reference = node is JsonObject obj ? JsonString(obj["$ref"]) : null;
        return reference is not null && reference.StartsWith(prefix, StringComparison.Ordinal) ? reference[prefix.Length..] : null;
    }

    // A shape is the JSON kind the $ref chain lands on. Enum, const, and
    // pattern forms are strings; a branch that mixes kinds resolves to no
    // shape, and the same-name rule skips it instead of guessing.
    /// <summary>Computes the JSON kind a field schema resolves to, or null when it mixes kinds.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <param name="visited">The definitions already visited.</param>
    /// <returns>The JSON kind, or null.</returns>
    private static string? FieldShape(JsonNode? node, JsonObject defs, HashSet<string> visited)
    {
        if (node is not JsonObject obj)
        {
            return null;
        }

        if (JsonString(obj["type"]) is string type)
        {
            return type switch
            {
                "string" => "string",
                "array" => "array",
                "object" => "object",
                "boolean" => "boolean",
                "integer" => "integer",
                _ => null,
            };
        }

        var target = FieldRefTarget(obj);
        if (target is not null)
        {
            if (!visited.Add(target))
            {
                return null;
            }

            try
            {
                return defs[target] is JsonObject resolved ? FieldShape(resolved, defs, visited) : null;
            }
            finally
            {
                visited.Remove(target);
            }
        }

        foreach (var key in new[] { "anyOf", "allOf", "oneOf" })
        {
            if (obj[key] is JsonArray branches && branches.Count > 0)
            {
                string? shape = null;
                foreach (var branch in branches)
                {
                    var next = FieldShape(branch, defs, visited);
                    if (next is null || (shape is not null && next != shape))
                    {
                        return null;
                    }

                    shape ??= next;
                }

                return shape;
            }
        }

        if (obj["properties"] is JsonObject)
        {
            return "object";
        }

        return obj["enum"] is JsonArray || obj["const"] is not null || JsonString(obj["pattern"]) is not null ? "string" : null;
    }

    /// <summary>Reports whether a field schema resolves to one named definition.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="defName">The definition name.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <param name="visited">The definitions already visited.</param>
    /// <returns>True when every branch resolves to the definition.</returns>
    private static bool ResolvesToDef(JsonNode? node, string defName, JsonObject defs, HashSet<string> visited)
    {
        if (node is not JsonObject obj)
        {
            return false;
        }

        var target = FieldRefTarget(obj);
        if (target is not null)
        {
            if (target == defName)
            {
                return true;
            }

            if (!visited.Add(target))
            {
                return false;
            }

            try
            {
                return defs[target] is JsonObject resolved && ResolvesToDef(resolved, defName, defs, visited);
            }
            finally
            {
                visited.Remove(target);
            }
        }

        foreach (var key in new[] { "anyOf", "allOf", "oneOf" })
        {
            if (obj[key] is JsonArray branches && branches.Count > 0)
            {
                return branches.All(branch => ResolvesToDef(branch, defName, defs, visited));
            }
        }

        return false;
    }

    // The identifier defs of one record type: its own $def and the derived
    // forms that end in the same name, such as derivedResultId beside resultId.
    /// <summary>Lists the identifier definitions of one record type.</summary>
    /// <param name="noun">The record type noun.</param>
    /// <param name="idDefs">The identifier definition names.</param>
    /// <returns>The identifier definitions of the record type.</returns>
    private static HashSet<string> TypeIdsFor(string noun, HashSet<string> idDefs) =>
        idDefs.Where(name => name.EndsWith(noun + "Id", StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.Ordinal);

    /// <summary>Reports whether a field is a list whose items are entries of one record type: its items schema fixes the type to the noun, or its items reference the noun's entry definition.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="noun">The record type noun the field name plurals, such as occasion.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <returns>True when the field is an array whose items state the noun as their type; otherwise false.</returns>
    private static bool HoldsEntriesOf(JsonNode? node, string noun, JsonObject defs)
    {
        if (node is not JsonObject obj || JsonString(obj["type"]) != "array" || obj["items"] is not JsonObject items)
        {
            return false;
        }

        // An entry type is optional and defaults from its parent list, so the
        // items reference may name the entry definition without a type constant.
        var target = FieldRefTarget(items);
        if (target is not null && target.Equals(noun + "Entry", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var entry = target is not null ? defs[target] as JsonObject : items;

        return entry?["properties"]?["type"]?["const"] is JsonValue constant
            && constant.TryGetValue<string>(out var type)
            && type == noun;
    }

    /// <summary>Reports whether a field schema reaches one of a record type's identifier definitions.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="typeIds">The identifier definitions of the record type.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <param name="visited">The definitions already visited.</param>
    /// <returns>True when every branch reaches an identifier definition, following an array's items.</returns>
    private static bool ReachesTypeId(JsonNode? node, HashSet<string> typeIds, JsonObject defs, HashSet<string> visited)
    {
        if (node is not JsonObject obj)
        {
            return false;
        }

        var target = FieldRefTarget(obj);
        if (target is not null)
        {
            if (typeIds.Contains(target))
            {
                return true;
            }

            if (!visited.Add(target))
            {
                return false;
            }

            try
            {
                return defs[target] is JsonObject resolved && ReachesTypeId(resolved, typeIds, defs, visited);
            }
            finally
            {
                visited.Remove(target);
            }
        }

        foreach (var key in new[] { "anyOf", "allOf", "oneOf" })
        {
            if (obj[key] is JsonArray branches && branches.Count > 0)
            {
                return branches.All(branch => ReachesTypeId(branch, typeIds, defs, visited));
            }
        }

        // A list of links: the items schema names the type.
        if (JsonString(obj["type"]) == "array" && obj["items"] is JsonObject items)
        {
            return ReachesTypeId(items, typeIds, defs, visited);
        }

        return false;
    }

    // A single link: the $ref chain lands on an identifier def, as a verb
    // naming one record does.
    /// <summary>Reports whether a field schema reaches any identifier definition.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="idDefs">The identifier definition names.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <param name="visited">The definitions already visited.</param>
    /// <returns>True when every branch reaches an identifier definition.</returns>
    private static bool ReachesAnyId(JsonNode? node, HashSet<string> idDefs, JsonObject defs, HashSet<string> visited)
    {
        if (node is not JsonObject obj)
        {
            return false;
        }

        var target = FieldRefTarget(obj);
        if (target is not null)
        {
            if (idDefs.Contains(target))
            {
                return true;
            }

            if (!visited.Add(target))
            {
                return false;
            }

            try
            {
                return defs[target] is JsonObject resolved && ReachesAnyId(resolved, idDefs, defs, visited);
            }
            finally
            {
                visited.Remove(target);
            }
        }

        foreach (var key in new[] { "anyOf", "allOf", "oneOf" })
        {
            if (obj[key] is JsonArray branches && branches.Count > 0)
            {
                return branches.All(branch => ReachesAnyId(branch, idDefs, defs, visited));
            }
        }

        return false;
    }

    // An ISO date either references the shared isoDate def or spells the date
    // shape inline, as the glossary schema does: a date format or a
    // year-month-day pattern.
    /// <summary>Reports whether a field schema resolves to an ISO date.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <param name="visited">The definitions already visited.</param>
    /// <returns>True when the schema resolves to an ISO date.</returns>
    private static bool ResolvesToIsoDate(JsonNode? node, JsonObject defs, HashSet<string> visited)
    {
        if (node is not JsonObject obj)
        {
            return false;
        }

        var target = FieldRefTarget(obj);
        if (target is not null)
        {
            if (target == "isoDate")
            {
                return true;
            }

            if (!visited.Add(target))
            {
                return false;
            }

            try
            {
                return defs[target] is JsonObject resolved && ResolvesToIsoDate(resolved, defs, visited);
            }
            finally
            {
                visited.Remove(target);
            }
        }

        foreach (var key in new[] { "anyOf", "allOf", "oneOf" })
        {
            if (obj[key] is JsonArray branches && branches.Count > 0)
            {
                return branches.All(branch => ResolvesToIsoDate(branch, defs, visited));
            }
        }

        return JsonString(obj["format"]) == "date" || IsInlineDatePattern(JsonString(obj["pattern"]));
    }

    /// <summary>Reports whether a field schema resolves to an ISO 8601 duration.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <param name="visited">The definitions already visited.</param>
    /// <returns>True when every branch resolves to an ISO 8601 duration.</returns>
    private static bool ResolvesToIsoDuration(JsonNode? node, JsonObject defs, HashSet<string> visited)
    {
        if (node is not JsonObject obj)
        {
            return false;
        }

        var target = FieldRefTarget(obj);
        if (target is not null)
        {
            if (target == "isoDuration")
            {
                return true;
            }

            if (!visited.Add(target))
            {
                return false;
            }

            try
            {
                return defs[target] is JsonObject resolved && ResolvesToIsoDuration(resolved, defs, visited);
            }
            finally
            {
                visited.Remove(target);
            }
        }

        foreach (var key in new[] { "anyOf", "allOf", "oneOf" })
        {
            if (obj[key] is JsonArray branches && branches.Count > 0)
            {
                return branches.All(branch => ResolvesToIsoDuration(branch, defs, visited));
            }
        }

        return JsonString(obj["format"]) == "duration" || IsInlineDurationPattern(JsonString(obj["pattern"]));
    }

    /// <summary>Reports whether a pattern spells a year-month-day date inline.</summary>
    /// <param name="pattern">The pattern text.</param>
    /// <returns>True when the pattern spells a date.</returns>
    private static bool IsInlineDatePattern(string? pattern) =>
        pattern is not null
        && (pattern.Contains("[0-9]{4}-[0-9]{2}-[0-9]{2}", StringComparison.Ordinal)
            || pattern.Contains(@"\d{4}-\d{2}-\d{2}", StringComparison.Ordinal));

    /// <summary>Reports whether a pattern spells an ISO 8601 duration inline.</summary>
    /// <param name="pattern">The pattern text.</param>
    /// <returns>True when the pattern spells a duration.</returns>
    private static bool IsInlineDurationPattern(string? pattern) =>
        pattern is not null
        && (pattern.Contains('P') && pattern.Contains('T'));

    /// <summary>Reports whether a field schema holds an enum.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <param name="visited">The definitions already visited.</param>
    /// <returns>True when every branch holds an enum.</returns>
    private static bool HoldsEnum(JsonNode? node, JsonObject defs, HashSet<string> visited)
    {
        if (node is not JsonObject obj)
        {
            return false;
        }

        var target = FieldRefTarget(obj);
        if (target is not null)
        {
            if (!visited.Add(target))
            {
                return false;
            }

            try
            {
                return defs[target] is JsonObject resolved && HoldsEnum(resolved, defs, visited);
            }
            finally
            {
                visited.Remove(target);
            }
        }

        foreach (var key in new[] { "anyOf", "allOf", "oneOf" })
        {
            if (obj[key] is JsonArray branches && branches.Count > 0)
            {
                if (key == "anyOf")
                {
                    var hasEnum = branches.Any(branch => HoldsEnum(branch, defs, visited));
                    var allConstrained = branches.All(branch =>
                        HoldsEnum(branch, defs, visited)
                        || (branch is JsonObject b && b["pattern"] is JsonValue));
                    return hasEnum && allConstrained;
                }

                return branches.All(branch => HoldsEnum(branch, defs, visited));
            }
        }

        return obj["enum"] is JsonArray { Count: > 0 };
    }

    /// <summary>Reports whether a field schema is an array whose items are strings.</summary>
    /// <param name="node">The field schema.</param>
    /// <param name="defs">The schema definitions.</param>
    /// <returns>True when the array items are strings.</returns>
    private static bool ArrayItemsAreStrings(JsonNode? node, JsonObject defs)
    {
        var current = node as JsonObject;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (current is not null && FieldRefTarget(current) is string target)
        {
            if (!visited.Add(target))
            {
                return false;
            }

            current = defs[target] as JsonObject;
        }

        return current?["items"] is JsonNode items && FieldShape(items, defs, []) == "string";
    }

    /// <summary>Reports whether a stem reads as a participle.</summary>
    /// <param name="stem">The name stem.</param>
    /// <returns>True when the stem is a participle.</returns>
    private static bool IsParticipleStem(string stem) =>
        stem.EndsWith("ed", StringComparison.Ordinal)
        || stem.EndsWith("en", StringComparison.Ordinal)
        || IrregularParticiples.Contains(stem);

    /// <summary>Reports whether a stem reads as a past-tense verb.</summary>
    /// <param name="stem">The name stem.</param>
    /// <returns>True when the stem is a past-tense verb.</returns>
    private static bool IsPastVerbStem(string stem) =>
        stem.EndsWith("ed", StringComparison.Ordinal) || stem == "read";

    /// <summary>Reports whether a field name starts with an is or has prefix.</summary>
    /// <param name="field">The field name.</param>
    /// <returns>True when the name carries the prefix.</returns>
    private static bool HasIsHasPrefix(string field) =>
        (field.StartsWith("is", StringComparison.Ordinal) && field.Length > 2 && char.IsUpper(field[2]))
        || (field.StartsWith("has", StringComparison.Ordinal) && field.Length > 3 && char.IsUpper(field[3]));
}
