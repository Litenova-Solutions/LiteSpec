using System.Text.RegularExpressions;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using static LiteSpec.Cli.Tests.Scaffold.ScaffoldScreenTests;

namespace LiteSpec.Cli.Tests.Scaffold.Screens;

/// <summary>
///     Proves <c>litespec sync --scaffold screen/&lt;id&gt;</c> produces <c>thin-route-script</c>-compliant routes,
///     omits placeholder slice files when the derived <c>screen-data-slices</c> target is active,
///     and scaffolds snippet-composed <c>*ScreenShell.generated.svelte</c> routes for CRUD archetypes.
/// </summary>
public sealed class ScreenScaffoldCeilingTests
{
    /// <summary>Matches the instance <c>&lt;script lang="ts"&gt;</c> body of a scaffolded route.</summary>
    private static readonly Regex InstanceScriptRegex = new(
        @"<script\s+lang=""ts"">\s*(?<body>.*?)\s*</script>",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    /// <summary>Matches forbidden function declarations inside a route instance script.</summary>
    private static readonly Regex FunctionDeclarationRegex = new(
        @"(?:^|\s)function\s+[A-Za-z_$]",
        RegexOptions.CultureInvariant);

    /// <summary>Matches forbidden direct data or form hook calls inside a route instance script.</summary>
    private static readonly Regex ForbiddenDataCallRegex = new(
        @"\b(?:createQuery|createMutation|createForm|useQuery|useMutation|useQueryClient)\s*\(",
        RegexOptions.CultureInvariant);

    /// <summary>Form, wizard, settings, workbench, report, auth, and outcome routes contain no forbidden function declarations, $state, or direct data calls.</summary>
    /// <param name="screenId">The screen identifier to scaffold.</param>
    /// <param name="routeFolder">The route folder relative to <c>apps/catalog/src/routes</c>.</param>
    /// <param name="sliceFolder">The screen slice folder under <c>src/lib/screens</c>.</param>
    /// <param name="expectedHandlerAttr">The template handler attribute bound to <c>screenState</c>.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("screen/library-app.register-copy", "register-copy", "register-copy", "onSubmit={screenState.submit}")]
    [InlineData("screen/library-app.loan-wizard", "loans/new-wizard", "loan-wizard", "onSubmit={screenState.submit}")]
    [InlineData("screen/library-app.settings", "settings", "settings", "onSave={screenState.save}")]
    [InlineData("screen/library-app.loan-review", "loans/[loanId]/review", "loan-review", "onDecide={screenState.decide}")]
    [InlineData("screen/library-app.loan-report", "loan-report", "loan-report", "onApply={screenState.apply}")]
    [InlineData("screen/library-app.sign-in", "sign-in", "sign-in", "onSubmit={screenState.submit}")]
    [InlineData("screen/library-app.loan-outcome", "loans/[loanId]/submitted", "loan-outcome", "state={screenState.pageState}")]
    public void ScaffoldRoutesPassThinRouteScriptAndDelegateToSliceState(
        string screenId,
        string routeFolder,
        string sliceFolder,
        string expectedHandlerAttr)
    {
        using var temp = PrepareLibrary();
        WriteScreen(temp.Path, "library-app.loan-wizard", "Loan Wizard", "/loans/new-wizard", "wizard", ["use-case/lending.register-copy"]);
        WriteScreen(temp.Path, "library-app.sign-in", "Sign In", "/sign-in", "auth", ["use-case/lending.register-copy"]);

        var result = TestCli.Run("sync", "--scaffold", screenId, "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var pageText = File.ReadAllText(RoutePath(temp.Path, routeFolder));
        AssertThinRouteScript(pageText);
        Assert.Contains($"#lib/screens/{sliceFolder}/state.svelte.ts", pageText, StringComparison.Ordinal);
        Assert.Contains(expectedHandlerAttr, pageText, StringComparison.Ordinal);

        var stateText = File.ReadAllText(SlicePath(temp.Path, sliceFolder, "state.svelte.ts"));
        Assert.Contains("ScreenState", stateText, StringComparison.Ordinal);
    }

    /// <summary>Route-bound form parameters live in slice state.svelte.ts rather than a route function declaration.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteBoundFormParametersDelegateThroughSliceState()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "screen/library-app.loan-extend", "--root", temp.Path).Status);
        var pageText = File.ReadAllText(RoutePath(temp.Path, "loans/[loanId]/extend"));
        AssertThinRouteScript(pageText);
        Assert.DoesNotContain("$app/state", pageText, StringComparison.Ordinal);
        Assert.Contains("onSubmit={screenState.submit}", pageText, StringComparison.Ordinal);

        var boundState = File.ReadAllText(SlicePath(temp.Path, "loan-extend", "state.svelte.ts"));
        Assert.Contains("import { page } from \"$app/state\";", boundState, StringComparison.Ordinal);
        Assert.Contains("\"use-case/lending.extend-loan\": { loanId: page.params.loanId }", boundState, StringComparison.Ordinal);
        Assert.Contains("const payload: FormValues = { ...submitted, ...fromRoute[\"use-case/lending.extend-loan\"] };", boundState, StringComparison.Ordinal);

        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "screen/library-app.register-copy", "--root", temp.Path).Status);
        var unboundState = File.ReadAllText(SlicePath(temp.Path, "register-copy", "state.svelte.ts"));
        Assert.DoesNotContain("$app/state", unboundState, StringComparison.Ordinal);
        Assert.DoesNotContain("fromRoute", unboundState, StringComparison.Ordinal);
    }

    /// <summary>When screen-data-slices serves the frontend, scaffold omits placeholder slice files and wires state.svelte.ts to generated modules.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScreenDataSlicesOmitsPlaceholderSliceFilesAndImportsGeneratedSlices()
    {
        using var temp = PrepareLibrary();
        AppendSync(temp.Path, """
            sync:
            - kind: screen-data-slices
              stack: svelte
              path: apps/catalog/src/lib/screens/{screen}
            - kind: screen-forms
              stack: svelte
              path: apps/catalog/src/lib/screens/{screen}
            """);

        var listResult = TestCli.Run("sync", "--scaffold", "screen/library-app.loan-list", "--root", temp.Path);
        Assert.Equal(0, listResult.Status);
        Assert.Contains("5 files written, 0 files skipped.", listResult.Stdout, StringComparison.Ordinal);

        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "catalog", "src", "routes", "loan-list", "+page.ts")), "+page.ts omitted");
        Assert.False(File.Exists(SlicePath(temp.Path, "loan-list", "commands.ts")), "commands.ts omitted");
        Assert.False(File.Exists(SlicePath(temp.Path, "loan-list", "queries.ts")), "queries.ts omitted");
        Assert.False(File.Exists(SlicePath(temp.Path, "loan-list", "prefetch.ts")), "prefetch.ts omitted");

        Assert.True(File.Exists(RoutePath(temp.Path, "loan-list")), "+page.svelte written");
        Assert.True(File.Exists(SlicePath(temp.Path, "loan-list", "view.ts")), "view.ts written");
        Assert.True(File.Exists(SlicePath(temp.Path, "loan-list", "state.svelte.ts")), "state.svelte.ts written");
        Assert.True(File.Exists(SlicePath(temp.Path, "loan-list", "view.test.ts")), "view.test.ts written");
        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "catalog", "tests", "routes", "loan-list.spec.ts")), "route test written");

        var listState = File.ReadAllText(SlicePath(temp.Path, "loan-list", "state.svelte.ts"));
        Assert.Contains("from \"./queries.generated.ts\"", listState, StringComparison.Ordinal);
        Assert.Contains("loanListPermissions", listState, StringComparison.Ordinal);
        Assert.Contains("listLoansQueryOptions", listState, StringComparison.Ordinal);
        Assert.DoesNotContain("forms.generated.svelte.ts", listState, StringComparison.Ordinal);

        var formResult = TestCli.Run("sync", "--scaffold", "screen/library-app.register-copy", "--root", temp.Path);
        Assert.Equal(0, formResult.Status);
        var formState = File.ReadAllText(SlicePath(temp.Path, "register-copy", "state.svelte.ts"));
        Assert.Contains("from \"./queries.generated.ts\"", formState, StringComparison.Ordinal);
        Assert.Contains("from \"./commands.generated.ts\"", formState, StringComparison.Ordinal);
        Assert.Contains("from \"./forms.generated.svelte.ts\"", formState, StringComparison.Ordinal);
        Assert.Contains("createRegisterCopyForm", formState, StringComparison.Ordinal);
        Assert.Contains("useQueryClient", formState, StringComparison.Ordinal);
    }

    /// <summary>The derived screen-data-slices target serves every screen, retired slices markers included, and a server-session transport skips browser command and form imports.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DerivedDataSlicesServeCustomMarkedScreenAndServerSessionSkipsBrowserCommandAndFormImports()
    {
        using var temp = PrepareLibrary();
        AppendSync(temp.Path, """
            sync:
            - kind: screen-data-slices
              stack: svelte
              path: apps/catalog/src/lib/screens/{screen}
            - kind: screen-forms
              stack: svelte
              path: apps/catalog/src/lib/screens/{screen}
            """);
        WriteScreenWithOptions(
            temp.Path,
            "library-app.custom-list",
            "Custom List",
            "/custom-list",
            "list",
            ["use-case/lending.list-loans"],
            slices: "custom");
        WriteScreenWithOptions(
            temp.Path,
            "library-app.bff-form",
            "BFF Form",
            "/bff-form",
            "form",
            ["use-case/lending.register-copy"],
            transport: "server-session");

        var customResult = TestCli.Run("sync", "--scaffold", "screen/library-app.custom-list", "--root", temp.Path);
        Assert.Equal(0, customResult.Status);
        Assert.Contains("5 files written, 0 files skipped.", customResult.Stdout, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "catalog", "src", "routes", "custom-list", "+page.ts")), "data slices omits +page.ts");
        Assert.False(File.Exists(SlicePath(temp.Path, "custom-list", "queries.ts")), "data slices omits queries.ts");
        Assert.False(File.Exists(SlicePath(temp.Path, "custom-list", "commands.ts")), "data slices omits commands.ts");
        Assert.False(File.Exists(SlicePath(temp.Path, "custom-list", "prefetch.ts")), "data slices omits prefetch.ts");
        var customState = File.ReadAllText(SlicePath(temp.Path, "custom-list", "state.svelte.ts"));
        Assert.Contains("from \"./queries.generated.ts\"", customState, StringComparison.Ordinal);
        Assert.Contains("customListPermissions", customState, StringComparison.Ordinal);
        Assert.Contains("listLoansQueryOptions", customState, StringComparison.Ordinal);
        Assert.DoesNotContain("forms.generated.svelte.ts", customState, StringComparison.Ordinal);

        var bffResult = TestCli.Run("sync", "--scaffold", "screen/library-app.bff-form", "--root", temp.Path);
        Assert.Equal(0, bffResult.Status);
        Assert.Contains("5 files written, 0 files skipped.", bffResult.Stdout, StringComparison.Ordinal);
        var bffState = File.ReadAllText(SlicePath(temp.Path, "bff-form", "state.svelte.ts"));
        Assert.Contains("bffFormPermissions", bffState, StringComparison.Ordinal);
        Assert.DoesNotContain("commands.generated.ts", bffState, StringComparison.Ordinal);
        Assert.DoesNotContain("forms.generated.svelte.ts", bffState, StringComparison.Ordinal);
    }

    /// <summary>CRUD screens with shell: generated scaffold concise shell-composed routes with named Svelte 5 snippets.</summary>
    /// <param name="name">The screen name under library-app.</param>
    /// <param name="route">The route path.</param>
    /// <param name="routeFolder">The route folder under <c>src/routes</c>.</param>
    /// <param name="archetype">The CRUD archetype.</param>
    /// <param name="offers">The offered use-case ids.</param>
    /// <param name="expectedShell">The expected generated shell component name.</param>
    /// <param name="expectedSnippets">The expected snippet names in the route file.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData(
        "library-app.shell-list",
        "/shell-list",
        "shell-list",
        "list",
        new[] { "use-case/lending.list-loans" },
        "ListScreenShell",
        new[] { "{#snippet cells()}", "{#snippet empty()}" })]
    [InlineData(
        "library-app.shell-detail",
        "/shell-loans/{loanId}",
        "shell-loans/[loanId]",
        "detail",
        new[] { "use-case/lending.read-loan" },
        "DetailScreenShell",
        new[] { "{#snippet facts()}", "{#snippet main()}" })]
    [InlineData(
        "library-app.shell-form",
        "/shell-register",
        "shell-register",
        "form",
        new[] { "use-case/lending.register-copy" },
        "FormScreenShell",
        new[] { "{#snippet fields()}", "{#snippet actions()}" })]
    [InlineData(
        "library-app.shell-settings",
        "/shell-settings",
        "shell-settings",
        "settings",
        new[] { "use-case/lending.extend-loan", "use-case/lending.return-copy" },
        "SettingsScreenShell",
        new[] { "{#snippet sectionBody()}", "{#snippet sectionActions()}" })]
    public void GeneratedShellScaffoldsConciseSnippetComposedRoutes(
        string name,
        string route,
        string routeFolder,
        string archetype,
        string[] offers,
        string expectedShell,
        string[] expectedSnippets)
    {
        using var temp = PrepareLibrary();
        AppendSync(temp.Path, """
            sync:
            - kind: screen-data-slices
              stack: svelte
              path: apps/catalog/src/lib/screens/{screen}
            - kind: screen-forms
              stack: svelte
              path: apps/catalog/src/lib/screens/{screen}
            - kind: screen-shells
              stack: svelte
              path: apps/catalog/src/lib/screens/{screen}
            """);
        WriteScreenWithOptions(temp.Path, name, "Shell Screen", route, archetype, offers, shell: "generated");

        var result = TestCli.Run("sync", "--scaffold", $"screen/{name}", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var pageText = File.ReadAllText(RoutePath(temp.Path, routeFolder));
        AssertThinRouteScript(pageText);
        Assert.Contains($"import {expectedShell} from \"#lib/screens/{{screen}}/{expectedShell}.generated.svelte\";", pageText, StringComparison.Ordinal);
        Assert.Contains($"<{expectedShell} ", pageText, StringComparison.Ordinal);
        Assert.Contains("screen={screenState.shellContext()}", pageText, StringComparison.Ordinal);
        Assert.Contains($"</{expectedShell}>", pageText, StringComparison.Ordinal);
        Assert.Equal(Array.Empty<string>(), PageTemplatesImported(pageText));

        var sliceFolder = name[(name.IndexOf('.', StringComparison.Ordinal) + 1)..];
        var stateText = File.ReadAllText(SlicePath(temp.Path, sliceFolder, "state.svelte.ts"));
        Assert.Contains("shellContext(): { canRender: boolean; pageState: TemplateState; permissions: readonly string[] }", stateText, StringComparison.Ordinal);
        Assert.Contains("canRender: true,", stateText, StringComparison.Ordinal);
        Assert.Contains("pageState: this.pageState,", stateText, StringComparison.Ordinal);
        Assert.Contains("permissions: this.permissions,", stateText, StringComparison.Ordinal);

        foreach (var snippet in expectedSnippets)
        {
            Assert.Contains(snippet, pageText, StringComparison.Ordinal);
        }

        if (archetype == "form")
        {
            Assert.Contains("controller={screenState.form}", pageText, StringComparison.Ordinal);
        }
        else if (archetype == "settings")
        {
            Assert.Contains("controllers={screenState.controllers}", pageText, StringComparison.Ordinal);
        }

        var shellSectionLines = pageText[..pageText.IndexOf($"</{expectedShell}>", StringComparison.Ordinal)].Split('\n').Length + 1;
        Assert.InRange(shellSectionLines, 15, 40);
    }

    /// <summary>Non-CRUD archetypes with shell: generated keep their mapped page template, and missing shell facts fail loudly.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NonCrudShellFallsBackToMappedTemplateAndMissingFactsRefuse()
    {
        using var temp = PrepareLibrary();
        WriteScreenWithOptions(
            temp.Path,
            "library-app.shell-workbench",
            "Shell Workbench",
            "/loans/{loanId}/shell-workbench",
            "workbench",
            ["use-case/lending.read-loan", "use-case/lending.extend-loan"],
            shell: "generated");
        WriteScreenWithOptions(
            temp.Path,
            "library-app.broken-shell-form",
            "Broken Shell Form",
            "/broken-shell-form",
            "form",
            [],
            shell: "generated");

        var workbenchResult = TestCli.Run("sync", "--scaffold", "screen/library-app.shell-workbench", "--root", temp.Path);
        Assert.Equal(0, workbenchResult.Status);
        var workbenchPage = File.ReadAllText(RoutePath(temp.Path, "loans/[loanId]/shell-workbench"));
        Assert.Equal(new[] { "WorkbenchPage" }, PageTemplatesImported(workbenchPage));
        Assert.DoesNotContain("ScreenShell", workbenchPage, StringComparison.Ordinal);

        var brokenResult = TestCli.Run("sync", "--scaffold", "screen/library-app.broken-shell-form", "--root", temp.Path);
        Assert.Equal(1, brokenResult.Status);
        Assert.Contains("submits no command", brokenResult.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Asserts that the route's instance script obeys <c>@litespec/thin-route-script</c>.</summary>
    /// <param name="pageText">The rendered <c>+page.svelte</c> file text.</param>
    private static void AssertThinRouteScript(string pageText)
    {
        var match = InstanceScriptRegex.Match(pageText);
        Assert.True(match.Success, "Expected an instance <script lang=\"ts\"> block.");
        var body = match.Groups["body"].Value;
        Assert.DoesNotMatch(FunctionDeclarationRegex, body);
        Assert.DoesNotContain("$state", body, StringComparison.Ordinal);
        Assert.DoesNotMatch(ForbiddenDataCallRegex, body);
    }

    /// <summary>Returns the path to a file inside a screen slice folder.</summary>
    /// <param name="root">The consumer test root.</param>
    /// <param name="folder">The screen slice folder name.</param>
    /// <param name="file">The file name inside the slice folder.</param>
    /// <returns>The full path to the slice file.</returns>
    private static string SlicePath(string root, string folder, string file) =>
        Path.Combine(root, "apps", "catalog", "src", "lib", "screens", folder, file);

    /// <summary>Appends sync configuration YAML to the fixture <c>project.yaml</c>.</summary>
    /// <param name="root">The consumer test root.</param>
    /// <param name="syncYaml">The <c>sync:</c> YAML block to append.</param>
    private static void AppendSync(string root, string syncYaml)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        var existing = File.ReadAllText(project).TrimEnd();
        File.WriteAllText(project, existing + "\n" + syncYaml.TrimEnd() + "\n");
    }

    /// <summary>Writes a screen record YAML with optional ceiling settings into the library fixture.</summary>
    /// <param name="root">The consumer test root.</param>
    /// <param name="name">The screen record name without prefix.</param>
    /// <param name="title">The screen title.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="offers">The offered use-case identifiers.</param>
    /// <param name="slices">Optional <c>slices</c> override.</param>
    /// <param name="forms">Optional <c>forms</c> override.</param>
    /// <param name="shell">Optional <c>shell</c> override.</param>
    /// <param name="transport">Optional <c>transport</c> override.</param>
    /// <param name="offlineCapable">Whether the screen sets <c>offlineCapable: true</c>.</param>
    private static void WriteScreenWithOptions(
        string root,
        string name,
        string title,
        string route,
        string archetype,
        string[] offers,
        string? slices = null,
        string? forms = null,
        string? shell = null,
        string? transport = null,
        bool offlineCapable = false)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        var lines = new List<string>
        {
            "type: screen",
            $"id: screen/{name}",
            $"title: {title}",
            $"summary: {title} screen written by the test.",
            $"route: {route}",
            offers.Length == 0 ? "offers: []" : "offers:",
        };
        lines.AddRange(offers.Select(offer => $"- {offer}"));
        lines.Add($"job: The reader uses the {title} screen.");
        lines.Add($"archetype: {archetype}");

        if (slices is not null)
        {
            lines.Add($"slices: {slices}");
        }

        if (forms is not null)
        {
            lines.Add($"forms: {forms}");
        }

        if (shell is not null)
        {
            lines.Add($"shell: {shell}");
        }

        if (transport is not null)
        {
            lines.Add($"transport: {transport}");
        }

        if (offlineCapable)
        {
            lines.Add("offlineCapable: true");
        }

        lines.AddRange([
            "states:",
            "- name: loading",
            "  shows: The facts show as placeholders while they load.",
            "- name: error",
            "  shows: The page says the facts are unavailable and offers to try again.",
        ]);
        File.WriteAllText(Path.Combine(folder, $"{name}.yaml"), string.Join('\n', lines) + "\n");
    }
}
