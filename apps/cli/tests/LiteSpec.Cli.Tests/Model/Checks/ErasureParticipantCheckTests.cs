using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the erasure participant check: every domain module that erases tenant data takes part in the tenant-erasure process, at tier G.</summary>
public sealed class ErasureParticipantCheckTests
{
    /// <summary>An erasing module the tenant-erasure process does not list reports.</summary>
    /// <proves>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</proves>
    [Fact]
    public void UnlistedErasingModuleReports()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"),
            Module(temp.Path, "closure", """["module/lending", "module/finance"]""", "process"),
            ErasingAggregate(temp.Path, "lending", "loan"),
            ErasingAggregate(temp.Path, "finance", "fine"),
            TenantErasure(temp.Path, """["module/lending"]"""));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Module 'module/finance' erases tenant data and no tenant-erasure process lists it as a participant.", finding.Message);
        Assert.Equal("module/finance", finding.Subject);
    }

    /// <summary>Two erasing modules with no tenant-erasure process report both.</summary>
    /// <proves>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</proves>
    [Fact]
    public void NoProcessWithTwoErasingModulesReports()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"),
            ErasingAggregate(temp.Path, "lending", "loan"),
            ErasingAggregate(temp.Path, "finance", "fine"));

        var findings = Findings(model).OrderBy(found => found.Subject, StringComparer.Ordinal).ToList();
        Assert.Equal(2, findings.Count);
        Assert.Equal("module/finance", findings[0].Subject);
        Assert.Equal("Module 'module/finance' erases tenant data and the project holds no tenant-erasure process.", findings[0].Message);
        Assert.Equal("module/lending", findings[1].Subject);
    }

    /// <summary>One erasing module with no tenant-erasure process passes.</summary>
    /// <proves>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</proves>
    [Fact]
    public void SingleErasingModuleWithoutProcessPasses()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"),
            ErasingAggregate(temp.Path, "lending", "loan"),
            RetainedAggregate(temp.Path, "finance", "fine"));

        Assert.Empty(Findings(model));
    }

    /// <summary>Erasing modules the tenant-erasure process lists pass.</summary>
    /// <proves>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</proves>
    [Fact]
    public void ListedModulesPass()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"),
            Module(temp.Path, "closure", """["module/lending", "module/finance"]""", "process"),
            ErasingAggregate(temp.Path, "lending", "loan"),
            ErasingAggregate(temp.Path, "finance", "fine"),
            TenantErasure(temp.Path, """["module/lending", "module/finance"]"""));

        Assert.Empty(Findings(model));
    }

    /// <summary>A module that only retains data is no erasing module.</summary>
    /// <proves>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</proves>
    [Fact]
    public void RetainedModuleIsNotErasing()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"),
            RetainedAggregate(temp.Path, "finance", "fine"));

        Assert.Empty(Findings(model));
    }

    /// <summary>Two modules whose only erasing aggregates hold account data report nothing.</summary>
    /// <proves>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</proves>
    [Fact]
    public void AccountScopedErasingAggregatesReportNothing()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"),
            AccountErasingAggregate(temp.Path, "lending", "loan"),
            AccountErasingAggregate(temp.Path, "finance", "fine"));

        Assert.Empty(Findings(model));
    }

    /// <summary>A module with one tenant and one account erasing aggregate still needs a participant.</summary>
    /// <proves>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</proves>
    [Fact]
    public void TenantAndAccountErasingModuleStillNeedsParticipant()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"),
            Module(temp.Path, "closure", """["module/lending", "module/finance"]""", "process"),
            ErasingAggregate(temp.Path, "lending", "loan"),
            AccountErasingAggregate(temp.Path, "lending", "session"),
            RetainedAggregate(temp.Path, "finance", "fine"),
            TenantErasure(temp.Path, """["module/finance"]"""));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("G", finding.Tier);
        Assert.Equal("module/lending", finding.Subject);
    }

    /// <summary>An aggregate with no data scope still counts as tenant.</summary>
    /// <proves>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</proves>
    [Fact]
    public void AggregateWithoutDataScopeCountsAsTenant()
    {
        var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "lending", "[]"),
            Module(temp.Path, "finance", "[]"),
            Module(temp.Path, "closure", """["module/lending", "module/finance"]""", "process"),
            ErasingAggregate(temp.Path, "lending", "loan"),
            TenantErasingAggregate(temp.Path, "finance", "fine"),
            TenantErasure(temp.Path, """["module/finance"]"""));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("G", finding.Tier);
        Assert.Equal("module/lending", finding.Subject);
    }

    /// <summary>A module record of the name, with the dependencies and kind.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="name">The module name.</param>
    /// <param name="dependsOn">The dependsOn value as JSON.</param>
    /// <param name="kind">The module kind, or null for no kind.</param>
    /// <returns>The module record.</returns>
    static Record Module(string root, string name, string dependsOn, string? kind = null) =>
        TestModel.Record(
            "module",
            $"module/{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", name, "module.yaml"),
            "{\"dependsOn\": " + dependsOn + (kind is null ? "" : ", \"kind\": \"" + kind + "\"") + "}");

    /// <summary>An aggregate record with one personal data class that erases tenant data.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="name">The aggregate name.</param>
    /// <returns>The aggregate record.</returns>
    static Record ErasingAggregate(string root, string module, string name) =>
        TestModel.Record(
            "aggregate",
            $"aggregate/{module}.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", module, "aggregates", name + "s", "aggregate.yaml"),
            """{"dataClasses": [{"name": "Borrower identity", "classification": "personal", "onErasure": "erase"}]}""");

    /// <summary>An aggregate record with one internal data class the module retains.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="name">The aggregate name.</param>
    /// <returns>The aggregate record.</returns>
    static Record RetainedAggregate(string root, string module, string name) =>
        TestModel.Record(
            "aggregate",
            $"aggregate/{module}.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", module, "aggregates", name + "s", "aggregate.yaml"),
            """{"dataClasses": [{"name": "Ledger entry", "classification": "internal", "onErasure": "retain"}]}""");

    /// <summary>An aggregate record with one personal data class that erases account data.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="name">The aggregate name.</param>
    /// <returns>The aggregate record.</returns>
    static Record AccountErasingAggregate(string root, string module, string name) =>
        TestModel.Record(
            "aggregate",
            $"aggregate/{module}.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", module, "aggregates", name + "s", "aggregate.yaml"),
            """{"dataScope": "account", "dataClasses": [{"name": "Borrower identity", "classification": "personal", "onErasure": "erase"}]}""");

    /// <summary>An aggregate record with one personal data class that erases tenant data.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="name">The aggregate name.</param>
    /// <returns>The aggregate record.</returns>
    static Record TenantErasingAggregate(string root, string module, string name) =>
        TestModel.Record(
            "aggregate",
            $"aggregate/{module}.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", module, "aggregates", name + "s", "aggregate.yaml"),
            """{"dataScope": "tenant", "dataClasses": [{"name": "Borrower identity", "classification": "personal", "onErasure": "erase"}]}""");

    /// <summary>The tenant-erasure process record with the participants.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="participants">The participants value as JSON.</param>
    /// <returns>The process record.</returns>
    static Record TenantErasure(string root, string participants) =>
        TestModel.Record(
            "process",
            "process/closure.account-closure",
            Path.Combine(root, ".litespec", "behavior", "modules", "closure", "processes", "account-closure", "account-closure.yaml"),
            "{\"participants\": " + participants + ", \"erases\": \"tenant\"}");

    /// <summary>The erasure-participant findings of a model.</summary>
    /// <param name="model">The model under test.</param>
    /// <returns>The findings whose code is erasure-participant-missing.</returns>
    static List<Finding> Findings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(found => found.Code == "erasure-participant-missing").ToList();
}
