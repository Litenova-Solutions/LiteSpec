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

    /// <summary>A fresh dotnet-svelte starter holds no sample literal in its rendered Platform code, in any casing.</summary>
    /// <proves>litespec/core/authoring#use-one-term-for-one-concept</proves>
    [Fact(DisplayName = "rendered starter Platform code holds no sample literal")]
    public void RenderedStarterPlatformCodeHoldsNoSampleLiteral()
    {
        using var consumer = TestCli.Temp("starter-platform-sample");

        var init = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = TestCli.Repository });
        Assert.True(init.Status == 0, init.Output);

        var platformRoot = PlatformRoot(consumer.Path);
        Assert.Empty(SampleLiteralOffenders(platformRoot));

        var planted = Path.Combine(platformRoot, "Planted.cs");
        File.WriteAllText(planted, "public sealed class SampleThing\n{\n    public const string Schema = \"sample\";\n}\n");
        Assert.NotEmpty(SampleLiteralOffenders(platformRoot));
    }

    /// <summary>A fresh dotnet-svelte starter registers the OpenAPI schema and document transformers in its Platform composition.</summary>
    /// <proves>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</proves>
    [Fact(DisplayName = "rendered starter Platform registers the OpenAPI schema transformers")]
    public void RenderedStarterPlatformRegistersOpenApiSchemaTransformers()
    {
        using var consumer = TestCli.Temp("starter-platform-openapi");

        var init = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses", "--bootstrap"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = TestCli.Repository });
        Assert.True(init.Status == 0, init.Output);

        var platformRoot = PlatformRoot(consumer.Path);
        var composition = File.ReadAllText(Path.Combine(platformRoot, "Modules", "PlatformComposition.cs"));
        Assert.Contains("AddSchemaTransformer<ClosedSetSchemaTransformer>()", composition);
        Assert.Contains("AddSchemaTransformer<TypedIdSchemaTransformer>()", composition);
        Assert.Contains("AddSchemaTransformer<NumberSchemaTransformer>()", composition);
        Assert.Contains("AddSchemaTransformer<MoneySchemaTransformer>()", composition);
        Assert.Contains("AddSchemaTransformer<ProblemDetailsSchemaTransformer>()", composition);
        Assert.Contains("AddSchemaTransformer<DecimalSchemaTransformer>()", composition);
        Assert.Contains("AddDocumentTransformer<PublishedCodesDocumentTransformer>()", composition);
        Assert.Contains("AddOperationTransformer<UseCaseOperationTransformer>()", composition);
        var webComposition = Directory.EnumerateFiles(consumer.Path, "WebApiComposition.cs", SearchOption.AllDirectories).Single();
        Assert.Contains("RequiredBodyMembers.Configure", File.ReadAllText(webComposition));

        foreach (var name in new[] { "ClosedSetSchemaTransformer", "TypedIdSchemaTransformer", "NumberSchemaTransformer", "MoneySchemaTransformer", "ProblemDetailsSchemaTransformer", "DecimalSchemaTransformer", "PublishedCodesDocumentTransformer" })
        {
            var file = Path.Combine(platformRoot, "Http", "OpenApi", name + ".cs");
            Assert.True(File.Exists(file), file);
            Assert.Contains("class " + name, File.ReadAllText(file));
        }
    }

    /// <summary>Finds the rendered Platform project folder under the api sources of one starter.</summary>
    /// <param name="root">The starter root.</param>
    /// <returns>The Platform folder.</returns>
    private static string PlatformRoot(string root) =>
        Directory.EnumerateDirectories(Path.Combine(root, "apps", "api", "src"))
            .Single(directory => Path.GetFileName(directory).EndsWith(".Platform", StringComparison.Ordinal));

    /// <summary>Lists the rendered Platform files that hold a sample literal in any casing.</summary>
    /// <param name="platformRoot">The Platform folder.</param>
    /// <returns>The offending files, relative to the Platform folder.</returns>
    private static string[] SampleLiteralOffenders(string platformRoot) =>
        Directory.EnumerateFiles(platformRoot, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            .Where(file => File.ReadAllText(file).Contains("sample", StringComparison.OrdinalIgnoreCase))
            .Select(file => Path.GetRelativePath(platformRoot, file))
            .ToArray();
}
