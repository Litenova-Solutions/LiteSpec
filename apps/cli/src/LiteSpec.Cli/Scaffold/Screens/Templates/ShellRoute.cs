using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>
///     Builds the concise shell-composed route for a CRUD screen that opts into <c>shell: generated</c>,
///     delegating state to the screen slice and passing named Svelte 5 <c>{#snippet}</c> slots into
///     <c>ListScreenShell</c>, <c>DetailScreenShell</c>, <c>FormScreenShell</c>, or <c>SettingsScreenShell</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ShellRoute
{
    /// <summary>Renders the shell-composed route file.</summary>
    /// <param name="context">The route inputs with a non-null <see cref="RouteContext.ShellComponent"/>.</param>
    /// <returns>The page file text with LF line endings.</returns>
    /// <exception cref="ScreenRouteException">The screen record lacks the contract facts required by its archetype.</exception>
    internal static string Render(RouteContext context)
    {
        var shell = context.ShellComponent
            ?? throw new InvalidOperationException($"Screen '{context.Screen.Id}' has no generated shell component.");

        ValidateContract(context, shell);

        var folder = ScreenScaffoldRender.FolderOf(context.Screen.Id);
        var pascal = Naming.Pascal(folder);
        var hasLeaveGuard = shell is "FormScreenShell" or "SettingsScreenShell";
        var lines = new List<string>();
        lines.AddRange(TemplateRoute.MarkLines(context.Screen.Id));
        lines.Add("<script lang=\"ts\">");

        if (hasLeaveGuard)
        {
            lines.Add("  import { beforeNavigate, goto } from \"$app/navigation\";");
        }

        lines.Add($"  import {shell} from \"{context.ShellsImportBase}/{shell}.generated.svelte\";");
        lines.Add($"  import {{ screens }} from \"{TemplateRoute.ContractsImport}\";");
        lines.Add($"  import {{ {pascal}ScreenState }} from \"#lib/screens/{folder}/state.svelte.ts\";");
        lines.Add("");
        lines.Add($"  const contract = screens[\"{LiteSpec.Cli.Sync.SyncNaming.EscapeLiteral(context.Screen.Id)}\"];");
        lines.Add($"  const screenState = new {pascal}ScreenState();");

        if (hasLeaveGuard)
        {
            lines.Add("  beforeNavigate((navigation) => { screenState.guardLeave(navigation, goto); });");
        }

        lines.Add("</script>");
        lines.Add("");
        lines.Add(OpenTag(context, shell));
        lines.AddRange(SnippetLines(shell));
        lines.Add($"</{shell}>");
        lines.AddRange(TemplateRoute.ProofHookLines(context));

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Checks that the screen contract carries the required fields for its generated shell archetype.</summary>
    /// <param name="context">The route inputs.</param>
    /// <param name="shell">The generated shell component name.</param>
    /// <exception cref="ScreenRouteException">The contract lacks required list, detail, or form facts.</exception>
    private static void ValidateContract(RouteContext context, string shell)
    {
        switch (shell)
        {
            case "ListScreenShell" when context.Contract.Columns is null || context.Contract.List is null:
                throw new ScreenRouteException($"Screen '{context.Screen.Id}' names no row identity, so its list has no columns to draw.");
            case "DetailScreenShell" when context.Contract.Detail is null:
                throw new ScreenRouteException($"Screen '{context.Screen.Id}' offers no read query, so its detail page has no facts to draw.");
            case "FormScreenShell" when context.Contract.Form is null:
                throw new ScreenRouteException($"Screen '{context.Screen.Id}' submits no command, so its form has no fields to draw.");
        }
    }

    /// <summary>Formats the opening shell element tag with the archetype props bound to <c>screenState</c>.</summary>
    /// <param name="context">The route inputs.</param>
    /// <param name="shell">The generated shell component name.</param>
    /// <returns>The opening JSX/Svelte tag line.</returns>
    private static string OpenTag(RouteContext context, string shell)
    {
        var attributes = new List<string>
        {
            "{contract}",
            "labels={screenState.labels}",
            "screen={screenState.shellContext()}",
        };

        var embedded = shell == "FormScreenShell" && context.Contract.Form is { } form
            ? new[] { form.Command }
            : [];
        var hasExtraCommands = TemplateRoute.ExtraCommandsOf(context, embedded).Count > 0;

        switch (shell)
        {
            case "ListScreenShell":
                attributes.AddRange(["rows={screenState.rows}", "total={screenState.total}", "state={screenState.pageState}"]);
                if (hasExtraCommands)
                {
                    attributes.Add("commands={screenState.commands}");
                }

                break;

            case "DetailScreenShell":
                attributes.AddRange(["record={screenState.record}", "state={screenState.pageState}"]);
                if (hasExtraCommands)
                {
                    attributes.Add("commands={screenState.commands}");
                }

                break;

            case "FormScreenShell":
                if (context.UsesGeneratedForms)
                {
                    attributes.Add("controller={screenState.form}");
                }

                attributes.AddRange(["state={screenState.pageState}", "onSubmit={screenState.submit}", "bind:this={screenState.draftPage}"]);
                if (hasExtraCommands)
                {
                    attributes.Add("commands={screenState.commands}");
                }

                break;

            case "SettingsScreenShell":
                attributes.Add("sections={contract.settings.sections}");
                if (context.UsesGeneratedForms && (context.Contract.Settings?.Sections.Count ?? 0) > 0)
                {
                    attributes.Add("controllers={screenState.controllers}");
                }

                attributes.AddRange(["state={screenState.pageState}", "onSave={screenState.save}", "onChange={screenState.change}", "bind:this={screenState.draftPage}"]);
                break;
        }

        return $"<{shell} {string.Join(' ', attributes)}>";
    }

    /// <summary>Returns the named Svelte 5 <c>{#snippet}</c> slot blocks for one shell component.</summary>
    /// <param name="shell">The generated shell component name.</param>
    /// <returns>The snippet lines indented inside the shell tag.</returns>
    private static IReadOnlyList<string> SnippetLines(string shell) =>
        shell switch
        {
            "ListScreenShell" =>
            [
                "  {#snippet cells()}",
                "    <span></span>",
                "  {/snippet}",
                "  {#snippet empty()}",
                "    <span>{screenState.emptyMessage}</span>",
                "  {/snippet}",
            ],
            "DetailScreenShell" =>
            [
                "  {#snippet facts()}",
                "    <span>{screenState.labels.factsLabel}</span>",
                "  {/snippet}",
                "  {#snippet main()}",
                "    <span>{screenState.labels.title}</span>",
                "  {/snippet}",
            ],
            "FormScreenShell" =>
            [
                "  {#snippet fields()}",
                "    <span>{screenState.labels.submit}</span>",
                "  {/snippet}",
                "  {#snippet actions()}",
                "    <span></span>",
                "  {/snippet}",
            ],
            "SettingsScreenShell" =>
            [
                "  {#snippet sectionBody()}",
                "    <span></span>",
                "  {/snippet}",
                "  {#snippet sectionActions()}",
                "    <span></span>",
                "  {/snippet}",
            ],
            _ => [],
        };
}
