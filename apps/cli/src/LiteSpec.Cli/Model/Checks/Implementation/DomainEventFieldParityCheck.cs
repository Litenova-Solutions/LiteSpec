using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The domain event field parity check: the properties of a marked domain event
///     record match the fields its domain-event record declares in <c>fields</c>, one
///     positional or declared property per declared field, with no property left
///     undocumented.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#raise-immutable-domain-facts</follows>
internal static class DomainEventFieldParityCheck
{
    /// <summary>Reports domain-event-field-drift.</summary>
    /// <param name="model">The loaded project model that holds every domain-event record, each marked domain event element and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var events = model.Records
            .Where(record => record.Type == RecordTypes.DomainEvent && !record.Derived)
            .ToList();

        if (events.Count == 0)
        {
            return;
        }

        var marked = MarkedEventsOf(model);
        var propertiesByClass = PropertiesByClassOf(model, marked);

        foreach (var domainEvent in events)
        {
            if (!marked.TryGetValue(domainEvent.Id, out var element))
            {
                continue;
            }

            var declared = DeclaredFields(domainEvent);

            if (!propertiesByClass.TryGetValue(element.Class, out var properties) || properties.Count == 0)
            {
                continue;
            }

            // Parity is judged only once the event record carries properties at all.
            // A marked shell with no property or positional parameter yet is a stub
            // the generator has not filled, not drift.
            var parts = new List<string>();

            foreach (var (field, isId) in declared)
            {
                var pascal = Naming.Pascal(field);
                var matched = properties.Contains(pascal)
                    || (isId && !pascal.EndsWith("Id", StringComparison.Ordinal) && properties.Contains(pascal + "Id"));

                if (!matched)
                {
                    parts.Add($"declares field '{field}' but no property implements it");
                }
            }

            foreach (var property in properties.OrderBy(name => name, StringComparer.Ordinal))
            {
                if (property is "OccurredAt" or "EventId" or "Classification")
                {
                    continue;
                }

                var matched = declared.Any(entry =>
                {
                    var pascal = Naming.Pascal(entry.Name);
                    return pascal == property
                        || (entry.IsId && !pascal.EndsWith("Id", StringComparison.Ordinal) && pascal + "Id" == property);
                });

                if (!matched)
                {
                    parts.Add($"property '{property}' implements a field no declared field names");
                }
            }

            if (parts.Count == 0)
            {
                continue;
            }

            findings.Add(new Finding(
                "domain-event-field-drift",
                $"Domain event '{domainEvent.Id}' {string.Join("; ", parts)}.",
                domainEvent.File, domainEvent.Line, SubjectOf(domainEvent)));
        }
    }

    /// <summary>The first marked domain event element that carries each domain-event record, by record identifier.</summary>
    /// <param name="model">The loaded project model that holds the marked code elements.</param>
    /// <returns>The first element in element order carrying a non-follows mark for each record identifier.</returns>
    private static Dictionary<string, MarkedElement> MarkedEventsOf(ProjectModel model)
    {
        var marked = new Dictionary<string, MarkedElement>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements)
        {
            if (element.Kind != CodeKind.DomainEvent)
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Follows)
                {
                    marked.TryAdd(mark.RecordId, element);
                }
            }
        }

        return marked;
    }

    /// <summary>The fields a domain-event record declares, each as written with whether it is an identifier, in declaration order.</summary>
    /// <param name="domainEvent">The domain-event record whose fields array is read.</param>
    /// <returns>Each declared field name and identifier flag once, in declaration order.</returns>
    private static List<(string Name, bool IsId)> DeclaredFields(Record domainEvent)
    {
        var declared = new List<(string Name, bool IsId)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in domainEvent.Objects(RecordFields.Fields))
        {
            if (Str(entry, RecordFields.Name) is { Length: > 0 } written
                && seen.Add(written))
            {
                var isId = entry.TryGetProperty(RecordFields.Identifies, out _)
                    || string.Equals(Str(entry, RecordFields.Type), "id", StringComparison.Ordinal);
                declared.Add((written, isId));
            }
        }

        return declared;
    }

    /// <summary>The instance properties each marked domain event type declares across its partial parts, by type name.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="marked">The marked domain event elements, whose type names bound the index.</param>
    /// <returns>Each indexed type name mapped to its property names in PascalCase, present only when a declaration of the type exists.</returns>
    private static Dictionary<string, HashSet<string>> PropertiesByClassOf(
        ProjectModel model, Dictionary<string, MarkedElement> marked)
    {
        var byClass = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var classNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var element in marked.Values)
        {
            classNames.Add(element.Class);
        }

        if (classNames.Count == 0)
        {
            return byClass;
        }

        foreach (var source in ReviewSources.Trees(model))
        {
            if (source.Tree.GetRoot() is CompilationUnitSyntax root)
            {
                CollectProperties(root.Members, classNames, byClass);
            }
        }

        return byClass;
    }

    /// <summary>Collects the properties of the indexed type declarations among one member list, descending through namespaces.</summary>
    /// <param name="members">The members to read.</param>
    /// <param name="classNames">The type names being indexed.</param>
    /// <param name="byClass">The properties collected so far, by type name.</param>
    private static void CollectProperties(
        SyntaxList<MemberDeclarationSyntax> members,
        HashSet<string> classNames,
        Dictionary<string, HashSet<string>> byClass)
    {
        foreach (var member in members)
        {
            switch (member)
            {
                case BaseNamespaceDeclarationSyntax space:
                    CollectProperties(space.Members, classNames, byClass);
                    break;
                case TypeDeclarationSyntax declared
                    when classNames.Contains(declared.Identifier.ValueText):
                    if (!byClass.TryGetValue(declared.Identifier.ValueText, out var properties))
                    {
                        properties = new HashSet<string>(StringComparer.Ordinal);
                        byClass[declared.Identifier.ValueText] = properties;
                    }

                    if (declared is RecordDeclarationSyntax record && record.ParameterList is not null)
                    {
                        foreach (var parameter in record.ParameterList.Parameters)
                        {
                            properties.Add(parameter.Identifier.ValueText);
                        }
                    }

                    foreach (var property in declared.Members.OfType<PropertyDeclarationSyntax>())
                    {
                        if (!property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
                        {
                            properties.Add(property.Identifier.ValueText);
                        }
                    }

                    break;
            }
        }
    }
}
