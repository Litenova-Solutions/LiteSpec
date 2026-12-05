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

    /// <summary>The bridge aliases written after the token variables of each scheme block.</summary>
    private static readonly (string Target, string Source, string[] Required)[] BridgeAliases =
    [
        ("background", "page", ["page"]),
        ("foreground", "text", ["text"]),
        ("card", "layer-1", ["layer-1"]),
        ("popover", "layer-1", ["layer-1"]),
        ("card-foreground", "text", ["text", "layer-1"]),
        ("popover-foreground", "text", ["text", "layer-1"]),
        ("primary-foreground", "primary-text", ["primary-text"]),
        ("secondary", "layer-accent", ["layer-accent"]),
        ("accent", "layer-accent", ["layer-accent"]),
        ("secondary-foreground", "text", ["layer-accent", "text"]),
        ("accent-foreground", "text", ["layer-accent", "text"]),
        ("muted", "layer-2", ["layer-2"]),
        ("muted-foreground", "muted-text", ["muted-text"]),
        ("destructive", "tone.destructive.text", ["tone.destructive.text"]),
        ("destructive-foreground", "primary-text", ["tone.destructive.text", "primary-text"]),
        ("border", "layer-edge", ["layer-edge"]),
        ("input", "control-boundary", ["control-boundary"]),
        ("ring", "focus-ring", ["focus-ring"]),
    ];

    /// <summary>The fixed theme entries written in the theme block for a full token set.</summary>
    private static readonly (string Theme, string Source, string[] Required)[] ThemeEntries =
    [
        ("color-page", "page", ["page"]),
        ("color-background", "background", ["page"]),
        ("color-layer-1", "layer-1", ["layer-1"]),
        ("color-layer-2", "layer-2", ["layer-2"]),
        ("color-layer-accent", "layer-accent", ["layer-accent"]),
        ("color-layer-hover", "layer-hover", ["layer-hover"]),
        ("color-group-band", "group-band", ["group-band"]),
        ("color-layer-edge", "layer-edge", ["layer-edge"]),
        ("color-edge-strong", "edge-strong", ["edge-strong"]),
        ("color-border-strong", "border-strong", ["border-strong"]),
        ("color-separator", "separator", ["separator"]),
        ("color-control-boundary", "control-boundary", ["control-boundary"]),
        ("color-text", "text", ["text"]),
        ("color-foreground", "foreground", ["text"]),
        ("color-muted-text", "muted-text", ["muted-text"]),
        ("color-muted-foreground", "muted-foreground", ["muted-text"]),
        ("color-card", "card", ["layer-1"]),
        ("color-card-foreground", "card-foreground", ["text", "layer-1"]),
        ("color-popover", "popover", ["layer-1"]),
        ("color-popover-foreground", "popover-foreground", ["text", "layer-1"]),
        ("color-primary", "primary", ["primary"]),
        ("color-primary-foreground", "primary-foreground", ["primary-text"]),
        ("color-primary-hover", "primary-hover", ["primary-hover"]),
        ("color-secondary", "secondary", ["layer-accent"]),
        ("color-secondary-foreground", "secondary-foreground", ["layer-accent"]),
        ("color-muted", "muted", ["layer-2"]),
        ("color-accent", "accent", ["layer-accent"]),
        ("color-accent-foreground", "accent-foreground", ["layer-accent"]),
        ("color-destructive", "destructive", ["tone.destructive.text"]),
        ("color-destructive-foreground", "destructive-foreground", ["tone.destructive.text", "primary-text"]),
        ("color-border", "border", ["layer-edge"]),
        ("color-input", "input", ["control-boundary"]),
        ("color-ring", "ring", ["focus-ring"]),
    ];

    /// <summary>
    ///     Renders both schemes as CSS: the light scheme as <c>:root</c> and the dark scheme as
    ///     <c>.dark</c>, one variable per role, each scheme's variables in role order, with
    ///     bridge aliases at the end of each block and a theme block for a full token set.
    /// </summary>
    /// <param name="schemes">The resolved variables of each scheme.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCss(TokenSchemes schemes)
    {
        var lines = new List<string> { SyncNaming.CssHeaderLine };
        var lightRoles = RoleSet(schemes.Light);
        var darkRoles = RoleSet(schemes.Dark);

        if (schemes.Light.Count > 0)
        {
            AppendSchemeBlock(lines, ":root", schemes.Light, lightRoles);
        }

        if (schemes.Dark.Count > 0)
        {
            AppendSchemeBlock(lines, ".dark", schemes.Dark, darkRoles);
        }

        if (HasFullThemeSet(lightRoles))
        {
            AppendThemeBlock(lines, lightRoles);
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

    /// <summary>The set of roles a scheme defines, for presence checks.</summary>
    /// <param name="variables">The scheme variables.</param>
    /// <returns>The roles in ordinal comparison.</returns>
    private static HashSet<string> RoleSet(IReadOnlyList<TokenVariable> variables)
    {
        var roles = new HashSet<string>(StringComparer.Ordinal);

        foreach (var variable in variables)
        {
            roles.Add(variable.Role);
        }

        return roles;
    }

    /// <summary>Appends one scheme block with its token variables and its bridge aliases.</summary>
    /// <param name="lines">The CSS lines built so far.</param>
    /// <param name="selector">The block selector.</param>
    /// <param name="variables">The scheme variables.</param>
    /// <param name="roles">The roles the scheme defines.</param>
    private static void AppendSchemeBlock(List<string> lines, string selector, IReadOnlyList<TokenVariable> variables, HashSet<string> roles)
    {
        lines.Add(selector + " {");

        foreach (var variable in variables.OrderBy(entry => entry.Role, StringComparer.Ordinal))
        {
            lines.Add($"  {VariableName(variable.Role)}: {variable.Value};");
        }

        foreach (var bridge in BridgeLines(roles))
        {
            lines.Add(bridge);
        }

        lines.Add("}");
    }

    /// <summary>Whether every required role is present in a scheme.</summary>
    /// <param name="roles">The roles the scheme defines.</param>
    /// <param name="required">The roles required.</param>
    /// <returns>True when every required role is present.</returns>
    private static bool AllPresent(HashSet<string> roles, string[] required)
    {
        foreach (var name in required)
        {
            if (!roles.Contains(name))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The bridge alias lines a scheme block appends after its token variables.</summary>
    /// <param name="roles">The roles the scheme defines.</param>
    /// <returns>The alias lines in bridge order.</returns>
    private static List<string> BridgeLines(HashSet<string> roles)
    {
        var lines = new List<string>();

        foreach (var alias in BridgeAliases)
        {
            if (AllPresent(roles, alias.Required))
            {
                lines.Add($"  --{alias.Target}: var({VariableName(alias.Source)});");
            }
        }

        return lines;
    }

    /// <summary>Whether the light scheme carries a full token set for a theme block.</summary>
    /// <param name="lightRoles">The roles the light scheme defines.</param>
    /// <returns>True when page, layer-1, and text are present.</returns>
    private static bool HasFullThemeSet(HashSet<string> lightRoles) =>
        lightRoles.Contains("page") && lightRoles.Contains("layer-1") && lightRoles.Contains("text");

    /// <summary>Appends the theme block that exposes the light scheme as Tailwind utilities.</summary>
    /// <param name="lines">The CSS lines built so far.</param>
    /// <param name="lightRoles">The roles the light scheme defines.</param>
    private static void AppendThemeBlock(List<string> lines, HashSet<string> lightRoles)
    {
        lines.Add("@theme inline {");

        foreach (var line in ThemeLines(lightRoles))
        {
            lines.Add(line);
        }

        lines.Add("}");
    }

    /// <summary>The theme lines for a full light token set, in theme order.</summary>
    /// <param name="roles">The roles the light scheme defines.</param>
    /// <returns>The theme inner lines.</returns>
    private static List<string> ThemeLines(HashSet<string> roles)
    {
        var lines = new List<string>();

        foreach (var entry in ThemeEntries)
        {
            if (AllPresent(roles, entry.Required))
            {
                lines.Add($"  --{entry.Theme}: var(--{entry.Source});");
            }
        }

        foreach (var role in roles.Where(IsGroupThemeRole).OrderBy(role => role, StringComparer.Ordinal))
        {
            var hyphen = role.Replace('.', '-');
            lines.Add($"  --color-{hyphen}: var(--{hyphen});");
        }

        if (roles.Contains("elevation-surface"))
        {
            lines.Add("  --shadow-surface: var(--elevation-surface);");
        }

        if (roles.Contains("elevation-overlay"))
        {
            lines.Add("  --shadow-overlay: var(--elevation-overlay);");
        }

        return lines;
    }

    /// <summary>Whether a role belongs to a grouped theme family written after the fixed entries.</summary>
    /// <param name="role">The token role.</param>
    /// <returns>True for tone, category, chart, accent, and magnitude roles.</returns>
    private static bool IsGroupThemeRole(string role) =>
        role.StartsWith("tone.", StringComparison.Ordinal)
        || role.StartsWith("category.", StringComparison.Ordinal)
        || role.StartsWith("chart.", StringComparison.Ordinal)
        || role.StartsWith("accent.", StringComparison.Ordinal)
        || role.StartsWith("magnitude.", StringComparison.Ordinal);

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
