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

    /// <summary>The reasonless folder names as a list, for testing one path segment without allocating it.</summary>
    private static readonly string[] ReasonlessFolderNames = ["Shared", "Common", "Util", "Utils", "Helpers", "Misc", "Manager", "Providers"];

    /// <summary>Type names that name the absence of a reason.</summary>
    private static readonly HashSet<string> ReasonlessTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shared", "Common", "Util", "Utils", "Helpers", "Misc", "Manager",
    };

    /// <summary>The source count past which the tree walk runs in parallel; at or below it the walk stays sequential.</summary>
    private const int ParallelThreshold = 16;

    /// <summary>Reports each folder, project or type outside the Kernel whose name states no reason.</summary>
    /// <param name="model">The loaded project model that holds the scanned code and the Kernel path.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var kernel = model.Config.KernelRoot;
        var reportedFolders = new HashSet<string>(StringComparer.Ordinal);
        var reportedTypes = new HashSet<(string Type, string File, int Line)>();
        var files = new List<string>();
        var trees = ReviewSources.Trees(model);

        foreach (var source in trees)
        {
            files.Add(source.File);
        }

        foreach (var handler in model.Code.Handlers)
        {
            files.Add(handler.File);
        }

        var hosts = HostRow.All(model);

        foreach (var host in hosts)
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

        ReportFolderNames(model, kernel, files, reportedFolders, findings);
        ReportProjectNames(model, reportedFolders, findings);

        foreach (var (type, file, line) in ReasonlessTypeSites(model, trees, hosts))
        {
            if (UnderKernel(kernel, file) || !reportedTypes.Add((type, file, line)))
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

    /// <summary>Reports each reasonless folder holding one of the files, once per folder at its first file in ordinal order.</summary>
    /// <param name="model">The loaded project model that holds the consumer root.</param>
    /// <param name="kernel">The Kernel project path.</param>
    /// <param name="files">Every file the folder rule reads, before duplicates are removed.</param>
    /// <param name="reportedFolders">The folders already reported, so each folder reports once and project names skip it.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void ReportFolderNames(
        ProjectModel model, string kernel, IReadOnlyList<string> files, HashSet<string> reportedFolders, List<Finding> findings)
    {
        var distinct = files.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        // Each file scans into its own slot in parallel, and the slots merge in file order,
        // so each folder still reports at its first file exactly as the sequential scan did.
        var slots = new List<(string Folder, string Segment, string File)>[distinct.Count];

        if (distinct.Count <= ParallelThreshold)
        {
            for (var index = 0; index < distinct.Count; index++)
            {
                slots[index] = FolderCandidatesOf(model, kernel, distinct[index]);
            }
        }
        else
        {
            Parallel.For(0, distinct.Count, index => slots[index] = FolderCandidatesOf(model, kernel, distinct[index]));
        }

        foreach (var slot in slots)
        {
            foreach (var (folder, segment, file) in slot)
            {
                if (reportedFolders.Add(folder))
                {
                    findings.Add(new Finding(
                        "name-reason-missing",
                        $"Folder '{folder}' carries the reasonless name '{segment}'.",
                        file,
                        1,
                        null));
                }
            }
        }
    }

    /// <summary>Every reasonless folder holding one file outside the Kernel, in path order.</summary>
    /// <param name="model">The loaded project model that holds the consumer root.</param>
    /// <param name="kernel">The Kernel project path.</param>
    /// <param name="file">The full path of the file under test.</param>
    /// <returns>Each reasonless folder segment with its folder path, or none when the file sits outside the root or under the Kernel.</returns>
    private static List<(string Folder, string Segment, string File)> FolderCandidatesOf(ProjectModel model, string kernel, string file)
    {
        var candidates = new List<(string Folder, string Segment, string File)>();
        var relative = PathText.Relative(model.Config.Root, file);

        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            return candidates;
        }

        var start = 0;

        while (true)
        {
            var slash = relative.IndexOf('/', start);

            if (slash < 0)
            {
                break;
            }

            var segment = relative.AsSpan(start, slash - start);

            if (IsReasonlessFolder(segment))
            {
                candidates.Add((relative.Substring(0, slash), segment.ToString(), file));
            }

            start = slash + 1;
        }

        if (candidates.Count > 0 && UnderKernel(kernel, file))
        {
            return [];
        }

        return candidates;
    }

    /// <summary>Whether one path segment carries a reasonless folder name.</summary>
    /// <param name="segment">The path segment under test.</param>
    /// <returns>True when the segment is a reasonless folder name; otherwise false.</returns>
    private static bool IsReasonlessFolder(ReadOnlySpan<char> segment)
    {
        foreach (var name in ReasonlessFolderNames)
        {
            if (segment.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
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

        var start = 0;

        while (true)
        {
            var slash = relative.IndexOf('/', start);
            var end = slash < 0 ? relative.Length : slash;

            if (relative.AsSpan(start, end - start).Equals("Domain", StringComparison.Ordinal))
            {
                return true;
            }

            if (slash < 0)
            {
                return false;
            }

            start = slash + 1;
        }
    }

    /// <summary>Every reasonless type name with its first site, in file and line order.</summary>
    /// <param name="model">The loaded project model that holds each scanned source tree and code fact.</param>
    /// <param name="trees">Every backend file with its parsed tree, shared with the folder scan.</param>
    /// <param name="hosts">Every event handler and job host, shared with the folder scan.</param>
    /// <returns>Each reasonless type name with its first site, in file and line order.</returns>
    private static List<(string Type, string File, int Line)> ReasonlessTypeSites(
        ProjectModel model, IReadOnlyList<ReviewSources.ReviewSource> trees, IReadOnlyList<HostRow> hosts)
    {
        var sites = new List<(string Type, string File, int Line)>();
        var seen = new HashSet<(string Type, string File, int Line)>();
        var domainByFile = new Dictionary<string, bool>(StringComparer.Ordinal);

        void Add(string? type, string file, int line)
        {
            if (type is not { Length: > 0 })
            {
                return;
            }

            if (!ReasonlessTypes.Contains(type))
            {
                if (!type.EndsWith("Queries", StringComparison.Ordinal))
                {
                    return;
                }

                if (!domainByFile.TryGetValue(file, out var domain))
                {
                    domain = IsUnderDomain(model.Config.Root, file);
                    domainByFile[file] = domain;
                }

                if (!domain)
                {
                    return;
                }
            }

            if (seen.Add((type, file, line)))
            {
                sites.Add((type, file, line));
            }
        }

        var candidates = new List<(string Type, string File, int Line)>();

        if (trees.Count <= ParallelThreshold)
        {
            foreach (var source in trees)
            {
                candidates.AddRange(TypeCandidatesOf(model, source));
            }
        }
        else
        {
            // Each source is walked into its own list in parallel, and the lists join
            // in source order, so the sites match the sequential walk exactly.
            var slots = new List<(string Type, string File, int Line)>[trees.Count];

            Parallel.ForEach(
                Enumerable.Range(0, trees.Count),
                index => slots[index] = TypeCandidatesOf(model, trees[index]));

            foreach (var slot in slots)
            {
                candidates.AddRange(slot);
            }
        }

        foreach (var candidate in candidates)
        {
            Add(candidate.Type, candidate.File, candidate.Line);
        }

        foreach (var handler in model.Code.Handlers)
        {
            Add(handler.Class, handler.File, handler.Line);
        }

        foreach (var host in hosts)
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
            .OrderBy(entry => entry.File, StringComparer.Ordinal)
            .ThenBy(entry => entry.Line)];
    }

    /// <summary>Every reasonless-candidate type name one source file declares outside the Kernel, in declaration order.</summary>
    /// <param name="model">The loaded project model that holds the Kernel path.</param>
    /// <param name="source">The file with its parsed tree.</param>
    /// <returns>Each declared reasonless or Domain-Queries candidate name with its file and line.</returns>
    private static List<(string Type, string File, int Line)> TypeCandidatesOf(ProjectModel model, ReviewSources.ReviewSource source)
    {
        var candidates = new List<(string Type, string File, int Line)>();

        if (UnderKernel(model.Config.KernelRoot, source.File))
        {
            return candidates;
        }

        foreach (var node in source.Tree.GetRoot().DescendantNodes())
        {
            if (node is not BaseTypeDeclarationSyntax declared)
            {
                continue;
            }

            var name = declared.Identifier.ValueText;

            if (name.Length == 0
                || (!ReasonlessTypes.Contains(name) && !name.EndsWith("Queries", StringComparison.Ordinal)))
            {
                continue;
            }

            if (declared is TypeDeclarationSyntax typed
                && (GeneratedCode.HasGeneratedCodeAttribute(typed) || GeneratedCode.IsMigration(typed)))
            {
                continue;
            }

            var line = source.Tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
            candidates.Add((name, source.File, line));
        }

        return candidates;
    }
}
