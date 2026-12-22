using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.RecordShape;

/// <summary>The folder checks: every folder is one of the closed set of its layer and level, every module folder names a declared module, and every record sits in the folder and level its type allows.</summary>
/// <follows>litespec/core/model#write-every-record-in-its-home</follows>
/// <follows>litespec/core/model#give-every-record-one-parent</follows>
/// <follows>litespec/core/model#hold-module-rules-in-rule-folders</follows>
internal static class FolderChecks
{
    /// <summary>Type folders directly under <c>intent/</c>.</summary>
    private static readonly HashSet<string> IntentRootFolders = new(StringComparer.Ordinal)
    {
        "goals", "directions", "problems", "constraints", "decisions", "research", "actors", "flows", "roles", "requirements",
    };

    /// <summary>Folders directly under <c>implementation/</c>.</summary>
    private static readonly HashSet<string> ImplementationRootFolders = new(StringComparer.Ordinal)
    {
        "decisions", "modules", "api", "guides", "writing", "operations", "runbooks",
    };

    /// <summary>Folders under <c>implementation/modules/&lt;m&gt;/</c>.</summary>
    private static readonly HashSet<string> ImplementationModuleFolders = new(StringComparer.Ordinal)
    {
        "decisions", "runbooks",
    };

    /// <summary>Folders under <c>implementation/</c> whose documents nest freely: no record type lives there.</summary>
    private static readonly HashSet<string> ImplementationDocumentFolders = new(StringComparer.Ordinal)
    {
        "api", "guides", "writing", "operations",
    };

    /// <summary>Record layers with folders the check walks, beside the generated folders the check skips.</summary>
    private static readonly HashSet<string> Layers = new(StringComparer.Ordinal)
    {
        "intent", "behavior", "implementation", "governance", "proof",
    };

    /// <summary>File extensions a record layer holds: the record file and the explanation or document beside it. Every other file in the record tree is stray.</summary>
    private static readonly HashSet<string> RecordFileExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".yaml", ".md",
    };

    /// <summary>Known files at a record root that hold no record: the project, glossary, cast and product declarations, the refusal sets, the UI Registry lock and the record tree gitignore the starter writes.</summary>
    private static readonly HashSet<string> RootFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "refusals.yaml", "project.yaml", "glossary.yaml", "product.yaml", "cast.yaml", "ui-registry.lock.yaml", ".gitignore",
    };


    /// <summary>Reports record-placement-invalid.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var declared = DeclaredModules(model);
        var areas = DeclaredRulebooks(model);

        CheckFolders(model, declared, areas, findings);
        CheckStrayFiles(model, findings);
        CheckRecords(model, findings);
    }

    /// <summary>The names of the declared modules.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>Each module name the model declares, from its module records.</returns>
    private static HashSet<string> DeclaredModules(ProjectModel model)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record.Type == RecordTypes.Module
                && Identifiers.TrySplit(record.Id, out var prefix, out var home, out var name)
                && home is null
                && prefix == RecordTypes.Module)
            {
                declared.Add(name);
            }
        }

        return declared;
    }

    /// <summary>The names of the declared rulebooks.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>Each rulebook name the model declares, from its rulebook records.</returns>
    private static HashSet<string> DeclaredRulebooks(ProjectModel model)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record.Type == RecordTypes.Rulebook
                && Identifiers.TrySplit(record.Id, out var prefix, out var home, out var name)
                && home is null
                && prefix == RecordTypes.Rulebook)
            {
                declared.Add(name);
            }
        }

        return declared;
    }

    /// <summary>Reports each folder outside the closed set, each module folder naming no declared module, and each rulebook folder naming no declared rulebook.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <param name="declared">The names of the declared modules.</param>
    /// <param name="areas">The names of the declared rulebooks.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFolders(ProjectModel model, HashSet<string> declared, HashSet<string> areas, List<Finding> findings)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var modules = new List<(string Directory, string Name)>();
        var rulebooks = new List<(string Directory, string Name)>();

        foreach (var root in model.Config.RecordRoots)
        {
            var anchored = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (!seen.Add(anchored) || !Directory.Exists(anchored))
            {
                continue;
            }

            var stack = new Stack<string>(Directory
                .EnumerateDirectories(anchored)
                .OrderByDescending(child => child, StringComparer.Ordinal));

            while (stack.Count > 0)
            {
                var directory = stack.Pop();

                if (SourceTree.SkippedFolders.Contains(Path.GetFileName(directory)))
                {
                    continue;
                }

                var full = AnchoredSegments(anchored, directory);

                // Generated folders and free-form documents are allowed and their
                // children are skipped; an invalid folder is reported and pruned,
                // so one stray subtree draws one finding.
                if (SkipSubtree(full))
                {
                    CollectModule(full, directory, modules);
                    CollectRulebook(full, directory, rulebooks);
                    continue;
                }

                if (!IsFolder(full, anchored, directory))
                {
                    if (full is ["behavior", "modules", _, var sub] && !RecordFolders.BehaviorModuleFolders.Contains(sub))
                    {
                        findings.Add(new Finding(
                            "record-placement-invalid",
                            $"Folder '{PathText.Relative(model.Config.Root, directory)}' is no typed folder of its module; aggregates live in 'behavior/modules/<m>/aggregates/<aggregate>/', and the other module children in their named folders.",
                            directory,
                            1,
                            null));
                        continue;
                    }

                    if (full is ["behavior", "rulebooks", _, var area] && area != "rule-tables")
                    {
                        findings.Add(new Finding(
                            "record-placement-invalid",
                            $"Folder '{PathText.Relative(model.Config.Root, directory)}' is no typed folder of its rulebook; rule tables lives in 'behavior/rulebooks/<area>/rule-tables/<name>/'.",
                            directory,
                            1,
                            null));
                        continue;
                    }

                    findings.Add(new Finding(
                        "record-placement-invalid",
                        $"Folder '{PathText.Relative(model.Config.Root, directory)}' sits outside the closed folder set of its layer and level.",
                        directory,
                        1,
                        null));
                    continue;
                }

                CollectModule(full, directory, modules);
                CollectRulebook(full, directory, rulebooks);

                foreach (var child in Directory
                    .EnumerateDirectories(directory)
                    .OrderByDescending(next => next, StringComparer.Ordinal))
                {
                    stack.Push(child);
                }
            }
        }

        foreach (var (directory, name) in modules.OrderBy(entry => entry.Directory, StringComparer.Ordinal))
        {
            if (!declared.Contains(name))
            {
                findings.Add(new Finding(
                    "record-placement-invalid",
                    $"Module folder '{PathText.Relative(model.Config.Root, directory)}' names no declared module.",
                    directory,
                    1,
                    null));
            }
        }

        foreach (var (directory, name) in rulebooks.OrderBy(entry => entry.Directory, StringComparer.Ordinal))
        {
            if (!areas.Contains(name))
            {
                findings.Add(new Finding(
                    "record-placement-invalid",
                    $"Rulebook folder '{PathText.Relative(model.Config.Root, directory)}' names no declared rulebook.",
                    directory,
                    1,
                    null));
            }
        }
    }

    /// <summary>Reports each stray file in the record tree and each empty record folder: a record layer holds only record files and explanations, and a folder a named record owns holds its record.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStrayFiles(ProjectModel model, List<Finding> findings)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in model.Config.RecordRoots)
        {
            var anchored = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (!seen.Add(anchored) || !Directory.Exists(anchored))
            {
                continue;
            }

            CheckStrayFilesUnderRoot(model, anchored, findings);
        }
    }

    /// <summary>Reports each stray file under one record root and each record folder under it that holds no files, skipping the generated folders and the proof layer.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <param name="root">The record root to walk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStrayFilesUnderRoot(ProjectModel model, string root, List<Finding> findings)
    {
        var files = new List<string>();
        var folders = new List<string>();
        var stack = new Stack<string>([root]);

        while (stack.Count > 0)
        {
            var directory = stack.Pop();
            folders.Add(directory);

            foreach (var file in EnumerateFilesOf(directory))
            {
                files.Add(file);
            }

            foreach (var child in EnumerateDirectoriesOf(directory))
            {
                var segments = AnchoredSegments(root, child);

                if (segments.Length > 0
                    && (Records.GeneratedFolders.Names.Contains(segments[0]) || segments[0] == "proof"))
                {
                    continue;
                }

                stack.Push(child);
            }
        }

        files.Sort(StringComparer.Ordinal);

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            if (RootFiles.Contains(fileName))
            {
                continue;
            }

            var extension = Path.GetExtension(file);

            if (RecordFileExtensions.Contains(extension))
            {
                continue;
            }

            var message = string.Equals(extension, ".yml", StringComparison.OrdinalIgnoreCase)
                ? $"File '{PathText.Relative(model.Config.Root, file)}' sits in the record tree, which holds only '.yaml' records and '.md' explanations; rename '.yml' to '.yaml'."
                : $"File '{PathText.Relative(model.Config.Root, file)}' sits in the record tree, which holds only '.yaml' records and '.md' explanations; move it out of the record tree.";

            findings.Add(new Finding("record-placement-invalid", message, file, 1, null));
        }

        if (files.Count == 0)
        {
            return;
        }

        var holding = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            AddAncestors(file, root, holding);
        }

        foreach (var record in model.Records)
        {
            if (!record.Derived)
            {
                AddAncestors(record.File, root, holding);
            }
        }

        folders.Sort(StringComparer.Ordinal);

        foreach (var folder in folders)
        {
            var full = AnchoredSegments(root, folder);

            if (full.Length == 0
                || !RecordFolders.IsRecordFolder(full)
                || holding.Contains(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)))
            {
                continue;
            }

            findings.Add(new Finding(
                "record-placement-invalid",
                $"Folder '{PathText.Relative(model.Config.Root, folder)}' is a record folder and holds no files; write the record it names or remove the folder.",
                folder,
                1,
                null));
        }
    }

    /// <summary>Adds each ancestor folder of one path, up to its record root, to a holding set: the folders a file or a declared record sits under.</summary>
    /// <param name="path">The absolute file path whose ancestors are collected.</param>
    /// <param name="root">The record root the walk stops at.</param>
    /// <param name="holding">The ancestor folders collected so far, appended in place.</param>
    private static void AddAncestors(string path, string root, HashSet<string> holding)
    {
        for (var parent = Path.GetDirectoryName(path); parent is { Length: > 0 }; parent = Path.GetDirectoryName(parent))
        {
            holding.Add(parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            if (string.Equals(parent, root, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
        }
    }

    /// <summary>Every file directly in one folder in ordinal order, or an empty list when the folder cannot be read.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <returns>The files directly in the folder in ordinal order.</returns>
    private static List<string> EnumerateFilesOf(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder)
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Every child folder of one folder in ordinal order, without skipped tool folders, or an empty list when the folder cannot be read.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <returns>The child folders in ordinal order.</returns>
    private static List<string> EnumerateDirectoriesOf(string folder)
    {
        try
        {
            return Directory.EnumerateDirectories(folder)
                .Where(child => !SourceTree.SkippedFolders.Contains(Path.GetFileName(child)))
                .OrderBy(child => child, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The directory path as segments anchored at its record layer.</summary>
    /// <param name="root">The record root the directory sits under.</param>
    /// <param name="directory">The absolute directory path.</param>
    /// <returns>The segments from the record layer down, or the relative segments when the root names no layer.</returns>
    private static string[] AnchoredSegments(string root, string directory)
    {
        var relative = PathText.Relative(root, directory);

        if (relative == ".")
        {
            return [];
        }

        var segments = relative.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        var anchor = Path.GetFileName(root);

        return IsLayer(anchor) ? [anchor, .. segments] : segments;
    }

    /// <summary>Whether the name is a record layer or a generated folder.</summary>
    /// <param name="name">The folder name under test.</param>
    /// <returns>True when the name is a record layer or a generated folder; otherwise false.</returns>
    private static bool IsLayer(string name) => Layers.Contains(name) || Records.GeneratedFolders.Names.Contains(name);

    /// <summary>Whether the folder's subtree is skipped: generated output or free-form documents.</summary>
    /// <param name="full">The directory segments anchored at the record layer.</param>
    /// <returns>True when the folder is allowed and its children are skipped; otherwise false.</returns>
    private static bool SkipSubtree(string[] full)
    {
        if (full.Length == 0)
        {
            return true;
        }

        if (Records.GeneratedFolders.Names.Contains(full[0]) || full[0] == "proof")
        {
            return true;
        }

        // Project conventions are provision-shaped Markdown that rules reads; no record type lives there.
        if (full is ["governance", "conventions", ..])
        {
            return true;
        }

        // Documents and contracts nest freely: no record type lives there.
        if (full[0] == "implementation" && full.Length >= 3 && ImplementationDocumentFolders.Contains(full[1]))
        {
            return true;
        }

        return false;
    }

    /// <summary>Whether the folder is one of the closed set of its layer and level.</summary>
    /// <param name="full">The directory segments anchored at the record layer.</param>
    /// <param name="root">The record root the directory sits under.</param>
    /// <param name="directory">The absolute directory path.</param>
    /// <returns>True when the folder is allowed; otherwise false.</returns>
    private static bool IsFolder(string[] full, string root, string directory)
    {
        if (full.Length == 0)
        {
            return true;
        }

        // A named record's own folder, such as intent/goals/<name> or a use-case folder inside an
        // aggregate. It holds the record beside its explanation, and the record check reads its name.
        if (RecordFolders.IsRecordFolder(full))
        {
            return true;
        }

        return full[0] switch
        {
            "intent" => IsIntentFolder(full),
            "behavior" => IsBehaviorFolder(full),
            "implementation" => IsImplementationFolder(full),
            "governance" => IsGovernanceFolder(full),
            _ when Records.GeneratedFolders.Names.Contains(full[0]) || full[0] == "proof" => true,
            _ => false,
        };
    }

    /// <summary>Whether the folder is one of the closed set of the intent layer.</summary>
    /// <param name="full">The directory segments anchored at the record layer.</param>
    /// <returns>True when the folder is allowed; otherwise false.</returns>
    private static bool IsIntentFolder(string[] full)
    {
        if (full.Length == 1)
        {
            return true;
        }

        // A problem's features sit in its features folder; each feature is a named record folder inside it.
        if (full[1] == "problems" && full.Length > 2)
        {
            return (full.Length == 4 && full[3] == "features")
                || (full.Length == 6 && full[3] == "features" && full[5] == "requirements");
        }

        if (full[1] == "requirements")
        {
            return full.Length <= 3;
        }

        return full.Length == 2 && IntentRootFolders.Contains(full[1]);
    }

    /// <summary>Whether the folder is one of the closed set of the behavior layer.</summary>
    /// <param name="full">The directory segments anchored at the record layer.</param>
    /// <returns>True when the folder is allowed; otherwise false.</returns>
    private static bool IsBehaviorFolder(string[] full)
    {
        if (full.Length == 1)
        {
            return true;
        }

        if (full[1] == "modules")
        {
            if (full.Length <= 3)
            {
                return true;
            }

            if (full.Length == 4)
            {
                return RecordFolders.BehaviorModuleFolders.Contains(full[3]);
            }

            // A typed child folder of a module is a named record folder, which the record folder check accepts
            // before this one. Only the aggregates folder holds a folder of its own, and each aggregate holds
            // its typed folders.
            if (full[3] != "aggregates")
            {
                return false;
            }

            return full.Length == 5 || (full.Length == 6 && RecordFolders.AggregateFolders.Contains(full[5]));
        }

        if (full[1] == "rulebooks")
        {
            if (full.Length <= 3)
            {
                return true;
            }

            // A rulebook holds only its rule tables. Each table is a named
            // record folder inside it, which the record folder check accepts before this one.
            return full.Length == 4 && full[3] == "rule-tables";
        }

        if (full[1] == "entry-points")
        {
            if (full.Length <= 3)
            {
                return true;
            }

            return full.Length == 4 && full[3] == "screens";
        }

        return full.Length == 2 && (full[1] == "rules" || full[1] == "external-systems");
    }

    /// <summary>Whether the folder is one of the closed set of the implementation layer.</summary>
    /// <param name="full">The directory segments anchored at the record layer.</param>
    /// <returns>True when the folder is allowed; otherwise false.</returns>
    private static bool IsImplementationFolder(string[] full)
    {
        if (full.Length == 1)
        {
            return true;
        }

        if (full[1] == "modules")
        {
            if (full.Length <= 3)
            {
                return true;
            }

            return full.Length == 4 && ImplementationModuleFolders.Contains(full[3]);
        }

        return full.Length == 2 && ImplementationRootFolders.Contains(full[1]);
    }

    /// <summary>Whether the folder is one of the closed set of the governance layer.</summary>
    /// <param name="full">The directory segments anchored at the record layer.</param>
    /// <returns>True when the folder is allowed; otherwise false.</returns>
    private static bool IsGovernanceFolder(string[] full)
    {
        if (full.Length == 1)
        {
            return true;
        }

        if (full[1] == "modules")
        {
            if (full.Length <= 3)
            {
                return true;
            }

            return full.Length == 4 && full[3] == "waivers";
        }

        return full.Length == 2 && full[1] == "waivers";
    }

    /// <summary>Collects the module folder for the declaration check.</summary>
    /// <param name="full">The directory segments anchored at the record layer.</param>
    /// <param name="directory">The absolute directory path.</param>
    /// <param name="modules">The module folders collected so far, appended in place.</param>
    private static void CollectModule(string[] full, string directory, List<(string Directory, string Name)> modules)
    {
        if (full is [var layer, "modules", var name]
            && (layer == "behavior" || layer == "implementation" || layer == "governance"))
        {
            modules.Add((directory, name));
        }
    }

    /// <summary>Collects the rulebook folder for the declaration check.</summary>
    /// <param name="full">The directory segments anchored at the record layer.</param>
    /// <param name="directory">The absolute directory path.</param>
    /// <param name="rulebooks">The rulebook folders collected so far, appended in place.</param>
    private static void CollectRulebook(string[] full, string directory, List<(string Directory, string Name)> rulebooks)
    {
        if (full is ["behavior", "rulebooks", var name])
        {
            rulebooks.Add((directory, name));
        }
    }

    /// <summary>Reports each record outside the folder and level its type allows.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRecords(ProjectModel model, List<Finding> findings)
    {
        foreach (var record in model.Records)
        {
            if (record.Derived || !RecordTypes.All.Contains(record.Type))
            {
                continue;
            }

            if (!UnderRoot(model.Config, record.File, out var segments))
            {
                continue;
            }

            if (segments.Length > 0 && Records.GeneratedFolders.Names.Contains(segments[0]))
            {
                continue;
            }

            CheckRecord(model, record, segments, findings);
        }
    }

    /// <summary>The record file path as segments relative to its record root, anchored at its record layer.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <param name="file">The absolute record file path.</param>
    /// <param name="segments">The segments from the record layer down.</param>
    /// <returns>True when the file sits under a record root; otherwise false.</returns>
    internal static bool UnderRoot(ConsumerConfig config, string file, out string[] segments)
    {
        foreach (var root in config.RecordRoots)
        {
            var trimmed = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var prefix = trimmed + Path.DirectorySeparatorChar;

            if (!file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relative = file[prefix.Length..].Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);

            if (relative.Length == 0)
            {
                segments = [];
                return false;
            }

            var anchor = Path.GetFileName(trimmed);

            segments = IsLayer(anchor) ? [anchor, .. relative] : relative;
            return true;
        }

        segments = [];
        return false;
    }

    /// <summary>Reports the record when it sits outside the folder and level its type allows.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <param name="record">The record whose file is inspected.</param>
    /// <param name="segments">The record file path as segments anchored at its record layer.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRecord(ProjectModel model, Record record, string[] segments, List<Finding> findings)
    {
        var fileName = segments[^1];
        var folders = segments[..^1];

        if (record.Type == RecordTypes.Term)
        {
            if (!IsGlossary(model.Config, record.File))
            {
                findings.Add(new Finding(
                    "record-placement-invalid",
                    $"Term '{record.Id}' sits in '{Display(folders)}', but {Expected(RecordTypes.Term)}.",
                    record.File, record.Line, SubjectOf(record)));
            }

            return;
        }

        if (fileName == "module.yaml" && record.Type == RecordTypes.Rule)
        {
            findings.Add(new Finding(
                "record-placement-invalid",
                $"Rule '{record.Id}' sits in '{PathText.Relative(model.Config.Root, record.File)}', but module rules live in their own folders under 'behavior/modules/<m>/rules/'.",
                record.File, record.Line, SubjectOf(record)));
            return;
        }

        if (record.Type == RecordTypes.Module && record.Has(RecordFields.Rules))
        {
            findings.Add(new Finding(
                "record-placement-invalid",
                $"Module '{record.Id}' holds rules in '{PathText.Relative(model.Config.Root, record.File)}'; module rules live in their own folders under 'behavior/modules/<m>/rules/'.",
                record.File, record.Line, SubjectOf(record)));
        }

        if (!RecordFolders.Places(record.Type, folders, fileName))
        {
            findings.Add(new Finding(
                "record-placement-invalid",
                $"{Label(record.Type)} '{record.Id}' sits in '{Display(folders)}', but {Expected(record.Type)}.",
                record.File, record.Line, SubjectOf(record)));
            return;
        }

        CheckAggregateFolder(model, record, folders, findings);
        CheckEventTranslates(model, record, folders, findings);

        // The entries of a file share its page's file, so the folder finding names the page once.
        if (!record.IsEntry && RecordFolders.FolderMismatch(record.Type, folders, fileName))
        {
            findings.Add(new Finding(
                "record-placement-invalid",
                $"{Label(record.Type)} '{record.Id}' sits in folder '{folders[folders.Length - 1]}', but its file is '{fileName}'; the folder must carry the file's name.",
                record.File, record.Line, SubjectOf(record)));
        }
    }

    /// <summary>Reports a record under an aggregates folder whose folder is not the plural its aggregate takes.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record.</param>
    /// <param name="record">The record whose aggregate folder is inspected.</param>
    /// <param name="folders">The record file path as folders anchored at its record layer.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAggregateFolder(ProjectModel model, Record record, string[] folders, List<Finding> findings)
    {
        if (folders is not ["behavior", "modules", _, "aggregates", var written, ..])
        {
            return;
        }

        string expected;

        if (record.Type == RecordTypes.Aggregate)
        {
            // The aggregate record names its own folder: the plural of its name part.
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                return;
            }

            expected = Naming.PluralKebab(name);
        }
        else if (AggregateFolderNames.OwnerDirectory(record.File) is { } owner
            && AggregateFolderNames.Resolve(model, written, owner) is (false, var resolved))
        {
            // Under an owned folder the aggregate record's own finding covers the folder,
            // so only an unowned folder is reported here.
            expected = resolved;
        }
        else
        {
            return;
        }

        if (string.Equals(expected, written, StringComparison.Ordinal))
        {
            return;
        }

        findings.Add(new Finding(
            "record-placement-invalid",
            record.Type == RecordTypes.Aggregate
                ? $"Aggregate '{record.Id}' sits in folder '{written}', but its folder is the plural of its name: '{expected}'."
                : $"{Label(record.Type)} '{record.Id}' sits in aggregate folder '{written}', but its aggregate lives in '{expected}'.",
            record.File, record.Line, SubjectOf(record)));
    }

    /// <summary>Reports a module or integration event filed under another module or aggregate than the domain event it translates, and an inbound integration event filed under another aggregate than the use case it runs.</summary>
    /// <param name="model">The loaded project model that holds the translated domain event.</param>
    /// <param name="record">The event record whose folder is inspected.</param>
    /// <param name="folders">The record file path as folders anchored at its record layer.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckEventTranslates(ProjectModel model, Record record, string[] folders, List<Finding> findings)
    {
        if (record.Type != RecordTypes.ModuleEvent && record.Type != RecordTypes.IntegrationEvent)
        {
            return;
        }

        if (folders is not ["behavior", "modules", var module, "aggregates", var written, ..])
        {
            return;
        }

        // An inbound event carries no translates: it sits under the aggregate of
        // its receiving module whose use case it runs.
        if (record.Type == RecordTypes.IntegrationEvent && record.Field(RecordFields.Direction) == "receive")
        {
            CheckInboundEventAggregate(model, record, module, written, findings);
            return;
        }

        // A missing or dangling translates is owned by the shape and link checks, so one defect draws one finding.
        var translatedIds = record.Ids(RecordFields.Translates);
        var translated = translatedIds.Count > 0 ? translatedIds[0] : null;

        if (translated is not { Length: > 0 }
            || !model.ById.TryGetValue(Identifiers.BaseId(translated), out var domainEvent)
            || domainEvent.Type != RecordTypes.DomainEvent)
        {
            return;
        }

        if (!UnderRoot(model.Config, domainEvent.File, out var eventSegments)
            || eventSegments is not ["behavior", "modules", var eventModule, "aggregates", var eventAggregate, ..])
        {
            return;
        }

        if (!string.Equals(eventModule, module, StringComparison.Ordinal))
        {
            findings.Add(new Finding(
                "record-placement-invalid",
                $"{Label(record.Type)} '{record.Id}' sits in module '{module}', but the domain event it translates lives in module '{eventModule}'.",
                record.File, record.Line, SubjectOf(record)));
        }

        if (!string.Equals(eventAggregate, written, StringComparison.Ordinal))
        {
            findings.Add(new Finding(
                "record-placement-invalid",
                $"{Label(record.Type)} '{record.Id}' sits in aggregate folder '{written}', but the domain event it translates lives in '{eventAggregate}'.",
                record.File, record.Line, SubjectOf(record)));
        }
    }

    /// <summary>Reports an inbound integration event filed under another aggregate than the use case it runs in its receiving module.</summary>
    /// <param name="model">The loaded project model that holds the reactions answering the event and the use cases they run.</param>
    /// <param name="record">The inbound event record whose folder is inspected.</param>
    /// <param name="module">The receiving module the event file sits under.</param>
    /// <param name="written">The aggregate folder the event file sits under.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckInboundEventAggregate(ProjectModel model, Record record, string module, string written, List<Finding> findings)
    {
        // Each reaction answering the event runs one use case; the event sits
        // under the aggregate of the receiving module whose use case it runs.
        var expected = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var reaction in model.Records.Where(candidate =>
            !candidate.Derived && candidate.Type == RecordTypes.Reaction))
        {
            if (!reaction.Ids(RecordFields.TriggeredBy).Select(Identifiers.BaseId).Contains(record.Id, StringComparer.Ordinal))
            {
                continue;
            }

            foreach (var run in reaction.EdgeIds(RecordFields.Runs))
            {
                if (!model.ById.TryGetValue(Identifiers.BaseId(run), out var useCase)
                    || useCase.Type != RecordTypes.UseCase)
                {
                    continue;
                }

                if (UnderRoot(model.Config, useCase.File, out var segments)
                    && segments is ["behavior", "modules", var useModule, "aggregates", var useAggregate, ..]
                    && string.Equals(useModule, module, StringComparison.Ordinal))
                {
                    expected.Add(useAggregate);
                }
            }
        }

        // No runnable use case of the receiving module resolved: the link and
        // trigger checks own the gap, so one defect draws one finding.
        if (expected.Count == 0 || expected.Contains(written))
        {
            return;
        }

        var homes = string.Join("', '", expected);

        findings.Add(new Finding(
            "record-placement-invalid",
            $"Integration event '{record.Id}' sits in aggregate folder '{written}', but the use case it runs lives in '{homes}'.",
            record.File, record.Line, SubjectOf(record)));
    }

    /// <summary>Whether the file is the glossary.</summary>
    /// <param name="config">The consumer configuration holding the glossary path.</param>
    /// <param name="file">The absolute file path.</param>
    /// <returns>True when the file is the glossary; otherwise false.</returns>
    private static bool IsGlossary(ConsumerConfig config, string file) =>
        string.Equals(FullPath(config.GlossaryPath), FullPath(file), StringComparison.OrdinalIgnoreCase);

    /// <summary>The absolute path, or the path itself when it cannot be resolved.</summary>
    /// <param name="path">The path to resolve.</param>
    /// <returns>The absolute path.</returns>
    private static string FullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path;
        }
    }

    /// <summary>The folders as a relative path with forward slashes.</summary>
    /// <param name="folders">The folder segments.</param>
    /// <returns>The joined folders, or a dot when the file sits directly under its record root.</returns>
    private static string Display(string[] folders) =>
        folders.Length == 0 ? "." : string.Join('/', folders);

    /// <summary>The prose label a finding shows for a record type.</summary>
    /// <param name="type">The record type identifier.</param>
    /// <returns>The capitalized prose label.</returns>
    private static string Label(string type)
    {
        var words = type.Replace('-', ' ');

        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>Where a record of the type lives, as a finding says it.</summary>
    /// <param name="type">The record type identifier.</param>
    /// <returns>The phrase, from the folder map; a requirement lives in its own folder inside its feature's folder.</returns>
    private static string Expected(string type) =>
        type == RecordTypes.Requirement
            ? "requirements live in their own folder under their feature's 'requirements/' folder, 'intent/problems/<problem>/features/<feature>/requirements/<name>/<name>.yaml', or at product level in 'intent/requirements/<name>/<name>.yaml'"
            : RecordFolders.Phrase(type);
}
