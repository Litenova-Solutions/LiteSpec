using System;

namespace LiteSpec.Model;

/// <summary>
///     Shared fail-loud file classification entry point used by both CLI readers and Roslyn
///     analyzers so a source file under a claimed codebase root resolves to the exact same
///     <see cref="ArchitectureLayer"/> everywhere or returns <see cref="ArchitectureLayer.Unknown"/>
///     instead of silently dropping out.
/// </summary>
/// <follows>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</follows>
public static class FileClassification
{
    /// <summary>Classifies one C# source file using declared layer metadata, assembly name, folder structure, and role suffix.</summary>
    /// <param name="filePath">The file path as the host reports it, or null when absent.</param>
    /// <param name="assemblyName">The assembly name holding the file.</param>
    /// <param name="declaredLayer">The declared <c>LiteSpecLayer</c> MSBuild property, or null when unset.</param>
    /// <param name="inClaimedRoot">True when the file resides inside a claimed source or test root.</param>
    /// <returns>The resolved <see cref="ArchitectureLayer"/>, or <see cref="ArchitectureLayer.Unknown"/> when unclassified inside a claimed root.</returns>
    public static ArchitectureLayer Classify(string? filePath, string assemblyName, string? declaredLayer, bool inClaimedRoot = false)
    {
        var layer = ArchitectureLayerResolver.FileLayer(filePath, assemblyName, declaredLayer);
        if (layer != ArchitectureLayer.None)
        {
            return layer;
        }

        if (IsExemptGeneratedOrRootFile(filePath))
        {
            return ArchitectureLayer.None;
        }

        return inClaimedRoot ? ArchitectureLayer.Unknown : ArchitectureLayer.None;
    }

    /// <summary>Returns true when the file is a generated artifact or conventional assembly entry file exempt from layer classification.</summary>
    /// <param name="filePath">The file path to inspect.</param>
    /// <returns>True when exempt; otherwise false.</returns>
    public static bool IsExemptGeneratedOrRootFile(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return true;
        }

        var normalized = filePath!.Replace('\\', '/');
        if (normalized.IndexOf("/obj/", StringComparison.OrdinalIgnoreCase) >= 0
            || normalized.IndexOf("/bin/", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        var slash = normalized.LastIndexOf('/');
        var fileName = slash >= 0 ? normalized.Substring(slash + 1) : normalized;

        if (fileName.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("GlobalUsings.cs", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("ModuleInitializer.cs", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("Program.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (fileName.Equals("AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var segment in normalized.Split('/'))
            {
                if (segment.Equals("Domain", StringComparison.OrdinalIgnoreCase)
                    || segment.Equals("Application", StringComparison.OrdinalIgnoreCase)
                    || segment.Equals("Ports", StringComparison.OrdinalIgnoreCase)
                    || segment.Equals("Infrastructure", StringComparison.OrdinalIgnoreCase)
                    || segment.Equals("WebApi", StringComparison.OrdinalIgnoreCase)
                    || segment.Equals("ReadModels", StringComparison.OrdinalIgnoreCase)
                    || segment.Equals("Mcp", StringComparison.OrdinalIgnoreCase)
                    || segment.Equals("Rulebooks", StringComparison.OrdinalIgnoreCase)
                    || segment.Equals("Contracts", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }
}
