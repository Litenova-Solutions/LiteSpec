using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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
///     The five MCP tools the serve session exposes: the task packet with its
///     cross-layer trace context and compiled architecture guidance, the open
///     findings with screen gaps, the record impact, the use-case verify slice,
///     and the compiled Rule-as-Code explainer. Every tool reads the warm model
///     or in-memory rule catalog, so it answers from cache when nothing changed.
/// </summary>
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

    /// <summary>The rule explanation tool name.</summary>
    public const string ExplainRuleName = "litespec_explain_rule";

    /// <summary>The tool descriptors in tools/list order, each with its name, description and input schema.</summary>
    /// <returns>The MCP tool objects.</returns>
    internal static JsonArray Descriptors() => new(
        Descriptor(
            TaskPacketName,
            "The record or records the target file path or record id implements, with upstream intent, owned implementation and test files, fields, architecture guide and active compiled rules, neighbouring files, and the shortest cross-layer trace context.",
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
                ["depth"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "Maximum cross-layer trace hop depth. Defaults to 4.",
                },
                ["facet"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "Optional trace implements facet filter (for example query, mutation, form, route, translation).",
                },
                ["plane"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("domain", "integration", "http", "live"),
                    ["description"] = "Optional trace proves proof-plane filter: domain, integration, http, or live.",
                },
            },
            ["target"]),
        Descriptor(
            CheckName,
            "The open findings for the given paths, or for every path when paths is omitted, plus the design smells of the warm model and the screen gaps of the screens on the kept paths.",
            new JsonObject
            {
                ["paths"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "The file or folder paths to keep; every path when omitted.",
                },
                ["strict"] = new JsonObject
                {
                    ["type"] = "boolean",
                    ["description"] = "Promote review-level design smells to blocking findings when true. Defaults to false.",
                },
            },
            []),
        Descriptor(
            ImpactName,
            "The records, code and tests linked to the record in both directions, with the conflict-free wave partitioning of the project slices, optionally filtered to slices transitively impacted by a git diff.",
            new JsonObject
            {
                ["record_id"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The record id to report the links of.",
                },
                ["format"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("text", "json"),
                    ["description"] = "Output format: text or json. Defaults to text.",
                },
                ["diff"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "Optional git base revision; filters the wave partitioning to slices transitively impacted by changed records.",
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
            ExplainRuleName,
            "Look up any executable Roslyn rule (such as LS2103) or CLI finding code (such as di-registration-missing) from the compiled Rule-as-Code registry.",
            new JsonObject
            {
                ["rule_id"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The rule identifier or finding code to explain.",
                },
            },
            ["rule_id"]));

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
        if (name == ExplainRuleName)
        {
            var (ruleText, ruleError) = ExplainRuleText(Required(args, "rule_id"));
            if (ruleError)
            {
                return ErrorResult(ruleText);
            }

            return new JsonObject
            {
                ["content"] = new JsonArray((JsonNode)new JsonObject { ["type"] = "text", ["text"] = ruleText }),
            };
        }

        state.EnsureFresh();

        if (state.ReloadError.Length > 0)
        {
            return ErrorResult($"Reload failed: {state.ReloadError}");
        }

        var (text, isError) = name switch
        {
            TaskPacketName => TaskPacketText(state, Required(args, "target"), OptionalString(args, "format", "text"), OptionalInt(args, "depth"), OptionalNullableString(args, "facet"), OptionalNullableString(args, "plane")),
            CheckName => CheckText(state, Paths(args), OptionalBool(args, "strict", false)),
            ImpactName => ImpactText(state, Required(args, "record_id"), OptionalString(args, "format", "text"), OptionalNullableString(args, "diff")),
            VerifySliceName => VerifySliceText(state, Required(args, "use_case_id"), OptionalBool(args, "execute", false)),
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
    /// <param name="depth">Optional maximum cross-layer trace hop depth; 4 when omitted.</param>
    /// <param name="facet">Optional trace implements facet filter.</param>
    /// <param name="plane">Optional trace proves proof-plane filter.</param>
    /// <returns>The packet text and whether the target named nothing or the trace arguments are invalid.</returns>
    internal static (string Text, bool IsError) TaskPacketText(ServeModel state, string target, string format, int? depth = null, string? facet = null, string? plane = null)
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

        string? traceText = null;

        if (records.Count > 0)
        {
            var (rendered, traceError) = ServeTraceTools.TraceText(state, records[0].Id, depth, facet, plane, normalized);

            if (traceError)
            {
                return (rendered, true);
            }

            traceText = rendered;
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

        var guidance = GuidanceFor(state, target);

        if (guidance is not null)
        {
            lines.AppendLine($"Architecture guide: {guidance.Guide}");
            lines.AppendLine($"Design skill: {guidance.Skill}");
            lines.AppendLine($"Active compiled rules: {guidance.RoslynRules.Count} Roslyn rule(s), {guidance.CliRules.Count} CLI check(s) (call {ExplainRuleName} for details).");

            if (guidance.RoslynRules.Count > 0)
            {
                lines.AppendLine($"Key Roslyn rules: {string.Join(", ", guidance.RoslynRules.Take(16).Select(rule => rule.Id))}");
            }

            if (guidance.Conventions.Count > 0)
            {
                lines.AppendLine($"Project conventions ({guidance.Conventions.Count}):");
                foreach (var convention in guidance.Conventions)
                {
                    lines.AppendLine($"- {convention.Id}: {convention.Statement}");
                }
            }

            if (guidance.Waivers.Count > 0)
            {
                lines.AppendLine($"Active waivers ({guidance.Waivers.Count}):");
                foreach (var waiver in guidance.Waivers)
                {
                    lines.AppendLine($"- {waiver.Id}: {waiver.Reason}");
                }
            }
        }

        string? jsonOverride = null;
        AppendSwarmPacketContext(state, records, target, normalized, normalized == "json" ? traceText : null, lines, ref jsonOverride);

        if (normalized == "text" && traceText is not null)
        {
            lines.AppendLine("Trace context:");

            foreach (var line in traceText.Split('\n'))
            {
                var trimmed = line.TrimEnd('\r');

                if (trimmed.Length > 0)
                {
                    lines.AppendLine(trimmed);
                }
            }
        }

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

    /// <summary>The open findings text for the paths, or for every path when none are named, with the design smells and the screen gaps of the screens on the kept paths.</summary>
    /// <param name="state">The warm model the findings are read from.</param>
    /// <param name="paths">The file or folder paths to keep, or empty for every path.</param>
    /// <param name="strict">Whether review-level design smells promote to blocking findings.</param>
    /// <returns>The findings, design smells and screen gaps text, never an error: an empty filter reads as every path.</returns>
    internal static (string Text, bool IsError) CheckText(ServeModel state, IReadOnlyList<string> paths, bool strict = false)
    {
        var absolute = AbsolutePaths(state.Config, paths);
        var findings = state.Findings
            .Where(finding => absolute.Count == 0 || absolute.Any(root => Under(root, finding.Path)))
            .ToList();
        var findingLines = findings
            .Select(finding => $"{PathText.Relative(state.Config.Root, finding.Path)}:{finding.Line} [{finding.Code}] {finding.Message}")
            .ToList();

        return (AssembleCheckText(findings.Count, findingLines, ScreenGapLines(state, paths, absolute)), false);
    }

    /// <summary>Assembles the check text with the count line and the screen gaps summary header first, then the fitting head of the open findings, then the screen gap detail lines.</summary>
    /// <remarks>The summary headers and detail lines are reserved before the findings are measured against the output cap, so a long open findings list is cut instead of hiding the screen gaps section.</remarks>
    /// <param name="findingCount">The total number of open findings, including any the cap hides.</param>
    /// <param name="findingLines">The open finding lines in order.</param>
    /// <param name="screenLines">The screen gaps lines, summary header first.</param>
    /// <returns>The check text inside the output cap.</returns>
    static string AssembleCheckText(int findingCount, List<string> findingLines, List<string> screenLines)
    {
        var newline = Environment.NewLine.Length;
        var headers = new List<string> { $"{findingCount} open findings", screenLines[0] };
        var details = new List<string>();
        details.AddRange(screenLines.Skip(1));

        var reserved = headers.Sum(line => line.Length + newline) + details.Sum(line => line.Length + newline);
        var footer = $"[cut: {findingLines.Count} of {findingLines.Count} items not shown]";
        var budget = OutputCap - reserved - footer.Length - newline;
        var kept = 0;
        var used = 0;

        while (kept < findingLines.Count && used + findingLines[kept].Length + newline <= budget)
        {
            used += findingLines[kept].Length + newline;
            kept++;
        }

        var lines = new List<string>(headers);
        lines.AddRange(findingLines.Take(kept));

        if (kept < findingLines.Count)
        {
            lines.Add($"[cut: {findingLines.Count - kept} of {findingLines.Count} items not shown]");
        }

        lines.AddRange(details);
        return CapItems(lines);
    }

    /// <summary>The screen gaps lines of every screen on the kept paths, summary header first: every screen when no path is named.</summary>
    /// <param name="state">The warm model the screens are read from.</param>
    /// <param name="paths">The kept paths as named by the caller.</param>
    /// <param name="absolute">The kept paths resolved absolute.</param>
    /// <returns>The screen gaps lines.</returns>
    static List<string> ScreenGapLines(ServeModel state, IReadOnlyList<string> paths, IReadOnlyList<string> absolute)
    {
        var lines = new List<string>();
        var screens = state.Model.Records
            .Where(record => record.Type.Equals(RecordTypes.Screen, StringComparison.Ordinal))
            .Where(record => ScreenOnKeptPaths(state, record, paths, absolute))
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .ToList();
        lines.Add($"Screen gaps ({screens.Count} screens):");

        if (screens.Count == 0)
        {
            return lines;
        }

        var facts = ModelBuilder.FrontendCodingFactsOf(state.Model);

        foreach (var screen in screens)
        {
            var (text, isError) = ServeScreenGapTools.ScreenGapsText(state, screen.Id, "text", facts);

            if (isError)
            {
                lines.Add($"- {text}");
                continue;
            }

            foreach (var line in text.Split('\n'))
            {
                var trimmed = line.TrimEnd('\r');

                if (trimmed.Length > 0)
                {
                    lines.Add(trimmed);
                }
            }
        }

        return lines;
    }

    /// <summary>Whether a screen sits on one kept path: its record file, one of its route files, or its id named directly.</summary>
    /// <param name="state">The warm model the screen routes are read from.</param>
    /// <param name="screen">The screen record.</param>
    /// <param name="paths">The kept paths as named by the caller.</param>
    /// <param name="absolute">The kept paths resolved absolute.</param>
    /// <returns>True when the screen sits on a kept path, or when no path is kept.</returns>
    static bool ScreenOnKeptPaths(ServeModel state, Record screen, IReadOnlyList<string> paths, IReadOnlyList<string> absolute)
    {
        if (absolute.Count == 0)
        {
            return true;
        }

        if (paths.Any(path => string.Equals(path, screen.Id, StringComparison.Ordinal)))
        {
            return true;
        }

        if (screen.File.Length > 0 && absolute.Any(kept => Under(kept, screen.File)))
        {
            return true;
        }

        foreach (var route in state.Model.Screens.Where(route => string.Equals(route.ScreenId, screen.Id, StringComparison.Ordinal)))
        {
            var frontendRoot = state.Config.Frontends
                .FirstOrDefault(frontend => string.Equals(frontend.Name, route.Frontend, StringComparison.Ordinal))?.Path;

            if (frontendRoot is null || route.File.Length == 0)
            {
                continue;
            }

            string full;

            try
            {
                full = Path.GetFullPath(Path.Combine(frontendRoot, route.File.Replace('/', Path.DirectorySeparatorChar)));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                continue;
            }

            if (absolute.Any(kept => Under(kept, full)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The impact text for a record: its links, code and tests in both directions, followed by the wave partitioning.</summary>
    /// <param name="state">The warm model the links are read from.</param>
    /// <param name="recordId">The record id.</param>
    /// <returns>The impact text and whether the id names no record.</returns>
    internal static (string Text, bool IsError) ImpactText(ServeModel state, string recordId) =>
        ImpactText(state, recordId, "text", null);

    /// <summary>The impact output for a record: its links, code and tests in both directions, with the wave partitioning, as text or JSON.</summary>
    /// <param name="state">The warm model the links are read from.</param>
    /// <param name="recordId">The record id.</param>
    /// <param name="format">The output format: text or json.</param>
    /// <param name="diff">Optional git base revision filtering the wave partitioning to transitively impacted slices.</param>
    /// <returns>The impact output and whether the id names no record, the format is unknown, or the diff cannot be read.</returns>
    internal static (string Text, bool IsError) ImpactText(ServeModel state, string recordId, string format, string? diff)
    {
        var normalized = string.IsNullOrWhiteSpace(format) ? "text" : format.Trim().ToLowerInvariant();

        if (normalized is not ("text" or "json"))
        {
            return ($"Unknown format '{format}': {ImpactName} supports text and json.", true);
        }

        var model = state.Model;

        if (recordId.Length == 0 || !model.ById.TryGetValue(recordId, out var record))
        {
            return ($"No record with id '{recordId}'.", true);
        }

        var outgoing = ModelLinks.ResolvedLinks(model, record)
            .OrderBy(link => link.Key, StringComparer.Ordinal)
            .Select(link => (link.Key, Targets: link.Value.OrderBy(target => target, StringComparer.Ordinal).ToList()))
            .ToList();
        var incoming = Incoming(model, recordId)
            .OrderBy(link => link.Id, StringComparer.Ordinal)
            .Select(link => (link.Id, Fields: link.Fields.OrderBy(field => field, StringComparer.Ordinal).ToList()))
            .ToList();
        var code = model.Implements
            .Where(link => link.To == recordId)
            .DistinctBy(link => link.Path + "\0" + (link.Facet ?? ""), StringComparer.Ordinal)
            .OrderBy(link => link.Path, StringComparer.Ordinal)
            .ThenBy(link => link.Facet ?? "", StringComparer.Ordinal)
            .Select(link => link.Facet is null ? link.Path : $"{link.Path} #{link.Facet}")
            .ToList();
        var follows = model.Follows
            .Where(link => link.To == recordId)
            .OrderBy(link => link.Path, StringComparer.Ordinal)
            .Select(link => $"{link.Path} follows ({link.Kind})")
            .ToList();
        var tests = model.Proves
            .Where(link => link.Claim == recordId)
            .OrderBy(link => link.Scenario, StringComparer.Ordinal)
            .ToList();
        var screens = model.Calls
            .Where(link => link.To == recordId)
            .Select(link => link.Screen)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(screen => screen, StringComparer.Ordinal)
            .ToList();

        if (normalized == "json")
        {
            return (ImpactJson(state, record, outgoing, incoming, code, follows, tests, screens), false);
        }

        var lines = new List<string>();
        lines.Add($"Impact for {recordId} ({record.Type}): {record.Title}");
        lines.Add($"file: {PathText.Relative(state.Config.Root, record.File)}");
        lines.Add("Outgoing links:");

        foreach (var (field, targets) in outgoing)
        {
            lines.Add($"- {field}: {string.Join(", ", targets)}");
        }

        lines.Add("Incoming links:");

        foreach (var (id, fields) in incoming)
        {
            lines.Add($"- {id}: {string.Join(", ", fields)}");
        }

        lines.Add("Code:");

        foreach (var path in code)
        {
            lines.Add($"- {path}");
        }

        foreach (var follow in follows)
        {
            lines.Add($"- {follow}");
        }

        lines.Add("Tests:");

        foreach (var link in tests)
        {
            lines.Add($"- {link.Scenario}: confirmed {YesNo(link.Confirmed)}, {PassingText(link.Passing)}");
        }

        lines.Add("Screens:");

        foreach (var screen in screens)
        {
            lines.Add($"- {screen}");
        }

        return (CapItems(lines), false);
    }

    /// <summary>The impact of a record as one JSON object: its links, code, follows, tests and screens.</summary>
    /// <param name="state">The warm model holding the consumer root.</param>
    /// <param name="record">The impacted record.</param>
    /// <param name="outgoing">The outgoing link fields with their ordered targets.</param>
    /// <param name="incoming">The incoming record ids with their ordered link fields.</param>
    /// <param name="code">The implementing code paths, with the facet stated when present.</param>
    /// <param name="follows">The follows entries as path and kind text.</param>
    /// <param name="tests">The proving links of the record.</param>
    /// <param name="screens">The screens calling the record.</param>
    /// <returns>The impact JSON text inside the output cap.</returns>
    static string ImpactJson(
        ServeModel state,
        Record record,
        List<(string Key, List<string> Targets)> outgoing,
        List<(string Id, List<string> Fields)> incoming,
        List<string> code,
        List<string> follows,
        List<ProvesLink> tests,
        List<string> screens)
    {
        var outgoingJson = new JsonObject();

        foreach (var (field, targets) in outgoing)
        {
            outgoingJson[field] = CliJson.Strings(targets);
        }

        var incomingJson = new JsonObject();

        foreach (var (id, fields) in incoming)
        {
            incomingJson[id] = CliJson.Strings(fields);
        }

        var payload = new JsonObject
        {
            ["recordId"] = record.Id,
            ["type"] = record.Type,
            ["title"] = record.Title,
            ["file"] = PathText.Relative(state.Config.Root, record.File),
            ["outgoingLinks"] = outgoingJson,
            ["incomingLinks"] = incomingJson,
            ["code"] = CliJson.Strings(code),
            ["follows"] = CliJson.Strings(follows),
            ["tests"] = new JsonArray([.. tests.Select(link => (JsonNode?)new JsonObject
            {
                ["scenario"] = link.Scenario,
                ["confirmed"] = link.Confirmed,
                ["passing"] = link.Passing is { } passing ? (JsonNode)JsonValue.Create(passing) : null,
            })]),
            ["screens"] = CliJson.Strings(screens),
        };
        var json = CliJson.Serialize(payload);
        return json.Length <= OutputCap ? json : Cap(json);
    }

    /// <summary>The verify slice text for a use case without live execution.</summary>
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

    /// <summary>Appends upstream intent, owned implementation and test files, and optional JSON packet serialization when linked.</summary>
    /// <param name="state">The warm model the packet reads.</param>
    /// <param name="records">The resolved target records.</param>
    /// <param name="target">The requested file path or record id.</param>
    /// <param name="format">The requested output format: text or json.</param>
    /// <param name="traceJson">The rendered trace context as JSON, or null for a text packet.</param>
    /// <param name="lines">The text packet builder to append sections to.</param>
    /// <param name="jsonOverride">When non-null after the hook returns, replaces the text packet with structured JSON.</param>
    static partial void AppendSwarmPacketContext(ServeModel state, List<Record> records, string target, string format, string? traceJson, StringBuilder lines, ref string? jsonOverride);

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

    /// <summary>The compiled Rule-as-Code and architecture guidance for the target.</summary>
    /// <param name="state">The warm model holding the cached guidance bundle.</param>
    /// <param name="target">The file path or record id.</param>
    /// <returns>The resolved guidance, or null when the target resolves to no path or record context.</returns>
    static RuleGuidance.Guidance? GuidanceFor(ServeModel state, string target)
    {
        if (!state.EnsureJudgmentLoaded())
        {
            return null;
        }

        var judgment = state.CurrentSnapshot.Judgment;

        if (judgment is null)
        {
            return null;
        }

        if (PathContext.Resolve(state.Config, judgment.Backend, target) is not { } context)
        {
            return null;
        }

        return RuleGuidance.For(state.Config, context, judgment.Conventions, judgment.Waivers);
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

    /// <summary>Formats one compiled executable rule from <see cref="RuleCatalog" /> without touching disk.</summary>
    /// <param name="ruleId">The Roslyn rule ID or CLI finding code.</param>
    /// <returns>The formatted explanation text and error flag.</returns>
    static (string Text, bool IsError) ExplainRuleText(string? ruleId)
    {
        if (string.IsNullOrWhiteSpace(ruleId))
        {
            return ("rule_id is required.", true);
        }

        var rule = RuleCatalog.Find(ruleId);
        if (rule is null)
        {
            return ($"Unknown LiteSpec rule '{ruleId}'.", true);
        }

        var sb = new StringBuilder();
        sb.AppendLine($"{rule.Id}: {rule.Title}");
        sb.AppendLine($"Engine:   {rule.Engine}");
        sb.AppendLine($"Category: {rule.Category}");
        sb.AppendLine($"Severity: {rule.Severity}");
        sb.AppendLine($"CodeFix:  {(rule.HasCodeFix ? "yes" : "no")}");
        if (rule.AnalyzerClass is not null)
        {
            sb.AppendLine($"Analyzer: {rule.AnalyzerClass}");
        }

        if (rule.DocPage is not null)
        {
            sb.AppendLine($"Guide:    docs/{rule.DocPage}.md");
        }

        sb.AppendLine();
        sb.AppendLine($"Summary: {rule.Summary}");
        sb.AppendLine($"Guidance: {rule.Guidance}");

        if (rule.InvalidExample is not null && rule.ValidExample is not null)
        {
            sb.AppendLine();
            sb.AppendLine("Invalid:");
            sb.AppendLine(rule.InvalidExample);
            sb.AppendLine("Valid:");
            sb.AppendLine(rule.ValidExample);
        }

        return (sb.ToString().TrimEnd(), false);
    }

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
