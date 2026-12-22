using System.Diagnostics;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Behavior;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Factory;

/// <summary>
///     Proves the factory enforcement end to end: each new analyzer and CLI check catches a
///     deliberate violation planted in a real consumer folder, across Domain, Application,
///     WebApi, Infrastructure, Frontend and Proof, so no claimed layer stays unchecked.
/// </summary>
public sealed class FactoryEnforcementMetaTests
{
    const string LoansAggregatePath = ".litespec/behavior/modules/lending/aggregates/loans/aggregate.yaml";
    const string CopiesAggregatePath = ".litespec/behavior/modules/lending/aggregates/copies/aggregate.yaml";
    const string BorrowCopyPath = ".litespec/behavior/modules/lending/aggregates/loans/use-cases/borrow-copy/borrow-copy.yaml";
    const string BorrowCopyHandlerPath = "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs";
    const string BorrowCopyEndpointPath = "apps/api/src/Modules/Library.Lending/WebApi/Loans/BorrowCopy/BorrowCopyEndpoint.generated.cs";
    const string LoanBorrowedEventPath = "apps/api/src/Modules/Library.Lending/Domain/Loans/Events/LoanBorrowedDomainEvent.generated.cs";
    const string LoanGeneratedPath = "apps/api/src/Modules/Library.Lending/Domain/Loans/Loan.generated.cs";
    const string LendingModulePath = "apps/api/src/Modules/Library.Lending/LendingModule.cs";
    const string LendingModuleWiringPath = "apps/api/src/Modules/Library.Lending/Application/Startup/LendingModuleWiring.generated.cs";
    const string OutboxWiringPath = "apps/api/src/Modules/Library.Lending/Infrastructure/Messaging/LendingOutboxWiring.generated.cs";

    /// <summary>The output of building one scratch project that plants every new analyzer violation.</summary>
    static readonly Lazy<string> ScratchBuildOutput = new(BuildScratchProject);

    /// <summary>A transport request type omitting a declared input reports transport-field-drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void TransportRequestOmittingDeclaredInputReportsFieldDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/WebApi/Loans/ExtendLoan/ExtendLoanRequest.cs",
            "namespace Library.Lending.WebApi.Loans.ExtendLoan;\n\npublic sealed record ExtendLoanRequest(string Reason);\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "transport-field-drift");
    }

    /// <summary>A paged query string without bounded paging inputs reports paging-envelope-missing.</summary>
    /// <proves>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</proves>
    [Fact]
    public void PagedQueryStringWithoutBoundedInputsReportsEnvelopeMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/WebApi/Loans/ListLoans/ListLoansQueryString.cs",
            "namespace Library.Lending.WebApi.Loans.ListLoans;\n\npublic sealed record ListLoansQueryString(System.Guid ReaderId);\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "paging-envelope-missing");
    }

    /// <summary>A module catalog omitting a declared refusal reports refusal-status-drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void CatalogOmittingDeclaredRefusalReportsStatusDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/WebApi/Loans/BorrowCopy/RefusalProblems.cs",
            "namespace Library.Lending.WebApi.Loans.BorrowCopy;\n\npublic static class RefusalProblems\n{\n    public static void ContributeRefusalProblems()\n    {\n    }\n}\n");
        ReplaceInFile(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Application/Startup/LendingRefusalWiring.generated.cs",
            "        catalog.Replace(LendingRefusalCodes.CopyNotAvailable, 409, \"The copy is on loan or on hold for another reader.\", \"lending\");\n",
            string.Empty);

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "refusal-status-drift");
    }

    /// <summary>A second endpoint mapping the same method and route reports route-duplicate.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void DuplicateRouteMappingReportsRouteDuplicate()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/WebApi/Loans/ReturnCopy/DuplicateBorrowCopyEndpoint.cs",
            "namespace Library.Lending.WebApi.Loans.ReturnCopy;\n\n/// <implements>use-case/lending.borrow-copy</implements>\npublic static class DuplicateBorrowCopyEndpoint\n{\n    public static void Map(WebApplication app)\n    {\n        app.MapPost(\"/api/lending/borrow-copy\", Handle).WithName(\"BorrowCopyDuplicate\");\n    }\n\n    private static void Handle()\n    {\n    }\n}\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "route-duplicate");
    }

    /// <summary>An endpoint WithName in camelCase rather than the use case PascalCase reports operation-use-case-drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void CamelCaseOperationNameReportsOperationDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceInFile(
            temp.Path,
            BorrowCopyEndpointPath,
            ".WithName(\"BorrowCopy\")",
            ".WithName(\"borrowCopy\")");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "operation-use-case-drift");
    }

    /// <summary>An unregistered read-model reader class reports di-registration-missing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void UnregisteredReaderClassReportsDiRegistrationMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/ShelfBookReadModelReader.cs",
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;\n\npublic sealed class ShelfBookReadModelReader\n{\n}\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "di-registration-missing");
    }

    /// <summary>A marked options class registered without ValidateOnStart reports options-validation-missing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-composition-in-hosts</proves>
    [Fact]
    public void OptionsRegisteredWithoutValidationReportsValidationMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(
            temp.Path,
            ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml",
            SettingsCheckSupport.SettingJson("setting/lending.max-renewals", "Max renewals", "operator", "Lending:MaxRenewals"));
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/LendingOptions.cs",
            SettingsCheckSupport.OptionsClass("setting/lending.max-renewals", "Lending:MaxRenewals", "MaxRenewals"));
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/LendingRegistration.cs",
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;\n\npublic static class LendingRegistration\n{\n    public static void Register(ServiceRegistry services)\n    {\n        services.AddOptions<LendingOptions>();\n    }\n}\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "options-validation-missing");
    }

    /// <summary>An aggregate declaring a part no Domain type implements reports aggregate-part-drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact]
    public void DeclaredPartWithoutTypeReportsPartDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteGeneratedLoanRoot(temp.Path);
        AppendTo(temp.Path, LoansAggregatePath, "\nparts:\n- name: borrower\n  identity: false\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "aggregate-part-drift");
    }

    /// <summary>A marked domain event carrying a property no declared field names reports domain-event-field-drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact]
    public void UndeclaredEventPropertyReportsFieldDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        File.Delete(Path.Combine(temp.Path, LoanBorrowedEventPath.Replace('/', Path.DirectorySeparatorChar)));
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Domain/Loans/Events/LoanBorrowedDomainEvent.cs",
            "namespace Library.Lending.Domain.Loans.Events;\n\n/// <implements>domain-event/loan.loan-borrowed</implements>\npublic sealed record LoanBorrowedDomainEvent(Guid LoanId, Guid CopyId, Guid ReaderId, DateOnly DueDate, string ShelfMark) : IDomainEvent;\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "domain-event-field-drift");
    }

    /// <summary>A declared transition no root method implements reports aggregate-transition-drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void UnimplementedTransitionReportsTransitionDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Domain/Loans/Loan.cs",
            "using Library.Lending.Domain.Loans.Events;\n\nnamespace Library.Lending.Domain.Loans;\n\n/// <implements>aggregate/lending.loan</implements>\npublic sealed class Loan : AggregateRoot<Guid>\n{\n    public Guid Id { get; init; }\n\n    public object State { get; private set; } = new object();\n\n    /// <implements>use-case/lending.borrow-copy</implements>\n    public void Borrow()\n    {\n        State = new LoanActiveState();\n        RaiseDomainEvent(new LoanBorrowedDomainEvent(Id, Guid.Empty, Guid.Empty, new DateOnly(2026, 1, 1)));\n    }\n\n    /// <implements>use-case/lending.extend-loan</implements>\n    public void Extend()\n    {\n        RaiseDomainEvent(new LoanExtendedDomainEvent(Id, new DateOnly(2026, 2, 1)));\n    }\n\n    /// <implements>use-case/lending.return-copy</implements>\n    public void Return()\n    {\n        State = new LoanReturnedState();\n        RaiseDomainEvent(new LoanReturnedDomainEvent(Id, DateTimeOffset.UtcNow));\n    }\n\n    public void MarkOverdue()\n    {\n        State = new LoanOverdueState();\n    }\n}\n");
        DeleteGeneratedLoanRoot(temp.Path);
        AppendTo(temp.Path, LoansAggregatePath, "- from: Returned\n  to: Active\n  event: domain-event/loan.loan-returned\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "aggregate-transition-drift");
    }

    /// <summary>A rule-table row key no variant-set code carries reports rule-table-code-drift.</summary>
    /// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
    [Fact]
    public void RowKeyWithoutCodeReportsRuleTableDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Rulebooks/Library.Lending.Standard/FeeRows.cs",
            "namespace Library.Lending.Standard;\n\npublic static class FeeRows\n{\n    public const string Standard = \"standard\";\n}\n");
        TestRecords.Write(
            temp.Path,
            ".litespec/behavior/modules/lending/rule-tables/standard-fees/standard-fees.yaml",
            """
            {
              "type": "rule-table",
              "id": "rule-table/lending.standard-fees",
              "title": "Standard fees",
              "summary": "The standard shelf fees.",
              "rows": [
                { "variant": "standard", "key": "shelf-fee", "value": 99 }
              ]
            }
            """);

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "rule-table-code-drift");
    }

    /// <summary>A notification sent through a port of another external system reports notification-via-drift.</summary>
    /// <proves>litespec/core/edges#describe-every-notification-with-audience-channel-and-consent</proves>
    [Fact]
    public void SendingThroughForeignPortReportsNotificationViaDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(
            temp.Path,
            ".litespec/behavior/modules/lending/notifications/loan-due.yaml",
            SettingsCheckSupport.NotificationJson("notification/lending.loan-due", "Loan due", "loan-due", "loanId"));
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Ports/Mail/IMailPort.cs",
            "namespace Library.Lending.Ports.Mail;\n\n/// <implements>external-system/lending.mail-gateway</implements>\npublic interface IMailPort\n{\n    void SendLoanDue(System.Guid loanId);\n}\n");
        Write(
            temp.Path,
            BorrowCopyHandlerPath,
            "using Library.Lending.Domain.Loans;\nusing Library.Lending.Domain.Loans.Exceptions;\nusing Library.Lending.Ports.Mail;\n\nnamespace Library.Lending.Application.UseCases.Loans.BorrowCopy;\n\n/// <implements>use-case/lending.borrow-copy</implements>\npublic sealed class BorrowCopyCommandHandler(IMailPort mailPort) : ICommandHandler<BorrowCopyCommand>\n{\n    // A dotted literal outside a Code member declares no refusal code.\n    private const string AuditAction = \"lending.borrow-copy\";\n\n    public Task Handle(BorrowCopyCommand command)\n    {\n        if (command.CopyId == Guid.Empty)\n            throw new LoanCopyNotAvailableDomainException();\n        mailPort.SendLoanDue(command.CopyId);\n        var loan = new Loan();\n        loan.Borrow();\n        return Task.CompletedTask;\n    }\n}\n");
        AppendTo(temp.Path, BorrowCopyPath, "\nsends:\n- notification/lending.loan-due\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "notification-via-drift");
    }

    /// <summary>A runbook omitting its verification and recovery sections reports runbook-section-missing.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void RunbookOmittingSectionsReportsSectionMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(
            temp.Path,
            ".litespec/implementation/runbooks/slow-listings/slow-listings.yaml",
            """
            {
              "type": "runbook",
              "id": "runbook/slow-listings",
              "title": "Slow Listings",
              "trigger": "The listing-latency-high alert fires.",
              "procedure": "Check the index lag. Warm the index."
            }
            """);

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "runbook-section-missing");
    }

    /// <summary>A success probe asserting only its HTTP status while the use case declares output fields reports probe-assertion-vague.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void StatusOnlyProbeOnFieldedUseCaseReportsVagueAssertion()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(
            temp.Path,
            ".litespec/behavior/modules/lending/aggregates/loans/list-loans-probe-scenario.yaml",
            """
            {
              "type": "scenario",
              "id": "scenario/list-loans.listed-loans",
              "title": "Listed loans",
              "given": "A reader holds loans.",
              "when": "The reader lists loans.",
              "result": "result/list-loans.listed",
              "then": "The loans are listed.",
              "probe": {
                "request": { "method": "GET", "path": "/api/lending/loans" },
                "expect": { "status": 200 }
              }
            }
            """);

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "probe-assertion-vague");
    }

    /// <summary>A frontend tsconfig omitting the required strict flags reports tsconfig-strictness-drift.</summary>
    /// <proves>litespec/packs/svelte/structure#apply-strict-typescript-flags</proves>
    [Fact]
    public void LaxTsconfigReportsStrictnessDrift()
    {
        using var temp = ModelFixture.Prepare("large");
        Write(temp.Path, "apps/catalog/tsconfig.json", "{\"compilerOptions\":{\"strict\":false}}\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "tsconfig-strictness-drift");
    }

    /// <summary>A route loader prefetch with no rejection handler reports prefetch-uncaught.</summary>
    /// <proves>litespec/packs/svelte/data#prefetch-route-data-without-failing-the-load</proves>
    [Fact]
    public void UncaughtPrefetchReportsPrefetchUncaught()
    {
        using var temp = ModelFixture.Prepare("large");
        ReplaceInFile(
            temp.Path,
            "apps/catalog/src/routes/loans/[loan]/+page.ts",
            ".catch(noop)",
            string.Empty);

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "prefetch-uncaught");
    }

    /// <summary>A generated command contract listing a query no command slice invalidates reports cache-invalidation-missing.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact]
    public void UninvalidatedQueryReportsCacheInvalidationMissing()
    {
        using var temp = ModelFixture.Prepare("large");
        Write(
            temp.Path,
            "packages/api/src/litespec/use-case-hooks.generated.ts",
            "export const borrowCopyContract = { id: \"use-case/lending.borrow-copy\", kind: \"command\", invalidates: [\"use-case/lending.list-loans\"] };\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "cache-invalidation-missing");
    }

    /// <summary>A web-reached use case declaring no HTTP method and route reports http-contract-missing.</summary>
    /// <proves>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</proves>
    [Fact]
    public void WebUseCaseWithoutHttpContractReportsContractMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceInFile(temp.Path, BorrowCopyPath, "  route: /api/lending/borrow-copy\n", string.Empty);

        var findings = DirectFindings(temp.Path, HttpContractChecks.Run);

        AssertCode(findings, "http-contract-missing");
    }

    /// <summary>A route placeholder naming no declared id input reports http-route-param-drift.</summary>
    /// <proves>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</proves>
    [Fact]
    public void RoutePlaceholderWithoutIdInputReportsParamDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        ReplaceInFile(temp.Path, BorrowCopyPath, "/api/lending/borrow-copy", "/api/lending/loans/{loanId}");

        var findings = DirectFindings(temp.Path, HttpContractChecks.Run);

        AssertCode(findings, "http-route-param-drift");
    }

    /// <summary>A feature-flag setting past its expiry date with no waiver reports setting-flag-expired.</summary>
    /// <proves>litespec/core/scopes#set-a-rule-aside-only-through-a-recorded-waiver</proves>
    [Fact]
    public void ExpiredFeatureFlagReportsFlagExpired()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(
            temp.Path,
            ".litespec/behavior/modules/lending/settings/retire-copy-flag/retire-copy-flag.yaml",
            """
            {
              "type": "setting",
              "id": "setting/lending.retire-copy-flag",
              "title": "Retire copy flag",
              "value": { "type": "boolean", "default": false },
              "setBy": "operator",
              "configurationPath": "Lending:RetireCopy",
              "rollout": { "kind": "feature-flag", "expiresOn": "2020-01-01", "owner": "Lending owner" },
              "fulfills": ["requirement/borrowing.max-active-loans"]
            }
            """);

        var findings = DirectFindings(temp.Path, SettingFlagChecks.Run);

        AssertCode(findings, "setting-flag-expired");
    }

    /// <summary>A declared unique index with no store configuration reports uniqueness-index-missing.</summary>
    /// <proves>litespec/core/backend-persistence#enforce-uniqueness-in-the-store</proves>
    [Fact]
    public void DeclaredIndexWithoutConfigurationReportsIndexMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTo(
            temp.Path,
            CopiesAggregatePath,
            "\nindexes:\n- name: copy-barcode\n  unique: true\n  fields:\n  - barcode\n  refusal: refusal/lending.copy-barcode-duplicate\n");

        var findings = DirectFindings(temp.Path, PersistenceMappingChecks.Run);

        AssertCode(findings, "uniqueness-index-missing");
    }

    /// <summary>A configured unique index with no conflict-map entry reports conflict-map-drift.</summary>
    /// <proves>litespec/core/backend-persistence#enforce-uniqueness-in-the-store</proves>
    [Fact]
    public void ConfiguredIndexWithoutConflictEntryReportsConflictDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Infrastructure/Persistence/Copies/CopyConfiguration.cs",
            "namespace Library.Lending.Infrastructure.Persistence.Copies;\n\ninternal sealed class CopyConfiguration\n{\n    internal void Configure(CopyModelBuilder builder)\n    {\n        builder.HasIndex(\"Barcode\").IsUnique();\n    }\n}\n");

        var findings = DirectFindings(temp.Path, PersistenceMappingChecks.Run);

        AssertCode(findings, "conflict-map-drift");
    }

    /// <summary>A migration dropping a table with no linked record or waiver reports migration-destructive-unwaived.</summary>
    /// <proves>litespec/core/backend-persistence#control-production-schema-changes</proves>
    [Fact]
    public void DestructiveMigrationWithoutLinkReportsMigrationUnwaived()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Infrastructure/Persistence/Migrations/AddShelfColumn.cs",
            "namespace Library.Lending.Infrastructure.Persistence.Migrations;\n\ninternal sealed class AddShelfColumn\n{\n    internal void Up(MigrationBuilder migrationBuilder)\n    {\n        migrationBuilder.DropTable(\"Loans\");\n    }\n}\n");

        var findings = DirectFindings(temp.Path, PersistenceMappingChecks.Run);

        AssertCode(findings, "migration-destructive-unwaived");
    }

    /// <summary>An event-raising aggregate with no harvesting registration reports outbox-harvest-missing.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void UnharvestedAggregateReportsHarvestMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteGeneratedLoanRoot(temp.Path);
        ReplaceInFile(
            temp.Path,
            LendingModuleWiringPath,
            "        new OutboxHarvestEntry(\"Loan\"),\n",
            string.Empty);
        ReplaceInFile(
            temp.Path,
            OutboxWiringPath,
            "        outbox.HarvestDomainEvents<Library.Lending.Domain.Loans.Loan>(\n            aggregate => aggregate.StagedDomainEvents.Select(domainEvent => (object)domainEvent),\n            aggregate => aggregate.DrainDomainEvents());\n",
            string.Empty);
        ReplaceInFile(
            temp.Path,
            OutboxWiringPath,
            "        outbox.IgnoreDomainEvent<LoanBorrowedDomainEvent>();\n",
            string.Empty);
        ReplaceInFile(
            temp.Path,
            OutboxWiringPath,
            "        outbox.IgnoreDomainEvent<LoanExtendedDomainEvent>();\n",
            string.Empty);
        ReplaceInFile(
            temp.Path,
            OutboxWiringPath,
            "        outbox.IgnoreDomainEvent<LoanReturnedDomainEvent>();\n",
            string.Empty);

        var findings = DirectFindings(temp.Path, PersistenceMappingChecks.Run);

        AssertCode(findings, "outbox-harvest-missing");
    }

    /// <summary>A typed identifier seated in Values rather than Identifiers reports code-placement-drift.</summary>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void TypedIdentifierInValuesReportsPlacementDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Domain/Loans/Values/LoanId.cs",
            "namespace Library.Lending.Domain.Loans.Values;\n\npublic readonly record struct LoanId(System.Guid Value) : ITypedId\n{\n}\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "code-placement-drift");
    }

    /// <summary>A marked handler seated in the flat Application folder rather than under UseCases reports code-placement-drift.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact]
    public void HandlerInFlatFolderReportsPlacementDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        var source = Path.Combine(temp.Path, BorrowCopyHandlerPath.Replace('/', Path.DirectorySeparatorChar));
        Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/BorrowCopyCommandHandler.cs", File.ReadAllText(source));

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "code-placement-drift");
    }

    /// <summary>A port interface named with a Port suffix inside its folder reports code-placement-drift.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact]
    public void SuffixedPortInterfaceReportsPlacementDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Ports/Shipper/IShipperPort.cs",
            "namespace Library.Lending.Ports.Shipper;\n\npublic interface IShipperPort\n{\n    void Send(string text);\n}\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "code-placement-drift");
    }

    /// <summary>A retired Persistence ReadModels folder reports code-placement-drift.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact]
    public void RetiredReadModelsFolderReportsPlacementDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Infrastructure/Persistence/ReadModels/Book.cs",
            "namespace Library.Lending.Infrastructure.Persistence.ReadModels;\n\npublic sealed class Book\n{\n}\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "code-placement-drift");
    }

    /// <summary>A retired lib/domain frontend folder reports code-placement-drift.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact]
    public void RetiredFrontendDomainFolderReportsPlacementDrift()
    {
        using var temp = ModelFixture.Prepare("large");
        Write(temp.Path, "apps/catalog/src/lib/domain/placeholder.ts", "export const retired = true;\n");

        var findings = FindingsOf(temp.Path);

        AssertCode(findings, "code-placement-drift");
    }

    /// <summary>A closed-set record without Code or factory and a module AggregateRoot redeclaration report LS1025 and LS1026.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    /// <proves>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</proves>
    [Fact]
    public void NewDomainAnalyzersReportPlantedViolations()
    {
        var output = ScratchBuildOutput.Value;

        Assert.DoesNotContain("error CS", output, StringComparison.Ordinal);
        AssertDiagnostic(output, "LS1025");
        AssertDiagnostic(output, "LS1026");
    }

    /// <summary>A validator holding a repository and a handler calling two acts report LS2064 and LS2065.</summary>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact]
    public void NewApplicationAnalyzersReportPlantedViolations()
    {
        var output = ScratchBuildOutput.Value;

        AssertDiagnostic(output, "LS2064");
        AssertDiagnostic(output, "LS2065");
    }

    /// <summary>Unversioned configurations, a self-committing handler, a raw HttpClient, an unguarded seed and an unclassified file report LS2066 to LS2069 and LS5015.</summary>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    /// <proves>litespec/core/backend-persistence#commit-each-command-pipeline-once</proves>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void NewInfrastructureAnalyzersReportPlantedViolations()
    {
        var output = ScratchBuildOutput.Value;

        AssertDiagnostic(output, "LS2066");
        AssertDiagnostic(output, "LS2067");
        AssertDiagnostic(output, "LS2068");
        AssertDiagnostic(output, "LS2069");
        AssertDiagnostic(output, "LS5015");
    }

    /// <summary>Builds the project model of the prepared fixture folder and returns every finding the model check reports.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>Every finding of the built model.</returns>
    static IReadOnlyList<Finding> FindingsOf(string root) =>
        Checker.Check(Build(root)).Findings;

    /// <summary>Runs one check the builder does not yet call over the built model and returns its findings beside the builder findings.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="run">The check to run over the built model.</param>
    /// <returns>The builder findings plus the findings the check adds.</returns>
    static List<Finding> DirectFindings(string root, Action<ProjectModel, List<Finding>> run)
    {
        var model = Build(root);
        var findings = new List<Finding>(model.Problems);
        run(model, findings);
        return findings;
    }

    /// <summary>Asserts one finding code appears among the findings.</summary>
    /// <param name="findings">The findings under test.</param>
    /// <param name="code">The finding code the planted violation must raise.</param>
    static void AssertCode(IEnumerable<Finding> findings, string code) =>
        Assert.Contains(findings, finding => finding.Code == code);

    /// <summary>Asserts one analyzer diagnostic identifier appears in build output.</summary>
    /// <param name="output">The build output text.</param>
    /// <param name="id">The diagnostic identifier the planted violation must raise.</param>
    static void AssertDiagnostic(string output, string id) =>
        Assert.Contains(id, output, StringComparison.Ordinal);

    /// <summary>Builds the project model of the prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The built project model.</returns>
    static ProjectModel Build(string root) =>
        ModelBuilder.Build(ConsumerConfig.Load(root));

    /// <summary>Writes one text file under the prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="relative">The file path under the root, with forward slashes.</param>
    /// <param name="text">The file text to write.</param>
    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>Deletes the sealed generated Loan root from the prepared fixture folder, leaving the hand-written Loan root as the sole declaration carrying the aggregate mark.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void DeleteGeneratedLoanRoot(string root) =>
        File.Delete(Path.Combine(root, LoanGeneratedPath.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>Appends text to one text file under the prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="relative">The file path under the root, with forward slashes.</param>
    /// <param name="text">The text to append.</param>
    static void AppendTo(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        File.AppendAllText(path, text);
    }

    /// <summary>Replaces every occurrence of one text in a file under the prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="relative">The file path under the root, with forward slashes.</param>
    /// <param name="find">The text to replace.</param>
    /// <param name="replace">The replacement text.</param>
    static void ReplaceInFile(string root, string relative, string find, string replace)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        File.WriteAllText(path, File.ReadAllText(path).Replace(find, replace, StringComparison.Ordinal));
    }

    /// <summary>Writes the planted analyzer violations into a scratch project, builds it in Release and returns the build output.</summary>
    /// <returns>The combined standard output and error text of the build.</returns>
    static string BuildScratchProject()
    {
        using var temp = TestCli.Temp("factory-analyzers");
        foreach (var (relative, text) in ScratchSources())
        {
            Write(temp.Path, relative, text);
        }

        var analyzerProject = Path.Combine(
            TestCli.Repository, "apps", "analyzers", "src", "LiteSpec.Analyzers", "LiteSpec.Analyzers.csproj");
        var modelProject = Path.Combine(
            TestCli.Repository, "apps", "model", "src", "LiteSpec.Model", "LiteSpec.Model.csproj");
        var modelRoslynProject = Path.Combine(
            TestCli.Repository, "apps", "model", "src", "LiteSpec.Model.Roslyn", "LiteSpec.Model.Roslyn.csproj");
        Write(
            temp.Path,
            "Claimwick.Spending.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
            + "  <PropertyGroup>\n"
            + "    <TargetFramework>net11.0</TargetFramework>\n"
            + "    <ImplicitUsings>disable</ImplicitUsings>\n"
            + "    <Nullable>disable</Nullable>\n"
            + "    <AssemblyName>Claimwick.Spending</AssemblyName>\n"
            + "    <RootNamespace>Claimwick.Spending</RootNamespace>\n"
            + "    <LiteSpecImplementation>litespec</LiteSpecImplementation>\n"
            + "    <LiteSpecProof>litespec</LiteSpecProof>\n"
            + "  </PropertyGroup>\n"
            + "  <ItemGroup>\n"
            + "    <CompilerVisibleProperty Include=\"LiteSpecImplementation\" />\n"
            + "    <CompilerVisibleProperty Include=\"LiteSpecProof\" />\n"
            + "    <CompilerVisibleProperty Include=\"LiteSpecLayer\" />\n"
            + "  </ItemGroup>\n"
            + "  <ItemGroup>\n"
            + "    <ProjectReference Include=\"" + analyzerProject + "\" OutputItemType=\"Analyzer\" ReferenceOutputAssembly=\"false\" />\n"
            + "    <ProjectReference Include=\"" + modelProject + "\" OutputItemType=\"Analyzer\" ReferenceOutputAssembly=\"false\" />\n"
            + "    <ProjectReference Include=\"" + modelRoslynProject + "\" OutputItemType=\"Analyzer\" ReferenceOutputAssembly=\"false\" />\n"
            + "  </ItemGroup>\n"
            + "</Project>\n");

        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = temp.Path,
        };
        start.ArgumentList.Add("build");
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("Release");
        start.ArgumentList.Add("--nologo");
        start.ArgumentList.Add(Path.Combine(temp.Path, "Claimwick.Spending.csproj"));

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(TimeSpan.FromMinutes(5)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("The scratch analyzer build did not finish in five minutes.");
        }

        return stdout.Result + stderr.Result;
    }

    /// <summary>Every planted analyzer violation source, by its path under the scratch project root.</summary>
    /// <returns>Each source file path and text.</returns>
    static (string Relative, string Text)[] ScratchSources() =>
    [
        ("Claimwick.Spending/Domain/ClosedSet.cs",
            "namespace Claimwick.Spending;\n\npublic abstract record RefundOutcome;\n\npublic sealed record RefundPendingOutcome : RefundOutcome;\n\npublic sealed record RefundSucceededOutcome : RefundOutcome;\n"),
        ("Claimwick.Spending/Domain/AggregateRoot.cs",
            "namespace Claimwick.Spending.Domain;\n\npublic abstract class AggregateRoot<TId>\n{\n    protected AggregateRoot(TId id)\n    {\n        Id = id;\n    }\n\n    public TId Id { get; }\n}\n"),
        ("Claimwick.Spending/Application/Loans.cs",
            "using System;\nusing System.Threading.Tasks;\nusing Claimwick.Spending.Domain;\n\nnamespace Shop.Loans;\n\npublic sealed record LoanId(Guid Value);\n\npublic sealed class Loan : AggregateRoot<LoanId>\n{\n    public Loan(LoanId id)\n        : base(id)\n    {\n    }\n\n    public void Approve()\n    {\n    }\n\n    public void Notify()\n    {\n    }\n}\n\npublic interface ILoanRepository\n{\n    Task<Loan> LoadAsync(string id);\n\n    void Store(Loan loan);\n}\n\npublic sealed record SubmitLoanCommand(string Amount);\n\ninternal sealed class SubmitLoanCommandValidator(ILoanRepository loanRepository)\n{\n    public bool Validate(SubmitLoanCommand command)\n    {\n        if (command.Amount.Length == 0)\n        {\n            throw new ArgumentException(\"The amount is required.\");\n        }\n\n        _ = loanRepository;\n        return true;\n    }\n}\n\npublic sealed record ApproveLoanCommand(string LoanId);\n\ninternal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)\n{\n    public async Task Handle(ApproveLoanCommand command)\n    {\n        var loan = await loanRepository.LoadAsync(command.LoanId);\n        loan.Approve();\n        loan.Notify();\n        loanRepository.Store(loan);\n    }\n}\n"),
        ("Claimwick.Spending/Domain/Expenses/Expense.cs",
            "namespace Claimwick.Spending.Domain.Expenses;\n\npublic sealed class Expense\n{\n    public int Version { get; set; }\n}\n"),
        ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs",
            "using System.Threading;\nusing System.Threading.Tasks;\n\nnamespace Claimwick.Spending.Infrastructure.Persistence\n{\n    public sealed class DocumentBuilder\n    {\n        public DocumentBuilder UseOptimisticConcurrency(bool enabled) => this;\n    }\n\n    public sealed class PropertyBuilder\n    {\n        public PropertyBuilder IsConcurrencyToken() => this;\n\n        public PropertyBuilder IsRowVersion() => this;\n    }\n\n    public sealed class EntityBuilder<T>\n    {\n        public PropertyBuilder Property<TProperty>(string name) => new();\n    }\n\n    public interface IEntityTypeConfiguration<T>\n    {\n    }\n\n    public interface IDocumentSession\n    {\n        Task SaveChangesAsync(CancellationToken cancellationToken = default);\n    }\n\n    public abstract class DbContext\n    {\n        public virtual Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);\n    }\n\n    public sealed class SpendingDbContext : DbContext\n    {\n    }\n}\n"),
        ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseStoreConfiguration.cs",
            "using Claimwick.Spending.Infrastructure.Persistence;\n\nnamespace Claimwick.Spending.Infrastructure.Persistence.Expenses;\n\ninternal sealed class ExpenseStoreConfiguration\n{\n    internal void Configure(DocumentBuilder builder)\n    {\n    }\n}\n"),
        ("Claimwick.Spending/Application/Expenses/SubmitExpenseCommandHandler.cs",
            "using System.Threading.Tasks;\nusing Claimwick.Spending.Infrastructure.Persistence;\n\nnamespace Claimwick.Spending.Application.Expenses;\n\ninternal sealed class SubmitExpenseCommandHandler\n{\n    internal Task Handle(IDocumentSession session)\n    {\n        return session.SaveChangesAsync();\n    }\n}\n"),
        ("Claimwick.Spending/Infrastructure/Expenses/ExpenseBatchExporter.cs",
            "using System.Threading.Tasks;\nusing Claimwick.Spending.Infrastructure.Persistence;\n\nnamespace Claimwick.Spending.Infrastructure.Expenses;\n\ninternal sealed class ExpenseBatchExporter\n{\n    internal Task Flush(IDocumentSession session)\n    {\n        return session.SaveChangesAsync();\n    }\n}\n"),
        ("Claimwick.Spending/Infrastructure/Mail/MailStubs.cs",
            "using System;\nusing System.Net.Http;\n\nnamespace Claimwick.Spending.Infrastructure.Mail\n{\n    public sealed class ClientBuilder\n    {\n        public ClientBuilder ConfigureHttpClient(Action<HttpClient> configure) => this;\n\n        public ClientBuilder AddStandardResilienceHandler() => this;\n\n        public ClientBuilder AddRetryHandler() => this;\n    }\n\n    public sealed class ServiceCollection\n    {\n        public ClientBuilder AddHttpClient(string name) => new();\n    }\n}\n"),
        ("Claimwick.Spending/Infrastructure/Mail/MailSenderAdapter.cs",
            "using System.Net.Http;\n\nnamespace Claimwick.Spending.Infrastructure.Mail;\n\ninternal sealed class MailSenderAdapter\n{\n    internal HttpClient Client()\n    {\n        return new HttpClient();\n    }\n}\n"),
        ("Claimwick.Spending/Infrastructure/Mail/MailRegistration.cs",
            "namespace Claimwick.Spending.Infrastructure.Mail;\n\ninternal sealed class MailRegistration\n{\n    internal void Register(ServiceCollection services)\n    {\n        services.AddHttpClient(\"mail\");\n    }\n}\n"),
        ("Claimwick.Spending/Infrastructure/Seeds/ExpenseSeed.cs",
            "namespace Claimwick.Spending.Infrastructure.Seeds;\n\n/// <summary>Seeds one library borrower for local runs. <seeds>person/ava</seeds></summary>\ninternal sealed class ExpenseSeed\n{\n}\n"),
        ("Claimwick.Spending/domain/LegacyExpense.cs",
            "namespace Claimwick.Spending.Legacy;\n\ninternal sealed class LegacyExpense\n{\n}\n"),
    ];
}
