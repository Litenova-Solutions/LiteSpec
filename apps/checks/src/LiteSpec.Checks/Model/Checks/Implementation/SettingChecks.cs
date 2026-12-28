using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>The setting-key and template-store checks: every operator setting names its configuration path, every pathed setting is bound by a marked options class spelling it, and the notification templates and the template store stay one set with every parameter used.</summary>
/// <follows>litespec/core/use-cases#name-the-configuration-key-of-every-operator-setting</follows>
/// <follows>litespec/core/use-cases#give-every-tenant-setting-a-change-use-case</follows>
/// <follows>litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element</follows>
/// <follows>litespec/core/edges#describe-every-notification-with-audience-channel-and-consent</follows>
/// <follows>litespec/core/edges#match-notification-templates-to-the-template-store</follows>
/// <follows>litespec/core/edges#use-every-declared-template-parameter</follows>
internal static class SettingChecks
{
    /// <summary>Reports setting-key-missing, setting-unimplemented, setting-key-drift, template-unimplemented, template-unrecorded, template-param-drift and notification-via-drift.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        CheckSettingKeyMissing(model, findings);
        CheckTenantSettingChange(model, findings);
        CheckSettingBound(model, findings);
        CheckTemplates(model, findings);
        CheckNotificationVia(model, findings);
    }

    /// <summary>Reports a tenant setting that no change use case changes.</summary>
    /// <param name="model">The loaded project model that holds every setting and use case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTenantSettingChange(ProjectModel model, List<Finding> findings)
    {
        var changed = model.RecordsOfType(RecordTypes.UseCase)
            .Where(record => !record.Derived
                && Identifiers.TrySplit(record.Id, out _, out _, out var name)
                && name.StartsWith("change-", StringComparison.Ordinal))
            .SelectMany(record => record.Ids(RecordFields.Reads))
            .Select(Identifiers.BaseId)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var setting in model.RecordsOfType(RecordTypes.Setting).Where(record => !record.Derived && record.Field(RecordFields.SetBy) == "tenant"))
        {
            if (!changed.Contains(setting.Id))
            {
                findings.Add(new Finding(
                    "tenant-setting-change-missing",
                    $"Setting '{setting.Id}' is set by the tenant and changed by no change use case.",
                    setting.File,
                    setting.Line,
                    SubjectOf(setting)));
            }
        }
    }

    /// <summary>Reports an operator setting naming no configuration path.</summary>
    /// <param name="model">The loaded project model that holds every setting record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSettingKeyMissing(ProjectModel model, List<Finding> findings)
    {
        foreach (var setting in model.RecordsOfType(RecordTypes.Setting))
        {
            if (setting.Field(RecordFields.SetBy) == "operator" && setting.Field(RecordFields.ConfigurationPath) is not { Length: > 0 })
            {
                findings.Add(new Finding(
                    "setting-key-missing",
                    $"Setting '{setting.Id}' is set by the operator and names no configuration path.",
                    setting.File,
                    setting.Line,
                    SubjectOf(setting)));
            }
        }
    }

    /// <summary>Reports a pathed setting no options class marks, and a marked options class not spelling its setting's configuration path.</summary>
    /// <param name="model">The loaded project model that holds every setting record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSettingBound(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: true))
        {
            return;
        }

        var pathed = new List<(Record Setting, string Path)>();

        foreach (var setting in model.RecordsOfType(RecordTypes.Setting))
        {
            if (setting.Field(RecordFields.ConfigurationPath) is { Length: > 0 } path)
            {
                pathed.Add((setting, path));
            }
        }

        if (pathed.Count == 0)
        {
            return;
        }

        var options = Readers.Settings.OptionsClassReader.Read(model);
        var marked = new HashSet<string>(StringComparer.Ordinal);

        foreach (var bound in options)
        {
            foreach (var id in bound.Settings)
            {
                marked.Add(id);
            }
        }

        foreach (var (setting, path) in pathed)
        {
            if (!marked.Contains(setting.Id) && !options.Any(bound => SpellsKey(bound, path)))
            {
                findings.Add(new Finding(
                    "setting-unimplemented",
                    $"Setting '{setting.Id}' names configuration path '{path}', which no options class binds.",
                    setting.File,
                    setting.Line,
                    SubjectOf(setting)));
            }
        }

        foreach (var bound in options)
        {
            foreach (var id in bound.Settings)
            {
                if (!model.ById.TryGetValue(id, out var setting) || setting.Type != RecordTypes.Setting)
                {
                    continue;
                }

                if (setting.Field(RecordFields.ConfigurationPath) is not { Length: > 0 } path)
                {
                    continue;
                }

                if (!SpellsKey(bound, path))
                {
                    findings.Add(new Finding(
                        "setting-key-drift",
                        $"Setting '{id}' names configuration path '{path}', which options class '{bound.Class}' does not spell with its SectionName and properties.",
                        bound.File,
                        bound.Line,
                        id));
                }
            }
        }
    }

    /// <summary>Whether the section value joined by <c>:</c> with one of the properties spells the configuration path.</summary>
    /// <param name="bound">The marked options class whose section name and properties are tested.</param>
    /// <param name="path">The configuration path the setting declares.</param>
    /// <returns>True when the section name joined with a property name spells the path exactly; otherwise false.</returns>
    private static bool SpellsKey(Readers.Settings.OptionsClass bound, string path)
    {
        if (bound.SectionName is not { Length: > 0 })
        {
            return false;
        }

        if (bound.SectionName.Equals(path, StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var property in bound.Properties)
        {
            if (string.Concat(bound.SectionName, ":", property).Equals(path, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports a declared template the store lacks, a stored key no notification declares, and a declared parameter no text uses.</summary>
    /// <param name="model">The loaded project model that holds every notification record and the template store path.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTemplates(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: true))
        {
            return;
        }

        if (model.Config.TemplateStore.Length == 0)
        {
            return;
        }

        var store = Readers.Settings.TemplateStoreReader.Read(model.Config.TemplateStore);

        if (store is null)
        {
            findings.Add(new Finding(
                "template-unimplemented",
                $"Template store '{PathText.Relative(model.Config.Root, model.Config.TemplateStore)}' names a file that does not exist.",
                model.Config.TemplateStore,
                1,
                null));
            return;
        }

        var held = new Dictionary<string, Readers.Settings.StoredTemplate>(StringComparer.Ordinal);

        foreach (var entry in store)
        {
            held.TryAdd(entry.Key, entry);
        }

        var declared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var notification in model.RecordsOfType(RecordTypes.Notification))
        {
            foreach (var key in TemplateKeys(notification))
            {
                declared.Add(key);

                if (!held.ContainsKey(key))
                {
                    findings.Add(new Finding(
                        "template-unimplemented",
                        $"Notification '{notification.Id}' declares template '{key}', which the template store lacks.",
                        notification.File,
                        notification.Line,
                        SubjectOf(notification)));
                }
            }
        }

        foreach (var entry in store)
        {
            if (!declared.Contains(entry.Key))
            {
                findings.Add(new Finding(
                    "template-unrecorded",
                    $"Template store '{PathText.Relative(model.Config.Root, model.Config.TemplateStore)}' holds '{entry.Key}', which no notification declares.",
                    model.Config.TemplateStore,
                    entry.Line,
                    null));
            }
        }

        foreach (var notification in model.RecordsOfType(RecordTypes.Notification))
        {
            CheckTemplateParams(notification, held, findings);
        }
    }

    /// <summary>The template keys a notification declares, without <c>none</c>; a <c>template: none</c> notification declares none.</summary>
    /// <param name="notification">The notification record whose declared template keys are read.</param>
    /// <returns>The declared keys in ordinal order without duplicates, or an empty list when the notification declares none.</returns>
    private static IReadOnlyList<string> TemplateKeys(Record notification)
    {
        if (notification.Field(RecordFields.Template) is not { Length: > 0 } template)
        {
            return [];
        }

        return [.. template
            .Split(',')
            .Select(key => key.Trim())
            .Where(key => key.Length > 0 && !key.StartsWith("none", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>Reports a declared parameter whose placeholder none of the notification's stored texts uses.</summary>
    /// <param name="notification">The notification record whose declared parameters are tested against its stored texts.</param>
    /// <param name="held">The stored templates by key, read from the template store.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTemplateParams(
        Record notification, Dictionary<string, Readers.Settings.StoredTemplate> held, List<Finding> findings)
    {
        var keys = TemplateKeys(notification);
        var placeholders = new HashSet<string>(StringComparer.Ordinal);
        var present = false;

        foreach (var key in keys)
        {
            if (held.TryGetValue(key, out var entry))
            {
                present = true;
                placeholders.UnionWith(entry.Placeholders);
            }
        }

        if (!present)
        {
            return;
        }

        var where = keys.Count == 1 ? $"template '{keys[0]}'" : "its templates";

        foreach (var param in notification.Strings(RecordFields.Parameters))
        {
            var pascal = Naming.Pascal(param);

            if (!placeholders.Contains(pascal))
            {
                findings.Add(new Finding(
                    "template-param-drift",
                    $"Notification '{notification.Id}' declares parameter '{param}', but {where} uses no '{{" + pascal + "}}' placeholder.",
                    notification.File,
                    notification.Line,
                    SubjectOf(notification)));
            }
        }
    }

    /// <summary>Reports a notification whose dispatch calls a port other than the port its declared <c>via</c> external system marks.</summary>
    /// <param name="model">The loaded project model that holds every notification, holder record, marked port and dispatch.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckNotificationVia(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: true))
        {
            return;
        }

        var portSystems = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var knownPorts = new HashSet<string>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements.Where(entry => entry.Kind == CodeKind.Port))
        {
            var systems = element.Marks
                .Where(mark => mark.Verb != MarkVerb.Follows
                    && mark.RecordId.StartsWith("external-system/", StringComparison.Ordinal))
                .Select(mark => mark.RecordId)
                .ToHashSet(StringComparer.Ordinal);

            if (systems.Count > 0)
            {
                knownPorts.Add(element.Class);
                portSystems[element.Class] = systems;
            }
        }

        var notifications = model.RecordsOfType(RecordTypes.Notification).ToList();

        if (notifications.Count == 0)
        {
            return;
        }

        foreach (var (holder, dispatches) in HoldersOf(model))
        {
            CheckNotificationVia(holder, dispatches, notifications, portSystems, knownPorts, findings);
        }
    }

    /// <summary>Reports each notification a holder sends through a port its <c>via</c> system does not mark.</summary>
    /// <param name="holder">The use case, reaction or job record that sends the notifications.</param>
    /// <param name="dispatches">The dispatches the holder makes in code.</param>
    /// <param name="notifications">Every notification record in the model.</param>
    /// <param name="portSystems">The external systems each marked port class delivers.</param>
    /// <param name="knownPorts">The port classes a mark ties to an external system.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckNotificationVia(
        Record holder,
        IReadOnlyList<CodeDispatch> dispatches,
        IReadOnlyList<Record> notifications,
        Dictionary<string, HashSet<string>> portSystems,
        HashSet<string> knownPorts,
        List<Finding> findings)
    {
        var sent = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var id in holder.EdgeIds(RecordFields.Sends))
        {
            if (notifications.FirstOrDefault(notification => notification.Id == id) is { } declared)
            {
                sent.TryAdd(declared.Id, declared);
            }
        }

        foreach (var dispatch in dispatches.Where(entry => entry.Verb == "sends"))
        {
            foreach (var notification in notifications.Where(entry => SendsMatches(entry, dispatch)))
            {
                sent.TryAdd(notification.Id, notification);
            }
        }

        var calls = dispatches.Where(entry => entry.Verb == "calls" && entry.Detail.Length > 0).ToList();

        if (calls.Count == 0)
        {
            return;
        }

        foreach (var notification in sent.Values.OrderBy(entry => entry.Id, StringComparer.Ordinal))
        {
            var viaIds = notification.Ids(RecordFields.Via);
            if (viaIds.Count == 0 || viaIds[0].Length == 0)
            {
                continue;
            }

            var via = viaIds[0];

            var viaPorts = knownPorts.Where(port => portSystems[port].Contains(via)).ToHashSet(StringComparer.Ordinal);

            if (calls.Any(call => viaPorts.Contains(call.Detail)))
            {
                continue;
            }

            var stem = via.Contains('/') ? via[(via.LastIndexOf('/') + 1)..] : via;
            var pascal = Naming.Pascal(stem);
            var offending = calls.FirstOrDefault(call =>
                knownPorts.Contains(call.Detail)
                || viaPorts.Count > 0
                || !call.Detail.Contains(pascal, StringComparison.OrdinalIgnoreCase));

            if (offending is not null)
            {
                findings.Add(new Finding(
                    "notification-via-drift",
                    $"Notification '{notification.Id}' declares via '{via}', but the dispatch calls '{offending.Detail}', which is not the port marked with '{via}'.",
                    offending.File,
                    offending.Line,
                    SubjectOf(notification)));
            }
        }
    }

    /// <summary>Every holder record with the dispatches its code makes: use-case handlers, reactions and jobs.</summary>
    /// <param name="model">The loaded project model that holds every holder record and dispatch.</param>
    /// <returns>Each holder record with its dispatches, in handler, reaction and job order.</returns>
    private static List<(Record Holder, IReadOnlyList<CodeDispatch> Dispatches)> HoldersOf(ProjectModel model)
    {
        var holders = new List<(Record, IReadOnlyList<CodeDispatch>)>();

        foreach (var handler in model.Code.Handlers)
        {
            if (model.ById.TryGetValue(handler.UseCaseId, out var useCase) && useCase.Type == RecordTypes.UseCase)
            {
                holders.Add((useCase, handler.Dispatches ?? []));
            }
        }

        foreach (var reaction in model.Code.Reactions)
        {
            if ((reaction.RecordId ?? reaction.UseCaseId) is { } id
                && model.ById.TryGetValue(id, out var record)
                && record.Type == RecordTypes.Reaction)
            {
                holders.Add((record, reaction.Dispatches ?? []));
            }
        }

        foreach (var job in model.Code.Jobs)
        {
            if ((job.RecordId ?? job.UseCaseId) is { } id
                && model.ById.TryGetValue(id, out var record)
                && record.Type == RecordTypes.Job)
            {
                holders.Add((record, job.Dispatches ?? []));
            }
        }

        return holders;
    }

    /// <summary>Whether a sends dispatch names the notification: a template key meets its template, and a message type meets its identifier.</summary>
    /// <param name="notification">The notification record under test.</param>
    /// <param name="dispatch">The scanned send dispatch under test.</param>
    /// <returns>True when the dispatch names the notification by template key or message type; otherwise false.</returns>
    private static bool SendsMatches(Record notification, CodeDispatch dispatch)
    {
        if (dispatch.Detail == "template")
        {
            return notification.Field(RecordFields.Template) is { } template
                && template.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                           .Contains(dispatch.Target, StringComparer.Ordinal);
        }

        var stem = dispatch.Target;

        foreach (var suffix in new[] { "IntegrationEvent", "ModuleEvent", "Notification", "Event", "Message" })
        {
            if (stem.EndsWith(suffix, StringComparison.Ordinal) && stem.Length > suffix.Length)
            {
                stem = stem[..^suffix.Length];
                break;
            }
        }

        var kebab = Naming.Kebab(stem);
        var rest = notification.Id.Contains('/') ? notification.Id[(notification.Id.IndexOf('/') + 1)..] : notification.Id;
        var normalized = rest.Replace('.', '-');
        var last = rest.Contains('.') ? rest[(rest.LastIndexOf('.') + 1)..] : rest;

        return kebab == normalized || kebab == last;
    }
}
