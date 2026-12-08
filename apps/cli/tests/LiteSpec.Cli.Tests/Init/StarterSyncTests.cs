using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Init;

/// <summary>
///     Proves the shipped starter against its own records: a project made by
///     <c>litespec init --bootstrap</c> holds every record-determined file exactly as
///     <c>litespec sync</c> writes it, so a new project starts with nothing to regenerate.
/// </summary>
public sealed class StarterSyncTests
{
    /// <summary>A fresh dotnet-svelte starter needs no sync: every generated route, frame file and module contract matches its records.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "a fresh dotnet-svelte starter needs no sync")]
    public void FreshDotnetSvelteStarterNeedsNoSync()
    {
        using var consumer = TestCli.Temp("starter-sync");

        var init = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = TestCli.Repository });
        Assert.True(init.Status == 0, init.Output);

        var check = TestCli.Run("sync", "--root", consumer.Path, "--check");

        Assert.True(check.Status == 0, check.Output);
    }

    /// <summary>A fresh dotnet-svelte starter passes the model check: its records carry no blocking finding, so a new project starts with nothing to explain.</summary>
    /// <proves>litespec/core/model#report-unverified-use-cases</proves>
    [Fact(DisplayName = "a fresh dotnet-svelte starter passes the model check")]
    public void FreshDotnetSvelteStarterPassesTheModelCheck()
    {
        using var consumer = TestCli.Temp("starter-model-check");

        var init = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = TestCli.Repository });
        Assert.True(init.Status == 0, init.Output);

        var check = TestCli.Run("model", "check", "--root", consumer.Path);

        Assert.True(check.Status == 0, check.Output);
    }

    /// <summary>A starter whose generated screen contract was edited by hand fails the sync check, so the passing case above proves the starter rather than an empty check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "an edited starter contract fails the sync check")]
    public void EditedStarterRouteFailsTheSyncCheck()
    {
        using var consumer = TestCli.Temp("starter-sync-edited");

        var init = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = TestCli.Repository });
        Assert.True(init.Status == 0, init.Output);

        var contracts = Path.Combine(consumer.Path, "apps", "web", "src", "lib", "app", "screen-contracts.generated.ts");
        File.AppendAllText(contracts, "// Edited by hand.\n");

        var check = TestCli.Run("sync", "--root", consumer.Path, "--check");

        Assert.NotEqual(0, check.Status);
    }
}
