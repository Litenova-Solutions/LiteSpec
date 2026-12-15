using LiteSpec.Cli.Verify.Production;

namespace LiteSpec.Cli.Tests.Verify.Production;

/// <summary>Proves the production smoke readiness body: stub adapters, disabled capabilities against optional external systems, and migrate and up failures before probing.</summary>
public sealed class ProductionSmokeReadinessTests
{
    /// <summary>Each stub adapter in the readiness body exits 1 with its own stub-adapter-shown finding.</summary>
    [Fact]
    public void StubAdaptersEachReportStubActive()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        using var server = TestSmokeServer.Start(request => (200, """{"stubAdapters":["mail","queue"]}"""));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, paths: []);
        var fake = new FakeProductionProcessRunner();

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(1, status);
        Assert.Equal(2, ProductionSmokeCommandTests.CountOccurrences(stdout, "[stub-adapter-shown]"));
        Assert.Contains("mail", stdout, StringComparison.Ordinal);
        Assert.Contains("queue", stdout, StringComparison.Ordinal);
    }

    /// <summary>An empty stub adapter list reports nothing.</summary>
    [Fact]
    public void EmptyStubAdaptersReportNothing()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        using var server = TestSmokeServer.Start(request => (200, """{"stubAdapters":[]}"""));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, paths: []);
        var fake = new FakeProductionProcessRunner();

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(0, status);
        Assert.DoesNotContain("[stub-adapter-shown]", stdout, StringComparison.Ordinal);
    }

    /// <summary>Disabled capabilities matching optional external systems pass the readiness check.</summary>
    [Fact]
    public void OptionalExternalSystemAllowsMatchingDisabledCapability()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        ProductionSmokeCommandTests.WriteExternalSystem(consumer.Path, "mail-relay", optional: true);
        using var server = TestSmokeServer.Start(request => (200, """{"disabledCapabilities":["mail-relay"]}"""));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, paths: []);
        var fake = new FakeProductionProcessRunner();

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(0, status);
        Assert.DoesNotContain("[production-readiness-failed]", stdout, StringComparison.Ordinal);
    }

    /// <summary>Disabled capabilities matching optional external systems also accept PascalCase capability names.</summary>
    [Fact]
    public void OptionalExternalSystemAllowsNormalizedDisabledCapabilityName()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        ProductionSmokeCommandTests.WriteExternalSystem(consumer.Path, "mail-relay", optional: true);
        using var server = TestSmokeServer.Start(request => (200, """{"disabledCapabilities":["MailRelay"]}"""));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, paths: []);
        var fake = new FakeProductionProcessRunner();

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(0, status);
        Assert.DoesNotContain("[production-readiness-failed]", stdout, StringComparison.Ordinal);
    }

    /// <summary>A disabled capability not mapped to an optional external system fails with production-readiness-failed.</summary>
    [Fact]
    public void NonOptionalDisabledCapabilityReportsReadinessFailed()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        ProductionSmokeCommandTests.WriteExternalSystem(consumer.Path, "mail-relay", optional: true);
        ProductionSmokeCommandTests.WriteExternalSystem(consumer.Path, "payout-bank", optional: false);
        using var server = TestSmokeServer.Start(request => (200, """{"disabledCapabilities":["mail-relay","payout-bank"]}"""));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, paths: []);
        var fake = new FakeProductionProcessRunner();

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(1, status);
        Assert.Equal(1, ProductionSmokeCommandTests.CountOccurrences(stdout, "[production-readiness-failed]"));
        Assert.Contains("payout-bank", stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("mail-relay", stdout, StringComparison.Ordinal);
    }

    /// <summary>A stub adapter still fails with stub-adapter-shown even when the external system is optional.</summary>
    [Fact]
    public void StubAdapterStillFailsWhenExternalSystemIsOptional()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        ProductionSmokeCommandTests.WriteExternalSystem(consumer.Path, "mail-relay", optional: true);
        using var server = TestSmokeServer.Start(request => (200, """{"disabledCapabilities":["mail-relay"],"stubAdapters":["mail-relay"]}"""));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, paths: []);
        var fake = new FakeProductionProcessRunner();

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(1, status);
        Assert.Contains("[stub-adapter-shown]", stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("[production-readiness-failed]", stdout, StringComparison.Ordinal);
    }

    /// <summary>A readiness body that is not JSON reports production-readiness-failed.</summary>
    [Fact]
    public void NonJsonHealthBodyReportsReadinessFailed()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        using var server = TestSmokeServer.Start(request => (200, "ok"));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, paths: []);
        var fake = new FakeProductionProcessRunner();

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(1, status);
        Assert.Contains("[production-readiness-failed]", stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("[stub-adapter-shown]", stdout, StringComparison.Ordinal);
    }

    /// <summary>The migrate command runs between up and down.</summary>
    [Fact]
    public void MigrateRunsBetweenUpAndDown()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        using var server = TestSmokeServer.Start(request => (200, "{}"));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, migrate: "docker compose -f deploy/compose.yaml run --rm migrate");
        var fake = new FakeProductionProcessRunner();

        var (status, _, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(0, status);
        Assert.Equal(
            new[]
            {
                "docker compose -f deploy/compose.yaml --env-file .env.example up -d --build",
                "docker compose -f deploy/compose.yaml run --rm migrate",
                "docker compose -f deploy/compose.yaml --env-file .env.example down -v",
            },
            fake.Commands);
    }

    /// <summary>A failing migrate exits 1 with production-readiness-failed, never probes the host, and still runs down.</summary>
    [Fact]
    public void FailedMigrateReportsProductionUnhealthyWithoutProbing()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        using var server = TestSmokeServer.Start(request => (200, "{}"));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl, migrate: "docker compose -f deploy/compose.yaml run --rm migrate");
        var fake = new FakeProductionProcessRunner
        {
            Handler = line => line.Contains("run --rm migrate", StringComparison.Ordinal)
                ? new ProductionProcessResult(1, "the database is down")
                : new ProductionProcessResult(0, string.Empty),
        };

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(1, status);
        Assert.Contains("[production-readiness-failed]", stdout, StringComparison.Ordinal);
        Assert.Equal(0, server.Hits);
        Assert.Equal(3, fake.Commands.Count);
        Assert.EndsWith("down -v", fake.Commands[2], StringComparison.Ordinal);
    }

    /// <summary>A failing up exits 1 with production-readiness-failed, never probes the host, and still runs down.</summary>
    [Fact]
    public void FailedUpReportsProductionUnhealthyWithoutProbing()
    {
        using var consumer = ProductionSmokeCommandTests.CreateConsumer();
        using var server = TestSmokeServer.Start(request => (200, "{}"));
        ProductionSmokeCommandTests.WriteProductionBlock(consumer.Path, server.BaseUrl);
        var fake = new FakeProductionProcessRunner
        {
            Handler = line => line.Contains("up -d --build", StringComparison.Ordinal)
                ? new ProductionProcessResult(1, "the daemon is down")
                : new ProductionProcessResult(0, string.Empty),
        };

        var (status, stdout, _) = ProductionSmokeCommandTests.RunSmoke(consumer.Path, fake, ["--root", consumer.Path], TimeSpan.FromSeconds(5), ProductionSmokeCommandTests.Poll, TimeSpan.FromSeconds(2));

        Assert.Equal(1, status);
        Assert.Contains("[production-readiness-failed]", stdout, StringComparison.Ordinal);
        Assert.Equal(0, server.Hits);
        Assert.Equal(2, fake.Commands.Count);
        Assert.EndsWith("down -v", fake.Commands[1], StringComparison.Ordinal);
    }
}
