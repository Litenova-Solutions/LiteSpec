using System.Diagnostics;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Init;

/// <summary>
///     Proves the shipped starter carries the cast-seeded HTML filmstrip command:
///     a project made by <c>litespec init --bootstrap</c> emits
///     <c>apps/web/tests/routes/filmstrip.mjs</c> with every token filled, the
///     emitted script passes the Node syntax check, and its usage boundary
///     refuses an unknown option.
/// </summary>
public sealed class StarterFilmstripTests
{
    /// <summary>Bootstrap emits the filmstrip command with every token filled, and the emitted script passes the Node syntax check and prints its usage for --help.</summary>
    /// <proves>litespec/core/ui-verification#render-cast-seeded-html-filmstrip</proves>
    [Fact(DisplayName = "the bootstrap starter emits the filmstrip command")]
    public void BootstrapEmitsTheFilmstripCommand()
    {
        using var consumer = TestCli.Temp("starter-filmstrip");
        var filmstrip = InitBootstrap(consumer.Path);

        Assert.True(File.Exists(filmstrip));
        var text = File.ReadAllText(filmstrip);
        Assert.DoesNotContain("__PROJECT__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__NAMESPACE__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__SCOPE__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_VERSION__", text, StringComparison.Ordinal);
        Assert.Contains(".agents/ui-preview/index.html", text, StringComparison.Ordinal);
        Assert.Contains(".litespec/cast.yaml", text, StringComparison.Ordinal);
        Assert.Contains("320", text, StringComparison.Ordinal);
        Assert.Contains("390", text, StringComparison.Ordinal);
        Assert.Contains("768", text, StringComparison.Ordinal);
        Assert.Contains("1280", text, StringComparison.Ordinal);
        Assert.Contains("1440", text, StringComparison.Ordinal);

        var check = RunNode("--check", filmstrip);
        Assert.True(check.Status == 0, check.Output);

        var help = RunNode(filmstrip, "--help");
        Assert.True(help.Status == 0, help.Output);
        Assert.Contains(".agents/ui-preview/index.html", help.Output, StringComparison.Ordinal);
    }

    /// <summary>A copy of the emitted filmstrip with broken syntax fails the Node syntax check, so the passing case proves the check rather than an empty run.</summary>
    /// <proves>litespec/core/ui-verification#render-cast-seeded-html-filmstrip</proves>
    [Fact(DisplayName = "a filmstrip with broken syntax fails the syntax check")]
    public void BrokenFilmstripFailsTheSyntaxCheck()
    {
        using var consumer = TestCli.Temp("starter-filmstrip-broken");
        var filmstrip = InitBootstrap(consumer.Path);
        var broken = Path.Combine(consumer.Path, "broken-filmstrip.mjs");
        File.Copy(filmstrip, broken);
        File.AppendAllText(broken, "\nconst = ;\n");

        var check = RunNode("--check", broken);

        Assert.NotEqual(0, check.Status);
    }

    /// <summary>The filmstrip command refuses an unknown option with its usage and exit 2, so a mistyped command writes no filmstrip.</summary>
    /// <proves>litespec/core/ui-verification#render-cast-seeded-html-filmstrip</proves>
    [Fact(DisplayName = "the filmstrip command refuses an unknown option")]
    public void FilmstripRefusesAnUnknownOption()
    {
        using var consumer = TestCli.Temp("starter-filmstrip-usage");
        var filmstrip = InitBootstrap(consumer.Path);

        var run = RunNode(filmstrip, "--no-such-option");

        Assert.Equal(2, run.Status);
        Assert.Contains("Usage:", run.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".agents", "ui-preview", "index.html")));
    }

    /// <summary>The filmstrip command refuses a --today value that names no real calendar date with its usage and exit 2, so 2026-02-30 never freezes the clock.</summary>
    /// <proves>litespec/core/ui-verification#render-cast-seeded-html-filmstrip</proves>
    [Fact(DisplayName = "the filmstrip command refuses a --today that is not a real date")]
    public void FilmstripRefusesATodayThatIsNotARealDate()
    {
        using var consumer = TestCli.Temp("starter-filmstrip-today");
        var filmstrip = InitBootstrap(consumer.Path);

        var run = RunNode(filmstrip, "--today=2026-02-30");

        Assert.Equal(2, run.Status);
        Assert.Contains("needs a real calendar date", run.Output, StringComparison.Ordinal);
        Assert.Contains("Usage:", run.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".agents", "ui-preview", "index.html")));
    }

    /// <summary>The filmstrip command refuses a cast today: value that names no real calendar date with exit 2, so an impossible frozen date writes no filmstrip.</summary>
    /// <proves>litespec/core/ui-verification#render-cast-seeded-html-filmstrip</proves>
    [Fact(DisplayName = "the filmstrip command refuses a cast today that is not a real date")]
    public void FilmstripRefusesACastTodayThatIsNotARealDate()
    {
        using var consumer = TestCli.Temp("starter-filmstrip-cast-today");
        var filmstrip = InitBootstrap(consumer.Path);
        File.WriteAllText(
            Path.Combine(consumer.Path, ".litespec", "cast.yaml"),
            "today: 2026-02-30\ntimeZone: America/New_York\n");

        var run = RunNode(filmstrip);

        Assert.Equal(2, run.Status);
        Assert.Contains("2026-02-30", run.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".agents", "ui-preview", "index.html")));
    }

    /// <summary>A --today naming a real leap day passes date validation, so the run proceeds past the usage refusal instead of exiting 2.</summary>
    /// <proves>litespec/core/ui-verification#render-cast-seeded-html-filmstrip</proves>
    [Fact(DisplayName = "the filmstrip command accepts a real leap day as --today")]
    public void FilmstripAcceptsARealLeapDay()
    {
        using var consumer = TestCli.Temp("starter-filmstrip-leap-day");
        var filmstrip = InitBootstrap(consumer.Path);

        var run = RunNode(filmstrip, "--today=2024-02-29");

        Assert.NotEqual(2, run.Status);
    }

    /// <summary>A valid --today overrides an invalid cast today: value, so the cast refusal applies only when the frozen date comes from the cast.</summary>
    /// <proves>litespec/core/ui-verification#render-cast-seeded-html-filmstrip</proves>
    [Fact(DisplayName = "a valid --today overrides an invalid cast today")]
    public void FilmstripTodayOverridesAnInvalidCastToday()
    {
        using var consumer = TestCli.Temp("starter-filmstrip-today-override");
        var filmstrip = InitBootstrap(consumer.Path);
        File.WriteAllText(
            Path.Combine(consumer.Path, ".litespec", "cast.yaml"),
            "today: 2026-02-30\ntimeZone: America/New_York\n");

        var run = RunNode(filmstrip, "--today=2026-01-15");

        Assert.NotEqual(2, run.Status);
    }

    /// <summary>Makes a dotnet-svelte starter project and returns its filmstrip command path.</summary>
    /// <param name="root">The folder the starter project is made in.</param>
    /// <returns>The full path of the emitted filmstrip.mjs.</returns>
    static string InitBootstrap(string root)
    {
        var init = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", root, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = TestCli.Repository });
        Assert.True(init.Status == 0, init.Output);
        return Path.Combine(root, "apps", "web", "tests", "routes", "filmstrip.mjs");
    }

    /// <summary>Runs Node with the arguments as its own process and returns the exit code and both streams.</summary>
    /// <param name="args">The arguments for Node.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    static CliResult RunNode(params string[] args)
    {
        var start = new ProcessStartInfo(FindNode())
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(1)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"node {string.Join(' ', args)} did not finish in one minute.");
        }

        return new CliResult(process.ExitCode, stdout.Result, stderr.Result);
    }

    /// <summary>Gets the Node executable from PATH, or fails the case when none is installed.</summary>
    /// <returns>The full path of the Node executable.</returns>
    static string FindNode()
    {
        string? node = null;
        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (folder.Length == 0 || node is not null)
            {
                continue;
            }

            foreach (var name in new[] { "node", "node.exe" })
            {
                var candidate = Path.Combine(folder, name);
                if (File.Exists(candidate))
                {
                    node = candidate;
                }
            }
        }

        Assert.True(node is not null, "node is not on PATH, so the filmstrip syntax check cannot run.");
        return node ?? "";
    }
}
