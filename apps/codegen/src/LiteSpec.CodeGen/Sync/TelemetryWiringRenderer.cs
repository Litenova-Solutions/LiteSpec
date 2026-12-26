using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the record-tagged OpenTelemetry wiring of one module: per module a C# helper
///     that stamps the use case, rules, and refusal attributes onto mediation pipeline spans
///     and counters, with one entry per use case holding the rules and refusals the records
///     declare so runtime telemetry carries the record identifiers without hand-written maps.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class TelemetryWiringRenderer
{
    /// <summary>The telemetry metadata one use case carries: its record id and the rules and refusals the records state for it.</summary>
    /// <param name="UseCaseId">The use case record identifier.</param>
    /// <param name="Rules">The rule record identifiers the use case names, joined in record order.</param>
    /// <param name="Refusals">The refusal codes the use case declares or derives, joined in code order.</param>
    public sealed record UseCaseTelemetry(string UseCaseId, string Rules, string Refusals);

    /// <summary>
    ///     Collects one generated telemetry wiring file per module that declares use cases:
    ///     a static helper carrying the record-tagged attribute names and the per-use-case
    ///     rules and refusals the records state, so a module can stamp mediation spans and
    ///     counters without hand-written maps. Each wiring file lands at
    ///     <c>{Module}/Application/Telemetry/{Module}TelemetryWiring.generated.cs</c> in
    ///     namespace <c>{Module}</c>, beside the <c>{Module}UseCaseTelemetry.generated.cs</c>
    ///     file holding the standalone per-use-case record the wiring references.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated telemetry-wiring sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        var useCases = model.Records
            .Where(record => record.Type == RecordTypes.UseCase && !record.Derived && record.Module is not null)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .ToList();

        foreach (var group in useCases
            .GroupBy(record => record.Module!, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var module = group.Key;

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }
            var entries = new List<UseCaseTelemetry>();

            foreach (var useCase in group)
            {
                entries.Add(new UseCaseTelemetry(
                    useCase.Id,
                    string.Join(",", RulesOf(useCase)),
                    string.Join(",", RefusalsOf(model, useCase))));
            }

            if (entries.Count == 0)
            {
                continue;
            }

            var folder = Path.Combine(
                SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module),
                "Application",
                "Telemetry");

            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var modulePascal = SyncNaming.ModulePascal(module);

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(folder, $"{modulePascal}TelemetryWiring.generated.cs"),
                RenderDotnet(module, entries, moduleNamespace)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(folder, $"{modulePascal}UseCaseTelemetry.generated.cs"),
                RenderUseCaseTelemetryDotnet(module, moduleNamespace)));
        }
    }

    /// <summary>
    ///     Renders the standalone use-case telemetry class of one module as C#: one public
    ///     sealed class with an explicit constructor carrying the use case identifier and
    ///     the rules and refusals the records state for it, in the module namespace beside
    ///     the telemetry wiring file that references it.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderUseCaseTelemetryDotnet(string module, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            $"{name}UseCaseTelemetry",
            "The telemetry metadata one use case carries: its record id and the rules and refusals the records state for it.",
            [
                SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(module)}", "wiring"),
                "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            ],
            [
                new SyncNaming.DataClassProperty("UseCaseId", "useCaseId", "string", "The use case record identifier."),
                new SyncNaming.DataClassProperty("Rules", "rules", "string", "The rule record identifiers the use case names, joined in record order."),
                new SyncNaming.DataClassProperty("Refusals", "refusals", "string", "The refusal codes the use case declares or derives, joined in code order."),
            ]));

        var lines = new List<string>(SyncNaming.FileHeaderLines());
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders one module's record-tagged telemetry wiring as C#: a public static class
    ///     with the attribute names the mediation pipeline stamps, the per-use-case rules and
    ///     refusals the records state, and helpers that stamp an activity or a counter tag
    ///     list with the use case, its rules, and the refusal when one is named.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="useCases">The module's use cases with the rules and refusals the records state for each.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string module, IReadOnlyList<UseCaseTelemetry> useCases, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);
        var ordered = useCases.OrderBy(entry => entry.UseCaseId, StringComparer.Ordinal).ToList();
        var lines = new List<string>();
        lines.AddRange(SyncNaming.XmlDocLines(
            $"The record-tagged OpenTelemetry wiring for the {SyncNaming.EscapeXml(module)} module:\nstamps use case, rules, and refusal attributes onto mediation spans and counters.",
            ""));
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(module)}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"public static class {name}TelemetryWiring");
        lines.Add("{");
        lines.Add("    /// <summary>The activity and counter attribute that names the use case record.</summary>");
        lines.Add("    public const string UseCaseAttribute = \"litespec.use_case\";");
        lines.Add("");
        lines.Add("    /// <summary>The activity and counter attribute that names the rules the use case cites.</summary>");
        lines.Add("    public const string RulesAttribute = \"litespec.rules\";");
        lines.Add("");
        lines.Add("    /// <summary>The activity and counter attribute that names the refusal code a result carries.</summary>");
        lines.Add("    public const string RefusalAttribute = \"litespec.refusal\";");
        lines.Add("");
        lines.Add("    /// <summary>Every use case the records declare with its rules and refusals, by use case identifier.</summary>");
        lines.Add($"    public static readonly IReadOnlyDictionary<string, {name}UseCaseTelemetry> All =");
        lines.Add($"        new Dictionary<string, {name}UseCaseTelemetry>(StringComparer.Ordinal)");
        lines.Add("    {");

        foreach (var entry in ordered)
        {
            lines.AddRange(SyncNaming.WrapArguments(
                $"[\"{SyncNaming.EscapeLiteral(entry.UseCaseId)}\"] = new {name}UseCaseTelemetry(",
                [
                    $"\"{SyncNaming.EscapeLiteral(entry.UseCaseId)}\"",
                    $"\"{SyncNaming.EscapeLiteral(entry.Rules)}\"",
                    $"\"{SyncNaming.EscapeLiteral(entry.Refusals)}\"",
                ],
                "),",
                "        "));
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Returns the telemetry metadata the records state for a use case, or");
        lines.Add("    /// <see langword=\"null\"/> when the use case is unknown.</summary>");
        lines.Add("    /// <param name=\"useCaseId\">The use case record identifier.</param>");
        lines.Add("    /// <returns>The telemetry metadata, or <see langword=\"null\"/>.</returns>");
        lines.Add($"    public static {name}UseCaseTelemetry? Find(string useCaseId) =>");
        lines.Add("        All.TryGetValue(useCaseId, out var telemetry) ? telemetry : null;");
        lines.Add("");
        lines.Add("    /// <summary>Stamps the use case, rules, and refusal attributes onto a mediation activity,");
        lines.Add("    /// so the span carries the record identifiers.</summary>");
        lines.Add("    /// <param name=\"activity\">The activity to tag, or <see langword=\"null\"/> when no listener observes it.</param>");
        lines.Add("    /// <param name=\"useCaseId\">The use case record identifier.</param>");
        lines.Add("    /// <param name=\"refusal\">The refusal code the result carries, or <see langword=\"null\"/> when none applies.</param>");
        lines.Add("    /// <returns>The tagged activity, or <see langword=\"null\"/>.</returns>");
        lines.Add("    public static Activity? TagActivity(Activity? activity, string useCaseId, string? refusal = null)");
        lines.Add("    {");
        lines.Add("        if (activity is null)");
        lines.Add("        {");
        lines.Add("            return null;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        activity.SetTag(UseCaseAttribute, useCaseId);");
        lines.Add("        if (All.TryGetValue(useCaseId, out var telemetry))");
        lines.Add("        {");
        lines.Add("            if (telemetry.Rules.Length > 0)");
        lines.Add("            {");
        lines.Add("                activity.SetTag(RulesAttribute, telemetry.Rules);");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        if (!string.IsNullOrWhiteSpace(refusal))");
        lines.Add("        {");
        lines.Add("            activity.SetTag(RefusalAttribute, refusal);");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return activity;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Builds the counter tags that stamp a mediation measurement with the use case,");
        lines.Add("    /// its rules, and the refusal when one is named.</summary>");
        lines.Add("    /// <param name=\"useCaseId\">The use case record identifier.</param>");
        lines.Add("    /// <param name=\"refusal\">The refusal code the result carries, or <see langword=\"null\"/> when none applies.</param>");
        lines.Add("    /// <returns>The tag list carrying the record identifiers.</returns>");
        lines.Add("    public static TagList Tags(string useCaseId, string? refusal = null)");
        lines.Add("    {");
        lines.Add("        var tags = new TagList");
        lines.Add("        {");
        lines.Add("            { UseCaseAttribute, useCaseId },");
        lines.Add("        };");
        lines.Add("");
        lines.Add("        if (All.TryGetValue(useCaseId, out var telemetry) && telemetry.Rules.Length > 0)");
        lines.Add("        {");
        lines.Add("            tags.Add(RulesAttribute, telemetry.Rules);");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        if (!string.IsNullOrWhiteSpace(refusal))");
        lines.Add("        {");
        lines.Add("            tags.Add(RefusalAttribute, refusal);");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return tags;");
        lines.Add("    }");
        lines.Add("}");

        var usings = SyncNaming.TrimUsings(
            ["System", "System.Collections.Generic", "System.Diagnostics"],
            string.Join('\n', lines),
            @namespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.Add($"namespace {@namespace};");
        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>The rule record identifiers a use case names, in record order, from the use case and its inputs.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The distinct rule identifiers in first-seen order.</returns>
    private static List<string> RulesOf(Record useCase)
    {
        var rules = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        AddIds(rules, seen, useCase.Ids("rules"));

        if (useCase.Raw.ValueKind == System.Text.Json.JsonValueKind.Object
            && useCase.Raw.TryGetProperty(RecordFields.Inputs, out var inputs)
            && inputs.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            foreach (var input in inputs.EnumerateArray())
            {
                if (input.ValueKind != System.Text.Json.JsonValueKind.Object
                    || !input.TryGetProperty("rules", out var declared))
                {
                    continue;
                }

                if (declared.ValueKind == System.Text.Json.JsonValueKind.String
                    && declared.GetString() is { Length: > 0 } single)
                {
                    Add(rules, seen, single);
                    continue;
                }

                if (declared.ValueKind != System.Text.Json.JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var rule in declared.EnumerateArray())
                {
                    if (rule.ValueKind == System.Text.Json.JsonValueKind.String
                        && rule.GetString() is { Length: > 0 } value)
                    {
                        Add(rules, seen, value);
                    }
                }
            }
        }

        return rules;
    }

    /// <summary>The refusal codes a use case declares or derives, in code order.</summary>
    /// <param name="model">The built project model holding the derived refusals.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The distinct refusal codes in ordinal order.</returns>
    private static List<string> RefusalsOf(ProjectModel model, Record useCase)
    {
        var refusals = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        AddIds(refusals, seen, useCase.Ids("refusals"));

        if (model.DerivedRefusals.TryGetValue(useCase.Id, out var derived))
        {
            AddIds(refusals, seen, derived);
        }

        refusals.Sort(StringComparer.Ordinal);
        return refusals;
    }

    /// <summary>Adds identifiers to the list when they are new.</summary>
    /// <param name="target">The target list.</param>
    /// <param name="seen">The identifiers already added.</param>
    /// <param name="values">The identifiers to add.</param>
    private static void AddIds(List<string> target, HashSet<string> seen, IReadOnlyList<string> values)
    {
        foreach (var value in values)
        {
            Add(target, seen, value);
        }
    }

    /// <summary>Adds one identifier to the list when it is new and not empty.</summary>
    /// <param name="target">The target list.</param>
    /// <param name="seen">The identifiers already added.</param>
    /// <param name="value">The identifier to add.</param>
    private static void Add(List<string> target, HashSet<string> seen, string value)
    {
        if (value.Length > 0 && seen.Add(value))
        {
            target.Add(value);
        }
    }
}

/// <summary>The telemetry wiring part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated OpenTelemetry wiring files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectTelemetryWiring(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        TelemetryWiringRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
