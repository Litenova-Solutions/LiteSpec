using LiteSpec.Cli.Model.Code;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The reaction duplicate checks: one reaction holds one concrete handler per subscribed event
///     type, and one handler shape with its dispatched command never repeats under distinct reactions.
///     Partial declarations of one handler class count once.
/// </summary>
/// <follows>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</follows>
internal static class ReactionDuplicateChecks
{
    /// <summary>Reports duplicate handlers of one reaction and event, and copied handler shapes across reactions.</summary>
    /// <param name="model">The loaded project model that holds every reaction record and each scanned event handler.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var concrete = model.Code.Reactions
            .Where(handler => !handler.IsAbstract
                && handler.RecordId is { Length: > 0 }
                && EventKeyOf(handler).Length > 0
                && !IsTestFile(handler.File))
            .ToList();

        RunHandlerDuplicates(concrete, findings);
        RunDispatchDuplicates(concrete, findings);
    }

    /// <summary>Reports each handler past the first that one reaction holds for one subscribed event type.</summary>
    /// <param name="handlers">The concrete event handlers with a reaction.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void RunHandlerDuplicates(List<CodeReaction> handlers, List<Finding> findings)
    {
        foreach (var group in handlers.GroupBy(
            handler => (handler.RecordId!, EventKeyOf(handler))))
        {
            var firstByIdentity = new Dictionary<string, CodeReaction>(StringComparer.Ordinal);

            foreach (var handler in Ordered(group))
            {
                firstByIdentity.TryAdd(IdentityOf(handler), handler);
            }

            if (firstByIdentity.Count < 2)
            {
                continue;
            }

            var ordered = firstByIdentity.Values
                .OrderBy(handler => handler.File, StringComparer.Ordinal)
                .ThenBy(handler => handler.Line)
                .ToList();

            foreach (var duplicate in ordered.Skip(1))
            {
                findings.Add(new Finding(
                    "reaction-handler-duplicate",
                    $"Reaction '{group.Key.Item1}' holds more than one concrete handler for '{group.Key.Item2}': '{ordered[0].Class}' and '{duplicate.Class}'. Keep one handler for the reaction and event.",
                    duplicate.File,
                    duplicate.Line,
                    group.Key.Item1));
            }
        }
    }

    /// <summary>Reports each handler past the first sharing one handler name, event type and dispatched command across distinct reactions.</summary>
    /// <param name="handlers">The concrete event handlers with a reaction.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void RunDispatchDuplicates(List<CodeReaction> handlers, List<Finding> findings)
    {
        var entries = new List<(string SimpleHandler, string EventKey, string Command, CodeReaction Handler)>();

        foreach (var handler in handlers)
        {
            if (handler.Dispatches is null)
            {
                continue;
            }

            foreach (var dispatch in handler.Dispatches)
            {
                if (dispatch.Verb == "runs" && dispatch.Target.Length > 0)
                {
                    entries.Add((SimpleNameOf(IdentityOf(handler)), EventKeyOf(handler), dispatch.Target, handler));
                }
            }
        }

        foreach (var group in entries.GroupBy(entry => (entry.SimpleHandler, entry.EventKey, entry.Command)))
        {
            var firstByIdentity = new Dictionary<string, CodeReaction>(StringComparer.Ordinal);

            foreach (var entry in group.OrderBy(entry => entry.Handler.File, StringComparer.Ordinal)
                .ThenBy(entry => entry.Handler.Line))
            {
                firstByIdentity.TryAdd(IdentityOf(entry.Handler), entry.Handler);
            }

            var reactions = firstByIdentity.Values
                .Select(handler => handler.RecordId!)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (firstByIdentity.Count < 2 || reactions.Count < 2)
            {
                continue;
            }

            var ordered = firstByIdentity.Values
                .OrderBy(handler => handler.File, StringComparer.Ordinal)
                .ThenBy(handler => handler.Line)
                .ToList();

            foreach (var duplicate in ordered.Skip(1))
            {
                findings.Add(new Finding(
                    "reaction-dispatch-duplicate",
                    $"Handlers '{ordered[0].Class}' ({ordered[0].RecordId}) and '{duplicate.Class}' ({duplicate.RecordId}) share the handler name, event '{group.Key.Item2}', and dispatched command '{group.Key.Item3}'. Keep the handler under the reaction it belongs to.",
                    duplicate.File,
                    duplicate.Line,
                    duplicate.RecordId));
            }
        }
    }

    /// <summary>The subscribed event key of one handler: its qualified event type, else its simple event type.</summary>
    /// <param name="handler">The event handler to read.</param>
    /// <returns>The event type key the duplicate checks group by.</returns>
    private static string EventKeyOf(CodeReaction handler) =>
        handler.QualifiedEventType.Length > 0 ? handler.QualifiedEventType : handler.EventType;

    /// <summary>The handler identity of one handler: its qualified handler name when read, else its class name. Partial parts share one identity.</summary>
    /// <param name="handler">The event handler to read.</param>
    /// <returns>The identity partial declarations of one class share.</returns>
    private static string IdentityOf(CodeReaction handler) =>
        handler.HandlerName.Length > 0 ? handler.HandlerName : handler.Class;

    /// <summary>The simple handler name at the end of a handler identity.</summary>
    /// <param name="identity">The handler identity.</param>
    /// <returns>The text after the last dot, or the whole identity.</returns>
    private static string SimpleNameOf(string identity)
    {
        var dot = identity.LastIndexOf('.');

        return dot >= 0 ? identity[(dot + 1)..] : identity;
    }

    /// <summary>Whether a file sits in a test project.</summary>
    /// <param name="file">The handler file path.</param>
    /// <returns>True when a path segment names a test project or folder.</returns>
    private static bool IsTestFile(string file) =>
        file.Contains(".Tests", StringComparison.OrdinalIgnoreCase)
        || file.Contains("/Tests/", StringComparison.OrdinalIgnoreCase)
        || file.Contains("\\Tests\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Orders handlers by file then line.</summary>
    /// <param name="handlers">The handlers to order.</param>
    /// <returns>The handlers in file then line order.</returns>
    private static IOrderedEnumerable<CodeReaction> Ordered(IEnumerable<CodeReaction> handlers) =>
        handlers.OrderBy(handler => handler.File, StringComparer.Ordinal).ThenBy(handler => handler.Line);
}
