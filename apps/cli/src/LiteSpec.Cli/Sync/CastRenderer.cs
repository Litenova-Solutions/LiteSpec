using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the project cast record as pure data for development and test seeding:
///     for .NET, one sealed generated file per cast type, each wrapped in
///     <c>#if DEBUG</c> with a <c>&lt;development-shortcut&gt;</c> tag and holding
///     exactly one top-level type whose name matches the file stem
///     (<c>CastData.generated.cs</c> for the cast day constants, one file per cast
///     entry class, and one file per cast entry collection); for Svelte, a
///     typed <c>cast.generated.ts</c> module.
///     Generated files carry no seeds marks so hand-written seeds remain responsible for
///     citing the cast entries they exercise.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
/// <follows>litespec/quality/development#keep-development-shortcuts-out-of-release-builds</follows>
static class CastRenderer
{
    /// <summary>Renders the project cast day constants as C# inside <c>#if DEBUG</c>: the single <c>CastData</c> type of <c>CastData.generated.cs</c>, with no nested type.</summary>
    /// <param name="cast">The cast page record.</param>
    /// <param name="model">The built project model holding the cast entries. Kept for the existing call signature; the entry records and collections render through <see cref="CollectDotnet" />.</param>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(Record cast, ProjectModel model, string @namespace)
    {
        _ = model;
        var today = cast.Field(RecordFields.Today);
        var timeZone = cast.Field(RecordFields.TimeZone);

        var lines = CastHeaderOf(@namespace);
        lines.Add("/// <summary>Generated cast values synced from the cast record for development and test seeding.</summary>");
        lines.Add("/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>");
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("public static class CastData");
        lines.Add("{");
        lines.Add("    /// <summary>The cast reference day, or null when unstated.</summary>");
        lines.Add($"    public const string? Today = {CSharpNullableString(today)};");
        lines.Add("    /// <summary>The cast reference time zone, or null when unstated.</summary>");
        lines.Add($"    public const string? TimeZone = {CSharpNullableString(timeZone)};");
        lines.Add("}");
        lines.Add("#endif");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Collects every generated .NET cast file for one cast record into the
    ///     target folder: <c>CastData.generated.cs</c>, one standalone file per cast
    ///     entry class (<c>CastFact</c>, <c>CastParty</c>, <c>CastPerson</c>,
    ///     <c>CastOccasion</c>, <c>CastFigure</c>), and one standalone file per cast
    ///     entry collection (<c>CastParties</c>, <c>CastPeople</c>,
    ///     <c>CastOccasions</c>, <c>CastFigures</c>). Each file holds exactly one
    ///     top-level type whose name matches the file stem and no nested type. A
    ///     hand-written top-level type of the same name in the folder suppresses
    ///     only its own file.
    /// </summary>
    /// <param name="cast">The cast page record.</param>
    /// <param name="model">The built project model holding the cast entries.</param>
    /// <param name="namespace">The target C# namespace.</param>
    /// <param name="folder">The folder the files render beside each other in.</param>
    /// <param name="target">The validated cast sync target, when the caller holds one.</param>
    /// <returns>The generated files in render order.</returns>
    public static List<SyncPlan.SyncedFile> CollectDotnet(Record cast, ProjectModel model, string @namespace, string folder, SyncTarget? target = null)
    {
        var parties = EntriesOf(model, RecordTypes.Party);
        var people = EntriesOf(model, RecordTypes.Person);
        var occasions = EntriesOf(model, RecordTypes.Occasion);
        var figures = EntriesOf(model, RecordTypes.Figure);
        var kind = target?.Kind ?? "cast";

        var files = new List<SyncPlan.SyncedFile>();
        AddGeneratedFile(files, folder, "CastData", "CastData.generated.cs", RenderDotnet(cast, model, @namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastFact", "CastFact.generated.cs", RenderCastFactDotnet(@namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastParty", "CastParty.generated.cs", RenderCastPartyDotnet(@namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastPerson", "CastPerson.generated.cs", RenderCastPersonDotnet(@namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastOccasion", "CastOccasion.generated.cs", RenderCastOccasionDotnet(@namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastFigure", "CastFigure.generated.cs", RenderCastFigureDotnet(@namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastParties", "CastParties.generated.cs", RenderCastPartiesDotnet(parties, @namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastPeople", "CastPeople.generated.cs", RenderCastPeopleDotnet(people, @namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastOccasions", "CastOccasions.generated.cs", RenderCastOccasionsDotnet(occasions, @namespace), model, cast, kind);
        AddGeneratedFile(files, folder, "CastFigures", "CastFigures.generated.cs", RenderCastFiguresDotnet(figures, @namespace), model, cast, kind);
        return files;
    }

    /// <summary>Adds one generated cast file unless a hand-written non-partial top-level type of the same name stands in the folder; a suppressor records one suppressed audit entry unless suppression is bypassed.</summary>
    /// <param name="files">The generated file list.</param>
    /// <param name="folder">The target folder.</param>
    /// <param name="typeName">The single top-level type the file declares.</param>
    /// <param name="fileName">The generated file name.</param>
    /// <param name="content">The rendered file text.</param>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="cast">The cast record the files implement.</param>
    /// <param name="kind">The sync target kind recorded on the audit entry.</param>
    private static void AddGeneratedFile(List<SyncPlan.SyncedFile> files, string folder, string typeName, string fileName, string content, ProjectModel model, Record cast, string kind)
    {
        var targetPath = Path.Combine(folder, fileName);

        if (NotificationsRenderer.NonPartialNamesakePathOf(folder, typeName) is { } suppressor
            && !SyncPlan.CurrentOptions.BypassSuppression)
        {
            SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                kind,
                cast.Module ?? "",
                cast.Id,
                Path.GetRelativePath(model.Config.Root, targetPath).Replace('\\', '/'),
                "suppressed",
                Path.GetRelativePath(model.Config.Root, suppressor).Replace('\\', '/'),
                "non-partial-type",
                $"Hand-written {typeName} suppresses the generated cast file."));
            return;
        }

        files.Add(new SyncPlan.SyncedFile(targetPath, content));
    }

    /// <summary>The shared header lines of one generated cast file: the sync banner, the debug gate, the usings, and the namespace.</summary>
    /// <param name="namespace">The target C# namespace.</param>
    /// <param name="usingName">The first using directive the file needs, in render order, or null when it needs none.</param>
    /// <param name="secondUsingName">The second using directive the file needs, in render order, or null.</param>
    /// <returns>The header lines, ending blank after the namespace declaration.</returns>
    private static List<string> CastHeaderOf(string @namespace, string? usingName = null, string? secondUsingName = null)
    {
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "#if DEBUG",
            "",
        };

        if (usingName is not null)
        {
            lines.Add($"using {usingName};");
        }

        if (secondUsingName is not null)
        {
            lines.Add($"using {secondUsingName};");
        }

        if (usingName is not null)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        return lines;
    }

    /// <summary>The lines of one cast collection <c>All</c> field: a single line when it fits the line width, wrapped one entry per line when it would run long.</summary>
    /// <param name="typeName">The cast entry type name of the collection.</param>
    /// <param name="names">The member names of the collection entries, in render order.</param>
    /// <returns>The <c>All</c> field lines.</returns>
    private static List<string> AllLinesOf(string typeName, List<string> names)
    {
        const string summary = "    /// <summary>Every generated cast entry in record order.</summary>";
        if (names.Count == 0)
        {
            return [summary, $"    public static readonly IReadOnlyList<{typeName}> All = [];"];
        }

        var single = $"    public static readonly IReadOnlyList<{typeName}> All = [{string.Join(", ", names)}];";

        if (single.Length <= 140)
        {
            return [summary, single];
        }

        var lines = new List<string>
        {
            summary,
            $"    public static readonly IReadOnlyList<{typeName}> All =",
            "    [",
        };
        lines.AddRange(names.Select(name => $"        {name},"));
        lines.Add("    ];");
        return lines;
    }

    /// <summary>Renders the standalone <c>CastFact</c> class as C# inside <c>#if DEBUG</c>.</summary>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastFactDotnet(string @namespace)
    {
        var lines = CastHeaderOf(@namespace);
        lines.AddRange(SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            "CastFact",
            "One term-and-value fact a cast party carries.",
            [
                "/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>",
                "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            ],
            [
                new("Term", "term", "string", "The term of the fact."),
                new("Value", "value", "string", "The value of the fact."),
            ])));
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the standalone <c>CastParty</c> class as C# inside <c>#if DEBUG</c>, with its fact lookup helpers.</summary>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastPartyDotnet(string @namespace)
    {
        var lines = CastHeaderOf(@namespace, "System.Collections.Generic", "System.Linq");
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            "CastParty",
            "One cast party: its identity, its name, its use, its description, and its facts.",
            [
                "/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>",
                "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            ],
            [
                new("Id", "id", "string", "The party record identifier."),
                new("Name", "name", "string", "The name of the party."),
                new("Uses", "uses", "string", "What the party is used for."),
                new("Description", "description", "string", "The description of the party."),
                new("Facts", "facts", "IReadOnlyList<CastFact>", "The facts the party carries."),
            ])).ToList();
        classLines.RemoveAt(classLines.Count - 1);
        classLines.Add("");
        classLines.Add("    /// <summary>Gets the value of the first fact with the given term.</summary>");
        classLines.Add("    /// <param name=\"termId\">The term identifier of the fact.</param>");
        classLines.Add("    /// <returns>The fact value, or null when no fact carries the term.</returns>");
        classLines.Add("    public string? Fact(string termId) =>");
        classLines.Add("        Facts.FirstOrDefault(fact => fact.Term == termId)?.Value;");
        classLines.Add("");
        classLines.Add("    /// <summary>Gets the values of every fact with the given term, in fact order.</summary>");
        classLines.Add("    /// <param name=\"termId\">The term identifier of the facts.</param>");
        classLines.Add("    /// <returns>The fact values in order.</returns>");
        classLines.Add("    public IReadOnlyList<string> FactsOf(string termId) =>");
        classLines.Add("        Facts.Where(fact => fact.Term == termId).Select(fact => fact.Value).ToList();");
        classLines.Add("}");
        lines.AddRange(classLines);
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the standalone <c>CastPerson</c> class as C# inside <c>#if DEBUG</c>.</summary>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastPersonDotnet(string @namespace)
    {
        var lines = CastHeaderOf(@namespace);
        lines.AddRange(SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            "CastPerson",
            "One cast person: its identity, its key, its name, its actor, its party, its email, and what the person does.",
            [
                "/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>",
                "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            ],
            [
                new("Id", "id", "string", "The person record identifier."),
                new("Key", "key", "string", "The person key, from the record identifier."),
                new("Name", "name", "string", "The name of the person."),
                new("Actor", "actor", "string", "The actor the person plays."),
                new("PartyId", "partyId", "string?", "The party the person belongs to, or null when none."),
                new("Email", "email", "string?", "The email address of the person, or null when none."),
                new("Does", "does", "string", "What the person does."),
            ])));
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the standalone <c>CastOccasion</c> class as C# inside <c>#if DEBUG</c>.</summary>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastOccasionDotnet(string @namespace)
    {
        var lines = CastHeaderOf(@namespace, "System.Collections.Generic");
        lines.AddRange(SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            "CastOccasion",
            "One cast occasion: its identity, its title, its date, its place, the entries it involves, and its scene.",
            [
                "/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>",
                "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            ],
            [
                new("Id", "id", "string", "The occasion record identifier."),
                new("Title", "title", "string", "The title of the occasion."),
                new("OccursOn", "occursOn", "string?", "The date the occasion occurs on, or null when none stands."),
                new("Place", "place", "string?", "The place of the occasion, or null when none stands."),
                new("Involves", "involves", "IReadOnlyList<string>", "The entries the occasion involves."),
                new("Scene", "scene", "string", "The scene of the occasion."),
            ])));
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the standalone <c>CastFigure</c> class as C# inside <c>#if DEBUG</c>.</summary>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastFigureDotnet(string @namespace)
    {
        var lines = CastHeaderOf(@namespace);
        lines.AddRange(SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            "CastFigure",
            "One cast figure: its identity, its title, its term, its kind, and its typed value fields.",
            [
                "/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>",
                "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            ],
            [
                new("Id", "id", "string", "The figure record identifier."),
                new("Title", "title", "string", "The title of the figure."),
                new("Term", "term", "string?", "The term the figure states, or null when none stands."),
                new("Kind", "kind", "string", "The kind of the figure value."),
                new("Amount", "amount", "decimal?", "The monetary amount of the figure, or null when the value is no money amount."),
                new("Currency", "currency", "string?", "The currency code of the monetary amount, or null when the value is no money amount."),
                new("Quantity", "quantity", "decimal?", "The quantity amount of the figure, or null when the value is no quantity."),
                new("Unit", "unit", "string?", "The unit of the quantity, or null when the value is no quantity."),
                new("Percentage", "percentage", "decimal?", "The percentage of the figure, or null when the value is no percentage."),
                new("Date", "date", "string?", "The date of the figure, or null when the value is no date."),
                new("Count", "count", "int?", "The count of the figure, or null when the value is no count."),
                new("Text", "text", "string?", "The text of the figure, or null when the value is no text."),
            ])));
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the project cast as a typed TypeScript module.</summary>
    /// <param name="cast">The cast page record.</param>
    /// <param name="model">The built project model holding the cast entries.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTypeScript(Record cast, ProjectModel model)
    {
        var today = cast.Field(RecordFields.Today);
        var timeZone = cast.Field(RecordFields.TimeZone);
        var parties = EntriesOf(model, RecordTypes.Party);
        var people = EntriesOf(model, RecordTypes.Person);
        var occasions = EntriesOf(model, RecordTypes.Occasion);
        var figures = EntriesOf(model, RecordTypes.Figure);

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            $"/** @implements {cast.Id} */",
            $"export const castToday: string | null = {TsNullableString(today)};",
            $"export const castTimeZone: string | null = {TsNullableString(timeZone)};",
            "",
            "export interface CastFact {",
            "  readonly term: string;",
            "  readonly value: string;",
            "}",
            "",
            "export interface CastParty {",
            "  readonly id: string;",
            "  readonly key: string;",
            "  readonly name: string;",
            "  readonly uses: \"product\" | \"appears-in-data\";",
            "  readonly description: string;",
            "  readonly facts: readonly CastFact[];",
            "}",
            "",
            "export interface CastPerson {",
            "  readonly id: string;",
            "  readonly key: string;",
            "  readonly name: string;",
            "  readonly actor: string;",
            "  readonly partyId: string | null;",
            "  readonly email: string | null;",
            "  readonly does: string;",
            "}",
            "",
            "export interface CastOccasion {",
            "  readonly id: string;",
            "  readonly key: string;",
            "  readonly title: string;",
            "  readonly occursOn: string | null;",
            "  readonly place: string | null;",
            "  readonly involves: readonly string[];",
            "  readonly scene: string;",
            "}",
            "",
            "export interface CastFigure {",
            "  readonly id: string;",
            "  readonly key: string;",
            "  readonly title: string;",
            "  readonly term: string | null;",
            "  readonly kind: string;",
            "  readonly amount: string | null;",
            "  readonly currency: string | null;",
            "  readonly quantity: string | null;",
            "  readonly unit: string | null;",
            "  readonly percentage: string | null;",
            "  readonly date: string | null;",
            "  readonly count: number | null;",
            "  readonly text: string | null;",
            "}",
        };

        AppendPartiesTypeScript(lines, parties);
        AppendPeopleTypeScript(lines, people);
        AppendOccasionsTypeScript(lines, occasions);
        AppendFiguresTypeScript(lines, figures);

        lines.Add("");
        lines.Add("export function partyFact(party: CastParty, termId: string): string | null {");
        lines.Add("  const match = party.facts.find((fact) => fact.term === termId);");
        lines.Add("  return match ? match.value : null;");
        lines.Add("}");
        lines.Add("");
        lines.Add("export function partyFacts(party: CastParty, termId: string): readonly string[] {");
        lines.Add("  return party.facts.filter((fact) => fact.term === termId).map((fact) => fact.value);");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Lists every non-derived entry record of the given type ordered by identifier.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="type">The record type to filter by.</param>
    /// <returns>The matching entries in ordinal identifier order.</returns>
    private static List<Record> EntriesOf(ProjectModel model, string type) =>
        model.Records
            .Where(record => record.Type == type && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .ToList();

    /// <summary>Renders the standalone <c>CastParties</c> collection as C# inside <c>#if DEBUG</c>: one named field per party record, plus the <c>All</c> list.</summary>
    /// <param name="parties">The ordered party records.</param>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastPartiesDotnet(IReadOnlyList<Record> parties, string @namespace)
    {
        var lines = CastHeaderOf(@namespace, "System.Collections.Generic");
        lines.Add("/// <summary>The generated cast parties for development and test seeding, by named entry and as one list.</summary>");
        lines.Add("/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>");
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("public static class CastParties");
        lines.Add("{");

        var taken = new HashSet<string>(StringComparer.Ordinal) { "All" };
        var names = new List<string>(parties.Count);

        foreach (var party in parties)
        {
            var key = StripPrefix(party.Id, "party/");
            var member = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(key), taken);
            names.Add(member);

            var name = party.Field(RecordFields.Name) ?? "";
            var uses = party.Field(RecordFields.Uses) ?? "";
            var description = party.Field(RecordFields.Description) ?? "";
            var facts = FactsOf(party);

            lines.Add($"    /// <summary>Cast party entry {SyncNaming.EscapeXml(party.Id)}.</summary>");
            lines.Add($"    public static readonly CastParty {member} = new(");
            lines.Add($"        {CSharpString(party.Id)},");
            lines.Add($"        {CSharpString(name)},");
            lines.Add($"        {CSharpString(uses)},");
            lines.Add($"        {CSharpString(description)},");

            if (facts.Count == 0)
            {
                lines.Add("        []);");
            }
            else
            {
                lines.Add("        [");
                foreach (var (term, value) in facts)
                {
                    lines.Add($"            new CastFact({CSharpString(term)}, {CSharpString(value)}),");
                }

                lines.Add("        ]);");
            }
        }

        lines.AddRange(AllLinesOf("CastParty", names));

        lines.Add("}");
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the standalone <c>CastPeople</c> collection as C# inside <c>#if DEBUG</c>: one named field per person record, plus the <c>All</c> list.</summary>
    /// <param name="people">The ordered person records.</param>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastPeopleDotnet(IReadOnlyList<Record> people, string @namespace)
    {
        var lines = CastHeaderOf(@namespace, "System.Collections.Generic");
        lines.Add("/// <summary>The generated cast people for development and test seeding, by named entry and as one list.</summary>");
        lines.Add("/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>");
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("public static class CastPeople");
        lines.Add("{");

        var taken = new HashSet<string>(StringComparer.Ordinal) { "All" };
        var names = new List<string>(people.Count);

        foreach (var person in people)
        {
            var key = StripPrefix(person.Id, "person/");
            var member = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(key), taken);
            names.Add(member);

            var name = person.Field(RecordFields.Name) ?? "";
            var actor = person.Field(RecordFields.Actor) ?? "";
            var partyId = person.Field(RecordFields.Party);
            var email = person.Field(RecordFields.Email);
            var does = person.Field(RecordFields.Does) ?? "";

            lines.Add($"    /// <summary>Cast person entry {SyncNaming.EscapeXml(person.Id)}.</summary>");
            lines.Add($"    public static readonly CastPerson {member} = new(");
            lines.Add($"        {CSharpString(person.Id)},");
            lines.Add($"        {CSharpString(key)},");
            lines.Add($"        {CSharpString(name)},");
            lines.Add($"        {CSharpString(actor)},");
            lines.Add($"        {CSharpNullableString(partyId)},");
            lines.Add($"        {CSharpNullableString(email)},");
            lines.Add($"        {CSharpString(does)});");
        }

        lines.AddRange(AllLinesOf("CastPerson", names));

        lines.Add("}");
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the standalone <c>CastOccasions</c> collection as C# inside <c>#if DEBUG</c>: one named field per occasion record, plus the <c>All</c> list.</summary>
    /// <param name="occasions">The ordered occasion records.</param>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastOccasionsDotnet(IReadOnlyList<Record> occasions, string @namespace)
    {
        var lines = CastHeaderOf(@namespace, "System.Collections.Generic");
        lines.Add("/// <summary>The generated cast occasions for development and test seeding, by named entry and as one list.</summary>");
        lines.Add("/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>");
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("public static class CastOccasions");
        lines.Add("{");

        var taken = new HashSet<string>(StringComparer.Ordinal) { "All" };
        var names = new List<string>(occasions.Count);

        foreach (var occasion in occasions)
        {
            var key = StripPrefix(occasion.Id, "occasion/");
            var member = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(key), taken);
            names.Add(member);

            var title = occasion.Field(RecordFields.Title) ?? "";
            var occursOn = occasion.Field(RecordFields.OccursOn);
            var place = occasion.Field(RecordFields.Place);
            var involves = occasion.Strings(RecordFields.Involves);
            var scene = occasion.Field(RecordFields.Scene) ?? "";

            var involvesExpr = involves.Count == 0
                ? "[]"
                : $"[{string.Join(", ", involves.Select(CSharpString))}]";

            lines.Add($"    /// <summary>Cast occasion entry {SyncNaming.EscapeXml(occasion.Id)}.</summary>");
            lines.Add($"    public static readonly CastOccasion {member} = new(");
            lines.Add($"        {CSharpString(occasion.Id)},");
            lines.Add($"        {CSharpString(title)},");
            lines.Add($"        {CSharpNullableString(occursOn)},");
            lines.Add($"        {CSharpNullableString(place)},");
            lines.Add($"        {involvesExpr},");
            lines.Add($"        {CSharpString(scene)});");
        }

        lines.AddRange(AllLinesOf("CastOccasion", names));

        lines.Add("}");
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the standalone <c>CastFigures</c> collection as C# inside <c>#if DEBUG</c>: one named field per figure record, plus the <c>All</c> list.</summary>
    /// <param name="figures">The ordered figure records.</param>
    /// <param name="namespace">The target C# namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCastFiguresDotnet(IReadOnlyList<Record> figures, string @namespace)
    {
        var lines = CastHeaderOf(@namespace, "System.Collections.Generic");
        lines.Add("/// <summary>The generated cast figures for development and test seeding, by named entry and as one list.</summary>");
        lines.Add("/// <development-shortcut>Generated cast values synced from .litespec/cast.yaml for development and test seeding.</development-shortcut>");
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("public static class CastFigures");
        lines.Add("{");

        var taken = new HashSet<string>(StringComparer.Ordinal) { "All" };
        var names = new List<string>(figures.Count);

        foreach (var figure in figures)
        {
            var key = StripPrefix(figure.Id, "figure/");
            var member = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(key), taken);
            names.Add(member);

            var title = figure.Field(RecordFields.Title) ?? "";
            var term = figure.Field(RecordFields.Term);
            var value = ReadFigureValue(figure);

            lines.Add($"    /// <summary>Cast figure entry {SyncNaming.EscapeXml(figure.Id)}.</summary>");
            lines.Add($"    public static readonly CastFigure {member} = new(");
            lines.Add($"        {CSharpString(figure.Id)},");
            lines.Add($"        {CSharpString(title)},");
            lines.Add($"        {CSharpNullableString(term)},");
            lines.Add($"        {CSharpString(value.Kind)},");
            lines.Add($"        {CSharpNullableDecimal(value.Amount)},");
            lines.Add($"        {CSharpNullableString(value.Currency)},");
            lines.Add($"        {CSharpNullableDecimal(value.Quantity)},");
            lines.Add($"        {CSharpNullableString(value.Unit)},");
            lines.Add($"        {CSharpNullableDecimal(value.Percentage)},");
            lines.Add($"        {CSharpNullableString(value.Date)},");
            lines.Add($"        {(value.Count is { } count ? count.ToString(CultureInfo.InvariantCulture) : "null")},");
            lines.Add($"        {CSharpNullableString(value.Text)});");
        }

        lines.AddRange(AllLinesOf("CastFigure", names));

        lines.Add("}");
        lines.Add("#endif");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Appends the TypeScript <c>castParties</c> constant to the output lines.</summary>
    /// <param name="lines">The lines buffer.</param>
    /// <param name="parties">The ordered party records.</param>
    private static void AppendPartiesTypeScript(List<string> lines, List<Record> parties)
    {
        lines.Add("");
        lines.Add("export const castParties = [");

        foreach (var party in parties)
        {
            var key = StripPrefix(party.Id, "party/");
            var name = party.Field(RecordFields.Name) ?? "";
            var uses = party.Field(RecordFields.Uses) == "product" ? "product" : "appears-in-data";
            var description = party.Field(RecordFields.Description) ?? "";
            var facts = FactsOf(party);

            lines.Add("  {");
            lines.Add($"    id: {TsString(party.Id)},");
            lines.Add($"    key: {TsString(key)},");
            lines.Add($"    name: {TsString(name)},");
            lines.Add($"    uses: {TsString(uses)},");
            lines.Add($"    description: {TsString(description)},");

            if (facts.Count == 0)
            {
                lines.Add("    facts: [],");
            }
            else
            {
                lines.Add("    facts: [");
                foreach (var (term, value) in facts)
                {
                    lines.Add($"      {{ term: {TsString(term)}, value: {TsString(value)} }},");
                }

                lines.Add("    ],");
            }

            lines.Add("  },");
        }

        lines.Add("] as const satisfies readonly CastParty[];");
    }

    /// <summary>Appends the TypeScript <c>castPeople</c> constant to the output lines.</summary>
    /// <param name="lines">The lines buffer.</param>
    /// <param name="people">The ordered person records.</param>
    private static void AppendPeopleTypeScript(List<string> lines, List<Record> people)
    {
        lines.Add("");
        lines.Add("export const castPeople = [");

        foreach (var person in people)
        {
            var key = StripPrefix(person.Id, "person/");
            var name = person.Field(RecordFields.Name) ?? "";
            var actor = person.Field(RecordFields.Actor) ?? "";
            var partyId = person.Field(RecordFields.Party);
            var email = person.Field(RecordFields.Email);
            var does = person.Field(RecordFields.Does) ?? "";

            lines.Add("  {");
            lines.Add($"    id: {TsString(person.Id)},");
            lines.Add($"    key: {TsString(key)},");
            lines.Add($"    name: {TsString(name)},");
            lines.Add($"    actor: {TsString(actor)},");
            lines.Add($"    partyId: {TsNullableString(partyId)},");
            lines.Add($"    email: {TsNullableString(email)},");
            lines.Add($"    does: {TsString(does)},");
            lines.Add("  },");
        }

        lines.Add("] as const satisfies readonly CastPerson[];");
    }

    /// <summary>Appends the TypeScript <c>castOccasions</c> constant to the output lines.</summary>
    /// <param name="lines">The lines buffer.</param>
    /// <param name="occasions">The ordered occasion records.</param>
    private static void AppendOccasionsTypeScript(List<string> lines, List<Record> occasions)
    {
        lines.Add("");
        lines.Add("export const castOccasions = [");

        foreach (var occasion in occasions)
        {
            var key = StripPrefix(occasion.Id, "occasion/");
            var title = occasion.Field(RecordFields.Title) ?? "";
            var occursOn = occasion.Field(RecordFields.OccursOn);
            var place = occasion.Field(RecordFields.Place);
            var involves = occasion.Strings(RecordFields.Involves);
            var scene = occasion.Field(RecordFields.Scene) ?? "";

            var involvesExpr = involves.Count == 0
                ? "[]"
                : $"[{string.Join(", ", involves.Select(TsString))}]";

            lines.Add("  {");
            lines.Add($"    id: {TsString(occasion.Id)},");
            lines.Add($"    key: {TsString(key)},");
            lines.Add($"    title: {TsString(title)},");
            lines.Add($"    occursOn: {TsNullableString(occursOn)},");
            lines.Add($"    place: {TsNullableString(place)},");
            lines.Add($"    involves: {involvesExpr},");
            lines.Add($"    scene: {TsString(scene)},");
            lines.Add("  },");
        }

        lines.Add("] as const satisfies readonly CastOccasion[];");
    }

    /// <summary>Appends the TypeScript <c>castFigures</c> constant to the output lines.</summary>
    /// <param name="lines">The lines buffer.</param>
    /// <param name="figures">The ordered figure records.</param>
    private static void AppendFiguresTypeScript(List<string> lines, List<Record> figures)
    {
        lines.Add("");
        lines.Add("export const castFigures = [");

        foreach (var figure in figures)
        {
            var key = StripPrefix(figure.Id, "figure/");
            var title = figure.Field(RecordFields.Title) ?? "";
            var term = figure.Field(RecordFields.Term);
            var value = ReadFigureValue(figure);

            lines.Add("  {");
            lines.Add($"    id: {TsString(figure.Id)},");
            lines.Add($"    key: {TsString(key)},");
            lines.Add($"    title: {TsString(title)},");
            lines.Add($"    term: {TsNullableString(term)},");
            lines.Add($"    kind: {TsString(value.Kind)},");
            lines.Add($"    amount: {TsNullableString(value.Amount)},");
            lines.Add($"    currency: {TsNullableString(value.Currency)},");
            lines.Add($"    quantity: {TsNullableString(value.Quantity)},");
            lines.Add($"    unit: {TsNullableString(value.Unit)},");
            lines.Add($"    percentage: {TsNullableString(value.Percentage)},");
            lines.Add($"    date: {TsNullableString(value.Date)},");
            lines.Add($"    count: {(value.Count is { } count ? count.ToString(CultureInfo.InvariantCulture) : "null")},");
            lines.Add($"    text: {TsNullableString(value.Text)},");
            lines.Add("  },");
        }

        lines.Add("] as const satisfies readonly CastFigure[];");
    }

    /// <summary>Reads the term-value facts declared on a party record.</summary>
    /// <param name="party">The party record.</param>
    /// <returns>The declared term and value pairs in record order.</returns>
    private static List<(string Term, string Value)> FactsOf(Record party)
    {
        var result = new List<(string Term, string Value)>();

        if (party.Raw.ValueKind != JsonValueKind.Object
            || !party.Raw.TryGetProperty("facts", out var facts)
            || facts.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var item in facts.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var term = item.TryGetProperty("term", out var termNode) && termNode.ValueKind == JsonValueKind.String
                ? termNode.GetString()
                : null;
            var value = item.TryGetProperty("value", out var valueNode) && valueNode.ValueKind == JsonValueKind.String
                ? valueNode.GetString()
                : null;

            if (term is { Length: > 0 } && value is { Length: > 0 })
            {
                result.Add((term, value));
            }
        }

        return result;
    }

    /// <summary>Reads the typed value of a figure record.</summary>
    /// <param name="figure">The figure record.</param>
    /// <returns>The extracted figure value fields.</returns>
    private static FigureValueData ReadFigureValue(Record figure)
    {
        if (figure.Raw.ValueKind != JsonValueKind.Object
            || !figure.Raw.TryGetProperty(RecordFields.Value, out var valueNode)
            || valueNode.ValueKind != JsonValueKind.Object)
        {
            return new FigureValueData("unknown", null, null, null, null, null, null, null, null);
        }

        if (valueNode.TryGetProperty("money", out var money) && money.ValueKind == JsonValueKind.Object)
        {
            return new FigureValueData(
                "money",
                StringProp(money, "amount"),
                StringProp(money, "currency"),
                null,
                null,
                null,
                null,
                null,
                null);
        }

        if (valueNode.TryGetProperty("quantity", out var quantity) && quantity.ValueKind == JsonValueKind.Object)
        {
            return new FigureValueData(
                "quantity",
                null,
                null,
                StringProp(quantity, "amount"),
                StringProp(quantity, "unit"),
                null,
                null,
                null,
                null);
        }

        if (valueNode.TryGetProperty("percentage", out var percentage) && percentage.ValueKind == JsonValueKind.String)
        {
            return new FigureValueData("percentage", null, null, null, null, percentage.GetString(), null, null, null);
        }

        if (valueNode.TryGetProperty("date", out var date) && date.ValueKind == JsonValueKind.String)
        {
            return new FigureValueData("date", null, null, null, null, null, date.GetString(), null, null);
        }

        if (valueNode.TryGetProperty("count", out var count)
            && count.ValueKind == JsonValueKind.Number
            && count.TryGetInt32(out var countValue))
        {
            return new FigureValueData("count", null, null, null, null, null, null, countValue, null);
        }

        if (valueNode.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
        {
            return new FigureValueData("text", null, null, null, null, null, null, null, text.GetString());
        }

        return new FigureValueData("unknown", null, null, null, null, null, null, null, null);
    }

    /// <summary>Reads an optional string property from a JSON object.</summary>
    /// <param name="obj">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null when absent.</returns>
    private static string? StringProp(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;

    /// <summary>Strips a leading record type prefix from an identifier.</summary>
    /// <param name="id">The full record identifier.</param>
    /// <param name="prefix">The prefix to strip.</param>
    /// <returns>The identifier without the prefix.</returns>
    private static string StripPrefix(string id, string prefix) =>
        id.StartsWith(prefix, StringComparison.Ordinal) ? id[prefix.Length..] : id;

    /// <summary>Formats a non-null string as a C# string literal.</summary>
    /// <param name="value">The text value.</param>
    /// <returns>The escaped C# string literal.</returns>
    private static string CSharpString(string value) => $"\"{SyncNaming.EscapeLiteral(value)}\"";

    /// <summary>Formats a nullable string as a C# string literal or <c>null</c>.</summary>
    /// <param name="value">The text value, or null.</param>
    /// <returns>The escaped C# string literal or <c>null</c>.</returns>
    private static string CSharpNullableString(string? value) =>
        value is null ? "null" : $"\"{SyncNaming.EscapeLiteral(value)}\"";

    /// <summary>Formats a decimal string as a C# decimal literal or <c>null</c>.</summary>
    /// <param name="value">The decimal string, or null.</param>
    /// <returns>The decimal literal with an <c>m</c> suffix, or <c>null</c>.</returns>
    private static string CSharpNullableDecimal(string? value) =>
        value is not null && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed.ToString(CultureInfo.InvariantCulture) + "m"
            : "null";

    /// <summary>Formats a non-null string as a TypeScript string literal.</summary>
    /// <param name="value">The text value.</param>
    /// <returns>The escaped TypeScript string literal.</returns>
    private static string TsString(string value) => $"\"{SyncNaming.EscapeLiteral(value)}\"";

    /// <summary>Formats a nullable string as a TypeScript string literal or <c>null</c>.</summary>
    /// <param name="value">The text value, or null.</param>
    /// <returns>The escaped TypeScript string literal or <c>null</c>.</returns>
    private static string TsNullableString(string? value) =>
        value is null ? "null" : $"\"{SyncNaming.EscapeLiteral(value)}\"";

    /// <summary>Normalized typed figure value extracted from a figure record.</summary>
    /// <param name="Kind">The figure value kind.</param>
    /// <param name="Amount">The monetary amount text, when kind is money.</param>
    /// <param name="Currency">The ISO currency code, when kind is money.</param>
    /// <param name="Quantity">The quantity amount text, when kind is quantity.</param>
    /// <param name="Unit">The quantity unit, when kind is quantity.</param>
    /// <param name="Percentage">The percentage text, when kind is percentage.</param>
    /// <param name="Date">The ISO date text, when kind is date.</param>
    /// <param name="Count">The integer count, when kind is count.</param>
    /// <param name="Text">The text value, when kind is text.</param>
    private sealed record FigureValueData(
        string Kind,
        string? Amount,
        string? Currency,
        string? Quantity,
        string? Unit,
        string? Percentage,
        string? Date,
        int? Count,
        string? Text);
}
