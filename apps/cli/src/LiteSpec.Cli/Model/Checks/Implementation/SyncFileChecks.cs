using System.Text.Json;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The sync file check: every file <c>litespec sync</c> writes from the
///     configured targets and frontend clients exists and matches what the records render now,
///     no non-partial hand-written file suppresses a file sync renders cleanly, and no
///     hand-written partial companion stands beside a generated file outside the four
///     sanctioned partial hook slots.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SyncFileChecks
{
    /// <summary>Reports each synced file that is missing, differs from what the records render, is replaced and still present, and each hand-written file that suppresses a cleanly rendered sync output.</summary>
    /// <param name="model">The loaded project model holding the targets and frontend clients.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        // An invalid target renders nothing: the project schema owns its shape, and
        // sync names its error when it runs. The check judges the files that render.
        // A record sync cannot render from (a slot naming what no screen offers, two
        // screens on one route) stops the plan; the check reports that once instead
        // of failing the whole model check, and the record checks name the cause.
        SyncPlan.Plan plan;
        var sink = new List<SyncPlan.SyncAuditEntry>();
        var filterModule = model.OnlyModule ?? model.SyncFilterModule;

        try
        {
            plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(
                FilterModule: filterModule,
                AuditSink: sink,
                DotnetOnly: model.SyncDotnetOnly));
        }
        catch (InvalidOperationException exception)
        {
            findings.Add(new Finding(
                "sync-drift",
                $"`litespec sync` cannot render the records: {exception.Message}",
                ConsumerRoot.ProjectFile(model.Config.Root),
                1,
                null));
            return;
        }

        foreach (var file in plan.Files)
        {
            var relative = PathText.Relative(model.Config.Root, file.AbsolutePath);

            if (!File.Exists(file.AbsolutePath))
            {
                findings.Add(new Finding(
                    "sync-drift",
                    $"File '{relative}' is written by `litespec sync` and is missing. Run `litespec sync` and keep the files it writes.",
                    file.AbsolutePath,
                    1,
                    null));
                continue;
            }

            string current;

            try
            {
                current = File.ReadAllText(file.AbsolutePath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                current = "";
            }

            if (current != file.Content)
            {
                findings.Add(new Finding(
                    "sync-drift",
                    $"File '{relative}' differs from what `litespec sync` renders from the records. Run `litespec sync` and keep the files it writes.",
                    file.AbsolutePath,
                    1,
                    null));
            }
        }

        foreach (var deleted in plan.Deletions)
        {
            var relative = PathText.Relative(model.Config.Root, deleted.AbsolutePath);
            var isOrphan = string.Equals(
                Path.GetFullPath(deleted.AbsolutePath),
                Path.GetFullPath(deleted.ReplacedBy),
                StringComparison.OrdinalIgnoreCase);
            var message = isOrphan
                ? $"File '{relative}' is a generated file that `litespec sync` does not produce from the records and is still present. Run `litespec sync` and keep the files it writes."
                : $"File '{relative}' is replaced by '{PathText.Relative(model.Config.Root, deleted.ReplacedBy)}' from `litespec sync` and is still present. Run `litespec sync` and keep the files it writes.";

            findings.Add(new Finding(
                "sync-drift",
                message,
                deleted.AbsolutePath,
                1,
                null));
        }

        ReportSuppressed(model, plan, sink, findings, filterModule);
    }

    /// <summary>Reports each cleanly generatable sync output a non-partial hand-written file suppresses, from the audit entries of the normal build and from the files a suppression-bypassed build renders beside them, and each hand-written partial companion beside a generated file outside the four sanctioned partial hook slots. Nothing on disk is moved or written.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="plan">The normal plan rendered with suppression in force.</param>
    /// <param name="sink">The audit entries the normal build recorded.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="filterModule">Optional module filter restricting suppression checks.</param>
    private static void ReportSuppressed(ProjectModel model, SyncPlan.Plan plan, List<SyncPlan.SyncAuditEntry> sink, List<Finding> findings, string? filterModule)
    {
        var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var root = model.Config.Root;
        var bypassSink = new List<SyncPlan.SyncAuditEntry>();
        SyncPlan.Plan bypass;

        try
        {
            bypass = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(
                FilterModule: filterModule,
                AuditSink: bypassSink,
                BypassSuppression: true,
                DotnetOnly: true,
                SkipDeletions: true));
        }
        catch (InvalidOperationException exception)
        {
            findings.Add(new Finding(
                "sync-drift",
                $"`litespec sync` cannot render the records with suppression bypassed: {exception.Message}",
                ConsumerRoot.ProjectFile(model.Config.Root),
                1,
                null));
            return;
        }

        var bypassPaths = new HashSet<string>(
            bypass.Files.Select(file => Path.GetFullPath(file.AbsolutePath)),
            StringComparer.OrdinalIgnoreCase);
        var refusedTargets = new HashSet<string>(
            bypassSink
                .Where(candidate => candidate.Status == "shape-refused" && candidate.TargetPath.Length > 0)
                .Select(candidate => AbsoluteOf(root, candidate.TargetPath)),
            StringComparer.OrdinalIgnoreCase);
        var refusedRecords = new HashSet<(string Kind, string RecordId)>(
            bypassSink
                .Where(candidate => candidate.Status == "shape-refused" && candidate.Kind.Length > 0 && candidate.RecordId.Length > 0)
                .Select(candidate => (candidate.Kind, candidate.RecordId)));
        var reportedUnauthorized = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var generatedContent = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in plan.Files)
        {
            generatedContent[Path.GetFullPath(file.AbsolutePath)] = file.Content;
        }

        foreach (var file in bypass.Files)
        {
            generatedContent[Path.GetFullPath(file.AbsolutePath)] = file.Content;
        }

        foreach (var entry in sink
            .Where(candidate => candidate.Status == "suppressed" && candidate.TargetPath.Length > 0)
            .GroupBy(candidate => candidate.TargetPath, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(candidate => candidate.TargetPath, StringComparer.Ordinal))
        {
            var target = AbsoluteOf(root, entry.TargetPath);

            if (refusedTargets.Contains(target)
                || (entry.Kind.Length > 0 && entry.RecordId.Length > 0 && refusedRecords.Contains((entry.Kind, entry.RecordId)))
                || !bypassPaths.Contains(target))
            {
                continue;
            }

            var suppressor = SuppressorOf(model, entry.SuppressorPath, target);

            if (suppressor is not null && IsPartialCompanion(suppressor, StemOf(target)))
            {
                if (!IsSanctionedPartial(model, suppressor, target, GeneratedContentOf(generatedContent, target)))
                {
                    ReportUnauthorized(model, target, suppressor, findings, reportedUnauthorized);
                }

                continue;
            }

            if (!reported.Add(target))
            {
                continue;
            }

            findings.Add(SuppressedFinding(model, target, suppressor));
        }

        var normalPaths = new HashSet<string>(
            plan.Files.Select(file => file.AbsolutePath),
            StringComparer.OrdinalIgnoreCase);

        foreach (var file in bypass.Files
            .Where(candidate => !normalPaths.Contains(candidate.AbsolutePath))
            .OrderBy(candidate => candidate.AbsolutePath, StringComparer.Ordinal))
        {
            var fullTarget = Path.GetFullPath(file.AbsolutePath);

            if (reported.Contains(fullTarget) || refusedTargets.Contains(fullTarget))
            {
                continue;
            }

            var suppressor = FindSuppressor(file.AbsolutePath);

            if (suppressor is null)
            {
                continue;
            }

            if (IsPartialCompanion(suppressor, StemOf(file.AbsolutePath)))
            {
                if (!IsSanctionedPartial(model, suppressor, file.AbsolutePath, file.Content))
                {
                    ReportUnauthorized(model, file.AbsolutePath, suppressor, findings, reportedUnauthorized);
                }

                continue;
            }

            reported.Add(fullTarget);
            findings.Add(SuppressedFinding(model, file.AbsolutePath, suppressor));
        }

        ReportUnauthorizedCompanions(model, plan, generatedContent, refusedTargets, findings, reportedUnauthorized);
    }

    /// <summary>The suppressed-output finding for one generatable file and the hand-written file that suppresses it, when known.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="target">The absolute generated file path sync renders with suppression bypassed.</param>
    /// <param name="suppressor">The absolute hand-written suppressor path, or null when no suppressor file is named.</param>
    /// <returns>The sync-suppressed finding.</returns>
    private static Finding SuppressedFinding(ProjectModel model, string target, string? suppressor)
    {
        var relativeTarget = PathText.Relative(model.Config.Root, target);
        var message = suppressor is null
            ? $"A hand-written file suppresses generated file '{relativeTarget}' that `litespec sync` renders cleanly from the records. Remove the hand-written file, or keep it only as a partial companion in one of the four sanctioned partial hook slots, and run `litespec sync`."
            : $"File '{PathText.Relative(model.Config.Root, suppressor)}' suppresses generated file '{relativeTarget}' that `litespec sync` renders cleanly from the records. Remove the hand-written file, or keep it only as a partial companion in one of the four sanctioned partial hook slots, and run `litespec sync`.";

        return new Finding("sync-suppressed", message, suppressor ?? target, 1, null);
    }

    /// <summary>Reports one hand-written partial companion beside one generated file, once per companion and generated file pair.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="companion">The absolute hand-written partial companion path.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="reportedUnauthorized">The companion and generated file pairs already reported.</param>
    private static void ReportUnauthorized(ProjectModel model, string target, string companion, List<Finding> findings, HashSet<string> reportedUnauthorized)
    {
        var key = Path.GetFullPath(target) + "|" + Path.GetFullPath(companion);

        if (!reportedUnauthorized.Add(key))
        {
            return;
        }

        var relativeTarget = PathText.Relative(model.Config.Root, target);
        var relativeCompanion = PathText.Relative(model.Config.Root, companion);
        var message = $"File '{relativeCompanion}' is a hand-written partial companion of generated file '{relativeTarget}' outside the four sanctioned partial hook slots. Remove the partial companion, or move its code into one of the four sanctioned partial hook slots.";

        findings.Add(new Finding(
            "generated-partial-unauthorized",
            message,
            companion,
            1,
            null));
    }

    /// <summary>Reports each hand-written partial companion beside a generated file the normal plan renders, outside the four sanctioned partial hook slots.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="plan">The normal plan rendered with suppression in force.</param>
    /// <param name="generatedContent">The rendered content of each generated file by full path.</param>
    /// <param name="refusedTargets">The generated targets a shape-refused slice refuses.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="reportedUnauthorized">The companion and generated file pairs already reported.</param>
    private static void ReportUnauthorizedCompanions(ProjectModel model, SyncPlan.Plan plan, Dictionary<string, string> generatedContent, HashSet<string> refusedTargets, List<Finding> findings, HashSet<string> reportedUnauthorized)
    {
        foreach (var file in plan.Files
            .Where(candidate => candidate.AbsolutePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            .OrderBy(candidate => candidate.AbsolutePath, StringComparer.Ordinal))
        {
            var target = Path.GetFullPath(file.AbsolutePath);

            if (refusedTargets.Contains(target))
            {
                continue;
            }

            var folder = Path.GetDirectoryName(file.AbsolutePath);

            if (folder is null || !Directory.Exists(folder))
            {
                continue;
            }

            string[] siblings;

            try
            {
                siblings = Directory.GetFiles(folder, "*.cs");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var sibling in siblings.OrderBy(path => path, StringComparer.Ordinal))
            {
                if (sibling.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || !IsPartialCompanion(sibling, StemOf(file.AbsolutePath))
                    || IsSanctionedPartial(model, sibling, file.AbsolutePath, GeneratedContentOf(generatedContent, file.AbsolutePath)))
                {
                    continue;
                }

                ReportUnauthorized(model, file.AbsolutePath, sibling, findings, reportedUnauthorized);
            }

            var stem = StemOf(file.AbsolutePath);
            var legacyGeneratedFolder = Path.Combine(folder, "Generated");
            var legacyCompanion = Path.Combine(legacyGeneratedFolder, stem + ".cs");

            if (Directory.Exists(legacyGeneratedFolder)
                && File.Exists(legacyCompanion)
                && IsPartialCompanion(legacyCompanion, stem)
                && !IsSanctionedPartial(model, legacyCompanion, file.AbsolutePath, GeneratedContentOf(generatedContent, file.AbsolutePath)))
            {
                ReportUnauthorized(model, file.AbsolutePath, legacyCompanion, findings, reportedUnauthorized);
            }
        }
    }

    /// <summary>The rendered content of one generated file, from the rendered plans when known and else from the file on disk.</summary>
    /// <param name="generatedContent">The rendered content of each generated file by full path.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <returns>The rendered content, or null when no plan renders the file and it does not stand on disk.</returns>
    private static string? GeneratedContentOf(Dictionary<string, string> generatedContent, string target)
    {
        if (generatedContent.TryGetValue(Path.GetFullPath(target), out var content))
        {
            return content;
        }

        try
        {
            return File.Exists(target) ? File.ReadAllText(target) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether one hand-written partial companion stands in one of the four sanctioned partial hook slots for its generated file and the generated file declares that slot's hook: the aggregate root behavior slot (<c>partial void {Act}Body</c>), the cross-field validation slot (<c>partial void ValidateCrossFieldRules</c>), the custom handler slot (<c>partial Task ExecuteAsync</c> under <c>customHandler: true</c>), or the custom module adapter wiring slot (<c>partial void ConfigureCustomAdapters</c>).</summary>
    /// <param name="model">The loaded project model holding the use-case records.</param>
    /// <param name="companion">The absolute hand-written partial companion path.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="generatedContent">The rendered content of the generated file, or null when unknown.</param>
    /// <returns>True when the companion stands in a sanctioned partial hook slot whose hook the generated file declares.</returns>
    private static bool IsSanctionedPartial(ProjectModel model, string companion, string target, string? generatedContent)
    {
        var stem = StemOf(target);
        var exactName = string.Equals(Path.GetFileName(companion), stem + ".cs", StringComparison.OrdinalIgnoreCase);
        var targetDirectory = Path.GetDirectoryName(target);
        var companionDirectory = Path.GetDirectoryName(companion);
        var sameDirectory = targetDirectory is not null
            && companionDirectory is not null
            && string.Equals(Path.GetFullPath(targetDirectory), Path.GetFullPath(companionDirectory), StringComparison.OrdinalIgnoreCase);

        if (exactName
            && sameDirectory
            && stem.EndsWith("Validator", StringComparison.OrdinalIgnoreCase)
            && HasPartialVoidMethod(generatedContent, "ValidateCrossFieldRules"))
        {
            return true;
        }

        if (exactName
            && sameDirectory
            && stem.EndsWith("Module", StringComparison.OrdinalIgnoreCase)
            && HasPartialVoidMethod(generatedContent, "ConfigureCustomAdapters"))
        {
            return true;
        }

        if (exactName
            && stem.EndsWith("Module", StringComparison.OrdinalIgnoreCase)
            && targetDirectory is not null
            && companionDirectory is not null
            && string.Equals(Path.GetFileName(targetDirectory), "Generated", StringComparison.OrdinalIgnoreCase))
        {
            var moduleRoot = Path.GetDirectoryName(targetDirectory);

            if (moduleRoot is not null
                && string.Equals(Path.GetFullPath(companionDirectory), Path.GetFullPath(moduleRoot), StringComparison.OrdinalIgnoreCase)
                && HasPartialVoidMethod(generatedContent, "ConfigureCustomAdapters"))
            {
                return true;
            }
        }

        if (IsAggregateRootTarget(target, stem)
            && ((exactName && sameDirectory) || IsRootUseCaseCompanion(companion, target, stem))
            && HasPartialBodyMethod(generatedContent))
        {
            return true;
        }

        if (exactName
            && sameDirectory
            && stem.EndsWith("Handler", StringComparison.OrdinalIgnoreCase)
            && HasCustomHandler(model, stem)
            && HasPartialExecuteAsync(generatedContent))
        {
            return true;
        }

        return false;
    }

    /// <summary>Whether one generated file is an aggregate root file: it stands directly in the aggregate folder under Domain and its stem names no generated subkind.</summary>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="stem">The generated stem name.</param>
    /// <returns>True when the generated file stands as an aggregate root file.</returns>
    private static bool IsAggregateRootTarget(string target, string stem)
    {
        var segments = SegmentsOf(target);

        if (segments.Length < 3 || !string.Equals(segments[^3], "Domain", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var suffix in new[] { "Id", "State", "DomainEvent", "DomainException", "ModuleEvent", "Configuration", "Repository" })
        {
            if (stem.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether one companion is the aggregate root behavior companion in the use-case folder under the same aggregate folder.</summary>
    /// <param name="companion">The absolute hand-written partial companion path.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="stem">The generated stem name.</param>
    /// <returns>True when the companion stands in Domain, the aggregate folder, UseCases and one use-case folder, named for the root and the use case.</returns>
    private static bool IsRootUseCaseCompanion(string companion, string target, string stem)
    {
        var companionSegments = SegmentsOf(companion);
        var targetSegments = SegmentsOf(target);

        if (targetSegments.Length < 3)
        {
            return false;
        }

        var fileName = companionSegments.Length > 0 ? companionSegments[^1] : "";

        if (!fileName.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        for (var at = 0; at + 4 < companionSegments.Length; at++)
        {
            if (string.Equals(companionSegments[at], "Domain", StringComparison.OrdinalIgnoreCase)
                && string.Equals(companionSegments[at + 1], targetSegments[^2], StringComparison.OrdinalIgnoreCase)
                && string.Equals(companionSegments[at + 2], "UseCases", StringComparison.OrdinalIgnoreCase)
                && at + 4 == companionSegments.Length - 1)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the use case of one generated handler stem declares <c>customHandler: true</c>.</summary>
    /// <param name="model">The loaded project model holding the use-case records.</param>
    /// <param name="stem">The generated handler stem name.</param>
    /// <returns>True when the handler use-case record sets customHandler to true.</returns>
    private static bool HasCustomHandler(ProjectModel model, string stem)
    {
        var message = stem[..^"Handler".Length];

        if (message.EndsWith("Command", StringComparison.Ordinal))
        {
            message = message[..^"Command".Length];
        }
        else if (message.EndsWith("Query", StringComparison.Ordinal))
        {
            message = message[..^"Query".Length];
        }

        var suffix = "." + KebabOf(message);

        foreach (var record in model.Records)
        {
            if (!record.Id.EndsWith(suffix, StringComparison.Ordinal))
            {
                continue;
            }

            var raw = record.Raw;

            if (raw.ValueKind == JsonValueKind.Object
                && raw.TryGetProperty("customHandler", out var value)
                && (value.ValueKind == JsonValueKind.True
                    || (value.ValueKind == JsonValueKind.String && string.Equals(value.GetString(), "true", StringComparison.OrdinalIgnoreCase))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The kebab-case form of one PascalCase name.</summary>
    /// <param name="pascal">The PascalCase name.</param>
    /// <returns>The kebab-case name.</returns>
    private static string KebabOf(string pascal)
    {
        var kebab = "";

        for (var at = 0; at < pascal.Length; at++)
        {
            var current = pascal[at];

            if (at > 0 && char.IsUpper(current))
            {
                kebab += "-";
            }

            kebab += char.ToLowerInvariant(current);
        }

        return kebab;
    }

    /// <summary>Whether one generated text declares a partial void method of the given name.</summary>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <param name="name">The partial method name sought.</param>
    /// <returns>True when the generated text declares a partial void method of that name.</returns>
    private static bool HasPartialVoidMethod(string? content, string name)
    {
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(content).GetRoot();

        return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && declaration.ReturnType is PredefinedTypeSyntax predefined
                && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword)
                && string.Equals(declaration.Identifier.ValueText, name, StringComparison.Ordinal));
    }

    /// <summary>Whether one generated text declares the custom handler hook: a partial <c>ExecuteAsync</c> method returning <c>Task</c> or <c>Task&lt;TResult&gt;</c>.</summary>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <returns>True when the generated text declares the partial ExecuteAsync hook.</returns>
    private static bool HasPartialExecuteAsync(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(content).GetRoot();

        return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && string.Equals(declaration.Identifier.ValueText, "ExecuteAsync", StringComparison.Ordinal)
                && IsTaskReturn(declaration.ReturnType));
    }

    /// <summary>Whether one return type syntax is <c>Task</c> or <c>Task&lt;TResult&gt;</c>.</summary>
    /// <param name="returnType">The declared return type syntax.</param>
    /// <returns>True when the return type names Task.</returns>
    private static bool IsTaskReturn(TypeSyntax returnType) => returnType switch
    {
        GenericNameSyntax generic => string.Equals(generic.Identifier.ValueText, "Task", StringComparison.Ordinal),
        IdentifierNameSyntax identifier => string.Equals(identifier.Identifier.ValueText, "Task", StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>Whether one generated text declares a partial void method whose name ends with Body, the aggregate root behavior hook.</summary>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <returns>True when the generated text declares a partial void body method.</returns>
    private static bool HasPartialBodyMethod(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(content).GetRoot();

        return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && declaration.ReturnType is PredefinedTypeSyntax predefined
                && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword)
                && declaration.Identifier.ValueText.Length > "Body".Length
                && declaration.Identifier.ValueText.EndsWith("Body", StringComparison.Ordinal));
    }

    /// <summary>The non-empty path segments of one path.</summary>
    /// <param name="path">The path to split.</param>
    /// <returns>The path segments.</returns>
    private static string[] SegmentsOf(string path) =>
        path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The absolute path of one root-relative or rooted path as written.</summary>
    /// <param name="root">The consumer root the relative path resolves under.</param>
    /// <param name="path">The path as written, with forward slashes.</param>
    /// <returns>The absolute path.</returns>
    private static string AbsoluteOf(string root, string path)
    {
        var local = path.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);

        return Path.GetFullPath(Path.IsPathRooted(local) ? local : Path.Combine(root, local));
    }

    /// <summary>The suppressor of one suppressed output: the path the audit entry names, else the hand-written sibling of the generated stem, else null.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="suppressorPath">The suppressor path the audit entry names, or null.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <returns>The absolute suppressor path, or null when none is named or stands beside the target.</returns>
    private static string? SuppressorOf(ProjectModel model, string? suppressorPath, string target)
    {
        if (suppressorPath is { Length: > 0 })
        {
            return AbsoluteOf(model.Config.Root, suppressorPath);
        }

        var folder = Path.GetDirectoryName(target);
        var sibling = folder is null ? null : Path.Combine(folder, StemOf(target) + ".cs");

        return sibling is not null && File.Exists(sibling) ? sibling : null;
    }

    /// <summary>The hand-written file beside one generatable output that suppresses it: the same-stem sibling, else the first sibling file declaring a type of the generated stem name.</summary>
    /// <param name="target">The absolute generated file path.</param>
    /// <returns>The absolute suppressor path, or null when no sibling suppresses it.</returns>
    private static string? FindSuppressor(string target)
    {
        var folder = Path.GetDirectoryName(target);

        if (folder is null || !Directory.Exists(folder))
        {
            return null;
        }

        var stem = StemOf(target);
        var sibling = Path.Combine(folder, stem + ".cs");

        if (File.Exists(sibling))
        {
            return sibling;
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*.cs").OrderBy(path => path, StringComparer.Ordinal))
        {
            if (file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (DeclaresType(file, stem))
            {
                return file;
            }
        }

        return null;
    }

    /// <summary>The generated stem of one sync output file: its file name without the generated suffix.</summary>
    /// <param name="target">The absolute generated file path.</param>
    /// <returns>The stem the generated type carries.</returns>
    private static string StemOf(string target)
    {
        var name = Path.GetFileName(target);

        return name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            ? name[..^".generated.cs".Length]
            : Path.GetFileNameWithoutExtension(name);
    }

    /// <summary>Whether one hand-written file stands beside its generated output as a partial companion: it declares a partial top-level type of the generated stem name.</summary>
    /// <param name="file">The absolute hand-written file path.</param>
    /// <param name="stem">The generated stem name.</param>
    /// <returns>True when the file declares a partial top-level type of the stem name.</returns>
    private static bool IsPartialCompanion(string file, string stem)
    {
        if (!TryReadRoot(file, out var root) || root is null)
        {
            return false;
        }

        return root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Any(declaration => declaration.Parent is not TypeDeclarationSyntax
                && declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && string.Equals(declaration.Identifier.ValueText, stem, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether one hand-written file declares a top-level type of the given name.</summary>
    /// <param name="file">The absolute hand-written file path.</param>
    /// <param name="stem">The type name sought.</param>
    /// <returns>True when the file declares a top-level type of that name.</returns>
    private static bool DeclaresType(string file, string stem)
    {
        if (!TryReadRoot(file, out var root) || root is null)
        {
            return false;
        }

        return root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Any(declaration => declaration.Parent is not TypeDeclarationSyntax
                && string.Equals(declaration.Identifier.ValueText, stem, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The syntax root of one C# file, or null when the file cannot be read.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <param name="root">The syntax root, or null when the file cannot be read.</param>
    /// <returns>True when a root was read; otherwise false.</returns>
    private static bool TryReadRoot(string file, out SyntaxNode? root)
    {
        try
        {
            root = File.Exists(file) ? CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            root = null;
        }

        return root is not null;
    }
}
