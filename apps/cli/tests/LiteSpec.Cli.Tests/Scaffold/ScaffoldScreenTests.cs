using System.Text.RegularExpressions;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Scaffold;

/// <summary>Proves <c>litespec sync --scaffold screen/&lt;id&gt;</c> writes the route of one screen: the generated shell of a CRUD archetype, else its mapped page template.</summary>
public sealed class ScaffoldScreenTests
{
    /// <summary>The page template import of a route: a template is a page component whose name ends in Page or PageFrame.</summary>
    internal static readonly Regex PageImport = new("from \"#lib/components/blocks/(\\w*Page(?:Frame)?)\\.svelte\"", RegexOptions.CultureInvariant);

    /// <summary>Scaffold writes the generated shell of a list screen, and it imports no page template directly.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScaffoldWritesTheTemplateItsArchetypeMapsTo()
    {
        using var temp = PrepareLibrary();

        var result = TestCli.Run("sync", "--scaffold", "screen/library-app.loan-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Template: ListPage", result.Stdout, StringComparison.Ordinal);
        var text = File.ReadAllText(RoutePath(temp.Path, "loan-list"));
        Assert.Equal("<script module lang=\"ts\">", text.Split('\n')[0]);
        Assert.Contains("export const litespec = { implements: \"screen/library-app.loan-list\" } as const satisfies LiteSpecMark;", text);
        Assert.Contains("import ListScreenShell from \"#lib/screens/{screen}/ListScreenShell.generated.svelte\";", text);
        Assert.Contains("<ListScreenShell ", text, StringComparison.Ordinal);
        Assert.Contains("</ListScreenShell>", text, StringComparison.Ordinal);
        Assert.Equal(Array.Empty<string>(), PageTemplatesImported(text));

        var slice = Path.Combine(temp.Path, "apps", "catalog", "src", "lib", "screens", "loan-list");
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "catalog", "src", "routes", "loan-list", "+page.ts")), "page load file omitted");
        foreach (var sliceFile in new[] { "view.ts", "state.svelte.ts", "view.test.ts" })
        {
            Assert.True(File.Exists(Path.Combine(slice, sliceFile)), $"screen slice file {sliceFile}");
        }

        foreach (var sliceFile in new[] { "commands.ts", "queries.ts", "prefetch.ts" })
        {
            Assert.False(File.Exists(Path.Combine(slice, sliceFile)), $"generated screen slice file {sliceFile}");
        }

        Assert.DoesNotContain("implements", File.ReadAllText(Path.Combine(slice, "view.ts")), StringComparison.Ordinal);

        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "catalog", "tests", "routes", "loan-list.spec.ts")), "route test file");
    }

    /// <summary>Each archetype's route imports its mapped page template, or the generated shell of a CRUD archetype, and no other page template directly.</summary>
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

        var result = TestCli.Run("sync", "--scaffold", screen, "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains($"Template: {template}", result.Stdout, StringComparison.Ordinal);
        var text = File.ReadAllText(RoutePath(temp.Path, folder));
        var shell = template switch
        {
            "ListPage" => "ListScreenShell",
            "DetailPage" => "DetailScreenShell",
            "FormPage" => "FormScreenShell",
            "SettingsPage" => "SettingsScreenShell",
            _ => null,
        };

        if (shell is null)
        {
            Assert.Equal(new[] { template }, PageTemplatesImported(text));
        }
        else
        {
            Assert.Contains($"import {shell} from \"#lib/screens/{{screen}}/{shell}.generated.svelte\";", text);
            Assert.Contains($"<{shell} ", text, StringComparison.Ordinal);
            Assert.Contains($"</{shell}>", text, StringComparison.Ordinal);
            Assert.Equal(Array.Empty<string>(), PageTemplatesImported(text));
        }
    }

    /// <summary>The route looks its contract up by the screen id, from the generated contract file.</summary>
    [Fact]
    public void ScaffoldLooksUpTheContractByTheScreenId()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "screen/library-app.loan-list", "--root", temp.Path).Status);

        var text = File.ReadAllText(RoutePath(temp.Path, "loan-list"));
        Assert.Contains("import { screens } from \"#lib/app/screen-contracts.generated.ts\";", text);
        Assert.Contains("const contract = screens[\"screen/library-app.loan-list\"];", text);
    }

    /// <summary>The labels of a list screen state name every column the contract names.</summary>
    [Fact]
    public void ScaffoldListLabelsNameEveryColumn()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "screen/library-app.loan-list", "--root", temp.Path).Status);

        var labels = LabelsOf(File.ReadAllText(Path.Combine(temp.Path, "apps", "catalog", "src", "lib", "screens", "loan-list", "state.svelte.ts")));
        foreach (var column in new[] { "loan", "copy", "reader", "dueDate" })
        {
            Assert.Matches($"\\b{column}: \"", labels);
        }
    }

    /// <summary>The labels of a form screen state name every field the submitted command takes.</summary>
    [Fact]
    public void ScaffoldFormLabelsNameEveryField()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "screen/library-app.register-copy", "--root", temp.Path).Status);

        var labels = LabelsOf(File.ReadAllText(Path.Combine(temp.Path, "apps", "catalog", "src", "lib", "screens", "register-copy", "state.svelte.ts")));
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

        var result = TestCli.Run("sync", "--scaffold", "screen/library-app.about", "--root", temp.Path);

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
        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "screen/library-app.loan-list", "--root", temp.Path).Status);

        var result = TestCli.Run("sync", "--scaffold", "screen/library-app.loan-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Skipped (exists)", result.Stdout);
        Assert.Contains("0 files written, 5 files skipped.", result.Stdout);
    }

    /// <summary>Prepares the large fixture copy, removes its page files, and writes the screens these tests scaffold.</summary>
    /// <returns>The temp folder holding the prepared fixture; the caller deletes it.</returns>
    internal static TempFolder PrepareLibrary()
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
    internal static void WriteScreen(string root, string name, string title, string route, string archetype, string[] offers)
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
    internal static string RoutePath(string root, string folder)
    {
        var parts = new List<string> { root, "apps", "catalog", "src", "routes" };
        parts.AddRange(folder.Split('/', StringSplitOptions.RemoveEmptyEntries));
        parts.Add("+page.svelte");
        return Path.Combine([.. parts]);
    }

    /// <summary>The page templates a route imports, in order of first import.</summary>
    /// <param name="text">The route text.</param>
    /// <returns>The distinct template component names.</returns>
    internal static string[] PageTemplatesImported(string text) =>
        PageImport.Matches(text).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>The labels object of a route or screen state: the text from its declaration to its closing brace line.</summary>
    /// <param name="text">The route or screen state text.</param>
    /// <returns>The labels object text, or empty when the text declares no labels.</returns>
    internal static string LabelsOf(string text)
    {
        var start = text.IndexOf("labels:", StringComparison.Ordinal);

        if (start < 0)
        {
            return "";
        }

        var end = text.IndexOf("\n  };", start, StringComparison.Ordinal);
        return end < 0 ? text[start..] : text[start..end];
    }

    /// <summary>Writes a screen with no archetype, in the library-app entry point.</summary>
    /// <param name="root">The prepared library copy.</param>
    internal static void WriteAboutScreen(string root)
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
    internal static void ReplaceFrontends(string root)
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
    internal static void WriteReviewScreen(string root, string route = "/loans/review")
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
    internal static void WriteHostedScreen(string root)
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
