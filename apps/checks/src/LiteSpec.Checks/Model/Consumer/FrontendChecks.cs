using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Consumer;

/// <summary>
///     The frontend declaration checks of the consumer validator: every declared
///     frontend's directory exists and its declared platform is named in <c>stacks</c>.
///     UI primitives, layout contracts, tokens, and visual verification are owned by LiteUI.
/// </summary>
static class FrontendChecks
{
    /// <summary>Checks every declared frontend's directory and stack.</summary>
    /// <param name="run">The state of the run.</param>
    public static void CheckFrontends(ConsumerRun run)
    {
        var projectFile = ConsumerRoot.ProjectFile(run.Root);
        var frontends = (run.Project as JsonObject)?["frontends"] is JsonArray array ? array.ToList() : new List<JsonNode?>();
        var namedStacks = (run.Project as JsonObject)?["stacks"] is JsonArray namedArray
            ? namedArray.Select(JsonValues.AsString).OfType<string>().ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);

        foreach (var frontend in frontends)
        {
            var declared = frontend as JsonObject;
            var name = declared is not null && declared.TryGetPropertyValue("name", out var nameValue) && nameValue is not null
                ? JsonValues.Text(nameValue)
                : "(unnamed)";

            if (declared is not null && declared.TryGetPropertyValue("path", out var frontendPath) && JsonValues.AsString(frontendPath) is string frontendDir)
            {
                if (!File.Exists(Path.Join(run.Root, frontendDir)) && !Directory.Exists(Path.Join(run.Root, frontendDir)))
                {
                    run.Err(new Finding(
                        "frontend-invalid",
                        $"frontend '{name}' path '{frontendDir}' does not exist; the checks for that frontend read nothing",
                        projectFile,
                        1,
                        null));
                }
            }

            var stack = declared is not null ? JsonValues.PropString(declared, "platform") : null;

            if (stack is null)
            {
                continue;
            }

            if (!namedStacks.Contains(stack))
            {
                run.Err(new Finding(
                    "frontend-invalid",
                    $"frontend '{name}' platform '{stack}' is not a stack the project names in stacks",
                    projectFile,
                    1,
                    null));
            }
        }
    }
}
