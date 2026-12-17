using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2061: an architectural suffix lives in its fixed folder, so the file path names the role the type plays.</summary>
/// <follows>litespec/workspace/naming#use-architectural-suffixes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ArchitecturalSuffixAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2061);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the architectural suffix analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the void.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null)
        {
            return;
        }

        if (ExpectedFolderOf(type) is not (string suffix, string folder))
        {
            return;
        }

        if (type.Locations.Length == 0 || !type.Locations[0].IsInSource)
        {
            return;
        }

        if (!SitsInFolder(type, folder))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2061, type.Locations[0], type.Name, suffix, folder));
        }
    }

    /// <summary>Returns the architectural suffix the type carries and the folder it belongs in, or null when the type carries none.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The suffix and folder, or null when no architectural suffix applies.</returns>
    private static (string Suffix, string Folder)? ExpectedFolderOf(INamedTypeSymbol type)
    {
        var name = type.Name;
        var isClass = type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Struct;

        if (type.TypeKind == TypeKind.Interface
            && name.StartsWith("I", StringComparison.Ordinal)
            && name.EndsWith("Port", StringComparison.Ordinal)
            && name.Length > "IPort".Length)
        {
            return ("I*Port", "Ports/<Port>/");
        }

        if (!isClass)
        {
            return null;
        }

        if (name.EndsWith("ProcessOrchestrator", StringComparison.Ordinal))
        {
            return ("*ProcessOrchestrator", "Application/Processes/<Process>/");
        }

        if (name.EndsWith("ProcessState", StringComparison.Ordinal))
        {
            return ("*ProcessState", "Application/Processes/<Process>/");
        }

        if (name.EndsWith("ModelConfiguration", StringComparison.Ordinal)
            || name.EndsWith("StoreConfiguration", StringComparison.Ordinal))
        {
            return ("*ModelConfiguration or *StoreConfiguration", "Infrastructure/Persistence/");
        }

        if (name.EndsWith("Configuration", StringComparison.Ordinal)
            && name.Length > "Configuration".Length)
        {
            return ("*Configuration", "Infrastructure/Persistence/");
        }

        if (name.EndsWith("EventHandler", StringComparison.Ordinal))
        {
            return ("*EventHandler", "Application/Reactions/On<Event>/");
        }

        if (name.EndsWith("ReadModel", StringComparison.Ordinal))
        {
            return ("*ReadModel", "ReadModels/<Plural>/");
        }

        if (name.EndsWith("Adapter", StringComparison.Ordinal))
        {
            return ("*Adapter", "Infrastructure/<Port>/");
        }

        return null;
    }

    /// <summary>Returns true when the type's first source file sits in the expected folder; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="folder">The expected folder marker the suffix maps to.</param>
    /// <returns>True when the file path holds the suffix home.</returns>
    private static bool SitsInFolder(INamedTypeSymbol type, string folder)
    {
        string? file = null;
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (!string.IsNullOrEmpty(reference.SyntaxTree.FilePath))
            {
                file = reference.SyntaxTree.FilePath;
                break;
            }
        }

        if (string.IsNullOrEmpty(file))
        {
            return true;
        }

        var segments = file!.Split('/', '\\');

        return folder switch
        {
            "Ports/<Port>/" => HasSegment(segments, "Ports"),
            "Infrastructure/<Port>/" => IsAdapterFolder(segments),
            "ReadModels/<Plural>/" => HasSegment(segments, "ReadModels") && !HasSegment(segments, "Infrastructure"),
            "Application/Reactions/On<Event>/" => HasSegment(segments, "Reactions"),
            "Application/Processes/<Process>/" => HasSegment(segments, "Processes"),
            "Infrastructure/Persistence/" => HasSegment(segments, "Infrastructure") && HasSegment(segments, "Persistence"),
            _ => true,
        };
    }

    /// <summary>Returns true when the path holds an Infrastructure adapter folder: below Infrastructure but outside Persistence, Messaging and Pipeline; otherwise false.</summary>
    /// <param name="segments">The file path segments.</param>
    /// <returns>True when an adapter folder holds the file.</returns>
    private static bool IsAdapterFolder(string[] segments)
    {
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index].Equals("Infrastructure", StringComparison.Ordinal))
            {
                return !segments[index + 1].Equals("Persistence", StringComparison.Ordinal)
                    && !segments[index + 1].Equals("Messaging", StringComparison.Ordinal)
                    && !segments[index + 1].Equals("Pipeline", StringComparison.Ordinal);
            }
        }

        return false;
    }

    /// <summary>Returns true when the path holds the folder segment; otherwise false.</summary>
    /// <param name="segments">The file path segments.</param>
    /// <param name="folder">The folder segment to find.</param>
    /// <returns>True when the segment is present.</returns>
    private static bool HasSegment(string[] segments, string folder)
    {
        foreach (var segment in segments)
        {
            if (segment.Equals(folder, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
