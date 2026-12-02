using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the design tokens the records declare as CSS: one variable per token role per
///     color scheme, read from the consumer's DTCG tokens file the design contract names.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class TokensCssRenderer
{
    /// <summary>One token variable: the role it carries with its resolved value.</summary>
    /// <param name="Role">The token role, with dots between group keys.</param>
    /// <param name="Value">The resolved token value.</param>
    public sealed record TokenVariable(string Role, string Value);

    /// <summary>Both color schemes of a DTCG tokens file, with each scheme's resolved variables.</summary>
    /// <param name="Light">The light scheme variables.</param>
    /// <param name="Dark">The dark scheme variables.</param>
    public sealed record TokenSchemes(IReadOnlyList<TokenVariable> Light, IReadOnlyList<TokenVariable> Dark);

    /// <summary>
    ///     Renders both schemes as CSS: the light scheme as <c>:root</c> and the dark scheme as
    ///     <c>.dark</c>, one variable per role, each scheme's variables in role order.
    /// </summary>
    /// <param name="schemes">The resolved variables of each scheme.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCss(TokenSchemes schemes)
    {
        var lines = new List<string> { SyncNaming.CssHeaderLine };

        if (schemes.Light.Count > 0)
        {
            lines.Add(":root {");

            foreach (var variable in schemes.Light.OrderBy(entry => entry.Role, StringComparer.Ordinal))
            {
                lines.Add($"  {VariableName(variable.Role)}: {variable.Value};");
            }

            lines.Add("}");
        }

        if (schemes.Dark.Count > 0)
        {
            lines.Add(".dark {");

            foreach (var variable in schemes.Dark.OrderBy(entry => entry.Role, StringComparer.Ordinal))
            {
                lines.Add($"  {VariableName(variable.Role)}: {variable.Value};");
            }

            lines.Add("}");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Reads both schemes of a DTCG tokens file, resolving every alias against the file root.</summary>
    /// <param name="root">The parsed tokens file.</param>
    /// <returns>The resolved variables of the light and dark schemes; a scheme is empty when the file names no group for it.</returns>
    public static TokenSchemes ReadSchemes(JsonText root) =>
        new(ReadScheme(root, "light"), ReadScheme(root, "dark"));

    /// <summary>The CSS variable name of a token role: the role with dots read as hyphens, after two hyphens.</summary>
    /// <param name="role">The token role, with dots between group keys.</param>
    /// <returns>The CSS variable name.</returns>
    private static string VariableName(string role) =>
        "--" + role.Replace('.', '-');

    /// <summary>Every resolved variable of one scheme group, or empty when the file names no such group.</summary>
    /// <param name="root">The parsed tokens file the aliases resolve against.</param>
    /// <param name="scheme">The scheme name.</param>
    /// <returns>The scheme's variables in file order.</returns>
    private static List<TokenVariable> ReadScheme(JsonText root, string scheme)
    {
        var variables = new List<TokenVariable>();

        if (root.Kind != JsonKind.Object || !root.TryGetProperty(scheme, out var group) || group.Kind != JsonKind.Object)
        {
            return variables;
        }

        Collect(group, "", variables, root);

        return variables;
    }

    /// <summary>Appends every leaf token below a node, resolving aliases against the file root.</summary>
    /// <param name="node">The node to flatten.</param>
    /// <param name="prefix">The role of the node, with dots between group keys; empty at the scheme root.</param>
    /// <param name="sink">The variables collected so far, appended in place.</param>
    /// <param name="root">The parsed tokens file the aliases resolve against.</param>
    private static void Collect(JsonText node, string prefix, List<TokenVariable> sink, JsonText root)
    {
        if (node.Kind == JsonKind.Object)
        {
            if (node.TryGetProperty("$value", out var held))
            {
                if (prefix.Length > 0
                    && ResolveText(held, root, new HashSet<string>(StringComparer.Ordinal)) is { } value)
                {
                    sink.Add(new TokenVariable(prefix, value));
                }

                return;
            }

            foreach (var entry in node.Properties)
            {
                if (entry.Key.StartsWith('$'))
                {
                    continue;
                }

                Collect(entry.Value, prefix.Length == 0 ? entry.Key : prefix + "." + entry.Key, sink, root);
            }

            return;
        }

        if (node.Kind == JsonKind.Array)
        {
            var index = 0;

            foreach (var item in node.Items)
            {
                index++;
                Collect(item, $"{prefix}.{index}", sink, root);
            }

            return;
        }

        if (prefix.Length > 0
            && ResolveText(node, root, new HashSet<string>(StringComparer.Ordinal)) is { } leaf)
        {
            sink.Add(new TokenVariable(prefix, leaf));
        }
    }

    /// <summary>Resolves one token node to its text, following aliases against the file root.</summary>
    /// <param name="node">The token node.</param>
    /// <param name="root">The parsed tokens file the aliases resolve against.</param>
    /// <param name="seen">The alias paths already followed, against circles.</param>
    /// <returns>The resolved text, or null when the node holds no text or its alias resolves to nothing.</returns>
    private static string? ResolveText(JsonText node, JsonText root, HashSet<string> seen)
    {
        if (node.Kind == JsonKind.Object)
        {
            return node.TryGetProperty("$value", out var held)
                ? ResolveText(held, root, seen)
                : null;
        }

        var raw = node.GetString() ?? node.GetNumber();

        if (raw is null)
        {
            return null;
        }

        var trimmed = raw.Trim();

        if (!trimmed.StartsWith('{') || !trimmed.EndsWith('}'))
        {
            return trimmed.Length > 0 ? trimmed : null;
        }

        var path = trimmed[1..^1].Trim();

        if (path.Length == 0 || !seen.Add(path))
        {
            return null;
        }

        var target = root;

        foreach (var segment in path.Split('.'))
        {
            if (target.Kind != JsonKind.Object || !target.TryGetProperty(segment, out var child))
            {
                return null;
            }

            target = child;
        }

        return ResolveText(target, root, seen);
    }
}
