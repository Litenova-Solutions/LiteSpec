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

        foreach (var domainEvent in events)
        {
            var element = MarkedEventOf(model, domainEvent);

            if (element is null)
            {
                continue;
            }

            var declared = DeclaredFields(domainEvent);
            var properties = PropertiesOf(model, element.Class);

            // Parity is judged only once the event record carries properties at all.
            // A marked shell with no property or positional parameter yet is a stub
            // the generator has not filled, not drift.
            if (properties is null || properties.Count == 0)
            {
                continue;
            }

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

    /// <summary>The marked domain event element that carries one domain-event record, or null when none does.</summary>
    /// <param name="model">The loaded project model that holds the marked code elements.</param>
    /// <param name="domainEvent">The domain-event record under test.</param>
    /// <returns>The marked element naming the record, or null when the code carries no such mark.</returns>
    private static MarkedElement? MarkedEventOf(ProjectModel model, Record domainEvent)
    {
        foreach (var element in model.Code.Elements.Where(element => element.Kind == CodeKind.DomainEvent))
        {
            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Follows
                    && mark.RecordId.Equals(domainEvent.Id, StringComparison.Ordinal))
                {
                    return element;
                }
            }
        }

        return null;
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

    /// <summary>The instance properties a marked domain event record declares across its partial parts, or null when no declaration is found.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="className">The domain event type name.</param>
    /// <returns>The property names in PascalCase, or null when the trees hold no declaration of the type.</returns>
    private static HashSet<string>? PropertiesOf(ProjectModel model, string className)
    {
        HashSet<string>? properties = null;

        foreach (var source in ReviewSources.Trees(model))
        {
            foreach (var declared in source.Tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declared.Parent is TypeDeclarationSyntax
                    || declared.Identifier.ValueText != className)
                {
                    continue;
                }

                properties ??= new HashSet<string>(StringComparer.Ordinal);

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
            }
        }

        return properties;
    }
}
