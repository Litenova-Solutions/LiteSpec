using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the refusals block the consumer configuration reads, including the configured not-found code.</summary>
public sealed class ConsumerConfigRefusalsTests
{
    /// <summary>The configured refusals.notFound code is parsed.</summary>
    /// <proves>litespec/core/model#declare-size-and-stacks</proves>
    [Fact]
    public void NotFoundCodeIsParsed()
    {
        using var temp = TestCli.Temp("checks");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """{"refusals": {"notFound": "request.not-found"}}""");

        var config = ConsumerConfig.Load(temp.Path);

        Assert.Equal("request.not-found", config.RefusalsNotFound);
    }

    /// <summary>No refusals.notFound code leaves the configured code null.</summary>
    /// <proves>litespec/core/model#declare-size-and-stacks</proves>
    [Fact]
    public void MissingNotFoundCodeStaysNull()
    {
        using var temp = TestCli.Temp("checks");

        var config = ConsumerConfig.Load(temp.Path);

        Assert.Null(config.RefusalsNotFound);
    }

    /// <summary>The tenantFilterMode option on query-handlers sync targets is parsed cleanly.</summary>
    /// <proves>litespec/core/scope#write-every-hand-written-litespec-file-in-yaml</proves>
    [Fact]
    public void TenantFilterModeOnQueryHandlersSyncTargetIsParsed()
    {
        using var temp = TestCli.Temp("checks");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: query-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              tenantFilterMode: ambient-context
            """);

        var config = ConsumerConfig.Load(temp.Path);

        var target = Assert.Single(config.Sync);
        Assert.Equal("ambient-context", target.TenantFilterMode);
    }
}
