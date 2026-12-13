using System.Text.RegularExpressions;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Scaffold;

/// <summary>Proves <c>litespec scaffold screen/&lt;id&gt;</c> writes the page template of one screen, filled from its record.</summary>
public sealed class ScaffoldScreenTests
{
    /// <summary>The page template import of a route: a template is a page component whose name ends in Page or PageFrame.</summary>
    private static readonly Regex PageImport = new("from \"#lib/components/blocks/(\\w*Page(?:Frame)?)\\.svelte\"", RegexOptions.CultureInvariant);

    /// <summary>Scaffold writes the page template its archetype maps to, and it imports no other page template.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScaffoldWritesTheTemplateItsArchetypeMapsTo()
    {
        using var temp = PrepareLibrary();

        var result = TestCli.Run("scaffold", "screen/library-app.loan-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Template: ListPage", result.Stdout, StringComparison.Ordinal);
        var text = File.ReadAllText(RoutePath(temp.Path, "loan-list"));
        Assert.Equal("<script module lang=\"ts\">", text.Split('\n')[0]);
        Assert.Contains("export const litespec = { implements: \"screen/library-app.loan-list\" } as const satisfies LiteSpecMark;", text);
        Assert.Contains("import ListPage, { type ListPageLabels, type ListRow } from \"#lib/components/blocks/ListPage.svelte\";", text);
        Assert.Equal(new[] { "ListPage" }, PageTemplatesImported(text));
    }

    /// <summary>Each archetype's route imports the template its mapping names, and no other page template.</summary>
    /// <param name="screen">The library screen id.</param>
    /// <param name="template">The template the archetype maps to, by component name.</param>
    /// <param name="folder">The route folder of the screen, relative to the web app's routes folder.</param>
    [Theory]
    [InlineData("screen/library-app.loans", "HomePage", "loans")]
    [InlineData("screen/library-app.register-copy", "FormPage", "register-copy")]
    [InlineData("screen/library-app.loan", "DetailPage", "loans/[loan]")]
    [InlineData("screen/library-app.loan-review", "WorkbenchPage", "loans/[loanId]/review")]
    [InlineData("screen/library-app.loan-outcome", "OutcomePage", "loans/[loanId]/submitted")]
    [InlineData("screen/library-app.loan-report", "ReportPage", "loan-report")]
    [InlineData("screen/library-app.settings", "SettingsPage", "settings")]
    public void ScaffoldWritesEachArchetypeItsMappedTemplate(string screen, string template, string folder)
    {
        using var temp = PrepareLibrary();

        var result = TestCli.Run("scaffold", screen, "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains($"Template: {template}", result.Stdout, StringComparison.Ordinal);
        Assert.Equal(new[] { template }, PageTemplatesImported(File.ReadAllText(RoutePath(temp.Path, folder))));
    }

    /// <summary>The route looks its contract up by the screen id, from the generated contract file.</summary>
    [Fact]
    public void ScaffoldLooksUpTheContractByTheScreenId()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("scaffold", "screen/library-app.loan-list", "--root", temp.Path).Status);

        var text = File.ReadAllText(RoutePath(temp.Path, "loan-list"));
        Assert.Contains("import { screens, entryPointFormats } from \"#lib/app/screen-contracts.generated.ts\";", text);
        Assert.Contains("const contract = screens[\"screen/library-app.loan-list\"];", text);
    }

    /// <summary>The labels of a list route name every column the contract names.</summary>
    [Fact]
    public void ScaffoldListLabelsNameEveryColumn()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("scaffold", "screen/library-app.loan-list", "--root", temp.Path).Status);

        var labels = LabelsOf(File.ReadAllText(RoutePath(temp.Path, "loan-list")));
        foreach (var column in new[] { "loan", "copy", "reader", "dueDate" })
        {
            Assert.Matches($"\\b{column}: \"", labels);
        }
    }

    /// <summary>The labels of a form route name every field the submitted command takes.</summary>
    [Fact]
    public void ScaffoldFormLabelsNameEveryField()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("scaffold", "screen/library-app.register-copy", "--root", temp.Path).Status);

        var labels = LabelsOf(File.ReadAllText(RoutePath(temp.Path, "register-copy")));
        foreach (var field in new[] { "copyId", "shelf" })
        {
            Assert.Matches($"\\b{field}: \\{{ label:", labels);
        }
    }

    /// <summary>A screen with no archetype writes the custom route: the page frame and the layout primitives, and no page template.</summary>
    [Fact]
    public void ScaffoldWritesTheCustomRouteForAScreenWithNoArchetype()
    {
        using var temp = PrepareLibrary();
        WriteAboutScreen(temp.Path);

        var result = TestCli.Run("scaffold", "screen/library-app.about", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Template: PageFrame", result.Stdout, StringComparison.Ordinal);
        var text = File.ReadAllText(RoutePath(temp.Path, "about"));
        Assert.Equal(new[] { "PageFrame" }, PageTemplatesImported(text));
        Assert.DoesNotContain("screen-contracts", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<p>", text, StringComparison.Ordinal);
    }

    /// <summary>A second run skips every file and writes nothing: an existing route is never overwritten.</summary>
    [Fact]
    public void ScaffoldSecondRunSkipsEveryFile()
    {
        using var temp = PrepareLibrary();
        Assert.Equal(0, TestCli.Run("scaffold", "screen/library-app.loan-list", "--root", temp.Path).Status);

        var result = TestCli.Run("scaffold", "screen/library-app.loan-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Skipped (exists)", result.Stdout);
        Assert.Contains("0 files written, 1 files skipped.", result.Stdout);
    }

    /// <summary>A hand-edited route keeps its content: scaffold leaves an existing file alone.</summary>
    [Fact]
    public void ScaffoldLeavesAnExistingRouteAlone()
    {
        using var temp = PrepareLibrary();
        var file = RoutePath(temp.Path, "loan-list");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "<p>Kept.</p>\n");

        var result = TestCli.Run("scaffold", "screen/library-app.loan-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Equal("<p>Kept.</p>\n", File.ReadAllText(file));
        Assert.Contains("0 files written, 1 files skipped.", result.Stdout);
    }

    /// <summary>--diff prints the starting route it would create and writes nothing.</summary>
    [Fact]
    public void ScaffoldDiffPrintsStartingRouteWithoutWriting()
    {
        using var temp = PrepareLibrary();

        var result = TestCli.Run("scaffold", "screen/library-app.loan-list", "--root", temp.Path, "--diff");

        Assert.Equal(0, result.Status);
        Assert.Contains("--- apps/catalog/src/routes/loan-list/+page.svelte", result.Stdout.Replace(Path.DirectorySeparatorChar, '/'));
        Assert.Contains("<ListPage", result.Stdout, StringComparison.Ordinal);
        Assert.False(File.Exists(RoutePath(temp.Path, "loan-list")), "no file written");
    }

    /// <summary>A parameterized screen route maps braces to brackets in the route folder.</summary>
    [Fact]
    public void ScaffoldMapsRouteParametersToBrackets()
    {
        using var temp = PrepareLibrary();

        var result = TestCli.Run("scaffold", "screen/library-app.loan", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(RoutePath(temp.Path, "loans/[loan]")), "parameterized route file");
    }

    /// <summary>A form route fills its route-bound field from the route parameter, and a form with no route-bound field reads no route.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScaffoldFillsARouteBoundFieldFromTheRouteParameter()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("scaffold", "screen/library-app.loan-extend", "--root", temp.Path).Status);
        var bound = File.ReadAllText(RoutePath(temp.Path, "loans/[loanId]/extend"));
        Assert.Contains("import { page } from \"$app/state\";", bound, StringComparison.Ordinal);
        Assert.Contains("  \"use-case/lending.extend-loan\": { loanId: page.params.loanId },", bound, StringComparison.Ordinal);
        Assert.Contains("const payload: FormValues = { ...submitted, ...fromRoute[\"use-case/lending.extend-loan\"] };", bound, StringComparison.Ordinal);

        Assert.Equal(0, TestCli.Run("scaffold", "screen/library-app.register-copy", "--root", temp.Path).Status);
        var unbound = File.ReadAllText(RoutePath(temp.Path, "register-copy"));
        Assert.DoesNotContain("$app/state", unbound, StringComparison.Ordinal);
        Assert.DoesNotContain("fromRoute", unbound, StringComparison.Ordinal);
    }

    /// <summary>A screen whose entry point declares no money and moment formats is refused, since its page template formats its tables with them.</summary>
    [Fact]
    public void ScaffoldRefusesAScreenWhoseEntryPointDeclaresNoFormats()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        WriteReviewScreen(temp.Path);

        var result = TestCli.Run("scaffold", "screen/library-app.loan-review", "--root", temp.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("declares no money and moment formats", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "web", "src", "routes", "loans", "review", "+page.svelte")), "no file written");
    }

    /// <summary>--help prints the usage text, and bad input is a usage or scaffold error.</summary>
    [Fact]
    public void ScaffoldScreenHelpAndUsageErrors()
    {
        var help = TestCli.Run("scaffold", "--help");

        Assert.Equal(0, help.Status);
        Assert.Contains("screen/<id>", help.Stdout, StringComparison.Ordinal);

        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        WriteReviewScreen(temp.Path);

        Assert.Equal(2, TestCli.Run("scaffold", "--root", temp.Path).Status);

        var unknown = TestCli.Run("scaffold", "screen/library-app.no-such-screen", "--root", temp.Path);
        Assert.Equal(1, unknown.Status);
        Assert.Contains("not found", unknown.Stderr, StringComparison.Ordinal);

        WriteHostedScreen(temp.Path);
        var noRoute = TestCli.Run("scaffold", "screen/library-app.hosted", "--root", temp.Path);
        Assert.Equal(1, noRoute.Status);
        Assert.Contains("no route", noRoute.Stderr, StringComparison.Ordinal);

        using var bare = ModelFixture.Prepare("small");
        WriteReviewScreen(bare.Path);
        var missing = TestCli.Run("scaffold", "screen/library-app.loan-review", "--root", bare.Path);
        Assert.Equal(1, missing.Status);
        Assert.Contains("no svelte frontend", missing.Stderr, StringComparison.Ordinal);

        Assert.Equal(2, TestCli.Run("scaffold", "screen/library-app.loan-review", "--root", temp.Path, "--bogus").Status);
    }

    /// <summary>Scaffold writes nothing and names each invalid file when a record file does not parse.</summary>
    [Fact]
    public void ScaffoldScreenRefusesWhenARecordFileDoesNotParse()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        WriteReviewScreen(temp.Path);
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "broken.yaml"),
            "type: rule\nid: rule/lending.broken\nmeaning: The statuses, each with the day it applies from: registered or exempt\n");

        var result = TestCli.Run("scaffold", "screen/library-app.loan-review", "--root", temp.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("broken.yaml", result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "web", "src", "routes", "loans", "review", "+page.svelte")), "no file written");
    }

    /// <summary>Prepares the large fixture copy, removes its page files, and writes the screens these tests scaffold.</summary>
    /// <returns>The temp folder holding the prepared fixture; the caller deletes it.</returns>
    private static TempFolder PrepareLibrary()
    {
        var temp = ModelFixture.Prepare("large");

        foreach (var page in Directory.GetFiles(temp.Path, "+page.svelte", SearchOption.AllDirectories))
        {
            File.Delete(page);
        }

        WriteScreen(temp.Path, "library-app.loan-list", "Loan List", "/loan-list", "list", ["use-case/lending.list-loans"]);
        WriteScreen(temp.Path, "library-app.register-copy", "Register Copy", "/register-copy", "form", ["use-case/lending.register-copy"]);
        WriteScreen(temp.Path, "library-app.loan-review", "Loan Review", "/loans/{loanId}/review", "workbench", ["use-case/lending.read-loan", "use-case/lending.extend-loan", "use-case/lending.return-copy"]);
        WriteScreen(temp.Path, "library-app.loan-outcome", "Loan Outcome", "/loans/{loanId}/submitted", "outcome", ["use-case/lending.extend-loan"]);
        WriteScreen(temp.Path, "library-app.loan-report", "Loan Report", "/loan-report", "report", ["use-case/lending.list-loans"]);
        WriteScreen(temp.Path, "library-app.settings", "Library Settings", "/settings", "settings", ["use-case/lending.extend-loan", "use-case/lending.return-copy"]);
        WriteScreen(temp.Path, "library-app.loan-extend", "Extend Loan", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"]);

        return temp;
    }

    /// <summary>Writes one screen record into the library app entry point of a prepared fixture copy.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The screen name after the prefix, such as library-app.loan-list.</param>
    /// <param name="title">The screen title.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="offers">The offered use-case identifiers, in record order.</param>
    private static void WriteScreen(string root, string name, string title, string route, string archetype, string[] offers)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        var yaml = "type: screen\n"
            + $"id: screen/{name}\n"
            + $"title: {title}\n"
            + $"summary: {title} screen written by the test.\n"
            + $"route: {route}\n"
            + "offers:\n"
            + string.Concat(offers.Select(offer => $"- {offer}\n"))
            + $"job: The reader uses the {title} screen.\n"
            + $"archetype: {archetype}\n"
            + "states:\n"
            + "- name: loading\n"
            + "  shows: The facts show as placeholders while they load.\n"
            + "- name: error\n"
            + "  shows: The page says the facts are unavailable and offers to try again.\n";
        File.WriteAllText(Path.Combine(folder, $"{name}.yaml"), yaml);
    }

    /// <summary>The route file of a web app route folder, such as loans/[loan] for the loan record.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="folder">The route folder under the web app routes, empty for the root route.</param>
    /// <returns>The route file path.</returns>
    private static string RoutePath(string root, string folder)
    {
        var parts = new List<string> { root, "apps", "catalog", "src", "routes" };
        parts.AddRange(folder.Split('/', StringSplitOptions.RemoveEmptyEntries));
        parts.Add("+page.svelte");
        return Path.Combine([.. parts]);
    }

    /// <summary>The page templates a route imports, in order of first import.</summary>
    /// <param name="text">The route text.</param>
    /// <returns>The distinct template component names.</returns>
    private static string[] PageTemplatesImported(string text) =>
        PageImport.Matches(text).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>The labels object of a route: the text from its declaration to its closing brace line.</summary>
    /// <param name="text">The route text.</param>
    /// <returns>The labels object text.</returns>
    private static string LabelsOf(string text)
    {
        var start = text.IndexOf("const labels", StringComparison.Ordinal);
        var end = text.IndexOf("\n  };", start, StringComparison.Ordinal);
        return start < 0 || end < 0 ? "" : text[start..end];
    }

    /// <summary>Writes a screen with no archetype, in the library-app entry point.</summary>
    /// <param name="root">The prepared library copy.</param>
    private static void WriteAboutScreen(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", "library-app.about");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "library-app.about.yaml"),
            """
            type: screen
            id: screen/library-app.about
            title: About
            summary: A page that says what the product is for.
            route: /about
            offers: []
            job: The reader learns what the product is for.
            """);
    }

    /// <summary>Replaces the fixture frontends line with the svelte web frontend serving the library app entry point.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void ReplaceFrontends(string root)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        File.WriteAllText(
            project,
            File.ReadAllText(project).Replace(
                "frontends: []",
                """
                frontends:
                - name: web
                  path: apps/web
                  platform: svelte
                  entryPoint: entry-point/library-app
                """,
                StringComparison.Ordinal));
    }

    /// <summary>Writes the loan review screen of the workbench archetype.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="route">The screen route.</param>
    private static void WriteReviewScreen(string root, string route = "/loans/review")
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", "library-app.loan-review");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "library-app.loan-review.yaml"),
            $$"""
            type: screen
            id: screen/library-app.loan-review
            title: Loan Review
            summary: A librarian reviews one active loan and decides whether to extend it.
            route: {{route}}
            offers:
            - use-case/lending.borrow-copy
            - use-case/lending.return-copy
            job: The librarian reviews one active loan and chooses whether to extend it.
            archetype: workbench
            states:
            - name: loading
              shows: The loan facts show as placeholders while the loan loads.
            - name: error
              shows: The page says the loan is unavailable and offers to try again.
            """);
    }

    /// <summary>Writes a screen with no route, rendering inside another screen.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void WriteHostedScreen(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", "library-app.hosted");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "library-app.hosted.yaml"),
            """
            type: screen
            id: screen/library-app.hosted
            title: Hosted
            summary: A screen rendering inside another screen.
            host: screen/library-app.loan-list
            offers:
            - use-case/lending.list-loans
            job: The reader reads a part of the loan list.
            states:
            - name: loading
              shows: The part shows as a placeholder while it loads.
            """);
    }
}
