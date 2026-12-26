using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks.Behavior
{

/// <summary>
///     The shared refusal namespace checks: the shared kernel owns every <c>shared.*</c> refusal code in the
///     shared kernel refusal catalog, and no module catalog declares one, so a kernel value-object refusal
///     never collides with a module-prefixed refusal code.
/// </summary>
/// <follows>litespec/core/use-cases#declare-each-modules-refusals-once</follows>
internal static class SharedRefusalNamespaceChecks
{
    /// <summary>Reports shared-refusal-invalid.</summary>
    /// <param name="model">The loaded project model that holds every refusal set.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var firstByCode = new Dictionary<string, RefusalEntry>(StringComparer.Ordinal);

        foreach (var entry in model.RefusalSets)
        {
            var sharedCode = HomeOf(entry.Code) == RefusalSetReader.SharedHome;
            var sharedEntry = entry.Module == RefusalSetReader.SharedHome;

            if (sharedCode && !sharedEntry)
            {
                findings.Add(new Finding(
                    "shared-refusal-invalid",
                    $"Refusal '{entry.Code}' is declared in the module refusal file '{entry.File}' instead of the shared kernel refusal catalog. Declare shared.* refusals in 'behavior/shared/refusals.yaml' or 'behavior/refusals.yaml'.",
                    entry.File,
                    entry.Line,
                    null));
            }

            if (sharedEntry && !sharedCode)
            {
                findings.Add(new Finding(
                    "shared-refusal-invalid",
                    $"Refusal '{entry.Code}' is declared in the shared kernel refusal catalog '{entry.File}' but its code is not in the shared.* namespace. Declare it in the refusal catalog of its module.",
                    entry.File,
                    entry.Line,
                    null));
            }

            if (sharedEntry && IsModuleCatalog(model, entry.File))
            {
                findings.Add(new Finding(
                    "shared-refusal-invalid",
                    $"Refusal '{entry.Code}' is declared by module 'shared' in '{entry.File}'. A module catalog cannot own the shared.* namespace; rename the module or declare the refusal in the shared kernel refusal catalog.",
                    entry.File,
                    entry.Line,
                    null));
            }

            if (firstByCode.TryGetValue(entry.Code, out var first))
            {
                if (sharedCode
                    || sharedEntry
                    || first.Module == RefusalSetReader.SharedHome
                    || HomeOf(first.Code) == RefusalSetReader.SharedHome)
                {
                    findings.Add(new Finding(
                        "shared-refusal-invalid",
                        $"Refusal '{entry.Code}' is declared more than once, in '{first.File}' and '{entry.File}'. Declare a shared.* refusal once in the shared kernel refusal catalog, so it never collides with a module refusal code.",
                        entry.File,
                        entry.Line,
                        null));
                }
            }
            else
            {
                firstByCode[entry.Code] = entry;
            }
        }
    }

    /// <summary>The home of a refusal code: its segment before the first dot, or null when the code holds no dot.</summary>
    /// <param name="code">The refusal code, <c>&lt;home&gt;.&lt;name&gt;</c>.</param>
    /// <returns>The code home, or null when the code names no home.</returns>
    private static string? HomeOf(string code)
    {
        var dot = code.IndexOf('.', StringComparison.Ordinal);

        return dot > 0 ? code[..dot] : null;
    }

    /// <summary>Whether a refusal file sits in a module catalog under the behavior folder's <c>modules</c> folder.</summary>
    /// <param name="model">The loaded project model that holds the behavior folder.</param>
    /// <param name="file">The refusal set file path.</param>
    /// <returns>True when the file sits under the <c>modules</c> folder of the behavior folder; otherwise false.</returns>
    private static bool IsModuleCatalog(ProjectModel model, string file)
    {
        var behaviorDocs = model.Config.BehaviorDocs;

        if (behaviorDocs.Length == 0 || !Path.IsPathRooted(file))
        {
            return false;
        }

        var segments = Path.GetRelativePath(behaviorDocs, file)
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        return segments.Length > 0 && segments[0] == "modules";
    }
}
}

#pragma warning disable SA1402 // The partial checker hook lives beside its check in this file.
namespace LiteSpec.Cli.Model
{

/// <summary>The shared refusal namespace part of the checker.</summary>
static partial class Checker
{
    /// <summary>Runs the shared refusal namespace checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    static partial void RunSharedRefusalNamespaceChecks(ProjectModel model, List<Finding> findings) =>
        LiteSpec.Cli.Model.Checks.Behavior.SharedRefusalNamespaceChecks.Run(model, findings);
}
}
#pragma warning restore SA1402
