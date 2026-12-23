using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.ModelBridge;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Rules.Parity;

/// <summary>
///     LS5020: the synced model bridge is missing, outdated, or stale relative to the
///     consumer <c>.litespec</c> records when a project file is present.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ModelBridgeFreshnessAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The first path segments below <c>.litespec/</c> the records-hash contract excludes.</summary>
    private static readonly string[] ExcludedFirstSegments = ["model", "book", "generated", "bin", "obj", "node_modules"];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS5020);

    /// <summary>Registers the analyzer with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start => start.RegisterCompilationEndAction(Analyze));
    }

    /// <summary>Reports a missing, outdated, or stale model bridge for a compilation carrying a project file.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private static void Analyze(CompilationAnalysisContext context)
    {
        var additionalFiles = context.Options.AdditionalFiles;
        if (!HasProjectFile(additionalFiles))
        {
            return;
        }

        var location = CompilationStartLocation(context.Compilation);
        var index = LiteSpecModelIndex.Load(additionalFiles, context.CancellationToken);
        if (!index.IsPresent)
        {
            Report(context, location, "is missing or unreadable");
            return;
        }

        if (index.SchemaVersion < 2 || string.IsNullOrEmpty(index.RecordsHash))
        {
            Report(context, location, "uses an outdated schema version or lacks recordsHash");
            return;
        }

        var records = LiteSpecYamlRecords(additionalFiles, context.CancellationToken);
        if (string.Equals(ComputeHash(records, RendererRelative), index.RecordsHash, StringComparison.OrdinalIgnoreCase)
            || string.Equals(ComputeHash(records, BridgeRelative), index.RecordsHash, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Report(context, location, "is stale relative to .litespec records");
    }

    /// <summary>Reports the freshness diagnostic with one detail phrase.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="location">The diagnostic location.</param>
    /// <param name="detail">The detail phrase completing the descriptor message.</param>
    private static void Report(CompilationAnalysisContext context, Location location, string detail) =>
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS5020, location, detail));

    /// <summary>Reads every <c>.litespec</c> YAML additional file with both contract-relative paths.</summary>
    /// <param name="additionalFiles">The compilation additional files.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The records in additional-file order, each with its renderer and bridge relative paths.</returns>
    private static List<(string RendererRelative, string BridgeRelative, string Content)> LiteSpecYamlRecords(
        ImmutableArray<AdditionalText> additionalFiles, System.Threading.CancellationToken cancellationToken)
    {
        var records = new List<(string RendererRelative, string BridgeRelative, string Content)>();
        foreach (var file in additionalFiles)
        {
            if (!TryLiteSpecRelative(file.Path, out var rendererRelative, out var bridgeRelative))
            {
                continue;
            }

            var content = file.GetText(cancellationToken)?.ToString() ?? string.Empty;
            records.Add((rendererRelative, bridgeRelative, content));
        }

        return records;
    }

    /// <summary>Computes the records hash over one relative-path view of the records.</summary>
    /// <param name="records">The records read from the additional files.</param>
    /// <param name="relativeOf">Selects the relative path view to hash.</param>
    /// <returns>The lowercase hex SHA-256 digest over the sorted included records.</returns>
    private static string ComputeHash(
        List<(string RendererRelative, string BridgeRelative, string Content)> records,
        Func<(string RendererRelative, string BridgeRelative, string Content), string?> relativeOf)
    {
        var entries = ImmutableArray.CreateBuilder<(string RelativePath, string Content)>();
        foreach (var record in records
            .Select(entry => (RelativePath: relativeOf(entry), entry.Content))
            .Where(entry => entry.RelativePath is not null)
            .OrderBy(entry => entry.RelativePath, StringComparer.Ordinal))
        {
            entries.Add((record.RelativePath!, record.Content));
        }

        return LiteSpecModelIndex.ComputeRecordsHash(entries.ToImmutable());
    }

    /// <summary>Returns the renderer-contract relative path of a record, or null when that contract excludes it.</summary>
    /// <param name="record">The record carrying both relative paths.</param>
    /// <returns>The <c>.litespec/...</c> path, or null for a generated record.</returns>
    private static string? RendererRelative((string RendererRelative, string BridgeRelative, string Content) record) =>
        record.RendererRelative.StartsWith(".litespec/generated/", StringComparison.OrdinalIgnoreCase)
            ? null
            : record.RendererRelative;

    /// <summary>Returns the bridge-contract relative path of a record, or null when that contract excludes it.</summary>
    /// <param name="record">The record carrying both relative paths.</param>
    /// <returns>The path below <c>.litespec/</c>, or null for an excluded folder.</returns>
    private static string? BridgeRelative((string RendererRelative, string BridgeRelative, string Content) record)
    {
        var firstSegment = record.BridgeRelative.Split('/')[0];
        return ExcludedFirstSegments.Any(
            excluded => string.Equals(excluded, firstSegment, StringComparison.OrdinalIgnoreCase))
            ? null
            : record.BridgeRelative;
    }

    /// <summary>Reads the renderer and bridge relative paths of one <c>.litespec</c> YAML additional file.</summary>
    /// <param name="path">The additional file path.</param>
    /// <param name="rendererRelative">The path from the repository root, starting at the <c>.litespec</c> segment.</param>
    /// <param name="bridgeRelative">The path below the <c>.litespec</c> segment.</param>
    /// <returns>True when the path names a YAML file below a <c>.litespec</c> segment; otherwise false.</returns>
    private static bool TryLiteSpecRelative(string? path, out string rendererRelative, out string bridgeRelative)
    {
        rendererRelative = string.Empty;
        bridgeRelative = string.Empty;
        if (path is null || path.Length == 0
            || !path.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var segments = PathSegments(path);
        for (var index = 0; index < segments.Count; index++)
        {
            if (!segments[index].Equals(".litespec", StringComparison.OrdinalIgnoreCase)
                || index + 1 >= segments.Count)
            {
                continue;
            }

            rendererRelative = string.Join("/", segments.Skip(index));
            bridgeRelative = string.Join("/", segments.Skip(index + 1));
            return true;
        }

        return false;
    }

    /// <summary>Returns true when a path names the <c>.litespec/project.yaml</c> file; otherwise false.</summary>
    /// <param name="additionalFiles">The compilation additional files.</param>
    /// <returns>True when a project file is present among the additional files; otherwise false.</returns>
    private static bool HasProjectFile(ImmutableArray<AdditionalText> additionalFiles)
    {
        foreach (var file in additionalFiles)
        {
            var segments = PathSegments(file.Path);
            for (var index = 0; index + 1 < segments.Count; index++)
            {
                if (segments[index].Equals(".litespec", StringComparison.OrdinalIgnoreCase)
                    && segments[index + 1].Equals("project.yaml", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the non-empty forward-slash segments of a path.</summary>
    /// <param name="path">The path under inspection.</param>
    /// <returns>The path segments.</returns>
    private static List<string> PathSegments(string? path) =>
        string.IsNullOrEmpty(path)
            ? new List<string>()
            : path!.Replace('\\', '/').Split('/').Where(segment => segment.Length > 0).ToList();

    /// <summary>Returns the location at the very start of the first syntax tree, or none when the compilation has none.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <returns>The start-of-tree location.</returns>
    private static Location CompilationStartLocation(Compilation compilation)
    {
        var tree = compilation.SyntaxTrees.FirstOrDefault();
        return tree is null ? Location.None : Location.Create(tree, new TextSpan(0, 0));
    }
}
