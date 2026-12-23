using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves semantic package resolution reads every restored project assets file in the solution, matches its target framework, and honors the fast paths.</summary>
public sealed class BackendSemanticsPackageTests
{
    /// <summary>Resolves Packages Across Projects.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ResolvesPackagesAcrossProjects()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        CopyPackageAssembly(temp.Path, "fake.package/1.0.0", "lib/net8.0/Fake.Package.dll", RoslynCSharpAssembly);
        CopyPackageAssembly(temp.Path, "fake.package/1.0.0", "ref/net8.0/Fake.Package.dll", RoslynCSharpAssembly);
        CopyPackageAssembly(temp.Path, "second.package/2.0.0", "lib/net8.0/Second.Package.dll", RoslynAssembly);
        CopyPackageAssembly(temp.Path, "third.package/3.0.0", "lib/net8.0/Third.Package.dll", JsonAssembly);
        WriteAssetsFile(
            temp.Path,
            "src/App",
            DictFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Fake.Package/1.0.0"] = Library("fake.package/1.0.0", "lib/net8.0/Fake.Package.dll", "ref/net8.0/Fake.Package.dll"),
                },
            });
        WriteAssetsFile(
            temp.Path,
            "src/WebApi",
            ObjectFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Third.Package/3.0.0"] = Library("third.package/3.0.0", "lib/net8.0/Third.Package.dll"),
                },
            });
        WriteAssetsFile(
            temp.Path,
            "src/Tools",
            StringFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Second.Package/2.0.0"] = Library("second.package/2.0.0", "lib/net8.0/Second.Package.dll"),
                },
            });

        var config = ConsumerConfig.Load(temp.Path);
        var binaries = BackendSemantics.PackageBinaries(config);

        Assert.Equal(3, binaries.Count);
        Assert.Contains(binaries, binary => Slash(binary).Contains("/ref/net8.0/Fake.Package.dll", StringComparison.Ordinal));
        Assert.Contains(binaries, binary => Slash(binary).Contains("/Second.Package.dll", StringComparison.Ordinal));
        Assert.Contains(binaries, binary => Slash(binary).Contains("/Third.Package.dll", StringComparison.Ordinal));

        var semantics = BackendSemantics.TryCreate(config, EmptyTrees(), "semantic");

        Assert.NotNull(semantics);
        Assert.Equal(3, semantics.PackageReferenceCount);
        Assert.Equal(3, semantics.AssetsFileCount);
        Assert.True(semantics.FrameworkReferenceCount >= 1);
        Assert.Contains("3 package references", semantics.ReferenceSummary, StringComparison.Ordinal);
        Assert.Equal(3, semantics.Evidence.Count(evidence => evidence.EndsWith("project.assets.json", StringComparison.Ordinal)));
    }

    /// <summary>Automatic Mode Discovers Assets Outside Backend Roots.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void AutomaticModeDiscoversAssetsOutsideBackendRoots()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        CopyPackageAssembly(temp.Path, "second.package/2.0.0", "lib/net8.0/Second.Package.dll", RoslynAssembly);
        WriteAssetsFile(
            temp.Path,
            "src/Tools",
            StringFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Second.Package/2.0.0"] = Library("second.package/2.0.0", "lib/net8.0/Second.Package.dll"),
                },
            });

        var config = ConsumerConfig.Load(temp.Path);

        Assert.Null(BackendSemantics.TryCreate(config, EmptyTrees(), "syntax"));

        var semantics = BackendSemantics.TryCreate(config, EmptyTrees(), null);

        Assert.NotNull(semantics);
        Assert.Equal(1, semantics.PackageReferenceCount);
        Assert.Equal(1, semantics.AssetsFileCount);
    }

    /// <summary>Chooses The Best Matching Target.</summary>
    /// <param name="targets">The comma-separated target names.</param>
    /// <param name="wanted">The comma-separated wanted frameworks, or empty for none.</param>
    /// <param name="expected">The expected best target name.</param>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Theory]
    [InlineData("net8.0/win-x64,net8.0", "net8.0", "net8.0")]
    [InlineData("netstandard2.0,net8.0", "net8.0", "net8.0")]
    [InlineData("net9.0,net8.0/win-x64", "net8.0", "net8.0/win-x64")]
    [InlineData("net9.0/ubuntu.22.04-x64,net7.0", "net8.0", "net7.0")]
    [InlineData("net9.0/win-x64,net7.0", "", "net7.0")]
    public void ChoosesTheBestMatchingTarget(string targets, string wanted, string expected)
    {
        var wantedFrameworks = wanted.Length == 0 ? [] : wanted.Split(',');

        Assert.Equal(expected, BackendSemantics.ChooseTarget(targets.Split(','), wantedFrameworks));
    }

    /// <summary>Chooses No Target When None Exists.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ChoosesNoTargetWhenNoneExists() =>
        Assert.Null(BackendSemantics.ChooseTarget([], []));

    /// <summary>Resolves Binaries From The Plain Target.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ResolvesBinariesFromThePlainTarget()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        CopyPackageAssembly(temp.Path, "rid.package/1.0.0", "lib/net8.0/Rid.Package.dll", RoslynAssembly);
        CopyPackageAssembly(temp.Path, "plain.package/1.0.0", "lib/net8.0/Plain.Package.dll", RoslynCSharpAssembly);
        WriteAssetsFile(
            temp.Path,
            "src/App",
            DictFolders(temp.Path),
            new JsonObject
            {
                ["net8.0/win-x64"] = new JsonObject
                {
                    ["Rid.Package/1.0.0"] = Library("rid.package/1.0.0", "lib/net8.0/Rid.Package.dll"),
                },
                ["net8.0"] = new JsonObject
                {
                    ["Plain.Package/1.0.0"] = Library("plain.package/1.0.0", "lib/net8.0/Plain.Package.dll"),
                },
            });

        var config = ConsumerConfig.Load(temp.Path);
        var binaries = BackendSemantics.PackageBinaries(config);

        var binary = Assert.Single(binaries);

        Assert.Contains("Plain.Package.dll", Slash(binary), StringComparison.Ordinal);

        var semantics = BackendSemantics.TryCreate(config, EmptyTrees(), "semantic");

        Assert.NotNull(semantics);
        Assert.Equal(1, semantics.PackageReferenceCount);
    }

    /// <summary>No Semantic Compile Skips Compilation.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void NoSemanticCompileSkipsCompilation()
    {
        using var temp = TestCli.Temp("reader");
        var config = WriteRestoredFixture(temp.Path);

        Assert.Null(BackendSemantics.TryCreate(config, EmptyTrees(), BackendSemantics.NoSemanticCompileMode));
        Assert.Null(BackendSemantics.TryCreate(config, EmptyTrees(), "semantic", noSemanticCompile: true));
        Assert.Null(BackendSemantics.TryCreate(config, EmptyTrees(), null, noSemanticCompile: true));
        Assert.NotNull(BackendSemantics.TryCreate(config, EmptyTrees(), "semantic", noSemanticCompile: false));
    }

    /// <summary>Model Bridge Delegates Automatic Mode Only When The Parity Analyzers Are Wired.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ModelBridgeDelegatesAutomaticMode()
    {
        using var temp = TestCli.Temp("reader");
        var config = WriteRestoredFixture(temp.Path);

        Assert.False(BackendSemantics.FuseDelegated(config));
        Assert.NotNull(BackendSemantics.TryCreate(config, EmptyTrees(), null));

        var bridgeFolder = Path.Combine(temp.Path, ".litespec", "generated");
        Directory.CreateDirectory(bridgeFolder);
        File.WriteAllText(Path.Combine(bridgeFolder, "litespec-model.json"), """{"schemaVersion":1}""");

        // A bridge file alone proves no analyzer runs: every sync writes one.
        Assert.False(BackendSemantics.FuseDelegated(config));
        Assert.NotNull(BackendSemantics.TryCreate(config, EmptyTrees(), null));

        File.WriteAllText(
            Path.Combine(temp.Path, "Directory.Build.props"),
            """
            <Project>
              <ItemGroup>
                <PackageReference Include="LiteSpec.Analyzers" Version="7.0.0" PrivateAssets="all" />
                <AdditionalFiles Include=".litespec/generated/litespec-model.json" />
              </ItemGroup>
            </Project>
            """);

        Assert.True(BackendSemantics.FuseDelegated(config));
        Assert.Null(BackendSemantics.TryCreate(config, EmptyTrees(), null));
        Assert.NotNull(BackendSemantics.TryCreate(config, EmptyTrees(), "semantic"));
    }

    /// <summary>Build Timing And Counts Are Exact.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void BuildTimingAndCountsAreExact()
    {
        using var temp = TestCli.Temp("reader");
        var config = WriteRestoredFixture(temp.Path);

        var semantics = BackendSemantics.TryCreate(config, EmptyTrees(), "semantic");

        Assert.NotNull(semantics);
        Assert.True(semantics.FrameworkReferenceCount >= 1);
        Assert.Equal(1, semantics.PackageReferenceCount);
        Assert.Equal(1, semantics.AssetsFileCount);
        Assert.Equal(0, semantics.UnresolvedPackageCount);
        Assert.Equal(
            $"{semantics.FrameworkReferenceCount} framework references, 1 package references",
            semantics.ReferenceSummary);

        // The stopwatch must actually run: a real compilation build takes measurable time.
        Assert.True(semantics.BuildDuration > TimeSpan.Zero);
        Assert.Equal((long)semantics.BuildDuration.TotalMilliseconds, semantics.BuildElapsedMilliseconds);

        var match = Regex.Match(
            semantics.BuildSummary,
            @"^(\d+) framework references, 1 package references from 1 assets files, built in (\d+) ms$");

        Assert.True(match.Success, semantics.BuildSummary);
        Assert.Equal(semantics.FrameworkReferenceCount, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
        Assert.Equal(semantics.BuildElapsedMilliseconds, long.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
        Assert.Equal($"built in {semantics.BuildElapsedMilliseconds} ms", semantics.TimingSummary);
    }

    /// <summary>Keeps Both Versions Of One Assembly File Name.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void KeepsBothVersionsOfOneAssemblyFileName()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        CopyPackageAssembly(temp.Path, "fake.package/1.0.0", "lib/net8.0/Shared.Library.dll", RoslynAssembly);
        CopyPackageAssembly(temp.Path, "other.package/2.0.0", "lib/net8.0/Shared.Library.dll", JsonAssembly);
        WriteAssetsFile(
            temp.Path,
            "src/App",
            DictFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Fake.Package/1.0.0"] = Library("fake.package/1.0.0", "lib/net8.0/Shared.Library.dll"),
                },
            });
        WriteAssetsFile(
            temp.Path,
            "src/WebApi",
            DictFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Other.Package/2.0.0"] = Library("other.package/2.0.0", "lib/net8.0/Shared.Library.dll"),
                },
            });

        var binaries = BackendSemantics.PackageBinaries(ConsumerConfig.Load(temp.Path));

        Assert.Equal(2, binaries.Count);
        Assert.Contains(binaries, binary => Slash(binary).Contains("/fake.package/1.0.0/", StringComparison.Ordinal));
        Assert.Contains(binaries, binary => Slash(binary).Contains("/other.package/2.0.0/", StringComparison.Ordinal));
    }

    /// <summary>Chooses The Framework Matching Asset.</summary>
    /// <param name="assets">The comma-separated asset paths.</param>
    /// <param name="framework">The target framework.</param>
    /// <param name="expected">The expected preferred asset.</param>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Theory]
    [InlineData("ref/net7.0/Shared.Library.dll,lib/net8.0/Shared.Library.dll", "net8.0", "lib/net8.0/Shared.Library.dll")]
    [InlineData("lib/net8.0/Shared.Library.dll,ref/net8.0/Shared.Library.dll", "net8.0", "ref/net8.0/Shared.Library.dll")]
    [InlineData("lib/net7.0/Shared.Library.dll,ref/net7.0/Shared.Library.dll", "net8.0", "ref/net7.0/Shared.Library.dll")]
    [InlineData("lib/netstandard2.0/Shared.Library.dll", "net8.0", "lib/netstandard2.0/Shared.Library.dll")]
    public void ChoosesTheFrameworkMatchingAsset(string assets, string framework, string expected) =>
        Assert.Equal(
            SlashPath(expected),
            BackendSemantics.PreferredAsset(assets.Split(','), framework));

    /// <summary>Resolves The Central Artifacts Layout And Ignores Unowned Trees.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ResolvesTheCentralArtifactsLayoutAndIgnoresUnownedTrees()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        CopyPackageAssembly(temp.Path, "fake.package/1.0.0", "lib/net8.0/Fake.Package.dll", RoslynAssembly);
        CopyPackageAssembly(temp.Path, "stray.package/9.0.0", "lib/net8.0/Stray.Package.dll", JsonAssembly);

        // The project file that owns the central artifacts assets file.
        var projectFolder = Path.Combine(temp.Path, "src", "App");
        Directory.CreateDirectory(projectFolder);
        File.WriteAllText(Path.Combine(projectFolder, "App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
        WriteAssetsAtFolder(
            Path.Combine(temp.Path, "artifacts", "obj", "App"),
            DictFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Fake.Package/1.0.0"] = Library("fake.package/1.0.0", "lib/net8.0/Fake.Package.dll"),
                },
            });

        // A stray object tree no discovered project owns is never read.
        WriteAssetsAtFolder(
            Path.Combine(temp.Path, "fixtures", "stray", "obj"),
            DictFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Stray.Package/9.0.0"] = Library("stray.package/9.0.0", "lib/net8.0/Stray.Package.dll"),
                },
            });

        var config = ConsumerConfig.Load(temp.Path);
        var binaries = BackendSemantics.PackageBinaries(config);
        var discovered = BackendSemantics.DiscoveredAssetsFiles(config);

        Assert.Contains(binaries, binary => Slash(binary).Contains("/Fake.Package.dll", StringComparison.Ordinal));
        Assert.DoesNotContain(binaries, binary => Slash(binary).Contains("/Stray.Package.dll", StringComparison.Ordinal));
        Assert.Contains(discovered, file => Slash(file).Contains("/artifacts/obj/App/project.assets.json", StringComparison.Ordinal));
        Assert.DoesNotContain(discovered, file => Slash(file).Contains("/fixtures/stray/", StringComparison.Ordinal));
    }

    /// <summary>Symlinked Ancestor Folder Visits Once.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void SymlinkedAncestorFolderVisitsOnce()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Creating a directory link needs a privilege this test does not take on Windows.");
        }

        using var temp = TestCli.Temp("reader");
        var config = WriteRestoredFixture(temp.Path);
        Directory.CreateSymbolicLink(Path.Combine(temp.Path, "loop"), temp.Path);

        var binaries = BackendSemantics.PackageBinaries(config);

        var binary = Assert.Single(binaries);

        Assert.Contains("Fake.Package.dll", Slash(binary), StringComparison.Ordinal);
    }

    /// <summary>Unresolved Packages Are Reported.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void UnresolvedPackagesAreReported()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        CopyPackageAssembly(temp.Path, "fake.package/1.0.0", "lib/net8.0/Fake.Package.dll", RoslynAssembly);
        WriteAssetsFile(
            temp.Path,
            "src/App",
            DictFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Fake.Package/1.0.0"] = Library("fake.package/1.0.0", "lib/net8.0/Fake.Package.dll"),
                    ["Missing.Package/1.0.0"] = Library("missing.package/1.0.0", "lib/net8.0/Missing.Package.dll"),
                },
            });

        var config = ConsumerConfig.Load(temp.Path);
        var semantics = BackendSemantics.TryCreate(config, EmptyTrees(), "semantic");

        Assert.NotNull(semantics);
        Assert.Equal(1, semantics.PackageReferenceCount);
        Assert.Equal(["Missing.Package/1.0.0"], semantics.UnresolvedPackages);
        Assert.Equal(1, semantics.UnresolvedPackageCount);
        Assert.Contains("1 unresolved package references", semantics.BuildSummary, StringComparison.Ordinal);
    }

    /// <summary>Zero Resolved Packages Fails Semantic With The Reason.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ZeroResolvedPackagesFailsSemanticWithTheReason()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteAssetsFile(
            temp.Path,
            "src/App",
            DictFolders(temp.Path),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Missing.Package/1.0.0"] = Library("missing.package/1.0.0", "lib/net8.0/Missing.Package.dll"),
                },
            });

        var config = ConsumerConfig.Load(temp.Path);
        var (semantics, reason) = BackendSemantics.TryCreateWithReason(config, EmptyTrees(), "semantic");

        Assert.Null(semantics);
        Assert.Contains("no package references resolved", reason, StringComparison.Ordinal);
        Assert.Contains("Missing.Package/1.0.0", reason, StringComparison.Ordinal);
    }

    /// <summary>Failed Semantic Compilation Reports The Concrete Reason.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void FailedSemanticCompilationReportsTheConcreteReason()
    {
        using var temp = TestCli.Temp("reader");
        var config = WriteRestoredFixture(temp.Path);
        var trees = new Dictionary<string, SyntaxTree>(StringComparer.Ordinal) { ["bad.cs"] = null! };

        var (semantics, reason) = BackendSemantics.TryCreateWithReason(config, trees, "semantic");

        Assert.Null(semantics);
        Assert.False(string.IsNullOrWhiteSpace(reason));
        Assert.Contains("semantic compilation failed (", reason, StringComparison.Ordinal);
        Assert.Contains("Argument", reason, StringComparison.Ordinal);
    }

    /// <summary>Degraded Semantic Read Emits A Finding That Blocks At Release.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void DegradedSemanticReadEmitsFindingBlockingAtRelease()
    {
        using var fixture = ModelFixture.Prepare("small");
        var config = ConsumerConfig.Load(fixture.Path);
        var model = ModelBuilder.Build(config);
        model.BackendSemantics = null;
        model.SemanticUnavailableReason = "semantic compilation failed (ArgumentException): SyntaxTree is null";

        var (findings, _) = Checker.Check(model);
        var degraded = Assert.Single(findings, finding => finding.Code == "semantic-read-degraded");

        Assert.Contains("semantic compilation failed", degraded.Message, StringComparison.Ordinal);

        var release = ModelCommand.Decide(model, config, degraded, release: true);

        Assert.Equal(Outcome.Blocking, release.Outcome);
    }

    /// <summary>No Semantic Compile Flag And Variable Report The Delegated Mode End To End.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void NoSemanticCompileFlagAndVariableReportTheDelegatedModeEndToEnd()
    {
        using var fixture = ModelFixture.Prepare("small");
        var roots = SourceRoots.BackendRoots(ConsumerConfig.Load(fixture.Path));

        Assert.NotEmpty(roots);
        WriteAssetsFile(
            fixture.Path,
            Path.GetRelativePath(fixture.Path, roots[0]),
            StringFolders(fixture.Path),
            new JsonObject { ["net8.0"] = new JsonObject() });

        var control = TestCli.Run("check", "--root", fixture.Path);

        Assert.Contains("Backend reader: semantic (", control.Output, StringComparison.Ordinal);

        var flagged = TestCli.Run("check", "--root", fixture.Path, "--no-semantic-compile");

        Assert.Contains("Backend reader: no-semantic-compile.", flagged.Output, StringComparison.Ordinal);

        var flaggedJson = TestCli.Run("check", "--root", fixture.Path, "--no-semantic-compile", "--format", "json");

        Assert.Equal("no-semantic-compile", JsonNode.Parse(flaggedJson.Stdout)!["backendReader"]!.GetValue<string>());

        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LITESPEC_NO_SEMANTIC_COMPILE"] = "1",
        };
        var byVariable = TestCli.Run(["check", "--root", fixture.Path], environment: variables);

        Assert.Contains("Backend reader: no-semantic-compile.", byVariable.Output, StringComparison.Ordinal);
    }

    /// <summary>Restored Project Assets Resolve A Real Package.</summary>
    /// <returns>The task running the restored fixture restore.</returns>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public async Task RestoredProjectAssetsResolveARealPackage()
    {
        var cache = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        cache = string.IsNullOrEmpty(cache)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages")
            : cache;
        var packageAssembly = Path.Combine(cache, "newtonsoft.json", "13.0.3", "lib", "netstandard2.0", "Newtonsoft.Json.dll");

        if (!File.Exists(packageAssembly))
        {
            Assert.Skip("Newtonsoft.Json 13.0.3 is not in the local package cache, so the restored fixture cannot restore offline.");
        }

        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        var projectFolder = Path.Combine(temp.Path, "src", "App");
        Directory.CreateDirectory(projectFolder);
        File.WriteAllText(
            Path.Combine(projectFolder, "App.csproj"),
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <ImplicitUsings>enable</ImplicitUsings>
                <Nullable>enable</Nullable>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
              </ItemGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(projectFolder, "Program.cs"), "internal static class Program\n{\n    static void Main()\n    {\n    }\n}\n");

        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = temp.Path,
        };
        start.ArgumentList.Add("restore");
        start.ArgumentList.Add(Path.Combine(projectFolder, "App.csproj"));
        start.ArgumentList.Add("--ignore-failed-sources");
        start.ArgumentList.Add("-p:NuGetAudit=false");

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

        if (!process.WaitForExit(TimeSpan.FromMinutes(3)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("The restored fixture restore did not finish in three minutes.");
        }

        Assert.Equal(0, process.ExitCode);
        Assert.True(
            File.Exists(Path.Combine(projectFolder, "obj", "project.assets.json")),
            await stdout + await stderr);

        var config = ConsumerConfig.Load(temp.Path);
        var binaries = BackendSemantics.PackageBinaries(config);

        Assert.Contains(binaries, binary => Slash(binary).EndsWith("/Newtonsoft.Json.dll", StringComparison.Ordinal));
        Assert.Contains(binaries, binary => Slash(binary).Contains("/newtonsoft.json/13.0.3/", StringComparison.OrdinalIgnoreCase));

        var semantics = BackendSemantics.TryCreate(config, EmptyTrees(), "semantic");

        Assert.NotNull(semantics);
        Assert.True(semantics.PackageReferenceCount >= 1);
        Assert.Equal(0, semantics.UnresolvedPackageCount);
    }

    static string RoslynAssembly => typeof(SyntaxTree).Assembly.Location;

    static string RoslynCSharpAssembly => typeof(Microsoft.CodeAnalysis.CSharp.CSharpCompilation).Assembly.Location;

    static string JsonAssembly => typeof(JsonDocument).Assembly.Location;

    static Dictionary<string, SyntaxTree> EmptyTrees() => new(StringComparer.Ordinal);

    static string Slash(string path) => path.Replace('\\', '/');

    static string SlashPath(string path) => path.Replace('/', Path.DirectorySeparatorChar);

    static string CacheRoot(string root) => Path.Combine(root, "packages");

    static void CopyPackageAssembly(string root, string packagePath, string assetPath, string source)
    {
        var destination = Path.Combine(CacheRoot(root), SlashPath(packagePath), SlashPath(assetPath));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite: true);
    }

    static JsonObject Library(string path, params string[] compileAssets)
    {
        var compile = new JsonObject();

        foreach (var asset in compileAssets)
        {
            compile[asset] = new JsonObject();
        }

        return new JsonObject
        {
            ["type"] = "package",
            ["path"] = path,
            ["compile"] = compile,
        };
    }

    static JsonNode DictFolders(string root) =>
        new JsonObject { [CacheRoot(root) + "/"] = new JsonObject() };

    static JsonNode StringFolders(string root)
    {
        var folders = new JsonArray();
        folders.Add(CacheRoot(root));
        return folders;
    }

    static JsonNode ObjectFolders(string root)
    {
        var folders = new JsonArray();
        folders.Add(new JsonObject { ["path"] = CacheRoot(root) });
        return folders;
    }

    static ConsumerConfig WriteRestoredFixture(string root)
    {
        WriteProject(root);
        CopyPackageAssembly(root, "fake.package/1.0.0", "lib/net8.0/Fake.Package.dll", RoslynCSharpAssembly);
        WriteAssetsFile(
            root,
            "src/App",
            DictFolders(root),
            new JsonObject
            {
                ["net8.0"] = new JsonObject
                {
                    ["Fake.Package/1.0.0"] = Library("fake.package/1.0.0", "lib/net8.0/Fake.Package.dll"),
                },
            });

        return ConsumerConfig.Load(root);
    }

    static void WriteProject(string root) =>
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            """
            {"stacks": ["dotnet"], "stackConfig": {"dotnet": {
              "modules": "src/App",
              "webapi": "src/WebApi"}}}
            """);

    static void WriteAssetsFile(string root, string project, JsonNode packageFolders, JsonObject targets)
    {
        var projectFolder = Path.Combine(root, SlashPath(project));
        Directory.CreateDirectory(projectFolder);
        var projectFile = Path.Combine(projectFolder, Path.GetFileName(projectFolder) + ".csproj");

        if (!File.Exists(projectFile))
        {
            File.WriteAllText(projectFile, "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
        }

        WriteAssetsAtFolder(Path.Combine(projectFolder, "obj"), packageFolders, targets);
    }

    static void WriteAssetsAtFolder(string folder, JsonNode packageFolders, JsonObject targets)
    {
        Directory.CreateDirectory(folder);
        var assets = new JsonObject
        {
            ["version"] = 3,
            ["packageFolders"] = packageFolders,
            ["targets"] = targets,
        };
        File.WriteAllText(Path.Combine(folder, "project.assets.json"), assets.ToJsonString());
    }
}
