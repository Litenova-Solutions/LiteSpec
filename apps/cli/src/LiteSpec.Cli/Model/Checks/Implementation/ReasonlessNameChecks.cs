using LiteSpec.Cli.Model.Checks.Implementation.Handlers;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>The reasonless-name check: no folder, project or type is named for the absence of a reason, such as Common, Shared or Helpers.</summary>
/// <follows>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</follows>
internal static class ReasonlessNameChecks
{
    /// <summary>Folder names that name the absence of a reason, including the project-only Providers name.</summary>
    private static readonly HashSet<string> ReasonlessFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shared", "Common", "Util", "Utils", "Helpers", "Misc", "Manager", "Providers",
    };

    /// <summary>Type names that name the absence of a reason.</summary>
    private static readonly HashSet<string> ReasonlessTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shared", "Common", "Util", "Utils", "Helpers", "Misc", "Manager",
    };

    /// <summary>Reports each folder, project or type outside the Kernel whose name states no reason.</summary>
    /// <param name="model">The loaded project model that holds the scanned code and the Kernel path.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var kernel = model.Config.KernelRoot;
        var reportedFolders = new HashSet<string>(StringComparer.Ordinal);
        var reportedTypes = new HashSet<string>(StringComparer.Ordinal);
        var files = new List<string>();

        foreach (var source in ReviewSources.Trees(model.Config))
        {
            files.Add(source.File);
        }

        foreach (var handler in model.Code.Handlers)
        {
            files.Add(handler.File);
        }

        foreach (var host in HostRow.All(model))
        {
            files.Add(host.File);
        }

        foreach (var domainEvent in model.Code.Events)
        {
            files.Add(domainEvent.File);
        }

        foreach (var endpoint in model.Code.Endpoints)
        {
            files.Add(endpoint.File);
        }

        foreach (var literal in model.Code.Literals)
        {
            files.Add(literal.File);
        }

        foreach (var comment in model.Code.Comments)
        {
            files.Add(comment.File);
        }

        foreach (var file in files.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (UnderKernel(kernel, file))
            {
                continue;
            }

            var relative = PathText.Relative(model.Config.Root, file);

            if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            {
                continue;
            }

            var parts = relative.Split('/');

            for (var index = 0; index < parts.Length - 1; index++)
            {
                var folder = string.Join('/', parts[..(index + 1)]);

                if (ReasonlessFolders.Contains(parts[index]) && reportedFolders.Add(folder))
                {
                    findings.Add(new Finding(
                        "name-reason-missing",
                        $"Folder '{folder}' carries the reasonless name '{parts[index]}'.",
                        file,
                        1,
                        null));
                }
            }
        }

        ReportProjectNames(model, reportedFolders, findings);

        foreach (var (type, file, line) in ReasonlessTypeSites(model))
        {
            if (UnderKernel(kernel, file) || !reportedTypes.Add(type + "\n" + file + "\n" + line))
            {
                continue;
            }

            findings.Add(new Finding(
                "name-reason-missing",
                $"Type '{type}' carries a reasonless name.",
                file,
                line,
                null));
        }
    }

    /// <summary>Reports each configured project folder whose own name states no reason.</summary>
    /// <param name="model">The loaded project model that holds the configured roots.</param>
    /// <param name="reportedFolders">The folders already reported, so each project reports once.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void ReportProjectNames(ProjectModel model, HashSet<string> reportedFolders, List<Finding> findings)
    {
        var roots = new List<string>();
        roots.AddRange(model.Config.ModulesRoots);
        roots.AddRange(model.Config.WebApiRoots);
        roots.AddRange(model.Config.WorkerRoots);

        if (model.Config.KernelRoot.Length > 0)
        {
            roots.Add(model.Config.KernelRoot);
        }

        if (model.Config.PlatformRoot.Length > 0)
        {
            roots.Add(model.Config.PlatformRoot);
        }

        var rulebooks = SourceRoots.RulebookRoot(model.Config);

        if (rulebooks.Length > 0)
        {
            roots.Add(rulebooks);
        }

        foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal))
        {
            if (UnderKernel(model.Config.KernelRoot, root))
            {
                continue;
            }

            var name = SourceRoots.FolderName(root);

            if (!ReasonlessFolders.Contains(name))
            {
                continue;
            }

            var relative = PathText.Relative(model.Config.Root, root);

            if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            {
                continue;
            }

            if (reportedFolders.Add(relative))
            {
                findings.Add(new Finding(
                    "name-reason-missing",
                    $"Folder '{relative}' carries the reasonless name '{name}'.",
                    root,
                    1,
                    null));
            }
        }
    }

    /// <summary>Whether the file sits under the Kernel project.</summary>
    /// <param name="kernel">The Kernel project path.</param>
    /// <param name="file">The full path of the file under test.</param>
    /// <returns>True when the file sits under the Kernel project; otherwise false.</returns>
    private static bool UnderKernel(string kernel, string file)
    {
        if (kernel.Length == 0)
        {
            return false;
        }

        var relative = PathText.Relative(kernel, file);

        return !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }

    /// <summary>Whether the file sits in a Domain folder under the consumer root.</summary>
    /// <param name="root">The consumer root the file is relative to.</param>
    /// <param name="file">The full path of the file under test.</param>
    /// <returns>True when a Domain segment holds the file; otherwise false.</returns>
    private static bool IsUnderDomain(string root, string file)
    {
        var relative = PathText.Relative(root, file);

        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            return false;
        }

        return relative.Split('/').Contains("Domain", StringComparer.Ordinal);
    }

    /// <summary>Every reasonless type name with its first site, in file and line order.</summary>
    /// <param name="model">The loaded project model that holds each scanned source tree and code fact.</param>
    /// <returns>Each reasonless type name with its first site, in file and line order.</returns>
    private static List<(string Type, string File, int Line)> ReasonlessTypeSites(ProjectModel model)
    {
        var sites = new Dictionary<string, (string File, int Line)>(StringComparer.Ordinal);

        void Add(string? type, string file, int line)
        {
            if (type is not { Length: > 0 } || sites.ContainsKey(type + "\n" + file + "\n" + line))
            {
                return;
            }

            var key = type + "\n" + file + "\n" + line;

            if (ReasonlessTypes.Contains(type))
            {
                sites[key] = (file, line);

                return;
            }

            if (type.EndsWith("Queries", StringComparison.Ordinal) && IsUnderDomain(model.Config.Root, file))
            {
                sites[key] = (file, line);
            }
        }

        foreach (var source in ReviewSources.Trees(model.Config))
        {
            if (UnderKernel(model.Config.KernelRoot, source.File))
            {
                continue;
            }

            foreach (var declared in source.Tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
            {
                if (declared is TypeDeclarationSyntax typed
                    && (GeneratedCode.HasGeneratedCodeAttribute(typed) || GeneratedCode.IsMigration(typed)))
                {
                    continue;
                }

                var name = declared.Identifier.ValueText;

                if (name.Length == 0)
                {
                    continue;
                }

                var line = source.Tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
                Add(name, source.File, line);
            }
        }

        foreach (var handler in model.Code.Handlers)
        {
            Add(handler.Class, handler.File, handler.Line);
        }

        foreach (var host in HostRow.All(model))
        {
            Add(host.Class, host.File, host.Line);
        }

        foreach (var domainEvent in model.Code.Events)
        {
            Add(domainEvent.Class, domainEvent.File, domainEvent.Line);
        }

        foreach (var literal in model.Code.Literals)
        {
            Add(literal.Class, literal.File, literal.Line);
        }

        return [.. sites
            .OrderBy(entry => entry.Value.File, StringComparer.Ordinal)
            .ThenBy(entry => entry.Value.Line)
            .Select(entry =>
            {
                var separator = entry.Key.LastIndexOf('\n');
                var second = entry.Key.LastIndexOf('\n', separator - 1);
                var type = entry.Key.Substring(0, second);
                return (type, entry.Value.File, entry.Value.Line);
            })];
    }
}
