using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior
{

/// <summary>
///     The event visibility checks: each event record declares the visibility its type carries
///     (domain for a domain event, module for a module event and integration for an integration
///     event), each reaction answers an event at its own boundary, and no field of an integration
///     event or an integration-visibility event carries the domain-only money value type.
/// </summary>
/// <follows>litespec/core/automation#trigger-every-reaction-from-its-declared-events</follows>
internal static class EventVisibilityChecks
{
    /// <summary>The domain visibility: the event stays inside its publishing module.</summary>
    private const string DomainVisibility = "domain";

    /// <summary>The module visibility: the event crosses between modules of the product.</summary>
    private const string ModuleVisibility = "module";

    /// <summary>The integration visibility: the event crosses the product boundary.</summary>
    private const string IntegrationVisibility = "integration";

    /// <summary>The money value type: a domain-only value object that integration events never carry.</summary>
    private const string MoneyType = "money";

    /// <summary>Reports each event whose declared visibility contradicts its type, each reaction triggering on such an event or across a module boundary, and each money field on an integration event or an integration-visibility event.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var published in model.Records.Where(record => !record.Derived
            && ImpliedVisibility(record.Type) is not null))
        {
            var implied = ImpliedVisibility(published.Type)!;
            var declared = published.Field(RecordFields.Visibility);

            if (declared is { Length: > 0 } && declared != implied)
            {
                findings.Add(new Finding(
                    "event-visibility-mismatch",
                    $"Event '{published.Id}' of type '{published.Type}' declares visibility '{declared}'; events of that type carry visibility '{implied}'. Align the declared visibility with the event type.",
                    published.File,
                    published.Line,
                    SubjectOf(published)));
            }

            if (published.Type == RecordTypes.IntegrationEvent
                || EffectiveVisibility(published) == IntegrationVisibility)
            {
                CheckMoneyFields(published, findings);
            }
        }

        CheckReactionTriggers(model, findings);
    }

    /// <summary>The visibility an event type carries when it declares none: domain, module or integration by type, and null for a record that is no event.</summary>
    /// <param name="type">The record type to read.</param>
    /// <returns>The visibility the type implies, or null when the type is no event type.</returns>
    private static string? ImpliedVisibility(string type) => type switch
    {
        RecordTypes.DomainEvent => DomainVisibility,
        RecordTypes.ModuleEvent => ModuleVisibility,
        RecordTypes.IntegrationEvent => IntegrationVisibility,
        _ => null,
    };

    /// <summary>The visibility an event carries: its declared visibility when it states one, otherwise the visibility its type implies.</summary>
    /// <param name="published">The event record whose visibility is read.</param>
    /// <returns>The declared visibility, or the type-implied visibility when none is declared.</returns>
    private static string EffectiveVisibility(Record published) =>
        published.Field(RecordFields.Visibility) is { Length: > 0 } declared
            ? declared
            : ImpliedVisibility(published.Type) ?? "";

    /// <summary>Reports each reaction trigger whose event declares a visibility its type does not carry, and each reaction in another module that triggers on a domain-visibility event.</summary>
    /// <param name="model">The loaded project model that holds every reaction and event record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckReactionTriggers(ProjectModel model, List<Finding> findings)
    {
        foreach (var reaction in model.Records.Where(record => record.Type == RecordTypes.Reaction))
        {
            var checkedTriggers = new HashSet<string>(StringComparer.Ordinal);

            foreach (var trigger in ReactionEventTriggers(reaction).Order(StringComparer.Ordinal))
            {
                var baseId = Identifiers.BaseId(trigger);

                if (!checkedTriggers.Add(baseId)
                    || !model.ById.TryGetValue(baseId, out var resolved)
                    || ImpliedVisibility(resolved.Type) is not { } implied)
                {
                    continue;
                }

                var declared = resolved.Field(RecordFields.Visibility);
                var effective = EffectiveVisibility(resolved);
                var declarationMismatch = declared is { Length: > 0 } && declared != implied;
                var boundaryMismatch = effective == DomainVisibility && CrossesModule(reaction, resolved);

                if (!declarationMismatch && !boundaryMismatch)
                {
                    continue;
                }

                var message = declarationMismatch
                    ? $"Reaction '{reaction.Id}' triggers on event '{trigger}' of type '{resolved.Type}' which declares visibility '{declared}'; events of that type carry visibility '{implied}'. Align the declared visibility with the event type, or trigger on an event whose type matches the declared visibility."
                    : $"Reaction '{reaction.Id}' triggers on event '{trigger}' of type '{resolved.Type}' with visibility '{effective}' from another module than its own.";

                if (boundaryMismatch)
                {
                    message += " A reaction in another module cannot answer a domain-visibility event; it answers a module or integration event instead.";
                }

                findings.Add(new Finding(
                    "event-visibility-mismatch",
                    message,
                    reaction.File,
                    reaction.Line,
                    SubjectOf(reaction)));
            }
        }
    }

    /// <summary>Reports each money field of an integration event or an integration-visibility event, nested object and list item fields included.</summary>
    /// <param name="published">The integration event record whose fields are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMoneyFields(Record published, List<Finding> findings)
    {
        var moneyFields = new List<string>();

        foreach (var field in published.Objects(RecordFields.Fields))
        {
            CollectMoneyFields(field, null, moneyFields);
        }

        foreach (var fieldName in moneyFields)
        {
            findings.Add(new Finding(
                "integration-event-value-invalid",
                $"Event '{published.Id}' is an integration event or declares integration visibility, but field '{fieldName}' uses the domain-only value type 'money'. Replace it with primitive amount and currency code fields.",
                published.File,
                published.Line,
                SubjectOf(published)));
        }
    }

    /// <summary>Adds the name of each money-typed field the element holds, descending into nested fields and list items.</summary>
    /// <param name="element">The field entry to read.</param>
    /// <param name="inheritedName">The name of the field holding this entry, read when the entry states none, as a list item does.</param>
    /// <param name="found">The names of the money-typed fields found, in read order.</param>
    private static void CollectMoneyFields(JsonElement element, string? inheritedName, List<string> found)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var name = Str(element, RecordFields.Name) is { Length: > 0 } own ? own : inheritedName;

            if (string.Equals(Str(element, RecordFields.Type), MoneyType, StringComparison.OrdinalIgnoreCase))
            {
                found.Add(name ?? "unnamed field");
            }

            foreach (var property in element.EnumerateObject())
            {
                CollectMoneyFields(property.Value, name, found);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in element.EnumerateArray())
            {
                CollectMoneyFields(entry, inheritedName, found);
            }
        }
    }

    /// <summary>Whether the reaction sits in another module than the publishing event.</summary>
    /// <param name="reaction">The reaction record whose module is read.</param>
    /// <param name="published">The event record whose publishing module is read.</param>
    /// <returns>True when both modules are known and differ; otherwise false.</returns>
    private static bool CrossesModule(Record reaction, Record published)
    {
        var reactionModule = ModuleOf(reaction);
        var publishedModule = ModuleOf(published);

        return reactionModule is not null
            && publishedModule is not null
            && reactionModule != publishedModule;
    }

    /// <summary>The module a record belongs to: its folder module, or the home its identifier names for the record types whose identifier home is a module.</summary>
    /// <param name="record">The record whose module is read.</param>
    /// <returns>The module name, or null when the record holds it in neither place.</returns>
    private static string? ModuleOf(Record record)
    {
        if (record.Module is { Length: > 0 } module)
        {
            return module;
        }

        if ((record.Type is RecordTypes.ModuleEvent or RecordTypes.Reaction)
            && Identifiers.TrySplit(record.Id, out _, out var home, out _))
        {
            return home;
        }

        return null;
    }
}

}

#pragma warning disable SA1402 // The partial checker hook lives beside its check in this file.
namespace LiteSpec.Cli.Model
{

/// <summary>The event visibility part of the checker.</summary>
static partial class Checker
{
    /// <summary>Runs the event visibility checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    static partial void RunEventVisibilityChecks(ProjectModel model, List<Finding> findings) =>
        LiteSpec.Cli.Model.Checks.Behavior.EventVisibilityChecks.Run(model, findings);
}
}
#pragma warning restore SA1402
