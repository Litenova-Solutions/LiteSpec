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
        using var temp = PrepareClaimwick();

        var result = TestCli.Run("scaffold", "screen/claimwick-app.expense-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Template: ListPage", result.Stdout, StringComparison.Ordinal);
        var text = File.ReadAllText(RoutePath(temp.Path, "expenses"));
        Assert.Equal("<script module lang=\"ts\">", text.Split('\n')[0]);
        Assert.Contains("export const litespec = { implements: \"screen/claimwick-app.expense-list\" } as const satisfies LiteSpecMark;", text);
        Assert.Contains("import ListPage, { type ListPageLabels, type ListRow } from \"#lib/components/blocks/ListPage.svelte\";", text);
        Assert.Equal(new[] { "ListPage" }, PageTemplatesImported(text));
    }

    /// <summary>Each archetype's route imports the template its mapping names, and no other page template.</summary>
    /// <param name="screen">The Claimwick screen id.</param>
    /// <param name="template">The template the archetype maps to, by component name.</param>
    /// <param name="folder">The route folder of the screen, relative to the web app's routes folder.</param>
    [Theory]
    [InlineData("screen/claimwick-app.home", "HomePage", "")]
    [InlineData("screen/claimwick-app.new-expense", "FormPage", "expenses/new")]
    [InlineData("screen/claimwick-app.expense-record", "DetailPage", "expenses/[expenseId]")]
    [InlineData("screen/claimwick-app.expense-decision", "WorkbenchPage", "expenses/[expenseId]/decision")]
    [InlineData("screen/claimwick-app.expense-submitted", "OutcomePage", "expenses/[expenseId]/submitted")]
    [InlineData("screen/claimwick-app.report", "ReportPage", "reports")]
    [InlineData("screen/claimwick-app.settings", "SettingsPage", "settings")]
    public void ScaffoldWritesEachArchetypeItsMappedTemplate(string screen, string template, string folder)
    {
        using var temp = PrepareClaimwick();

        var result = TestCli.Run("scaffold", screen, "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains($"Template: {template}", result.Stdout, StringComparison.Ordinal);
        Assert.Equal(new[] { template }, PageTemplatesImported(File.ReadAllText(RoutePath(temp.Path, folder))));
    }

    /// <summary>The route looks its contract up by the screen id, from the generated contract file.</summary>
    [Fact]
    public void ScaffoldLooksUpTheContractByTheScreenId()
    {
        using var temp = PrepareClaimwick();

        Assert.Equal(0, TestCli.Run("scaffold", "screen/claimwick-app.expense-list", "--root", temp.Path).Status);

        var text = File.ReadAllText(RoutePath(temp.Path, "expenses"));
        Assert.Contains("import { screens, entryPointFormats } from \"#lib/app/screen-contracts.generated.ts\";", text);
        Assert.Contains("const contract = screens[\"screen/claimwick-app.expense-list\"];", text);
    }

    /// <summary>The labels of a list route name every column the contract names.</summary>
    [Fact]
    public void ScaffoldListLabelsNameEveryColumn()
    {
        using var temp = PrepareClaimwick();

        Assert.Equal(0, TestCli.Run("scaffold", "screen/claimwick-app.expense-list", "--root", temp.Path).Status);

        var labels = LabelsOf(File.ReadAllText(RoutePath(temp.Path, "expenses")));
        foreach (var column in new[] { "expenseId", "description", "amount", "state", "submittedAt", "hasReceipt" })
        {
            Assert.Matches($"\\b{column}: \"", labels);
        }
    }

    /// <summary>The labels of a form route name every field the submitted command takes.</summary>
    [Fact]
    public void ScaffoldFormLabelsNameEveryField()
    {
        using var temp = PrepareClaimwick();

        Assert.Equal(0, TestCli.Run("scaffold", "screen/claimwick-app.new-expense", "--root", temp.Path).Status);

        var labels = LabelsOf(File.ReadAllText(RoutePath(temp.Path, "expenses/new")));
        foreach (var field in new[] { "amount", "currency", "description", "receipt" })
        {
            Assert.Matches($"\\b{field}: \\{{ label:", labels);
        }
    }

    /// <summary>A screen with no archetype writes the custom route: the page frame and the layout primitives, and no page template.</summary>
    [Fact]
    public void ScaffoldWritesTheCustomRouteForAScreenWithNoArchetype()
    {
        using var temp = PrepareClaimwick();
        WriteAboutScreen(temp.Path);

        var result = TestCli.Run("scaffold", "screen/claimwick-app.about", "--root", temp.Path);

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
        using var temp = PrepareClaimwick();
        Assert.Equal(0, TestCli.Run("scaffold", "screen/claimwick-app.expense-list", "--root", temp.Path).Status);

        var result = TestCli.Run("scaffold", "screen/claimwick-app.expense-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Skipped (exists)", result.Stdout);
        Assert.Contains("0 files written, 1 files skipped.", result.Stdout);
    }

    /// <summary>A hand-edited route keeps its content: scaffold leaves an existing file alone.</summary>
    [Fact]
    public void ScaffoldLeavesAnExistingRouteAlone()
    {
        using var temp = PrepareClaimwick();
        var file = RoutePath(temp.Path, "expenses");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "<p>Kept.</p>\n");

        var result = TestCli.Run("scaffold", "screen/claimwick-app.expense-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Equal("<p>Kept.</p>\n", File.ReadAllText(file));
        Assert.Contains("0 files written, 1 files skipped.", result.Stdout);
    }

    /// <summary>--diff prints the starting route it would create and writes nothing.</summary>
    [Fact]
    public void ScaffoldDiffPrintsStartingRouteWithoutWriting()
    {
        using var temp = PrepareClaimwick();

        var result = TestCli.Run("scaffold", "screen/claimwick-app.expense-list", "--root", temp.Path, "--diff");

        Assert.Equal(0, result.Status);
        Assert.Contains("--- apps/web/src/routes/expenses/+page.svelte", result.Stdout.Replace(Path.DirectorySeparatorChar, '/'));
        Assert.Contains("<ListPage", result.Stdout, StringComparison.Ordinal);
        Assert.False(File.Exists(RoutePath(temp.Path, "expenses")), "no file written");
    }

    /// <summary>A parameterized screen route maps braces to brackets in the route folder.</summary>
    [Fact]
    public void ScaffoldMapsRouteParametersToBrackets()
    {
        using var temp = PrepareClaimwick();

        var result = TestCli.Run("scaffold", "screen/claimwick-app.expense-record", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(RoutePath(temp.Path, "expenses/[expenseId]")), "parameterized route file");
    }

    /// <summary>A form route fills its route-bound field from the route parameter, and a form with no route-bound field reads no route.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScaffoldFillsARouteBoundFieldFromTheRouteParameter()
    {
        using var temp = PrepareClaimwick();

        Assert.Equal(0, TestCli.Run("scaffold", "screen/claimwick-app.expense-erasure", "--root", temp.Path).Status);
        var bound = File.ReadAllText(RoutePath(temp.Path, "expenses/[expenseId]/erasure"));
        Assert.Contains("import { page } from \"$app/state\";", bound, StringComparison.Ordinal);
        Assert.Contains("  \"use-case/spending.erase-personal-data\": { expense: page.params.expenseId },", bound, StringComparison.Ordinal);
        Assert.Contains("const payload: FormValues = { ...submitted, ...fromRoute[\"use-case/spending.erase-personal-data\"] };", bound, StringComparison.Ordinal);

        Assert.Equal(0, TestCli.Run("scaffold", "screen/claimwick-app.new-expense", "--root", temp.Path).Status);
        var unbound = File.ReadAllText(RoutePath(temp.Path, "expenses/new"));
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

    /// <summary>Copies the Claimwick consumer to a temp folder and removes its page files, so scaffold writes each route.</summary>
    /// <returns>The temp folder holding the copy; the caller deletes it.</returns>
    private static TempFolder PrepareClaimwick()
    {
        var temp = TestCli.Temp("scaffold-claimwick");
        CopyTree(Path.Combine(TestCli.Repository, "examples", "claimwick"), temp.Path);

        foreach (var page in Directory.GetFiles(temp.Path, "+page.svelte", SearchOption.AllDirectories))
        {
            File.Delete(page);
        }

        return temp;
    }

    /// <summary>Copies a folder tree, leaving out installed packages and build output.</summary>
    /// <param name="source">The folder to copy.</param>
    /// <param name="target">The folder receiving the copy.</param>
    private static void CopyTree(string source, string target)
    {
        var skipped = new[] { "node_modules", ".svelte-kit", "bin", "obj" };

        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories)
            .Where(directory => !directory.Split(Path.DirectorySeparatorChar).Any(skipped.Contains)))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(skipped.Contains)))
        {
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)));
        }
    }

    /// <summary>The route file of a web app route folder, such as expenses/[expenseId] for the expense record.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="folder">The route folder under the web app routes, empty for the root route.</param>
    /// <returns>The route file path.</returns>
    private static string RoutePath(string root, string folder)
    {
        var parts = new List<string> { root, "apps", "web", "src", "routes" };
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

    /// <summary>Writes a screen with no archetype, in the Claimwick claimwick-app entry point.</summary>
    /// <param name="root">The prepared Claimwick copy.</param>
    private static void WriteAboutScreen(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "claimwick-app", "screens", "claimwick-app.about");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "claimwick-app.about.yaml"),
            """
            type: screen
            id: screen/claimwick-app.about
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
