using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Factory;

/// <summary>
///     Proves each shipped bootstrap starter against its own records: a project made by
///     <c>litespec init --bootstrap</c> with either persistence pairing holds every
///     record-determined file exactly as <c>litespec sync</c> writes it and passes
///     <c>litespec model check</c>, so a new project starts with nothing to regenerate
///     and nothing to explain, on Marten and on EF Core alike.
/// </summary>
public sealed class FactoryBootstrapRoundTripTests
{
    /// <summary>A fresh Marten starter needs no sync and passes the model check.</summary>
    /// <proves>litespec/core/designing#keep-generators-templates-and-analyzers-on-one-contract</proves>
    [Fact(DisplayName = "a fresh Marten starter needs no sync and passes the model check")]
    public void MartenStarterNeedsNoSyncAndPassesTheModelCheck()
    {
        using var consumer = TestCli.Temp("factory-marten-starter");
        InitStarter(consumer.Path, persistence: null);

        AssertStarterIsClean(consumer.Path);
    }

    /// <summary>A fresh EF Core starter needs no sync and passes the model check.</summary>
    /// <proves>litespec/core/designing#keep-generators-templates-and-analyzers-on-one-contract</proves>
    [Fact(DisplayName = "a fresh EF Core starter needs no sync and passes the model check")]
    public void EfCoreStarterNeedsNoSyncAndPassesTheModelCheck()
    {
        using var consumer = TestCli.Temp("factory-efcore-starter");
        InitStarter(consumer.Path, persistence: "efcore");

        AssertStarterIsClean(consumer.Path);
    }

    /// <summary>A fresh starter named before Microsoft and System alphabetically needs no sync and passes the model check.</summary>
    /// <param name="persistence">The persistence pairing to select, or null for Marten.</param>
    /// <proves>litespec/core/designing#keep-generators-templates-and-analyzers-on-one-contract</proves>
    [Theory(DisplayName = "a fresh starter named AcmeBooks needs no sync and passes the model check")]
    [InlineData(null)]
    [InlineData("efcore")]
    public void EarlyAlphabetNameStarterNeedsNoSyncAndPassesTheModelCheck(string? persistence)
    {
        using var consumer = TestCli.Temp("factory-acmebooks-starter");
        InitStarter(consumer.Path, persistence: persistence, name: "Acme Books");

        AssertStarterIsClean(consumer.Path);
    }

    /// <summary>The EF Core starter selects the EF Core pairing and carries its DbContext; the Marten starter carries neither.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "each starter carries the persistence pairing it selects")]
    public void EachStarterCarriesItsSelectedPersistencePairing()
    {
        using var efCore = TestCli.Temp("factory-efcore-pairing");
        InitStarter(efCore.Path, persistence: "efcore");

        var project = File.ReadAllText(Path.Combine(efCore.Path, ".litespec", "project.yaml"));
        Assert.Contains("orm: efcore", project, StringComparison.Ordinal);
        Assert.Contains("provider: sqlite", project, StringComparison.Ordinal);
        var dbContext = Path.Combine(
            efCore.Path, "apps", "api", "src", "TeamExpenses.Platform", "Persistence", "TeamExpensesDbContext.cs");
        Assert.True(File.Exists(dbContext), dbContext);

        using var marten = TestCli.Temp("factory-marten-pairing");
        InitStarter(marten.Path, persistence: null);

        var martenProject = File.ReadAllText(Path.Combine(marten.Path, ".litespec", "project.yaml"));
        Assert.DoesNotContain("orm: efcore", martenProject, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            marten.Path, "apps", "api", "src", "TeamExpenses.Platform", "Persistence", "TeamExpensesDbContext.cs")));
        var packages = File.ReadAllText(Path.Combine(marten.Path, "apps", "api", "Directory.Packages.props"));
        Assert.Contains("<PackageVersion Include=\"Marten\"", packages, StringComparison.Ordinal);
    }

    /// <summary>An EF Core starter whose generated screen contract was edited by hand fails the sync check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "an edited EF Core starter contract fails the sync check")]
    public void EditedEfCoreStarterFailsTheSyncCheck()
    {
        using var consumer = TestCli.Temp("factory-efcore-edited");
        InitStarter(consumer.Path, persistence: "efcore");

        var contracts = Path.Combine(consumer.Path, "apps", "web", "src", "lib", "app", "screen-contracts.generated.ts");
        File.AppendAllText(contracts, "// Edited by hand.\n");

        var check = TestCli.Run("sync", "--root", consumer.Path, "--check");

        Assert.NotEqual(0, check.Status);
    }

    /// <summary>Writes one bootstrap starter into the folder with the real release templates.</summary>
    /// <param name="root">The consumer folder the starter is written into.</param>
    /// <param name="persistence">The persistence pairing to select, or null for the Marten default.</param>
    /// <param name="name">The project name.</param>
    static void InitStarter(string root, string? persistence, string name = "Team Expenses")
    {
        var args = new List<string>
        {
            "init", "--preset", "dotnet-svelte", "--size", "small",
            "--root", root, "--name", name,
        };

        if (persistence is not null)
        {
            args.Add("--persistence");
            args.Add(persistence);
        }

        args.Add("--bootstrap");

        var init = TestCli.Run(
            args,
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = TestCli.Repository });
        Assert.True(init.Status == 0, init.Output);
    }

    /// <summary>Asserts one fresh starter passes the sync check and the model check with no drift and no finding.</summary>
    /// <param name="root">The starter folder.</param>
    static void AssertStarterIsClean(string root)
    {
        var sync = TestCli.Run("sync", "--root", root, "--check");
        Assert.True(sync.Status == 0, sync.Output);

        var model = TestCli.Run("model", "check", "--root", root);
        Assert.True(model.Status == 0, model.Output);
    }
}
