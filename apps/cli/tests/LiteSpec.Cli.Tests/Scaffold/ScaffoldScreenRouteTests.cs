using System.Text.RegularExpressions;
using static LiteSpec.Cli.Tests.Scaffold.ScaffoldScreenTests;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Scaffold;

/// <summary>Proves <c>litespec sync --scaffold screen/&lt;id&gt;</c> writes and refuses the route files of one screen.</summary>
public sealed class ScaffoldScreenRouteTests
{
    /// <summary>A hand-edited route keeps its content: scaffold leaves an existing file alone.</summary>
    [Fact]
    public void ScaffoldLeavesAnExistingRouteAlone()
    {
        using var temp = PrepareLibrary();
        var file = RoutePath(temp.Path, "loan-list");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "<p>Kept.</p>\n");

        var result = TestCli.Run("sync", "--scaffold", "screen/library-app.loan-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Equal("<p>Kept.</p>\n", File.ReadAllText(file));
        Assert.Contains("4 files written, 1 files skipped.", result.Stdout);
    }

    /// <summary>--diff prints the starting route it would create and writes nothing.</summary>
    [Fact]
    public void ScaffoldDiffPrintsStartingRouteWithoutWriting()
    {
        using var temp = PrepareLibrary();

        var result = TestCli.Run("sync", "--scaffold", "screen/library-app.loan-list", "--root", temp.Path, "--diff");

        Assert.Equal(0, result.Status);
        Assert.Contains("--- apps/catalog/src/routes/loan-list/+page.svelte", result.Stdout.Replace(Path.DirectorySeparatorChar, '/'));
        Assert.Contains("<ListScreenShell", result.Stdout, StringComparison.Ordinal);
        Assert.False(File.Exists(RoutePath(temp.Path, "loan-list")), "no file written");
    }

    /// <summary>A parameterized screen route maps braces to brackets in the route folder.</summary>
    [Fact]
    public void ScaffoldMapsRouteParametersToBrackets()
    {
        using var temp = PrepareLibrary();

        var result = TestCli.Run("sync", "--scaffold", "screen/library-app.loan", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(RoutePath(temp.Path, "loans/[loan]")), "parameterized route file");
    }

    /// <summary>A form route fills its route-bound field from the route parameter, and a form with no route-bound field reads no route.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScaffoldFillsARouteBoundFieldFromTheRouteParameter()
    {
        using var temp = PrepareLibrary();

        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "screen/library-app.loan-extend", "--root", temp.Path).Status);
        var boundState = File.ReadAllText(Path.Combine(temp.Path, "apps", "catalog", "src", "lib", "screens", "loan-extend", "state.svelte.ts"));
        Assert.Contains("import { page } from \"$app/state\";", boundState, StringComparison.Ordinal);
        Assert.Contains("\"use-case/lending.extend-loan\": { loanId: page.params.loanId },", boundState, StringComparison.Ordinal);
        Assert.Contains("const payload: FormValues = { ...submitted, ...fromRoute[\"use-case/lending.extend-loan\"] };", boundState, StringComparison.Ordinal);

        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "screen/library-app.register-copy", "--root", temp.Path).Status);
        var unboundState = File.ReadAllText(Path.Combine(temp.Path, "apps", "catalog", "src", "lib", "screens", "register-copy", "state.svelte.ts"));
        Assert.DoesNotContain("$app/state", unboundState, StringComparison.Ordinal);
        Assert.DoesNotContain("fromRoute", unboundState, StringComparison.Ordinal);
    }

    /// <summary>A screen whose entry point declares no money and moment formats is refused, since its page template formats its tables with them.</summary>
    [Fact]
    public void ScaffoldRefusesAScreenWhoseEntryPointDeclaresNoFormats()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        WriteReviewScreen(temp.Path);

        var result = TestCli.Run("sync", "--scaffold", "screen/library-app.loan-review", "--root", temp.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("declares no money and moment formats", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "web", "src", "routes", "loans", "review", "+page.svelte")), "no file written");
    }

    /// <summary>--help prints the usage text, and bad input is a usage or scaffold error.</summary>
    [Fact]
    public void ScaffoldScreenHelpAndUsageErrors()
    {
        var help = TestCli.Run("sync", "--help");

        Assert.Equal(0, help.Status);
        Assert.Contains("--scaffold <id>", help.Stdout, StringComparison.Ordinal);

        using var temp = ModelFixture.Prepare("small");
        ReplaceFrontends(temp.Path);
        WriteReviewScreen(temp.Path);

        Assert.Equal(2, TestCli.Run("sync", "--scaffold", "--root", temp.Path).Status);

        var unknown = TestCli.Run("sync", "--scaffold", "screen/library-app.no-such-screen", "--root", temp.Path);
        Assert.Equal(1, unknown.Status);
        Assert.Contains("not found", unknown.Stderr, StringComparison.Ordinal);

        WriteHostedScreen(temp.Path);
        var noRoute = TestCli.Run("sync", "--scaffold", "screen/library-app.hosted", "--root", temp.Path);
        Assert.Equal(1, noRoute.Status);
        Assert.Contains("no route", noRoute.Stderr, StringComparison.Ordinal);

        using var bare = ModelFixture.Prepare("small");
        WriteReviewScreen(bare.Path);
        var missing = TestCli.Run("sync", "--scaffold", "screen/library-app.loan-review", "--root", bare.Path);
        Assert.Equal(1, missing.Status);
        Assert.Contains("no svelte frontend", missing.Stderr, StringComparison.Ordinal);

        Assert.Equal(2, TestCli.Run("sync", "--scaffold", "screen/library-app.loan-review", "--root", temp.Path, "--bogus").Status);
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

        var result = TestCli.Run("sync", "--scaffold", "screen/library-app.loan-review", "--root", temp.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("broken.yaml", result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "web", "src", "routes", "loans", "review", "+page.svelte")), "no file written");
    }
}
