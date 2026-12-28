using System.Text.Json;
using LiteSpec.CommandLine;
using LiteSpec.Model;

namespace LiteSpec.Cli.Rules;

/// <summary>
///     Explains any executable LiteSpec rule (Roslyn <c>LSxxxx</c> diagnostic or CLI finding code)
///     directly from the compiled <see cref="RuleCatalog" /> without reading disk files.
/// </summary>
internal static class ExplainCommand
{
    /// <summary>Command usage text printed for help and argument errors.</summary>
    private const string Usage = """
        Usage: litespec explain <rule-id> [--format json]
               litespec explain --list [--engine roslyn|cli] [--format json]

        Prints the compiled Rule-as-Code definition for any Roslyn analyzer rule (such as LS2104)
        or cross-repository CLI finding code (such as di-registration-missing).
        """;

    /// <summary>Runs <c>litespec explain</c>.</summary>
    /// <param name="args">Command arguments after <c>explain</c>.</param>
    /// <returns>Zero on success, one when the rule is unknown, two on usage error.</returns>
    public static int Run(string[] args)
    {
        var json = false;
        var list = false;
        string? engineFilter = null;
        string? ruleId = null;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--help" or "-h" or "help":
                    CliHost.Out.WriteLine(Usage);
                    return 0;
                case "--list":
                    list = true;
                    break;
                case "--format" when index + 1 < args.Length:
                    var format = args[++index];
                    if (format.Equals("json", StringComparison.OrdinalIgnoreCase))
                    {
                        json = true;
                    }
                    else if (!format.Equals("text", StringComparison.OrdinalIgnoreCase))
                    {
                        return CommandFailure.UsageError($"Unknown format '{format}'.", Usage, json: false);
                    }

                    break;
                case "--engine" when index + 1 < args.Length:
                    engineFilter = args[++index];
                    break;
                default:
                    if (args[index].StartsWith('-'))
                    {
                        return CommandFailure.UsageError($"Unknown option '{args[index]}'.", Usage, json);
                    }

                    if (ruleId is not null)
                    {
                        return CommandFailure.UsageError("Specify at most one rule id.", Usage, json);
                    }

                    ruleId = args[index];
                    break;
            }
        }

        if (list)
        {
            return WriteList(engineFilter, json);
        }

        if (string.IsNullOrWhiteSpace(ruleId))
        {
            return CommandFailure.UsageError("Missing rule id (or pass --list).", Usage, json);
        }

        var rule = RuleCatalog.Find(ruleId);
        if (rule is null)
        {
            CliHost.Error.WriteLine($"Unknown LiteSpec rule '{ruleId}'. Run 'litespec explain --list' to view all executable rules.");
            return 1;
        }

        if (json)
        {
            WriteRuleJson(rule);
        }
        else
        {
            WriteRuleText(rule);
        }

        return 0;
    }

    /// <summary>Prints the filtered list of executable rules in text or JSON format.</summary>
    /// <param name="engineFilter">Optional engine filter (<c>roslyn</c> or <c>cli</c>).</param>
    /// <param name="json">Whether to output JSON.</param>
    /// <returns>Zero on success, two on invalid engine filter.</returns>
    private static int WriteList(string? engineFilter, bool json)
    {
        IEnumerable<ExecutableRule> rules = engineFilter?.ToLowerInvariant() switch
        {
            null => RuleCatalog.All,
            "roslyn" => RuleCatalog.Roslyn,
            "cli" => RuleCatalog.Cli,
            _ => [],
        };

        if (engineFilter is not null && !engineFilter.Equals("roslyn", StringComparison.OrdinalIgnoreCase) && !engineFilter.Equals("cli", StringComparison.OrdinalIgnoreCase))
        {
            return CommandFailure.UsageError($"Unknown engine '{engineFilter}'. Expected 'roslyn' or 'cli'.", Usage, json);
        }

        var items = rules.ToList();
        if (json)
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteNumber("count", items.Count);
                writer.WriteStartArray("rules");
                foreach (var rule in items)
                {
                    WriteRuleObject(writer, rule);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            CliHost.Out.WriteLine(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
            return 0;
        }

        foreach (var rule in items)
        {
            var fixTag = rule.HasCodeFix ? " [codefix]" : string.Empty;
            CliHost.Out.WriteLine($"{rule.Id,-36} {rule.Engine,-7} {rule.Severity,-7} {rule.Title}{fixTag}");
        }

        CliHost.Out.WriteLine($"{items.Count} executable rule(s).");
        return 0;
    }

    /// <summary>Writes one rule in plain human-readable text.</summary>
    /// <param name="rule">The executable rule to print.</param>
    private static void WriteRuleText(ExecutableRule rule)
    {
        CliHost.Out.WriteLine($"{rule.Id}: {rule.Title}");
        CliHost.Out.WriteLine($"Engine:   {rule.Engine}");
        CliHost.Out.WriteLine($"Category: {rule.Category}");
        CliHost.Out.WriteLine($"Severity: {rule.Severity}");
        CliHost.Out.WriteLine($"CodeFix:  {(rule.HasCodeFix ? "yes" : "no")}");
        if (rule.AnalyzerClass is not null)
        {
            CliHost.Out.WriteLine($"Analyzer: {rule.AnalyzerClass}");
        }

        if (rule.DocPage is not null)
        {
            CliHost.Out.WriteLine($"Guide:    docs/{rule.DocPage}.md");
        }

        CliHost.Out.WriteLine();
        CliHost.Out.WriteLine("Summary:");
        CliHost.Out.WriteLine($"  {rule.Summary}");
        CliHost.Out.WriteLine();
        CliHost.Out.WriteLine("Guidance:");
        CliHost.Out.WriteLine($"  {rule.Guidance}");

        if (rule.InvalidExample is not null && rule.ValidExample is not null)
        {
            CliHost.Out.WriteLine();
            CliHost.Out.WriteLine("Invalid:");
            foreach (var line in rule.InvalidExample.Split('\n'))
            {
                CliHost.Out.WriteLine($"  {line}");
            }

            CliHost.Out.WriteLine();
            CliHost.Out.WriteLine("Valid:");
            foreach (var line in rule.ValidExample.Split('\n'))
            {
                CliHost.Out.WriteLine($"  {line}");
            }
        }
    }

    /// <summary>Writes one rule as formatted JSON.</summary>
    /// <param name="rule">The executable rule to serialize.</param>
    private static void WriteRuleJson(ExecutableRule rule)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            WriteRuleObject(writer, rule);
        }

        CliHost.Out.WriteLine(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
    }

    /// <summary>Writes one rule JSON object into <paramref name="writer" />.</summary>
    /// <param name="writer">The target UTF-8 JSON writer.</param>
    /// <param name="rule">The executable rule to write.</param>
    private static void WriteRuleObject(Utf8JsonWriter writer, ExecutableRule rule)
    {
        writer.WriteStartObject();
        writer.WriteString("id", rule.Id);
        writer.WriteString("engine", rule.Engine == RuleEngine.Roslyn ? "roslyn" : "cli");
        writer.WriteString("category", rule.Category);
        writer.WriteString("severity", rule.Severity);
        writer.WriteString("title", rule.Title);
        writer.WriteString("summary", rule.Summary);
        writer.WriteString("guidance", rule.Guidance);
        writer.WriteBoolean("hasCodeFix", rule.HasCodeFix);
        if (rule.AnalyzerClass is not null)
        {
            writer.WriteString("analyzerClass", rule.AnalyzerClass);
        }

        if (rule.DocPage is not null)
        {
            writer.WriteString("docPage", rule.DocPage);
        }

        if (rule.InvalidExample is not null && rule.ValidExample is not null)
        {
            writer.WriteStartObject("examples");
            writer.WriteString("invalid", rule.InvalidExample);
            writer.WriteString("valid", rule.ValidExample);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }
}
