using System.Text.Json;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The persistence mapping checks: each declared unique index exists in the store configuration,
///     each configured unique index is mapped to its refusal code in the platform conflict map, each
///     destructive migration operation is linked to a migration record or a waiver, and each aggregate
///     that raises domain events is registered for harvesting or Platform outbox delivery.
/// </summary>
/// <follows>litespec/core/backend-persistence#enforce-uniqueness-in-the-store</follows>
/// <follows>litespec/core/backend-persistence#control-production-schema-changes</follows>
/// <follows>litespec/core/outbox#decide-every-domain-event-outcome</follows>
internal static class PersistenceMappingChecks
{
    /// <summary>Reports uniqueness-index-missing, conflict-map-drift, migration-destructive-unwaived and outbox-harvest-missing.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record, each aggregate root element and the parsed backend trees.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: false))
        {
            return;
        }

        var roots = RootsOf(model);
        var declared = DeclaredUniqueIndexes(model);
        var configured = ConfiguredUniqueIndexes(roots, ReviewSources.Trees(model));
        var conflictTokens = ConflictMapTokens(model);

        foreach (var index in declared)
        {
            if (!configured.Any(done => done.Root == index.Root && FieldsMatch(done.Fields, index.Fields)))
            {
                findings.Add(new Finding(
                    "uniqueness-index-missing",
                    $"Unique index '{index.Name}' on aggregate '{index.AggregateId}' declares fields ({string.Join(", ", index.Fields)}) with no unique index in its store or entity configuration.",
                    index.File,
                    index.Line,
                    index.AggregateId));
            }
        }

        foreach (var fact in configured)
        {
            var matched = declared.FirstOrDefault(index => index.Root == fact.Root && FieldsMatch(fact.Fields, index.Fields));
            var mapped = (fact.Name is not null && conflictTokens.Contains(fact.Name))
                || (fact.Name is null
                    && fact.Fields.Count > 0
                    && (conflictTokens.Contains(string.Join(", ", fact.Fields))
                        || fact.Fields.All(field => conflictTokens.Any(token => token.Contains(field, StringComparison.OrdinalIgnoreCase)))))
                || (matched is not null && conflictTokens.Contains(matched.RefusalSegment));

            if (!mapped)
            {
                var label = fact.Name ?? string.Join(", ", fact.Fields);
                findings.Add(new Finding(
                    "conflict-map-drift",
                    $"Unique index '{label}' for aggregate '{fact.Root}' has no entry in the platform unique-constraint-to-refusal-code map.",
                    fact.File,
                    fact.Line,
                    AggregateIdOf(roots, fact.Root)));
            }
        }

        RunMigrationChecks(model, findings);
        RunOutboxHarvestChecks(model, roots, findings);
    }

    /// <summary>Reports each destructive migration operation with no linked migration record or waiver.</summary>
    /// <param name="model">The loaded project model that holds every migration record and the parsed backend trees.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void RunMigrationChecks(ProjectModel model, List<Finding> findings)
    {
        foreach (var source in ReviewSources.Trees(model))
        {
            if (!HasSegment(source.File, "Migrations"))
            {
                continue;
            }

            var stem = StemOf(source.File);
            var linked = IsMigrationLinked(model, stem)
                || MigrationFollowsIds(source.Tree.GetText().ToString()).Count > 0;

            foreach (var invocation in source.Tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = MemberNameOf(invocation);
                string? destructive = name switch
                {
                    "DropTable" => "drops a table",
                    "DropColumn" => "drops a column",
                    "AlterColumn" when IsNarrowingAlterColumn(invocation) => "narrows a column",
                    _ => null,
                };

                if (destructive is null || linked)
                {
                    continue;
                }

                var line = source.Tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1;
                findings.Add(new Finding(
                    "migration-destructive-unwaived",
                    $"Migration '{stem}' {destructive} without a linked migration record or an active waiver.",
                    source.File,
                    line,
                    null));
            }
        }

        RunSqlMigrationChecks(model, findings);
    }

    /// <summary>
    ///     Reports each destructive SQL statement in a SQL migration file under a
    ///     <c>Migrations</c> folder with no linked migration record or waiver. A SQL
    ///     comment of the form <c>-- &lt;follows&gt;migration/&lt;id&gt;&lt;/follows&gt;</c> links the
    ///     file, as a record naming its stem or a waiver does.
    /// </summary>
    /// <param name="model">The loaded project model that holds every migration record and the backend roots.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void RunSqlMigrationChecks(ProjectModel model, List<Finding> findings)
    {
        foreach (var file in SqlMigrationFilesOf(model))
        {
            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                findings.Add(new Finding(
                    "reader-missing",
                    $"SQL migration file '{file}' could not be read: {exception.Message}",
                    file,
                    1,
                    null));
                continue;
            }

            var stem = StemOf(file);
            var linked = IsMigrationLinked(model, stem) || MigrationFollowsIds(text).Count > 0;

            if (linked)
            {
                continue;
            }

            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            for (var index = 0; index < lines.Length; index++)
            {
                if (DestructiveSqlOf(lines[index]) is not { } destructive)
                {
                    continue;
                }

                findings.Add(new Finding(
                    "migration-destructive-unwaived",
                    $"Migration '{stem}' {destructive} without a linked migration record or an active waiver.",
                    file,
                    index + 1,
                    null));
            }
        }
    }

    /// <summary>Reports each event-raising aggregate with no harvesting or Platform outbox delivery registration.</summary>
    /// <param name="model">The loaded project model that holds each aggregate method, outbox decision and parsed backend tree.</param>
    /// <param name="roots">Each aggregate root class by aggregate identifier, and its record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void RunOutboxHarvestChecks(ProjectModel model, Dictionary<string, RootFact> roots, List<Finding> findings)
    {
        var byRoot = new Dictionary<string, RootFact>(StringComparer.Ordinal);
        foreach (var (id, root) in roots)
        {
            byRoot[root.Class] = new RootFact(root.Class, root.Folder, id);
        }

        var decided = new HashSet<string>(
            model.Code.OutboxDecisions.Select(decision => decision.EventType),
            StringComparer.Ordinal);

        foreach (var group in model.Code.AggregateMethods
            .Where(method => method.Events.Count > 0)
            .GroupBy(method => method.Aggregate, StringComparer.Ordinal))
        {
            if (!byRoot.TryGetValue(group.Key, out var root)
                || !model.ById.TryGetValue(root.AggregateId, out var record))
            {
                continue;
            }

            var events = group.SelectMany(method => method.Events).Distinct(StringComparer.Ordinal).ToList();
            var harvested = model.Code.StageSubscribedDomainEvents
                || events.Any(decided.Contains)
                || IsHarvestRegistered(model, group.Key);

            if (!harvested)
            {
                findings.Add(new Finding(
                    "outbox-harvest-missing",
                    $"Aggregate '{root.AggregateId}' raises domain events ({string.Join(", ", events)}) with no registration in module event harvesting or Platform outbox delivery wiring.",
                    record.File,
                    record.Line,
                    root.AggregateId));
            }
        }
    }

    /// <summary>The aggregate root each aggregate record carries in code: its class and folder, by aggregate identifier.</summary>
    /// <param name="model">The loaded project model that holds each aggregate root element and its marks.</param>
    /// <returns>The first root element per aggregate identifier, in element order.</returns>
    private static Dictionary<string, RootFact> RootsOf(ProjectModel model)
    {
        var roots = new Dictionary<string, RootFact>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements.Where(element => element.Kind == CodeKind.AggregateRoot))
        {
            string? found = null;

            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Follows
                    || !mark.RecordId.StartsWith("aggregate/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (found is not null)
                {
                    found = null;
                    break;
                }

                found = mark.RecordId;
            }

            if (found is not null)
            {
                roots.TryAdd(found, new RootFact(
                    element.Class,
                    Path.GetDirectoryName(element.File) ?? element.File,
                    found));
            }
        }

        return roots;
    }

    /// <summary>Each unique index an aggregate record declares: its name, fields, refusal segment, root class, file and line.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record.</param>
    /// <returns>The declared unique indexes, in record order.</returns>
    private static List<DeclaredIndex> DeclaredUniqueIndexes(ProjectModel model)
    {
        var declared = new List<DeclaredIndex>();

        foreach (var aggregate in model.Records.Where(record => record.Type == RecordTypes.Aggregate && !record.Derived))
        {
            foreach (var entry in aggregate.Objects("indexes"))
            {
                if (!IsUnique(entry) || Str(entry, RecordFields.Name) is not { Length: > 0 } name)
                {
                    continue;
                }

                var fields = FieldNamesOf(entry);
                if (fields.Count == 0)
                {
                    continue;
                }

                var refusal = Str(entry, RecordFields.Refusal) ?? string.Empty;
                var segment = refusal.Substring(refusal.LastIndexOf('/') + 1);
                declared.Add(new DeclaredIndex(
                    aggregate.Id,
                    RootClassOf(aggregate.Id),
                    name,
                    fields,
                    segment,
                    aggregate.File,
                    aggregate.Line));
            }
        }

        return declared;
    }

    /// <summary>Returns the root class an aggregate identifier names: its last segment in PascalCase.</summary>
    /// <param name="aggregateId">The aggregate record identifier.</param>
    /// <returns>The root class name the persistence configuration carries.</returns>
    private static string RootClassOf(string aggregateId)
    {
        var tail = aggregateId.Substring(aggregateId.LastIndexOf('/') + 1);
        return Naming.Pascal(tail);
    }

    /// <summary>Returns true when one index entry declares unique true; otherwise false.</summary>
    /// <param name="entry">The index entry under inspection.</param>
    /// <returns>True when the entry is a unique index.</returns>
    private static bool IsUnique(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(RecordFields.Unique, out var flag)
        && flag.ValueKind == JsonValueKind.True;

    /// <summary>Returns the field names one index entry declares, in order.</summary>
    /// <param name="entry">The index entry under inspection.</param>
    /// <returns>The declared field names.</returns>
    private static List<string> FieldNamesOf(JsonElement entry)
    {
        var fields = new List<string>();
        if (entry.ValueKind == JsonValueKind.Object
            && entry.TryGetProperty(RecordFields.Fields, out var array)
            && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var field in array.EnumerateArray())
            {
                if (field.ValueKind == JsonValueKind.String && field.GetString() is { Length: > 0 } name)
                {
                    fields.Add(name);
                }
            }
        }

        return fields;
    }

    /// <summary>Every unique index a persistence configuration declares in the given backend trees.</summary>
    /// <param name="roots">Each aggregate root class by aggregate identifier.</param>
    /// <param name="sources">The backend trees to scan.</param>
    /// <returns>The configured unique indexes, in file order.</returns>
    private static List<ConfiguredIndex> ConfiguredUniqueIndexes(
        Dictionary<string, RootFact> roots,
        IReadOnlyList<ReviewSources.ReviewSource> sources)
    {
        var configured = new List<ConfiguredIndex>();

        foreach (var source in sources)
        {
            if (!IsConfigurationFile(source.File))
            {
                continue;
            }

            foreach (var invocation in source.Tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = MemberNameOf(invocation);
                if (name == "HasIndex" && ChainHasCall(invocation, "IsUnique"))
                {
                    configured.Add(new ConfiguredIndex(
                        RootOf(invocation, roots),
                        DatabaseNameOf(invocation),
                        FieldTokensOf(invocation),
                        source.File,
                        source.Tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1));
                }
                else if (name == "UniqueIndex")
                {
                    configured.Add(new ConfiguredIndex(
                        RootOf(invocation, roots),
                        DatabaseNameOf(invocation),
                        FieldTokensOf(invocation),
                        source.File,
                        source.Tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1));
                }
            }
        }

        return configured;
    }

    /// <summary>Returns the string literal tokens of every file whose name or path names a conflict or constraint-refusal map.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <returns>The literal tokens the conflict map carries.</returns>
    private static HashSet<string> ConflictMapTokens(ProjectModel model)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);

        foreach (var source in ReviewSources.Trees(model))
        {
            var unified = source.File.Replace('\\', '/');
            if (!unified.Contains("Conflict", StringComparison.OrdinalIgnoreCase)
                && !unified.Contains("Constraint", StringComparison.OrdinalIgnoreCase)
                && !unified.Contains("Refusal", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var literal in source.Tree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>())
            {
                if (literal.Token.Value is string text && text.Length > 0)
                {
                    tokens.Add(text);
                }
            }
        }

        return tokens;
    }

    /// <summary>Returns true when a harvesting or outbox registration call names the aggregate root; otherwise false.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="rootClass">The aggregate root class name.</param>
    /// <returns>True when a registration invocation mentions the root.</returns>
    private static bool IsHarvestRegistered(ProjectModel model, string rootClass)
    {
        foreach (var source in ReviewSources.Trees(model))
        {
            foreach (var invocation in source.Tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = MemberNameOf(invocation);
                var harvesting = name.Contains("Harvest", StringComparison.Ordinal)
                    || name.Contains("Outbox", StringComparison.Ordinal)
                    || name.Equals("RegisterEvents", StringComparison.Ordinal)
                    || name.Equals("AddEvents", StringComparison.Ordinal);
                if (harvesting && invocation.ToString().Contains(rootClass, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the two field lists match after PascalCase normalization, in order; otherwise false.</summary>
    /// <param name="left">One field list.</param>
    /// <param name="right">The other field list.</param>
    /// <returns>True when both lists name the same fields in the same order.</returns>
    private static bool FieldsMatch(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (!string.Equals(Naming.Pascal(left[index]), Naming.Pascal(right[index]), StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when the file is a persistence configuration file: its name carries Configuration and a Persistence segment holds it outside Migrations; otherwise false.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <returns>True for configuration files.</returns>
    private static bool IsConfigurationFile(string file) =>
        file.Contains("Configuration", StringComparison.Ordinal)
        && HasSegment(file, "Persistence")
        && !HasSegment(file, "Migrations");

    /// <summary>Returns the aggregate root a configuration invocation binds: the root named by its enclosing type or by a generic argument in its chain.</summary>
    /// <param name="invocation">The index invocation under inspection.</param>
    /// <param name="roots">Each aggregate root class by aggregate identifier.</param>
    /// <returns>The root class name, or null when none binds.</returns>
    private static string? RootOf(InvocationExpressionSyntax invocation, Dictionary<string, RootFact> roots)
    {
        var typeName = string.Empty;
        for (SyntaxNode? current = invocation; current is not null; current = current.Parent)
        {
            if (current is TypeDeclarationSyntax type)
            {
                typeName = type.Identifier.ValueText;
                break;
            }
        }

        var chainText = OutermostChainOf(invocation).ToString();
        foreach (var root in roots.Values)
        {
            if (typeName.StartsWith(root.Class, StringComparison.Ordinal)
                || chainText.Contains("<" + root.Class + ">", StringComparison.Ordinal)
                || chainText.Contains("<" + root.Class + ",", StringComparison.Ordinal))
            {
                return root.Class;
            }
        }

        return null;
    }

    /// <summary>Returns the database name literal of a HasDatabaseName call in the chain, or null when the chain states none.</summary>
    /// <param name="invocation">The index invocation under inspection.</param>
    /// <returns>The stated database name, or null.</returns>
    private static string? DatabaseNameOf(InvocationExpressionSyntax invocation)
    {
        foreach (var link in ChainOf(invocation))
        {
            if (MemberNameOf(link) == "HasDatabaseName"
                && link.ArgumentList.Arguments.Count > 0
                && link.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax literal
                && literal.Token.Value is string text)
            {
                return text;
            }
        }

        return null;
    }

    /// <summary>Returns true when the fluent chain from the invocation outward calls the named member; otherwise false.</summary>
    /// <param name="invocation">The index invocation under inspection.</param>
    /// <param name="memberName">The member name to find in the chain.</param>
    /// <returns>True when the chain calls the member.</returns>
    private static bool ChainHasCall(InvocationExpressionSyntax invocation, string memberName) =>
        ChainOf(invocation).Any(link => MemberNameOf(link) == memberName);

    /// <summary>The fluent chain from one invocation outward through every linked call, nearest first.</summary>
    /// <param name="invocation">The inner invocation under inspection.</param>
    /// <returns>The chain links in outward order.</returns>
    private static List<InvocationExpressionSyntax> ChainOf(InvocationExpressionSyntax invocation)
    {
        var chain = new List<InvocationExpressionSyntax>();
        for (SyntaxNode? current = invocation; current is InvocationExpressionSyntax link; current = OuterLinkOf(link))
        {
            chain.Add(link);
        }

        return chain;
    }

    /// <summary>Returns the outermost expression of the fluent chain holding the invocation.</summary>
    /// <param name="invocation">The inner invocation under inspection.</param>
    /// <returns>The outermost chain expression.</returns>
    private static ExpressionSyntax OutermostChainOf(InvocationExpressionSyntax invocation)
    {
        ExpressionSyntax outermost = invocation;
        while (OuterLinkOf((InvocationExpressionSyntax)outermost) is { } outer)
        {
            outermost = outer;
        }

        return outermost;
    }

    /// <summary>Returns the invocation chained directly from this link, or null when the chain ends.</summary>
    /// <param name="link">One fluent call in the chain.</param>
    /// <returns>The outer invocation, or null.</returns>
    private static InvocationExpressionSyntax? OuterLinkOf(InvocationExpressionSyntax link)
    {
        if (link.Parent is MemberAccessExpressionSyntax access
            && access.Expression == link
            && access.Parent is InvocationExpressionSyntax outer)
        {
            return outer;
        }

        return null;
    }

    /// <summary>Returns the indexed field tokens of one index call: lambda member names and string literals in its arguments.</summary>
    /// <param name="invocation">The index invocation under inspection.</param>
    /// <returns>The field tokens in argument order.</returns>
    private static List<string> FieldTokensOf(InvocationExpressionSyntax invocation)
    {
        var fields = new List<string>();
        foreach (var node in invocation.ArgumentList.DescendantNodes())
        {
            switch (node)
            {
                case MemberAccessExpressionSyntax access when access.Expression is IdentifierNameSyntax:
                    if (!fields.Contains(access.Name.Identifier.ValueText))
                    {
                        fields.Add(access.Name.Identifier.ValueText);
                    }

                    break;
                case LiteralExpressionSyntax literal when literal.Token.Value is string text && text.Length > 0:
                    if (!fields.Contains(text))
                    {
                        fields.Add(text);
                    }

                    break;
            }
        }

        return fields;
    }

    /// <summary>Returns true when an AlterColumn call narrows its column type from oldType to type; otherwise false.</summary>
    /// <param name="invocation">The alter column invocation under inspection.</param>
    /// <returns>True when both type literals parse and the new type is narrower.</returns>
    private static bool IsNarrowingAlterColumn(InvocationExpressionSyntax invocation)
    {
        string? newType = null;
        string? oldType = null;

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is not LiteralExpressionSyntax literal || literal.Token.Value is not string text)
            {
                continue;
            }

            if (argument.NameColon?.Name.Identifier.ValueText == "type")
            {
                newType = text;
            }
            else if (argument.NameColon?.Name.Identifier.ValueText == "oldType")
            {
                oldType = text;
            }
        }

        return oldType is not null && newType is not null && IsNarrower(oldType, newType);
    }

    /// <summary>Returns true when the new column type is narrower than the old one: a smaller length capacity, lower numeric width, or lower decimal precision; otherwise false.</summary>
    /// <param name="oldType">The column type before the change.</param>
    /// <param name="newType">The column type after the change.</param>
    /// <returns>True when the change narrows the column.</returns>
    private static bool IsNarrower(string oldType, string newType)
    {
        var oldCapacity = CapacityOf(oldType);
        var newCapacity = CapacityOf(newType);
        if (oldCapacity is not null && newCapacity is not null)
        {
            return newCapacity.Value < oldCapacity.Value;
        }

        var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["tinyint"] = 1,
            ["smallint"] = 2,
            ["int"] = 3,
            ["bigint"] = 4,
            ["integer"] = 3,
        };

        if (ranks.TryGetValue(BaseTypeOf(oldType), out var oldRank) && ranks.TryGetValue(BaseTypeOf(newType), out var newRank))
        {
            return newRank < oldRank;
        }

        return false;
    }

    /// <summary>Returns the length capacity of a column type: the number in parentheses, or the maximum for (max); otherwise null.</summary>
    /// <param name="typeName">The column type literal.</param>
    /// <returns>The capacity, or null when the literal states none.</returns>
    private static int? CapacityOf(string typeName)
    {
        var open = typeName.IndexOf('(');
        var close = typeName.IndexOf(')');
        if (open < 0 || close <= open + 1)
        {
            return null;
        }

        var inside = typeName.Substring(open + 1, close - open - 1).Trim();
        if (inside.Equals("max", StringComparison.OrdinalIgnoreCase))
        {
            return int.MaxValue;
        }

        var number = new System.Text.StringBuilder();
        foreach (var character in inside)
        {
            if (char.IsDigit(character))
            {
                number.Append(character);
            }
            else
            {
                break;
            }
        }

        return number.Length > 0 && int.TryParse(number.ToString(), out var capacity) ? capacity : null;
    }

    /// <summary>Returns the base type name without its parenthesized capacity.</summary>
    /// <param name="typeName">The column type literal.</param>
    /// <returns>The base type name.</returns>
    private static string BaseTypeOf(string typeName)
    {
        var open = typeName.IndexOf('(');
        return (open >= 0 ? typeName.Substring(0, open) : typeName).Trim();
    }

    /// <summary>Returns true when a record or waiver names the migration stem in its raw text; otherwise false.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="stem">The migration file stem.</param>
    /// <returns>True when the migration is linked.</returns>
    private static bool IsMigrationLinked(ProjectModel model, string stem)
    {
        foreach (var record in model.Records)
        {
            var raw = record.Raw.GetRawText();
            if (raw.Contains(stem, StringComparison.Ordinal)
                || (record.Type == RecordTypes.Waiver && raw.Contains("migration-destructive-unwaived", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns the migration identifiers a SQL comment reader finds in the text:
    ///     each <c>-- &lt;follows&gt;migration/&lt;id&gt;&lt;/follows&gt;</c> comment, the opening tag
    ///     preceded only by spaces after the comment dashes. A malformed or non-migration
    ///     follows tag never counts.
    /// </summary>
    /// <param name="text">The migration file text or syntax tree text to scan.</param>
    /// <returns>The migration follows identifiers, in text order.</returns>
    private static List<string> MigrationFollowsIds(string text)
    {
        var ids = new List<string>();
        var index = 0;

        while (index < text.Length)
        {
            var open = text.IndexOf("<follows>", index, StringComparison.Ordinal);
            if (open < 0)
            {
                break;
            }

            var before = open;
            while (before > 0 && text[before - 1] == ' ')
            {
                before--;
            }

            var start = open + "<follows>".Length;
            var close = text.IndexOf("</follows>", start, StringComparison.Ordinal);
            if (close < 0)
            {
                break;
            }

            if (before >= 2 && text[before - 2] == '-' && text[before - 1] == '-')
            {
                var id = text.Substring(start, close - start).Trim();
                if (id.StartsWith("migration/", StringComparison.Ordinal) && MarkRules.AcceptsFollows(id))
                {
                    ids.Add(id);
                }
            }

            index = close + "</follows>".Length;
        }

        return ids;
    }

    /// <summary>Returns the SQL migration files under every backend root: each <c>.sql</c> file a Migrations segment holds, in path order.</summary>
    /// <param name="model">The loaded project model that holds the backend roots.</param>
    /// <returns>The SQL migration files, in ordinal path order.</returns>
    private static List<string> SqlMigrationFilesOf(ProjectModel model)
    {
        var files = new List<string>();

        foreach (var root in SourceRoots.BackendRoots(model.Config))
        {
            if (root.Length == 0 || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*.sql", SearchOption.AllDirectories))
            {
                if (HasSegment(file, "Migrations"))
                {
                    files.Add(file);
                }
            }
        }

        files.Sort(StringComparer.Ordinal);
        return files;
    }

    /// <summary>Returns the destructive change one SQL line states: a dropped table or column, or null when the line states none. A comment line states no change.</summary>
    /// <param name="line">The SQL line under inspection.</param>
    /// <returns>The destructive change in plain words, or null.</returns>
    private static string? DestructiveSqlOf(string line)
    {
        if (line.TrimStart().StartsWith("--", StringComparison.Ordinal))
        {
            return null;
        }

        var upper = line.ToUpperInvariant();
        if (upper.Contains("DROP TABLE", StringComparison.Ordinal))
        {
            return "drops a table";
        }

        return upper.Contains("DROP COLUMN", StringComparison.Ordinal) ? "drops a column" : null;
    }

    /// <summary>Returns the aggregate identifier a root class carries, or null when no record names it.</summary>
    /// <param name="roots">Each aggregate root class by aggregate identifier.</param>
    /// <param name="rootClass">The root class name.</param>
    /// <returns>The aggregate identifier, or null.</returns>
    private static string? AggregateIdOf(Dictionary<string, RootFact> roots, string? rootClass)
    {
        if (rootClass is null)
        {
            return null;
        }

        foreach (var (id, root) in roots)
        {
            if (root.Class == rootClass)
            {
                return id;
            }
        }

        return null;
    }

    /// <summary>Returns the simple name of the invoked member, or an empty string when the invocation has none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The invoked member name.</returns>
    private static string MemberNameOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };

    /// <summary>Returns true when any path segment equals the name; otherwise false.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <param name="segment">The segment name to find.</param>
    /// <returns>True when the segment is present.</returns>
    private static bool HasSegment(string file, string segment)
    {
        foreach (var part in file.Replace('\\', '/').Split('/'))
        {
            if (part.Equals(segment, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the file stem without its extension.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <returns>The stem.</returns>
    private static string StemOf(string file)
    {
        var name = file.Replace('\\', '/');
        name = name.Substring(name.LastIndexOf('/') + 1);
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name.Substring(0, dot) : name;
    }

    /// <summary>One aggregate root element: its class, folder and aggregate identifier.</summary>
    /// <param name="Class">The root type name, such as Expense.</param>
    /// <param name="Folder">The folder holding the root file.</param>
    /// <param name="AggregateId">The aggregate record identifier.</param>
    private sealed record RootFact(string Class, string Folder, string AggregateId);

    /// <summary>One declared unique index: its aggregate, root class, name, fields, refusal segment, file and line.</summary>
    /// <param name="AggregateId">The aggregate record identifier.</param>
    /// <param name="Root">The root class name the configuration carries.</param>
    /// <param name="Name">The index name as the record writes it.</param>
    /// <param name="Fields">The declared field names.</param>
    /// <param name="RefusalSegment">The last segment of the refusal identifier.</param>
    /// <param name="File">The absolute record file path.</param>
    /// <param name="Line">The 1-based record line.</param>
    private sealed record DeclaredIndex(string AggregateId, string? Root, string Name, IReadOnlyList<string> Fields, string RefusalSegment, string File, int Line);

    /// <summary>One configured unique index: its root class, database name when stated, fields, file and line.</summary>
    /// <param name="Root">The root class name, or null when the invocation binds none.</param>
    /// <param name="Name">The database name when the chain states one.</param>
    /// <param name="Fields">The field tokens the call names.</param>
    /// <param name="File">The absolute configuration file path.</param>
    /// <param name="Line">The 1-based line of the index call.</param>
    private sealed record ConfiguredIndex(string? Root, string? Name, IReadOnlyList<string> Fields, string File, int Line);
}
