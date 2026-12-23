using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Init;

/// <summary>Tests for <c>litespec init --bootstrap</c>, through a small fixture starter tree.</summary>
public sealed class InitBootstrapTests
{
    /// <summary>Init with bootstrap copies the starter with every token filled in contents and paths.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with bootstrap copies the starter with every token filled")]
    public void CopiesStarterWithEveryTokenFilled()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var readme = File.ReadAllText(Path.Combine(consumer.Path, "README.md"));
        Assert.Contains("Team Expenses", readme, StringComparison.Ordinal);
        Assert.Contains("TeamExpenses", readme, StringComparison.Ordinal);
        Assert.Contains("team-expenses", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("__PROJECT__", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("__NAMESPACE__", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("__SCOPE__", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_VERSION__", readme, StringComparison.Ordinal);
        var kernel = Path.Combine(consumer.Path, "src", "TeamExpenses.Kernel", "Kernel.cs");
        Assert.True(File.Exists(kernel));
        Assert.False(Directory.Exists(Path.Combine(consumer.Path, "src", "__NAMESPACE__.Kernel")));
        var kernelText = File.ReadAllText(kernel);
        Assert.Contains("TeamExpenses", kernelText, StringComparison.Ordinal);
        Assert.Contains("team-expenses", kernelText, StringComparison.Ordinal);
        Assert.DoesNotContain("__NAMESPACE__", kernelText, StringComparison.Ordinal);
    }

    /// <summary>Init with bootstrap writes a template file without its .template suffix, with its tokens filled.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with bootstrap drops the template suffix")]
    public void DropsTheTemplateSuffix()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var folder = Path.Combine(consumer.Path, "src", "TeamExpenses.Kernel");
        var project = Path.Combine(folder, "TeamExpenses.Kernel.csproj");
        Assert.True(File.Exists(project));
        Assert.False(File.Exists(project + ".template"));
        Assert.Contains("<RootNamespace>TeamExpenses.Kernel</RootNamespace>", File.ReadAllText(project), StringComparison.Ordinal);
    }

    /// <summary>Init with bootstrap reads the starter archive an installed tool carries when the folder is absent.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with bootstrap reads the starter archive")]
    public void ReadsTheStarterArchive()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);
        var folder = Path.Combine(home.Path, "templates", "bootstrap", "dotnet-svelte");
        System.IO.Compression.ZipFile.CreateFromDirectory(folder, folder + ".zip");
        Directory.Delete(folder, recursive: true);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        Assert.Contains("Team Expenses", File.ReadAllText(Path.Combine(consumer.Path, "README.md")), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(consumer.Path, "src", "TeamExpenses.Kernel", "TeamExpenses.Kernel.csproj")));
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.bootstrap.yaml")));
        Assert.Contains("http://localhost:5005", File.ReadAllText(Path.Combine(consumer.Path, ".litespec", "project.yaml")), StringComparison.Ordinal);
    }

    /// <summary>Init with bootstrap copies a binary starter file unchanged.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with bootstrap copies a binary starter file unchanged")]
    public void CopiesBinaryFileUnchanged()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        byte[] expected = [0x00, 0x01, 0x02, 0xFF, 0xFE, 0x41];
        Assert.Equal(expected, File.ReadAllBytes(Path.Combine(consumer.Path, "assets", "logo.bin")));
    }

    /// <summary>Init with bootstrap merges the bootstrap project file into the written project and never copies it.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with bootstrap merges the bootstrap project file without copying it")]
    public void MergesBootstrapProjectFileWithoutCopyingIt()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.bootstrap.yaml")));
        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec", "project.yaml"))!.AsObject();
        Assert.Equal("http://localhost:5005", project["verify"]!["baseUrl"]!.GetValue<string>());
        Assert.Equal("Team Expenses", project["verify"]!["project"]!.GetValue<string>());
        Assert.Equal("team-expenses", project["verify"]!["scope"]!.GetValue<string>());
        Assert.Equal("TeamExpenses", project["verify"]!["namespace"]!.GetValue<string>());
    }

    /// <summary>Init with bootstrap refuses an existing target file and writes nothing.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with bootstrap refuses an existing target file and writes nothing")]
    public void RefusesAnExistingTargetFileAndWritesNothing()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);

        var taken = Path.Combine(consumer.Path, "README.md");
        File.WriteAllText(taken, "Ours.\n");

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(1, result.Status);
        Assert.Contains("already exists", result.Stderr, StringComparison.Ordinal);
        Assert.Equal("Ours.\n", File.ReadAllText(taken));
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.yaml")));
        Assert.False(File.Exists(Path.Combine(consumer.Path, "notes.txt")));
    }

    /// <summary>Init with bootstrap and another preset is a usage error and writes no project.</summary>
    /// <param name="preset">The preset that cannot bootstrap.</param>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Theory(DisplayName = "init with bootstrap and another preset is a usage error")]
    [InlineData("records")]
    public void RefusesAnotherPresetAsAUsageError(string preset)
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", preset, "--size", "small", "--root", consumer.Path, "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        // The fixture release carries a starter for dotnet-svelte only, so any other preset is refused before anything is written.
        Assert.Equal(2, result.Status);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.yaml")));
    }

    /// <summary>Init with bootstrap copies the overlay sync targets into the project with __NAMESPACE__ and __SCOPE__ filled and {Module} kept.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with bootstrap copies overlay sync targets with tokens filled")]
    public void CopiesBootstrapSyncTargetsWithTokensFilled()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec", "project.yaml"))!.AsObject();
        var sync = SyncTargetsOf(project);
        Assert.Equal(2, sync.Count);
        Assert.Equal(("refusal-codes", "dotnet", "apps/api/src/Modules/TeamExpenses.{Module}", "TeamExpenses.{Module}"), sync[0]);
        Assert.Equal(("cast", "svelte", "apps/web/src/lib/app/team-expenses", null), sync[1]);
        var written = project["sync"]!.ToJsonString();
        Assert.DoesNotContain("__NAMESPACE__", written, StringComparison.Ordinal);
        Assert.DoesNotContain("__SCOPE__", written, StringComparison.Ordinal);
        Assert.DoesNotContain("__PROJECT__", written, StringComparison.Ordinal);
    }

    /// <summary>Bare init activates the preset stacks' convention-derived sync targets for the project name, and copies no starter.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "bare init derives preset sync targets from the project name")]
    public void CopiesPresetSyncTargetsOnBareInit()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);
        FixturePresetWithSync(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        Assert.False(File.Exists(Path.Combine(consumer.Path, "README.md")));
        var sync = ConsumerConfig.Load(consumer.Path).Sync
            .Select(target => (target.Kind, target.Stack, target.Path, target.Namespace))
            .ToArray();
        Assert.Contains(("permissions", "dotnet", "apps/api/src/Modules/TeamExpenses.{Module}", "TeamExpenses.{Module}"), sync);
        Assert.Contains(("cast", "svelte", "apps/web/src/lib/app/dev", ""), sync);
    }

    /// <summary>Init with bootstrap writes the overlay sync targets instead of the preset sync targets when both declare them.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with bootstrap writes overlay sync targets instead of preset sync targets")]
    public void BootstrapSyncTargetsReplacePresetSyncTargets()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);
        FixturePresetWithSync(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec", "project.yaml"))!.AsObject();
        var sync = SyncTargetsOf(project);
        Assert.Equal(["refusal-codes", "cast"], sync.Select(target => target.Kind).ToArray());
    }

    /// <summary>Bare init with a preset that declares no sync targets writes a project with no sync targets.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "bare init with no preset sync targets writes no sync targets")]
    public void BareInitWithoutPresetSyncWritesNoSyncTargets()
    {
        using var home = TestCli.Temp("init-bootstrap-home");
        using var consumer = TestCli.Temp("init-bootstrap-consumer");
        FixtureBootstrapHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "records", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec", "project.yaml"))!.AsObject();
        Assert.Null(project["sync"]);
    }

    /// <summary>The shipped dotnet-svelte bootstrap overlay derives every activated sync target with its tokens unfilled.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the shipped bootstrap overlay derives the activated sync targets")]
    public void ShippedBootstrapOverlayDeclaresTheActivatedSyncTargets()
    {
        using var consumer = TestCli.Temp("init-bootstrap-overlay");
        var overlay = RecordText.Read(Path.Combine(
            TestCli.Repository, "templates", "bootstrap", "dotnet-svelte", ".litespec", "project.bootstrap.yaml"))!.AsObject();
        overlay["shape"] = "server";
        overlay["stacks"] = new JsonArray("dotnet", "svelte");
        Directory.CreateDirectory(Path.Combine(consumer.Path, ".litespec"));
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec", "project.yaml"), overlay.ToJsonString());

        var sync = ConsumerConfig.Load(consumer.Path).Sync
            .Select(target => (target.Kind, target.Stack, target.Path, target.Namespace))
            .ToArray();
        Assert.Equal(
            [
                ("refusal-codes", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("permissions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("event-decisions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("closed-sets", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("module-wiring", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("outbox-wiring", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("telemetry-wiring", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("persistence-registry", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("aggregate-transitions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("typed-ids", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("aggregate-states", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("aggregate-transition-guards", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("domain-events", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("domain-exceptions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("contract-events", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("rule-tables", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("use-case-messages", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("validators", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("pipeline-definitions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("parsers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("context-loaders", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("command-handlers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("sweep-persistence", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("query-handlers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("reaction-dispatch", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("process-dispatch", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("recurring-jobs", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("notifications", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("settings-accessors", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("marten-repositories", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("marten-configurations", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("read-models", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("read-model-projectors", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("cross-module-readers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("scope-owners-and-erasers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("stored-contracts", "dotnet", "apps/api/src/__NAMESPACE__.Platform/Persistence", "__NAMESPACE__.Platform.Persistence"),
                ("webapi-transport", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("external-systems", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("cast", "dotnet", "apps/api/src/__NAMESPACE__.Platform/Http", "__NAMESPACE__.Platform.Http"),
                ("calculation-examples", "dotnet", "apps/api/tests/__NAMESPACE__.{Module}.UnitTests/Calculations", "__NAMESPACE__.{Module}.UnitTests.Calculations"),
                ("scenario-harness", "dotnet", "apps/api/tests/__NAMESPACE__.IntegrationTests/Support", "__NAMESPACE__.IntegrationTests.Support"),
                ("scenario-tests", "dotnet", "apps/api/tests/__NAMESPACE__.IntegrationTests/{Module}/Scenarios", "__NAMESPACE__.IntegrationTests.{Module}.Scenarios"),
                ("withheld-tests", "dotnet", ".litespec/proof/withheld/__NAMESPACE__.WithheldTests", "__NAMESPACE__.WithheldTests"),
                ("svelte-use-case-hooks", "svelte", "apps/web/src/lib/hooks", ""),
                ("screen-data-slices", "svelte", "apps/web/src/lib/screens/{screen}", ""),
                ("screen-forms", "svelte", "apps/web/src/lib/screens/{screen}", ""),
                ("screen-shells", "svelte", "apps/web/src/lib/screens/{screen}", ""),
                ("browser-scenario-harness", "svelte", "apps/web/tests/scenarios", ""),
                ("cast", "svelte", "apps/web/src/lib/app/dev", ""),
            ],
            sync);
    }

    /// <summary>The shipped dotnet-svelte-efcore bootstrap overlay derives every activated sync target with its tokens unfilled.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the shipped efcore bootstrap overlay derives the activated sync targets")]
    public void ShippedEfCoreBootstrapOverlayDeclaresTheActivatedSyncTargets()
    {
        using var consumer = TestCli.Temp("init-bootstrap-overlay-efcore");
        var overlay = RecordText.Read(Path.Combine(
            TestCli.Repository, "templates", "bootstrap", "dotnet-svelte-efcore", ".litespec", "project.bootstrap.yaml"))!.AsObject();
        overlay["shape"] = "server";
        overlay["stacks"] = new JsonArray("dotnet", "svelte");
        Directory.CreateDirectory(Path.Combine(consumer.Path, ".litespec"));
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec", "project.yaml"), overlay.ToJsonString());

        var sync = ConsumerConfig.Load(consumer.Path).Sync
            .Select(target => (target.Kind, target.Stack, target.Path, target.Namespace))
            .ToArray();
        Assert.Equal(
            [
                ("refusal-codes", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("permissions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("event-decisions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("closed-sets", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("module-wiring", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("outbox-wiring", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("telemetry-wiring", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("persistence-registry", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("aggregate-transitions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("typed-ids", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("aggregate-states", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("aggregate-transition-guards", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("domain-events", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("domain-exceptions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("contract-events", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("rule-tables", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("use-case-messages", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("validators", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("pipeline-definitions", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("parsers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("context-loaders", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("command-handlers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("sweep-persistence", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("query-handlers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("reaction-dispatch", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("process-dispatch", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("recurring-jobs", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("notifications", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("settings-accessors", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("efcore-repositories", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("efcore-configurations", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("read-models", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("read-model-projectors", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("cross-module-readers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("scope-owners-and-erasers", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("stored-contracts", "dotnet", "apps/api/src/__NAMESPACE__.Platform/Persistence", "__NAMESPACE__.Platform.Persistence"),
                ("webapi-transport", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("external-systems", "dotnet", "apps/api/src/Modules/__NAMESPACE__.{Module}", "__NAMESPACE__.{Module}"),
                ("cast", "dotnet", "apps/api/src/__NAMESPACE__.Platform/Http", "__NAMESPACE__.Platform.Http"),
                ("calculation-examples", "dotnet", "apps/api/tests/__NAMESPACE__.{Module}.UnitTests/Calculations", "__NAMESPACE__.{Module}.UnitTests.Calculations"),
                ("scenario-harness", "dotnet", "apps/api/tests/__NAMESPACE__.IntegrationTests/Support", "__NAMESPACE__.IntegrationTests.Support"),
                ("scenario-tests", "dotnet", "apps/api/tests/__NAMESPACE__.IntegrationTests/{Module}/Scenarios", "__NAMESPACE__.IntegrationTests.{Module}.Scenarios"),
                ("withheld-tests", "dotnet", ".litespec/proof/withheld/__NAMESPACE__.WithheldTests", "__NAMESPACE__.WithheldTests"),
                ("svelte-use-case-hooks", "svelte", "apps/web/src/lib/hooks", ""),
                ("screen-data-slices", "svelte", "apps/web/src/lib/screens/{screen}", ""),
                ("screen-forms", "svelte", "apps/web/src/lib/screens/{screen}", ""),
                ("screen-shells", "svelte", "apps/web/src/lib/screens/{screen}", ""),
                ("browser-scenario-harness", "svelte", "apps/web/tests/scenarios", ""),
                ("cast", "svelte", "apps/web/src/lib/app/dev", ""),
            ],
            sync);
    }

    /// <summary>Reads the sync targets of one project document as kind, stack, path, and namespace tuples.</summary>
    /// <param name="project">The project document holding the sync targets.</param>
    /// <returns>The sync targets in written order.</returns>
    static List<(string? Kind, string? Stack, string? Path, string? Namespace)> SyncTargetsOf(JsonObject project) =>
        (project["sync"] as JsonArray ?? [])
            .Select(entry => (
                (string?)entry?["kind"],
                (string?)entry?["stack"],
                (string?)entry?["path"],
                (string?)entry?["namespace"]))
            .ToList();

    /// <summary>Rewrites the fixture dotnet-svelte preset so it declares sync targets spelling __NAMESPACE__ and __SCOPE__.</summary>
    /// <param name="home">The fixture checkout folder.</param>
    static void FixturePresetWithSync(string home)
    {
        File.WriteAllText(
            Path.Combine(home, "templates", "presets", "dotnet-svelte.yaml"),
            "shape: server\n"
            + "stacks:\n- dotnet\n- svelte\n"
            + "frontends:\n- name: web\n  path: apps/web\n  platform: svelte\n  ui:\n    profile: application-balanced\n"
            + "paths: {}\n"
            + "sync:\n- kind: permissions\n  stack: dotnet\n  path: apps/api/src/Modules/__NAMESPACE__.{Module}\n  namespace: __NAMESPACE__.{Module}\n"
            + "- kind: cast\n  stack: svelte\n  path: apps/web/src/lib/app/__SCOPE__\n");
    }

    /// <summary>
    ///     Builds a self-contained LiteSpec checkout with a small bootstrap starter tree:
    ///     a manifest, a minimal consumer template, the repository scaffold templates and
    ///     presets, and a fixture starter under <c>templates/bootstrap/dotnet-svelte/</c>.
    /// </summary>
    /// <param name="home">The folder to build the fixture checkout in.</param>
    static void FixtureBootstrapHome(string home)
    {
        File.WriteAllText(Path.Combine(home, "litespec.manifest.yaml"), """
            {
              "version": "9.9.9"
            }
            """);

        var templateDir = Path.Combine(home, "templates", "consumer");
        Directory.CreateDirectory(templateDir);
        File.WriteAllText(Path.Combine(templateDir, "project.yaml"), """
            {
              "project": {
                "name": "template-name"
              },
              "size": "small",
              "stacks": [],
              "layers": {"intent": "litespec", "behavior": "litespec", "implementation": "litespec", "proof": "litespec"},
              "reviewedLiteSpecVersion": "0.0.0-template",
              "sync": [
                {
                  "kind": "refusal-codes",
                  "stack": "dotnet",
                  "path": "apps/api/src/Modules/TemplateSync.{Module}",
                  "namespace": "TemplateSync.{Module}"
                }
              ],
              "paths": {
                "docs": ".litespec",
                "frontends": []
              },
              "selectedExtensions": []
            }
            """);

        foreach (var name in new[] { "project-agents.md", "glossary.yaml", "cast.yaml" })
        {
            File.Copy(
                Path.Combine(TestCli.Repository, "templates", "consumer", name),
                Path.Combine(templateDir, name));
        }

        var presetDir = Path.Combine(home, "templates", "presets");
        Directory.CreateDirectory(presetDir);
        foreach (var name in new[] { "dotnet-svelte", "records" })
        {
            File.Copy(
                Path.Combine(TestCli.Repository, "templates", "presets", $"{name}.yaml"),
                Path.Combine(presetDir, $"{name}.yaml"));
        }

        foreach (var relative in new[]
        {
            "litespec/SKILL.md", "litespec/references/commands.md", "litespec/references/report.md",
            "litespec-domain-design/SKILL.md", "litespec-application-design/SKILL.md", "litespec-svelte-design/SKILL.md",
        })
        {
            var source = Path.Combine(TestCli.Repository, "templates", "skill", relative.Replace('/', Path.DirectorySeparatorChar));
            var destination = Path.Combine(home, "templates", "skill", relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination);
        }

        var starter = Path.Combine(home, "templates", "bootstrap", "dotnet-svelte");
        Directory.CreateDirectory(Path.Combine(starter, "src", "__NAMESPACE__.Kernel"));
        Directory.CreateDirectory(Path.Combine(starter, "assets"));
        Directory.CreateDirectory(Path.Combine(starter, ".litespec"));
        File.WriteAllText(
            Path.Combine(starter, "README.md"),
            "# __PROJECT__\n\nNamespace __NAMESPACE__ serves scope __SCOPE__ on LiteSpec __LITESPEC_VERSION__.\n");
        File.WriteAllText(Path.Combine(starter, "notes.txt"), "Starter notes.\n");
        File.WriteAllText(
            Path.Combine(starter, "src", "__NAMESPACE__.Kernel", "Kernel.cs"),
            "// __PROJECT__ kernel in __NAMESPACE__.Kernel for @__SCOPE__.\n");
        File.WriteAllText(
            Path.Combine(starter, "src", "__NAMESPACE__.Kernel", "__NAMESPACE__.Kernel.csproj.template"),
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><RootNamespace>__NAMESPACE__.Kernel</RootNamespace></PropertyGroup></Project>\n");
        File.WriteAllBytes(
            Path.Combine(starter, "assets", "logo.bin"),
            [0x00, 0x01, 0x02, 0xFF, 0xFE, 0x41]);
        File.WriteAllText(
            Path.Combine(starter, ".litespec", "project.bootstrap.yaml"),
            "verify:\n  baseUrl: http://localhost:5005\n  project: __PROJECT__\n  scope: __SCOPE__\n  namespace: __NAMESPACE__\n"
            + "frontends:\n- name: web\n  path: apps/web\n  platform: svelte\n  client:\n    contract: packages/api/openapi/openapi.json\n    generated: packages/api/src/generated\n"
            + "sync:\n- kind: refusal-codes\n  stack: dotnet\n  path: apps/api/src/Modules/__NAMESPACE__.{Module}\n  namespace: __NAMESPACE__.{Module}\n"
            + "- kind: cast\n  stack: svelte\n  path: apps/web/src/lib/app/__SCOPE__\n");
    }
}
