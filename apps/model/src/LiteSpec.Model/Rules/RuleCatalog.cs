using System;
using System.Collections.Generic;

namespace LiteSpec.Model;

/// <summary>
///     Unified Rule-as-Code registry indexing every executable LiteSpec rule across Roslyn analyzers
///     and CLI cross-repository checks.
/// </summary>
public static class RuleCatalog
{
    /// <summary>Lazy cache of every executable rule across Roslyn and CLI.</summary>
    private static readonly Lazy<List<ExecutableRule>> AllLazy = new(BuildAll);

    /// <summary>Lazy cache of every CLI rule projected from <see cref="FindingCodes.All" />.</summary>
    private static readonly Lazy<List<ExecutableRule>> CliLazy = new(BuildCli);

    /// <summary>Lazy case-insensitive lookup index by rule ID.</summary>
    private static readonly Lazy<Dictionary<string, ExecutableRule>> ByIdLazy = new(BuildIndex);

    /// <summary>Gets every executable rule enforced by Roslyn analyzers and source generators.</summary>
    public static IReadOnlyList<ExecutableRule> Roslyn => RoslynRuleCatalog.All;

    /// <summary>Gets every executable rule enforced by the cross-repository CLI checker.</summary>
    public static IReadOnlyList<ExecutableRule> Cli => CliLazy.Value;

    /// <summary>Gets every executable rule across both engines.</summary>
    public static IReadOnlyList<ExecutableRule> All => AllLazy.Value;

    /// <summary>Looks up a rule by its identifier (for example <c>LS2103</c> or <c>di-registration-missing</c>), case-insensitively.</summary>
    /// <param name="id">The rule ID or finding code.</param>
    /// <returns>The matching executable rule, or null when unknown.</returns>
    public static ExecutableRule? Find(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return ByIdLazy.Value.TryGetValue(id.Trim(), out var rule) ? rule : null;
    }

    /// <summary>Maps a CLI finding layer to its owning documentation page under <c>docs/</c>.</summary>
    /// <param name="layer">The finding layer.</param>
    /// <returns>The docs-relative page path without extension.</returns>
    public static string DocPageForCliLayer(RecordLayer layer) => layer switch
    {
        RecordLayer.Intent => "architecture/intent",
        RecordLayer.Behavior => "architecture/behavior",
        RecordLayer.Proof => "architecture/verification",
        _ => "architecture/layers-and-records",
    };

    /// <summary>Projects every <see cref="FindingCode" /> into an <see cref="ExecutableRule" />.</summary>
    /// <returns>The CLI rule list.</returns>
    private static List<ExecutableRule> BuildCli()
    {
        var rules = new List<ExecutableRule>(FindingCodes.All.Count);
        foreach (var code in FindingCodes.All)
        {
            rules.Add(new ExecutableRule(
                code.Code,
                RuleEngine.Cli,
                $"LiteSpec.Cli.{code.Layer}",
                code.Level,
                TitleFromKebab(code.Code),
                code.Meaning,
                code.Fix,
                hasCodeFix: false,
                analyzerClass: null,
                docPage: DocPageForCliLayer(code.Layer)));
        }

        return rules;
    }

    /// <summary>Combines Roslyn and CLI rules into one list.</summary>
    /// <returns>The combined executable rule list.</returns>
    private static List<ExecutableRule> BuildAll()
    {
        var roslyn = RoslynRuleCatalog.All;
        var cli = CliLazy.Value;
        var all = new List<ExecutableRule>(roslyn.Count + cli.Count);
        all.AddRange(roslyn);
        all.AddRange(cli);
        return all;
    }

    /// <summary>Builds the case-insensitive rule lookup dictionary.</summary>
    /// <returns>The dictionary keyed by rule ID.</returns>
    private static Dictionary<string, ExecutableRule> BuildIndex()
    {
        var index = new Dictionary<string, ExecutableRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in AllLazy.Value)
        {
            if (!index.ContainsKey(rule.Id))
            {
                index[rule.Id] = rule;
            }
        }

        return index;
    }

    /// <summary>Converts a kebab-case finding code into a Title Case title.</summary>
    /// <param name="kebab">The kebab-case finding code.</param>
    /// <returns>The Title Case title.</returns>
    private static string TitleFromKebab(string kebab)
    {
        if (string.IsNullOrEmpty(kebab))
        {
            return kebab;
        }

        var parts = kebab.Split('-');
        for (var index = 0; index < parts.Length; index++)
        {
            var part = parts[index];
            if (part.Length > 0)
            {
                parts[index] = char.ToUpperInvariant(part[0]) + (part.Length > 1 ? part.Substring(1) : string.Empty);
            }
        }

        return string.Join(" ", parts);
    }
}
