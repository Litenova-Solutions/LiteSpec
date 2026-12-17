using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     The destructive vocabulary the checks read: the verbs the project states merged with
///     the built-in base verbs, and the selector that marks a destructive control. The
///     project file states them under <c>ui.actions</c>; anything missing reads as its
///     default. The project schema reports a value of the wrong shape, so this reader
///     never reports one.
/// </summary>
/// <param name="DestructiveVerbs">The destructive verbs the project states, in declaration order.</param>
/// <param name="DestructiveSelector">The selector that marks a destructive control, or null when the project states none.</param>
sealed record UiActionsConfig(IReadOnlyList<string> DestructiveVerbs, string? DestructiveSelector)
{
    /// <summary>Gets the built-in destructive verbs every project checks: delete, remove, discard, revoke, reverse, dispose, close, archive and cancel.</summary>
    public static IReadOnlyList<string> BaseVerbs { get; } =
    [
        "delete", "remove", "discard", "revoke", "reverse", "dispose", "close", "archive", "cancel",
    ];

    /// <summary>Gets the actions of a project without <c>ui.actions</c>: no stated verb and no selector.</summary>
    public static UiActionsConfig Defaults { get; } = new([], null);

    /// <summary>Gets every destructive verb the checks read: the base verbs plus the stated verbs, without a repeated verb.</summary>
    public IReadOnlyList<string> AllVerbs
    {
        get
        {
            var merged = new List<string>(BaseVerbs);

            foreach (var verb in DestructiveVerbs)
            {
                if (!merged.Contains(verb, StringComparer.OrdinalIgnoreCase))
                {
                    merged.Add(verb);
                }
            }

            return merged;
        }
    }

    /// <summary>Reads the actions from the project declaration, with the defaults for anything missing.</summary>
    /// <param name="document">The project declaration root object.</param>
    /// <returns>The actions the checks read.</returns>
    public static UiActionsConfig Read(JsonObject document)
    {
        var actions = document["ui"] is JsonObject ui && ui["actions"] is JsonObject found ? found : null;

        if (actions is null)
        {
            return Defaults;
        }

        var verbs = new List<string>();

        if (actions["destructiveVerbs"] is JsonArray listed)
        {
            foreach (var entry in listed.OfType<JsonValue>())
            {
                if (entry.TryGetValue<string>(out var verb)
                    && verb.Length > 0
                    && !verbs.Contains(verb, StringComparer.OrdinalIgnoreCase))
                {
                    verbs.Add(verb);
                }
            }
        }

        var selector = actions["destructiveSelector"] is JsonValue selectorValue
            && selectorValue.TryGetValue<string>(out var stated)
            && stated.Length > 0
            ? stated
            : null;

        return new UiActionsConfig(verbs, selector);
    }
}
