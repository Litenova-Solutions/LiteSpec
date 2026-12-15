using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the generated module wiring registers every generated service the records and the scanned code determine.</summary>
public sealed class ModuleWiringSyncTests
{
    /// <summary>The generated services registration writes every service, marked options validated on start, outbox harvest entry and refusal problem entry in sorted order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedServicesRegistersEveryEntryInOrder()
    {
        var refusals = new List<RefusalEntry>
        {
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "copies") { Status = 409 },
        };
        var uses = new List<ModuleWiringRenderer.WiredUseCase>
        {
            new("use-case/lending.borrow-copy", "command"),
        };
        var services = new ModuleWiringRenderer.GeneratedServices(
            [
                new ModuleWiringRenderer.ServiceRegistration(
                    "Library.Lending.Infrastructure.Persistence.Loans.ILoanFileStore",
                    "Library.Lending.Infrastructure.Persistence.Loans.LoanFileAdapter",
                    "Singleton"),
                new ModuleWiringRenderer.ServiceRegistration(
                    "Library.Lending.Domain.Loans.ILoanRepository",
                    "Library.Lending.Infrastructure.Persistence.Loans.MartenLoanRepository",
                    "Scoped"),
                new ModuleWiringRenderer.ServiceRegistration(
                    "Library.Lending.Domain.Loans.LoanPolicy",
                    "Library.Lending.Domain.Loans.LoanPolicy",
                    "Transient"),
            ],
            [
                new ModuleWiringRenderer.OptionsRegistration("Library.Lending.Reporting.ReportingOptions", null),
                new ModuleWiringRenderer.OptionsRegistration("Library.Lending.LendingOptions", "lending"),
            ],
            [
                new ModuleWiringRenderer.OutboxHarvestEntry("Library.Lending.Domain.Loans.Loan"),
                new ModuleWiringRenderer.OutboxHarvestEntry("Library.Lending.Domain.Copies.Copy"),
            ],
            [
                new ModuleWiringRenderer.RefusalProblemEntry("lending.copy-not-available", 409, "The copy is on loan.", "lending"),
            ]);

        var text = ModuleWiringRenderer.RenderDotnet("lending", refusals, uses, "Library.Lending", services);

        Assert.Contains("public static IServiceCollection AddLendingGeneratedServices(this IServiceCollection services)", text);
        Assert.Contains(
            "services.AddScoped<Library.Lending.Domain.Loans.ILoanRepository, Library.Lending.Infrastructure.Persistence.Loans.MartenLoanRepository>();",
            text);
        Assert.Contains(
            "services.AddSingleton<Library.Lending.Infrastructure.Persistence.Loans.ILoanFileStore, Library.Lending.Infrastructure.Persistence.Loans.LoanFileAdapter>();",
            text);
        Assert.Contains(
            "services.AddTransient<Library.Lending.Domain.Loans.LoanPolicy, Library.Lending.Domain.Loans.LoanPolicy>();",
            text);
        Assert.Contains(
            "services.AddOptions<Library.Lending.LendingOptions>().BindConfiguration(\"lending\").ValidateOnStart();",
            text);
        Assert.Contains(
            "services.AddOptions<Library.Lending.Reporting.ReportingOptions>().BindConfiguration(\"reporting\").ValidateOnStart();",
            text);
        Assert.Contains("new OutboxHarvestEntry(\"Library.Lending.Domain.Copies.Copy\"),", text);
        Assert.Contains("new RefusalProblemEntry(\"lending.copy-not-available\", 409, \"The copy is on loan.\", \"lending\"),", text);
        Assert.Contains("AddLendingMessageContracts(services);", text);
        Assert.True(
            text.IndexOf("ILoanRepository", StringComparison.Ordinal)
                < text.IndexOf("ILoanFileStore", StringComparison.Ordinal),
            "Services order by interface name.");
        Assert.True(
            text.IndexOf("Domain.Copies.Copy", StringComparison.Ordinal)
                < text.IndexOf("Domain.Loans.Loan\"", StringComparison.Ordinal),
            "Harvest entries order by aggregate name.");
    }

    /// <summary>An unknown lifetime registers scoped, so a mistyped lifetime never drops a registration.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnknownLifetimeRegistersScoped()
    {
        var services = new ModuleWiringRenderer.GeneratedServices(
            [new ModuleWiringRenderer.ServiceRegistration("ILoanRepository", "MartenLoanRepository", "PerRequest")],
            [],
            [],
            []);

        var text = ModuleWiringRenderer.RenderDotnet("lending", [], [], "Library.Lending", services);

        Assert.Contains("services.AddScoped<ILoanRepository, MartenLoanRepository>();", text);
    }

    /// <summary>The four-argument render emits the generated services method holding the refusal problem entries whose refusal records state a status.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void FourArgumentRenderCarriesStatedRefusalStatuses()
    {
        var refusals = new List<RefusalEntry>
        {
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "copies") { Status = 409 },
            new("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"),
        };

        var text = ModuleWiringRenderer.RenderDotnet("lending", refusals, [], "Library.Lending");

        Assert.Contains("public static IServiceCollection AddLendingGeneratedServices(this IServiceCollection services)", text);
        Assert.Contains("new RefusalProblemEntry(\"lending.copy-not-available\", 409, \"The copy is on loan.\", \"lending\"),", text);
        Assert.DoesNotContain("lending.loan-not-active\", 0", text);
        Assert.DoesNotContain("services.AddScoped<", text);
    }

    /// <summary>With no refusal stating a status and no scanned service, the generated services registration still renders and registers only the message contracts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyGeneratedServicesStillRendersRegistration()
    {
        var text = ModuleWiringRenderer.RenderDotnet("lending", [], [], "Library.Lending");

        Assert.Contains("public static IServiceCollection AddLendingGeneratedServices(this IServiceCollection services)", text);
        Assert.Contains("ArgumentNullException.ThrowIfNull(services);", text);
        Assert.Contains("AddLendingMessageContracts(services);", text);
        Assert.DoesNotContain("new RefusalProblemEntry(", text);
        Assert.DoesNotContain("new OutboxHarvestEntry(", text);
        Assert.DoesNotContain("ValidateOnStart", text);
    }
}
