using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Design;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Rules;
using LiteSpec.Cli.Ui;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     The eight MCP tools the serve session exposes: the task packet, the open
///     findings, the record impact, the use-case verify slice, the conflict-free
///     wave plan, the cross-layer trace, the screen gap fix packet, and the design
///     review. Every tool reads the warm model, so it answers from cache when
///     nothing changed.
/// </summary>
/// <follows>litespec/core/agent#select-task-context</follows>
static partial class ServeTools
{
    /// <summary>The most characters one task packet carries: 40,000 characters, about 10,000 tokens. A screen packet that holds the judgment provisions and the record fields runs to about 20,000.</summary>
    public const int PacketCap = 40000;

    /// <summary>The most characters one check, impact or verify slice output carries: 40,000 characters.</summary>
    public const int OutputCap = 40000;

    /// <summary>The task packet tool name.</summary>
    public const string TaskPacketName = "litespec_task_packet";

    /// <summary>The open findings tool name.</summary>
    public const string CheckName = "litespec_check";

    /// <summary>The record impact tool name.</summary>
    public const string ImpactName = "litespec_impact";

    /// <summary>The use-case verify slice tool name.</summary>
    public const string VerifySliceName = "litespec_verify_slice";

    /// <summary>The wave-planning tool name.</summary>
    public const string PlanWavesName = "litespec_plan_waves";

    /// <summary>The cross-layer trace tool name.</summary>
    public const string TraceName = "litespec_trace";

    /// <summary>The screen gaps fix-packet tool name.</summary>
    public const string ScreenGapsName = "litespec_screen_gaps";

    /// <summary>The design review tool name.</summary>
    public const string DesignReviewName = "litespec_design_review";

    /// <summary>The tool descriptors in tools/list order, each with its name, description and input schema.</summary>
    /// <returns>The MCP tool objects.</returns>
    internal static JsonArray Descriptors() => new(
        Descriptor(
            TaskPacketName,
            "The record or records the target file path or record id implements, with upstream intent, owned implementation and test files, fields, judgment provisions, and neighbouring files. Checked provisions are left to the checks.",
            new JsonObject
            {
                ["target"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "A file path under the consumer root or a record id.",
                },
                ["format"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("text", "json"),
                    ["description"] = "Output format: text or json. Defaults to text.",
                },
            },
            ["target"]),
        Descriptor(
            CheckName,
            "The open findings for the given paths, or for every path when paths is omitted, from the warm model.",
            new JsonObject
            {
                ["paths"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "The file or folder paths to keep; every path when omitted.",
                },
            },
            []),
        Descriptor(
            ImpactName,
            "The records, code and tests linked to the record in both directions.",
            new JsonObject
            {
                ["record_id"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The record id to report the links of.",
                },
            },
            ["record_id"]),
        Descriptor(
            VerifySliceName,
            "The use case's open findings, its scenarios with proof state, its code and test files, and optional live sync-drift and probe execution.",
            new JsonObject
            {
                ["use_case_id"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The use-case record id to verify.",
                },
                ["execute"] = new JsonObject
                {
                    ["type"] = "boolean",
                    ["description"] = "Run live sync-drift checks and targeted verify probes for the slice when true. Defaults to false.",
                },
            },
            ["use_case_id"]),
        Descriptor(
            PlanWavesName,
            "The conflict-free parallel slices, dependency waves, exclusive path globs, and frozen shared paths computed from the warm project model, optionally filtered to slices transitively impacted by a git diff.",
            new JsonObject
            {
                ["diff"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "Optional git base revision; filters waves to slices transitively impacted by changed records.",
                },
                ["format"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("json", "text"),
                    ["description"] = "Output format: json or text. Defaults to json.",
                },
            },
            []),
        Descriptor(
            TraceName,
            "Shortest cross-layer paths from a record across records, code, OpenAPI contracts, screens, and tests, with optional depth, facet, and proof-plane filters.",
            new JsonObject
            {
                ["record_id"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The starting record id to trace across layers.",
                },
                ["depth"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "Maximum cross-layer hop depth. Defaults to 4.",
                },
                ["facet"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "Optional implements facet filter (for example query, mutation, form, route, translation).",
                },
                ["plane"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("domain", "integration", "http", "live"),
                    ["description"] = "Optional proves proof-plane filter: domain, integration, http, or live.",
                },
                ["format"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("text", "json"),
                    ["description"] = "Output format: text or json. Defaults to text.",
                },
            },
            ["record_id"]),
        Descriptor(
            ScreenGapsName,
            "Structured file+line fix packet for a screen record across query calls, mutation calls, permission gates, refusal cases, cache invalidations, and route prefetches.",
            new JsonObject
            {
                ["screen_id"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The screen record id or route to inspect.",
                },
                ["format"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("text", "json"),
                    ["description"] = "Output format: text or json. Defaults to text.",
                },
            },
            ["screen_id"]),
        Descriptor(
            DesignReviewName,
            "The pre-code design review of the warm model: specification-smell findings, split-candidate recommendations, and the projected sync readiness of the configured sync targets, as structured JSON.",
            new JsonObject
            {
                ["strict"] = new JsonObject
                {
                    ["type"] = "boolean",
                    ["description"] = "Promote review-level smells to blocking findings when true. Defaults to false.",
                },
            },
            []));

    /// <summary>Caps a packet at <see cref="PacketCap"/> characters, stating the cut.</summary>
    /// <param name="text">The packet text.</param>
    /// <returns>The text unchanged when it fits, else the head with the cut stated.</returns>
    internal static string Cap(string text)
    {
        if (text.Length <= PacketCap)
        {
            return text;
        }

        // The note counts toward the cap, so a capped packet never exceeds it.
        var reserve = $"\n[cut: showing {PacketCap} of {text.Length} characters]".Length;
        var kept = PacketCap - reserve;
        return text[..kept] + $"\n[cut: showing {kept} of {text.Length} characters]";
    }

    /// <summary>Caps item lines at <see cref="OutputCap"/> characters, stating how many items the cut hides.</summary>
    /// <param name="lines">The output lines, one item per line.</param>
    /// <returns>The lines unchanged when they fit, else the longest fitting head with the hidden item count stated.</returns>
    internal static string CapItems(IReadOnlyList<string> lines) => CapItems(lines, OutputCap);

    /// <summary>Caps item lines at the stated character cap, stating how many items the cut hides.</summary>
    /// <param name="lines">The output lines, one item per line.</param>
    /// <param name="cap">The most characters the capped text carries, footer included.</param>
    /// <returns>The lines unchanged when they fit, else the longest fitting head with the hidden item count stated.</returns>
    internal static string CapItems(IReadOnlyList<string> lines, int cap)
    {
        var builder = new StringBuilder();

        foreach (var line in lines)
        {
            builder.AppendLine(line);
        }

        var text = builder.ToString();

        if (text.Length <= cap)
        {
            return text;
        }

        var newline = Environment.NewLine.Length;
        var prefix = new int[lines.Count + 1];

        for (var index = 0; index < lines.Count; index++)
        {
            prefix[index + 1] = prefix[index] + lines[index].Length + newline;
        }

        for (var kept = lines.Count - 1; kept >= 0; kept--)
        {
            var hidden = lines.Count - kept;
            var footer = $"[cut: {hidden} of {lines.Count} items not shown]";
            var total = kept == 0 ? footer.Length : prefix[kept] + footer.Length;

            if (total <= cap)
            {
                return kept == 0 ? footer : text[..prefix[kept]] + footer;
            }
        }

        var only = $"[cut: {lines.Count} of {lines.Count} items not shown]";
        return only.Length <= cap ? only : only[..cap];
    }

    /// <summary>Calls one tool against the warm model and projects the MCP result object.</summary>
    /// <param name="state">The warm model the tool answers from.</param>
    /// <param name="name">The tool name.</param>
    /// <param name="args">The tool arguments, or null when the call names none.</param>
    /// <returns>The MCP result object, or null when the name is no tool.</returns>
    internal static JsonObject? Call(ServeModel state, string? name, JsonObject? args)
    {
        state.EnsureFresh();

        if (state.ReloadError.Length > 0)
        {
            return ErrorResult($"Reload failed: {state.ReloadError}");
        }

        var (text, isError) = name switch
        {
            TaskPacketName => TaskPacketText(state, Required(args, "target"), OptionalString(args, "format", "text")),
            CheckName => CheckText(state, Paths(args)),
            ImpactName => ImpactText(state, Required(args, "record_id")),
            VerifySliceName => VerifySliceText(state, Required(args, "use_case_id"), OptionalBool(args, "execute", false)),
            PlanWavesName => PlanWavesText(state, OptionalString(args, "format", "json"), OptionalNullableString(args, "diff")),
            TraceName => TraceText(state, Required(args, "record_id"), OptionalInt(args, "depth"), OptionalNullableString(args, "facet"), OptionalNullableString(args, "plane"), OptionalString(args, "format", "text")),
            ScreenGapsName => ScreenGapsText(state, Required(args, "screen_id"), OptionalString(args, "format", "text")),
            DesignReviewName => DesignReviewText(state, OptionalBool(args, "strict", false)),
            _ => (null as string, false),
        };

        if (text is null)
        {
            return null;
        }

        var result = new JsonObject
        {
            ["content"] = new JsonArray((JsonNode)new JsonObject { ["type"] = "text", ["text"] = text }),
        };

        if (isError)
        {
            result["isError"] = true;
        }

        return result;
    }

    /// <summary>One MCP tool result that carries only an error text, flagged as an error.</summary>
    /// <param name="text">The error text.</param>
    /// <returns>The MCP result object with the error flag set.</returns>
    static JsonObject ErrorResult(string text) => new()
    {
        ["content"] = new JsonArray((JsonNode)new JsonObject { ["type"] = "text", ["text"] = text }),
        ["isError"] = true,
    };

    /// <summary>One tool descriptor: its name, description and object input schema.</summary>
    /// <param name="name">The tool name.</param>
    /// <param name="description">The one-line tool description.</param>
    /// <param name="properties">The input schema properties.</param>
    /// <param name="required">The required property names.</param>
    /// <returns>The MCP tool object.</returns>
    static JsonObject Descriptor(string name, string description, JsonObject properties, IReadOnlyList<string> required) => new()
    {
        ["name"] = name,
        ["description"] = description,
        ["inputSchema"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = CliJson.Strings(required),
            ["additionalProperties"] = false,
        },
    };

    /// <summary>The required string argument, or empty when the call names none.</summary>
    /// <param name="args">The tool arguments, or null.</param>
    /// <param name="field">The argument field name.</param>
    /// <returns>The argument value, or empty.</returns>
    static string Required(JsonObject? args, string field) =>
        args is not null && JsonValues.AsString(args[field]) is { Length: > 0 } value ? value : "";

    /// <summary>The optional string argument, or the fallback when omitted or empty.</summary>
    /// <param name="args">The tool arguments, or null.</param>
    /// <param name="field">The argument field name.</param>
    /// <param name="fallback">The default value when absent.</param>
    /// <returns>The argument value or fallback.</returns>
    static string OptionalString(JsonObject? args, string field, string fallback) =>
        args is not null && JsonValues.AsString(args[field]) is { Length: > 0 } value ? value : fallback;

    /// <summary>The optional string argument, or null when omitted or empty.</summary>
    /// <param name="args">The tool arguments, or null.</param>
    /// <param name="field">The argument field name.</param>
    /// <returns>The trimmed string value, or null.</returns>
    static string? OptionalNullableString(JsonObject? args, string field) =>
        args is not null && JsonValues.AsString(args[field]) is { Length: > 0 } value ? value : null;

    /// <summary>The optional integer argument, or null when omitted or not an integer.</summary>
    /// <param name="args">The tool arguments, or null.</param>
    /// <param name="field">The argument field name.</param>
    /// <returns>The integer value, or null.</returns>
    static int? OptionalInt(JsonObject? args, string field)
    {
        if (args is null || args[field] is not JsonValue value)
        {
            return null;
        }

        if (value.TryGetValue<int>(out var number))
        {
            return number;
        }

        if (value.TryGetValue<long>(out var wide) && wide is >= int.MinValue and <= int.MaxValue)
        {
            return (int)wide;
        }

        return null;
    }

    /// <summary>The optional boolean argument, or the fallback when omitted or not a boolean.</summary>
    /// <param name="args">The tool arguments, or null.</param>
    /// <param name="field">The argument field name.</param>
    /// <param name="fallback">The default value when absent.</param>
    /// <returns>The argument value or fallback.</returns>
    static bool OptionalBool(JsonObject? args, string field, bool fallback) =>
        args is not null && args[field] is JsonValue value && value.TryGetValue<bool>(out var flag) ? flag : fallback;

    /// <summary>The path list argument, or empty when the call names none.</summary>
    /// <param name="args">The tool arguments, or null.</param>
    /// <returns>The path entries in order.</returns>
    static IReadOnlyList<string> Paths(JsonObject? args)
    {
        if (args?["paths"] is not JsonArray array)
        {
            return [];
        }

        return [.. array.Select(JsonValues.AsString).OfType<string>().Where(path => path.Length > 0)];
    }

    /// <summary>The task packet text for a file path or record id target.</summary>
    /// <param name="state">The warm model the packet reads.</param>
    /// <param name="target">The file path or record id.</param>
    /// <returns>The packet text and whether the target named nothing.</returns>
    internal static (string Text, bool IsError) TaskPacketText(ServeModel state, string target) =>
        TaskPacketText(state, target, "text");

    /// <summary>The task packet text or JSON payload for a file path or record id target.</summary>
    /// <param name="state">The warm model the packet reads.</param>
    /// <param name="target">The file path or record id.</param>
    /// <param name="format">The output format: text or json.</param>
    /// <returns>The packet text and whether the target named nothing.</returns>
    internal static (string Text, bool IsError) TaskPacketText(ServeModel state, string target, string format)
    {
        var normalized = format.Trim().ToLowerInvariant();

        if (normalized.Length == 0)
        {
            normalized = "text";
        }

        if (normalized is not ("text" or "json"))
        {
            return ($"Unknown format '{format}': {TaskPacketName} supports text and json.", true);
        }

        if (target.Length == 0)
        {
            return ($"No target: {TaskPacketName} needs a file path or record id.", true);
        }

        var model = state.Model;
        var screen = ScreenPacket.TryResolve(model, state.Config, target);
        var records = screen is not null ? new List<Record> { screen } : RecordsFor(model, state.Config, target);

        if (records.Count == 0 && !IsFolder(state.Config, target))
        {
            return ($"No record or implements link names target '{target}'.", true);
        }

        var lines = new StringBuilder();
        lines.AppendLine($"Task packet for {target}");

        if (screen is not null)
        {
            foreach (var line in RulesScreenCard.DescribeRaw(state.Config, screen.Id, PathText.Relative(state.Config.Root, screen.File), screen.Raw))
            {
                lines.AppendLine(line);
            }

            var archetype = ArchetypeOf(screen);
            if (!PageTemplates.TryTemplateOf(archetype, out var template, out var templateError))
            {
                return (templateError!, true);
            }

            lines.AppendLine($"Page template: {template!.Component} ({template.Item}).");

            if (!PageTemplates.TryAllowedItems(archetype, out var items, out var itemsError))
            {
                return (itemsError!, true);
            }

            lines.AppendLine($"UI Registry items for archetype {archetype} ({items.Count}):");

            foreach (var item in items)
            {
                lines.AppendLine($"- {item.Name}: regions {item.Regions}. {item.WhenToUse}");
            }
        }
        else
        {
            lines.AppendLine($"Records ({records.Count}):");

            foreach (var record in records)
            {
                lines.AppendLine($"- {record.Id} ({record.Type}): {record.Title}");
                lines.AppendLine($"  file: {PathText.Relative(state.Config.Root, record.File)}");
            }
        }

        // The short sections come first and the full record fields last, so the cap trims the bulkiest part.
        var neighbours = Neighbours(state.Config, records, target);
        lines.AppendLine($"Neighbours ({neighbours.Count}):");

        foreach (var neighbour in neighbours)
        {
            lines.AppendLine($"- {neighbour}");
        }

        var matches = JudgmentFor(state, target);
        var judgment = matches.Where(match => !match.IsChecked).ToList();
        var checkedCount = matches.Count - judgment.Count;

        lines.AppendLine($"Judgment provisions ({judgment.Count}; {checkedCount} checked provisions are left to model check):");

        foreach (var match in judgment)
        {
            lines.AppendLine($"- {match.Entry.Id}: {match.Statement} [{string.Join("; ", match.Reasons)}]");
        }

        string? jsonOverride = null;
        AppendSwarmPacketContext(state, records, target, normalized, lines, ref jsonOverride);

        if (jsonOverride is not null)
        {
            // The JSON packet renders inside the cap by dropping sections, never by
            // slicing the serialized text, so it stays valid JSON as returned.
            return (jsonOverride, false);
        }

        lines.AppendLine("Record fields:");

        foreach (var record in records)
        {
            lines.AppendLine($"- {record.Id}:");
            lines.AppendLine(JsonValues.Text(JsonNode.Parse(record.Raw.GetRawText())));
        }

        return (Cap(lines.ToString()), false);
    }

    /// <summary>The archetype a screen declares; a screen that states none is custom, as the scaffold reads it.</summary>
    /// <param name="screen">The screen record.</param>
    /// <returns>The declared archetype, or custom.</returns>
    static string ArchetypeOf(Record screen) =>
        PageTemplates.ArchetypeOf(screen.Raw.TryGetProperty("archetype", out var node) && node.ValueKind == JsonValueKind.String ? node.GetString() : null);

    /// <summary>The open findings text for the paths, or for every path when none are named.</summary>
    /// <param name="state">The warm model the findings are read from.</param>
    /// <param name="paths">The file or folder paths to keep, or empty for every path.</param>
    /// <returns>The findings text, never an error: an empty filter reads as every path.</returns>
    internal static (string Text, bool IsError) CheckText(ServeModel state, IReadOnlyList<string> paths)
    {
        var absolute = AbsolutePaths(state.Config, paths);
        var findings = state.Findings
            .Where(finding => absolute.Count == 0 || absolute.Any(root => Under(root, finding.Path)))
            .ToList();

        var lines = new List<string> { $"{findings.Count} open findings" };

        foreach (var finding in findings)
        {
            lines.Add($"{PathText.Relative(state.Config.Root, finding.Path)}:{finding.Line} [{finding.Code}] {finding.Message}");
        }

        return (CapItems(lines), false);
    }

    /// <summary>The impact text for a record: its links, code and tests in both directions.</summary>
    /// <param name="state">The warm model the links are read from.</param>
    /// <param name="recordId">The record id.</param>
    /// <returns>The impact text and whether the id names no record.</returns>
    internal static (string Text, bool IsError) ImpactText(ServeModel state, string recordId)
    {
        var model = state.Model;

        if (recordId.Length == 0 || !model.ById.TryGetValue(recordId, out var record))
        {
            return ($"No record with id '{recordId}'.", true);
        }

        var lines = new List<string>();
        lines.Add($"Impact for {recordId} ({record.Type}): {record.Title}");
        lines.Add($"file: {PathText.Relative(state.Config.Root, record.File)}");
        lines.Add("Outgoing links:");

        foreach (var (field, targets) in ModelLinks.ResolvedLinks(model, record).OrderBy(link => link.Key, StringComparer.Ordinal))
        {
            lines.Add($"- {field}: {string.Join(", ", targets.OrderBy(target => target, StringComparer.Ordinal))}");
        }

        lines.Add("Incoming links:");

        foreach (var (id, fields) in Incoming(model, recordId).OrderBy(link => link.Id, StringComparer.Ordinal))
        {
            lines.Add($"- {id}: {string.Join(", ", fields.OrderBy(field => field, StringComparer.Ordinal))}");
        }

        lines.Add("Code:");

        foreach (var link in model.Implements.Where(link => link.To == recordId).DistinctBy(link => link.Path + "\0" + (link.Facet ?? ""), StringComparer.Ordinal).OrderBy(link => link.Path, StringComparer.Ordinal).ThenBy(link => link.Facet ?? "", StringComparer.Ordinal))
        {
            lines.Add(link.Facet is null ? $"- {link.Path}" : $"- {link.Path} #{link.Facet}");
        }

        foreach (var follow in model.Follows.Where(link => link.To == recordId).OrderBy(link => link.Path, StringComparer.Ordinal))
        {
            lines.Add($"- {follow.Path} follows ({follow.Kind})");
        }

        lines.Add("Tests:");

        foreach (var link in model.Proves.Where(link => link.Claim == recordId).OrderBy(link => link.Scenario, StringComparer.Ordinal))
        {
            lines.Add($"- {link.Scenario}: confirmed {YesNo(link.Confirmed)}, {PassingText(link.Passing)}");
        }

        lines.Add("Screens:");

        foreach (var screen in model.Calls.Where(link => link.To == recordId).Select(link => link.Screen).Distinct(StringComparer.Ordinal).OrderBy(screen => screen, StringComparer.Ordinal))
        {
            lines.Add($"- {screen}");
        }

        return (CapItems(lines), false);
    }

    /// <summary>The verify slice text for a use case: its findings, scenarios with proof, code and tests.</summary>
    /// <param name="state">The warm model the slice reads.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <returns>The slice text and whether the id names no use case.</returns>
    internal static (string Text, bool IsError) VerifySliceText(ServeModel state, string useCaseId) =>
        VerifySliceText(state, useCaseId, false);

    /// <summary>The verify slice text for a use case: its findings, scenarios with proof, code, tests, and optional live execution.</summary>
    /// <param name="state">The warm model the slice reads.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="execute">Whether to run live sync-drift checks and targeted verify probes for the slice.</param>
    /// <returns>The slice text and whether the id names no use case or execution failed.</returns>
    internal static (string Text, bool IsError) VerifySliceText(ServeModel state, string useCaseId, bool execute)
    {
        var model = state.Model;

        if (useCaseId.Length == 0 || !model.ById.TryGetValue(useCaseId, out var record))
        {
            return ($"No record with id '{useCaseId}'.", true);
        }

        if (!record.Type.Equals(RecordTypes.UseCase, StringComparison.Ordinal))
        {
            return ($"Record '{useCaseId}' is not a use case.", true);
        }

        var lines = new List<string>();
        lines.Add($"Verify slice for {useCaseId}: {record.Title}");

        if (model.Completion.TryGetValue(useCaseId, out var completion))
        {
            lines.Add($"completion: stage {completion.Stage}, proof {completion.Proof}");
        }

        var findings = state.Findings
            .Where(finding => useCaseId.Equals(finding.Subject, StringComparison.Ordinal)
                || string.Equals(finding.Path, record.File, StringComparison.OrdinalIgnoreCase))
            .ToList();

        lines.Add($"Findings ({findings.Count}):");

        foreach (var finding in findings)
        {
            lines.Add($"- {PathText.Relative(state.Config.Root, finding.Path)}:{finding.Line} [{finding.Code}] {finding.Message}");
        }

        var scenarios = ScenarioEntries(record);

        lines.Add($"Scenarios ({scenarios.Count}):");

        foreach (var (id, title, result) in scenarios)
        {
            var proof = model.ProofStatuses.TryGetValue(id, out var status)
                ? $"proof {status.Status}"
                    + (status.StaleReason is { Length: > 0 } reason ? $", stale: {reason}" : "")
                : "no passing run";
            lines.Add($"- {id}: {title} (result {result}; {proof})");
        }

        var scenarioIds = scenarios.Select(scenario => scenario.Id).ToHashSet(StringComparer.Ordinal);

        lines.Add("Code files:");

        foreach (var link in model.Implements.Where(link => link.To == useCaseId).DistinctBy(link => link.Path + "\0" + (link.Facet ?? ""), StringComparer.Ordinal).OrderBy(link => link.Path, StringComparer.Ordinal).ThenBy(link => link.Facet ?? "", StringComparer.Ordinal))
        {
            lines.Add(link.Facet is null ? $"- {link.Path}" : $"- {link.Path} #{link.Facet}");
        }

        lines.Add("Test files:");

        foreach (var test in model.Proves
            .Where(link => link.Claim == useCaseId || scenarioIds.Contains(link.Claim))
            .Select(link => link.Scenario)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(test => test, StringComparer.Ordinal))
        {
            lines.Add($"- {test}");
        }

        var execError = false;
        AppendVerifySliceExecution(state, useCaseId, execute, lines, ref execError);

        return (CapItems(lines), execError);
    }

    /// <summary>The conflict-free wave plan text or JSON for the warm project model.</summary>
    /// <param name="state">The warm model the wave plan reads.</param>
    /// <param name="format">The output format: json or text.</param>
    /// <returns>The rendered wave plan and whether rendering failed.</returns>
    internal static (string Text, bool IsError) PlanWavesText(ServeModel state, string format) =>
        PlanWavesText(state, format, diff: null);

    /// <summary>The conflict-free wave plan text or JSON for the warm project model, optionally scoped to a git diff.</summary>
    /// <param name="state">The warm model the wave plan reads.</param>
    /// <param name="format">The output format: json or text.</param>
    /// <param name="diff">Optional git base revision for transitive impact filtering.</param>
    /// <returns>The rendered wave plan and whether rendering failed.</returns>
    internal static (string Text, bool IsError) PlanWavesText(ServeModel state, string format, string? diff)
    {
        string? text = null;
        var isError = false;
        CollectPlanWavesText(state, format, diff, ref text, ref isError);

        if (text is null)
        {
            return ("Plan waves tool is not linked.", true);
        }

        return format.Trim().Equals("json", StringComparison.OrdinalIgnoreCase)
            ? (text, isError)
            : (Cap(text), isError);
    }

    /// <summary>Shortest cross-layer paths from a record across records, code, OpenAPI, screens, and tests.</summary>
    /// <param name="state">The warm model.</param>
    /// <param name="recordId">The starting record id.</param>
    /// <param name="depth">Optional max BFS depth.</param>
    /// <param name="facet">Optional implements facet filter.</param>
    /// <param name="plane">Optional proves proof-plane filter.</param>
    /// <param name="format">Output format: text or json.</param>
    /// <returns>The rendered trace and whether the request failed validation.</returns>
    internal static (string Text, bool IsError) TraceText(
        ServeModel state,
        string recordId,
        int? depth = null,
        string? facet = null,
        string? plane = null,
        string format = "text") =>
        ServeTraceTools.TraceText(state, recordId, depth, facet, plane, format);

    /// <summary>Structured file+line fix packet for a screen record across queries, mutations, permissions, refusals, invalidations, and prefetches.</summary>
    /// <param name="state">The warm model.</param>
    /// <param name="screenId">The screen record id or route.</param>
    /// <param name="format">Output format: text or json.</param>
    /// <returns>The rendered gap report and whether the request failed validation.</returns>
    internal static (string Text, bool IsError) ScreenGapsText(
        ServeModel state,
        string screenId,
        string format = "text") =>
        ServeScreenGapTools.ScreenGapsText(state, screenId, format);

    /// <summary>The pre-code design review of the warm model as structured JSON.</summary>
    /// <param name="state">The warm model the review reads.</param>
    /// <param name="strict">Whether review-level smells block as level G findings.</param>
    /// <returns>The review JSON with findings, split candidates and projected sync readiness, and whether the request failed.</returns>
    internal static (string Text, bool IsError) DesignReviewText(ServeModel state, bool strict = false)
    {
        var result = DesignChecks.Run(state.Model, new DesignChecks.Options(Strict: strict));
        return (CliJson.Serialize(DesignChecks.ToJson(result)), false);
    }

    /// <summary>Collects the rendered <c>litespec_plan_waves</c> output when linked.</summary>
    /// <param name="state">The warm model the wave plan reads.</param>
    /// <param name="format">The requested output format: json or text.</param>
    /// <param name="diff">Optional git base revision for transitive impact filtering.</param>
    /// <param name="text">The output text populated by the linked implementation.</param>
    /// <param name="isError">Whether the call failed.</param>
    static partial void CollectPlanWavesText(ServeModel state, string format, string? diff, ref string? text, ref bool isError);

    /// <summary>Appends upstream intent, owned implementation and test files, and optional JSON packet serialization when linked.</summary>
    /// <param name="state">The warm model the packet reads.</param>
    /// <param name="records">The resolved target records.</param>
    /// <param name="target">The requested file path or record id.</param>
    /// <param name="format">The requested output format: text or json.</param>
    /// <param name="lines">The text packet builder to append sections to.</param>
    /// <param name="jsonOverride">When non-null after the hook returns, replaces the text packet with structured JSON.</param>
    static partial void AppendSwarmPacketContext(ServeModel state, List<Record> records, string target, string format, StringBuilder lines, ref string? jsonOverride);

    /// <summary>Runs live slice sync-drift checks and targeted verify probes when <paramref name="execute"/> is true.</summary>
    /// <param name="state">The warm model the slice reads.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="execute">Whether live execution is requested.</param>
    /// <param name="lines">The output lines to append execution results to.</param>
    /// <param name="isError">Set true when execution detects blocking drift or failed probes.</param>
    static partial void AppendVerifySliceExecution(ServeModel state, string useCaseId, bool execute, List<string> lines, ref bool isError);

    /// <summary>The records a task packet target implements: the record itself, or the records a path's marks name.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="target">The file path or record id.</param>
    /// <returns>The records in model order.</returns>
    static List<Record> RecordsFor(ProjectModel model, ConsumerConfig config, string target)
    {
        if (model.ById.TryGetValue(target, out var named))
        {
            return [named];
        }

        var full = AbsolutePath(config, target);

        var ids = model.Implements
            .Where(link => full is not null && SameFile(config, link.Path, full) || Slashed(link.Path).Equals(Slashed(target), StringComparison.OrdinalIgnoreCase))
            .Select(link => link.To)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (ids.Count > 0)
        {
            return model.Records.Where(record => ids.Contains(record.Id, StringComparer.Ordinal)).ToList();
        }

        return model.Records
            .Where(record => full is not null && string.Equals(Path.GetFullPath(record.File), full, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>Whether the target is a folder under the consumer root.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="target">The candidate folder path.</param>
    /// <returns>True when the target is an existing folder.</returns>
    static bool IsFolder(ConsumerConfig config, string target)
    {
        var full = AbsolutePath(config, target);
        return full is not null && Directory.Exists(full);
    }

    /// <summary>The neighbouring files: every file beside the records' files, or inside the target folder.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="records">The packet records.</param>
    /// <param name="target">The packet target, a folder when no record matched.</param>
    /// <returns>At most 20 root-relative paths in order.</returns>
    static List<string> Neighbours(ConsumerConfig config, List<Record> records, string target)
    {
        var folders = records.Count > 0
            ? records.Select(record => Path.GetDirectoryName(record.File)!).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : AbsolutePath(config, target) is { } targetFolder && Directory.Exists(targetFolder) ? [targetFolder] : [];

        var neighbours = new List<string>();

        foreach (var folder in folders)
        {
            string[] files;

            try
            {
                files = Directory.GetFiles(folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            neighbours.AddRange(files
                .Select(file => PathText.Relative(config.Root, file))
                .OrderBy(path => path, StringComparer.Ordinal));
        }

        return [.. neighbours.Distinct(StringComparer.Ordinal).Take(20)];
    }

    /// <summary>The judgment provisions the rules command returns for the target: every match but the checked ones.</summary>
    /// <param name="state">The warm model holding the cached judgment bundle.</param>
    /// <param name="target">The file path or record id.</param>
    /// <returns>The retrieved provisions, or empty when the release or target cannot be read.</returns>
    static IReadOnlyList<ProvisionMatch> JudgmentFor(ServeModel state, string target)
    {
        if (!state.EnsureJudgmentLoaded())
        {
            return [];
        }

        var judgment = state.CurrentSnapshot.Judgment;

        if (judgment is null)
        {
            return [];
        }

        if (PathContext.Resolve(state.Config, judgment.Backend, target) is not { } context)
        {
            return [];
        }

        return ProvisionRetriever.Retrieve(
            judgment.Catalog,
            judgment.Conventions,
            judgment.Waivers,
            state.Config,
            context,
            judgment.Index);
    }

    /// <summary>The records linking to the record, with the fields that carry the link.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="id">The linked record id.</param>
    /// <returns>The linking record ids with their link fields.</returns>
    static List<(string Id, IReadOnlyList<string> Fields)> Incoming(ProjectModel model, string id)
    {
        var incoming = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var other in model.Records)
        {
            if (other.Raw.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var property in other.Raw.EnumerateObject())
            {
                if (!RecordTypes.LinkTargets.ContainsKey(property.Name)
                    && !RecordTypes.NestedLinkFields.Contains(property.Name)
                    && property.Name is not RecordFields.Refusal and not "provision")
                {
                    continue;
                }

                if (ModelBuilder.TargetsOf(property.Value).Any(target => string.Equals(target, id, StringComparison.Ordinal)))
                {
                    if (!incoming.TryGetValue(other.Id, out var fields))
                    {
                        fields = [];
                        incoming[other.Id] = fields;
                    }

                    fields.Add(property.Name);
                }
            }
        }

        return incoming.Select(entry => (entry.Key, (IReadOnlyList<string>)entry.Value)).ToList();
    }

    /// <summary>The nested scenario entries a use-case record carries.</summary>
    /// <param name="record">The use-case record.</param>
    /// <returns>One id, title and result per scenario entry.</returns>
    static List<(string Id, string Title, string Result)> ScenarioEntries(Record record)
    {
        var scenarios = new List<(string Id, string Title, string Result)>();

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty("scenarios", out var entries)
            || entries.ValueKind != JsonValueKind.Array)
        {
            return scenarios;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var id = entry.TryGetProperty("id", out var idValue) && idValue.ValueKind == JsonValueKind.String
                ? idValue.GetString() ?? ""
                : "";
            var title = entry.TryGetProperty("title", out var titleValue) && titleValue.ValueKind == JsonValueKind.String
                ? titleValue.GetString() ?? ""
                : "";
            var result = entry.TryGetProperty("result", out var resultValue) && resultValue.ValueKind == JsonValueKind.String
                ? resultValue.GetString() ?? ""
                : "";

            if (id.Length > 0)
            {
                scenarios.Add((id, title, result));
            }
        }

        return scenarios;
    }

    /// <summary>The absolute path a target names, or null when it cannot be resolved.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="target">The file path, absolute or root-relative.</param>
    /// <returns>The absolute path, or null.</returns>
    static string? AbsolutePath(ConsumerConfig config, string target)
    {
        try
        {
            return Path.IsPathFullyQualified(target)
                ? Path.GetFullPath(target)
                : Path.GetFullPath(Path.Combine(config.Root, target));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>The absolute paths the check keeps, skipping what cannot be resolved.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="paths">The file or folder paths.</param>
    /// <returns>The resolved absolute paths.</returns>
    static List<string> AbsolutePaths(ConsumerConfig config, IReadOnlyList<string> paths)
    {
        var absolute = new List<string>();

        foreach (var path in paths)
        {
            if (AbsolutePath(config, path) is { } full)
            {
                absolute.Add(full);
            }
        }

        return absolute;
    }

    /// <summary>Whether the finding path sits on one kept path: the path itself or under it.</summary>
    /// <param name="kept">The kept absolute path.</param>
    /// <param name="finding">The finding's absolute path.</param>
    /// <returns>True when the finding sits on the kept path.</returns>
    static bool Under(string kept, string finding) =>
        string.Equals(finding, kept, StringComparison.OrdinalIgnoreCase)
        || finding.StartsWith(kept.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether an implements-link path names the resolved target file.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="linkPath">The implements-link path, relative to the root.</param>
    /// <param name="full">The resolved target file.</param>
    /// <returns>True when both name one file.</returns>
    static bool SameFile(ConsumerConfig config, string linkPath, string full)
    {
        try
        {
            return string.Equals(Path.GetFullPath(Path.Combine(config.Root, linkPath)), full, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    /// <summary>The path with directory separators slashed, for a separator-blind compare.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The path with forward slashes.</returns>
    static string Slashed(string path) => path.Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>Yes or no for a confirmed flag.</summary>
    /// <param name="confirmed">Whether the proof confirmed the claim.</param>
    /// <returns>Yes when confirmed, else no.</returns>
    static string YesNo(bool confirmed) => confirmed ? "yes" : "no";

    /// <summary>The passing text for a proves link.</summary>
    /// <param name="passing">Whether the proving test passed, or null for no run.</param>
    /// <returns>Passing, failing, or no run.</returns>
    static string PassingText(bool? passing) => passing switch
    {
        true => "passing",
        false => "failing",
        _ => "no run",
    };
}
