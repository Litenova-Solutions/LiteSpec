using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Rules;

/// <summary>Tests for LS2080 to LS2089 and LS4011.</summary>
public sealed class ArchitectureRulesAnalyzersTests
{
    /// <summary>LS2080 reports direct DateTime.UtcNow access and clock-port parameters in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-domain#pass-nondeterministic-values-into-domain</proves>
    [Fact(DisplayName = "LS2080 reports direct DateTime.UtcNow access and clock-port parameters in Domain")]
    public Task ReportsClockAccessAndClockPortsInDomain() =>
        Verify.AnalyzerAsync<DomainClockAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/ClockStubs.cs", """
                    namespace System;
                    public abstract class TimeProvider;
                    """),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using System;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense
                    {
                        public DateTimeOffset Stamp(TimeProvider {|LS2080:clock|}) => {|LS2080:DateTimeOffset.UtcNow|};
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2080 accepts explicit DateTimeOffset values passed into Domain methods.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-domain#pass-nondeterministic-values-into-domain</proves>
    [Fact(DisplayName = "LS2080 accepts explicit DateTimeOffset values in Domain")]
    public Task AcceptsExplicitTimestampParameterInDomain() =>
        Verify.AnalyzerAsync<DomainClockAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using System;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense
                    {
                        public DateTimeOffset Stamp(DateTimeOffset now) => now;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2081 reports a closed-set base with no nested derived case and a top-level subtype.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS2081 reports empty closed-set base and top-level derived case")]
    public Task ReportsEmptyClosedSetBaseAndTopLevelDerivedCase() =>
        Verify.AnalyzerAsync<ClosedSetNestingAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/ExpenseStatus.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public abstract class {|LS2081:ExpenseStatus|}
                    {
                        private ExpenseStatus()
                        {
                        }

                        protected ExpenseStatus(string name)
                        {
                        }
                    }

                    public sealed class {|LS2081:DraftStatus|} : ExpenseStatus
                    {
                        public DraftStatus() : base("draft")
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2081 accepts a closed-set base whose derived case is nested inside it.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS2081 accepts nested closed-set cases")]
    public Task AcceptsNestedClosedSetCases() =>
        Verify.AnalyzerAsync<ClosedSetNestingAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/ExpenseStatus.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public abstract class ExpenseStatus
                    {
                        private ExpenseStatus()
                        {
                        }

                        public sealed class Draft : ExpenseStatus
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2082 reports a closed-set base missing a private parameterless constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS2082 reports closed-set base without private parameterless constructor")]
    public Task ReportsClosedSetBaseMissingPrivateCtor() =>
        Verify.AnalyzerAsync<ClosedSetPersistenceAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/ExpenseStatus.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public abstract class {|LS2082:ExpenseStatus|}
                    {
                        protected ExpenseStatus()
                        {
                        }

                        public sealed class Draft : ExpenseStatus
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2082 accepts a closed-set base with a private parameterless constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS2082 accepts closed-set base with private parameterless constructor")]
    public Task AcceptsClosedSetBaseWithPrivateCtor() =>
        Verify.AnalyzerAsync<ClosedSetPersistenceAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/ExpenseStatus.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public abstract class ExpenseStatus
                    {
                        private ExpenseStatus()
                        {
                        }

                        public sealed class Draft : ExpenseStatus
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2083 reports append-only history or audit entry types inside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2083 reports HistoryEntry and AuditEntry in Domain")]
    public Task ReportsHistoryAndAuditEntryInDomain() =>
        Verify.AnalyzerAsync<DomainBoundsAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/ExpenseHistoryEntry.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed record {|LS2083:ExpenseHistoryEntry|}(string Note);
                    public sealed record {|LS2083:ExpenseAuditEntry|}(string Note);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2084 reports revision parameters, AggregateRoot revision properties, and version-conflict Domain exceptions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2084 reports revision and concurrency leaks in Domain")]
    public Task ReportsRevisionAndConcurrencyLeaksInDomain() =>
        Verify.AnalyzerAsync<DomainRevisionAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/AggregateRoot.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public abstract class AggregateRoot
                    {
                        public int {|LS2084:Version|} { get; protected set; }
                    }

                    public sealed class Expense
                    {
                        public void Rename(string title, int {|LS2084:expectedRevision|})
                        {
                        }
                    }

                    public sealed class {|LS2084:ExpenseVersionConflictDomainException|} : System.Exception;
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2085 reports repeated concept words and redundant reference suffixes in public Domain names.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#use-architectural-suffixes</proves>
    [Fact(DisplayName = "LS2085 reports repeated concept words and redundant reference suffixes")]
    public Task ReportsRepeatedConceptAndRedundantSuffix() =>
        Verify.AnalyzerAsync<DomainNamingConceptAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/ExpenseExpenseRule.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class {|LS2085:ExpenseExpenseRule|};
                    public sealed class {|LS2085:InvoiceEvidenceReference|};
                    public sealed class ExpensePolicy;
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2086 reports handlers injecting IAccessAuthorizer or IAuditTrail.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2086 reports handlers injecting pipeline authorization or audit collaborators")]
    public Task ReportsPipelineStageLeaksInHandlers() =>
        Verify.AnalyzerAsync<PipelineStageLeakAnalyzer>(
            [
                ("Claimwick.Spending/Application/UseCases/Expenses/RenameExpense/RenameExpenseCommandHandler.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.RenameExpense;

                    public interface IAccessAuthorizer;
                    public interface IAuditTrail;

                    public sealed class RenameExpenseCommandHandler
                    {
                        public RenameExpenseCommandHandler(IAccessAuthorizer {|LS2086:authorizer|}, IAuditTrail {|LS2086:audit|})
                        {
                        }
                    }

                    public sealed class GetExpenseQueryHandler
                    {
                        public GetExpenseQueryHandler(IAccessAuthorizer {|LS2086:authorizer|}, IAuditTrail audit)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2087 reports two IAuditDefinition implementations targeting the same message type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2087 reports duplicate IAuditDefinition implementations for the same message")]
    public Task ReportsDuplicateAuditDefinitions() =>
        Verify.AnalyzerAsync<AuditTargetDefinitionAnalyzer>(
            [
                ("Claimwick.Spending/Application/UseCases/Expenses/RenameExpense/AuditDefs.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.RenameExpense;

                    public interface IAuditDefinition<T>;
                    public sealed record RenameExpenseCommand;

                    public sealed class {|LS2087:FirstRenameAudit|} : IAuditDefinition<RenameExpenseCommand>;
                    public sealed class {|LS2087:SecondRenameAudit|} : IAuditDefinition<RenameExpenseCommand>;
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2088 reports unscoped repository collection query methods unless marked TenantGlobal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/tenancy#scope-tenant-owned-records</proves>
    [Fact(DisplayName = "LS2088 reports unscoped List and Find repository methods unless exempt")]
    public Task ReportsUnscopedRepositoryQueries() =>
        Verify.AnalyzerAsync<RepositoryTenancyAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    using System;
                    using System.Collections.Generic;

                    namespace Claimwick.Spending.Domain.Expenses;

                    [AttributeUsage(AttributeTargets.Interface | AttributeTargets.Method)]
                    public sealed class TenantGlobalAttribute : Attribute;

                    public readonly record struct OrganizationId(Guid Value);

                    public interface IExpenseRepository
                    {
                        IReadOnlyList<string> {|LS2088:ListAll|}();
                        IReadOnlyList<string> ListForOrganization(OrganizationId organizationId);
                        IReadOnlyList<string> ListByIds(IReadOnlyCollection<OrganizationId> ids);

                        [TenantGlobal]
                        IReadOnlyList<string> ListGlobal();
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2089 reports personal-data markers and Domain types on Contracts integration events.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2089 reports personal-data fields and Domain types on Contracts integration events")]
    public Task ReportsPersonalDataAndDomainTypesOnIntegrationEvents() =>
        Verify.AnalyzerAsync<IntegrationEventContractAnalyzer>(
            [
                ("Claimwick.Spending.Contracts/Expenses/ExpenseSubmittedIntegrationEvent.cs", """
                    namespace Claimwick.Spending.Domain.Expenses
                    {
                        public readonly record struct ExpenseId(System.Guid Value);
                    }

                    namespace Claimwick.Spending.Contracts.Expenses
                    {
                        [System.AttributeUsage(System.AttributeTargets.Property)]
                        public sealed class NonPersonalAttribute : System.Attribute;

                        [System.AttributeUsage(System.AttributeTargets.Class)]
                        public sealed class InternalIntegrationEventAttribute : System.Attribute;

                        public sealed record ExpenseSubmittedIntegrationEvent(
                            System.Guid Id,
                            string {|LS2089:BuyerEmail|},
                            Claimwick.Spending.Domain.Expenses.ExpenseId {|LS2089:ExpenseId|})
                        {
                            [NonPersonal]
                            public string VenueAddress { get; init; } = string.Empty;
                        }

                        [InternalIntegrationEvent]
                        public sealed record ExpenseRenamedIntegrationEvent(string AttendeeName);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending.Contracts");

    /// <summary>LS4011 reports unjustified raw HttpClient calls outside Support/ and accepts commented calls.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4011 reports unjustified raw HttpClient calls outside Support")]
    public Task ReportsUnjustifiedRawHttpClientCalls() =>
        Verify.AnalyzerAsync<AcceptanceClientBoundaryAnalyzer>(
            [
                ("Claimwick.AcceptanceTests/Spending/ExpenseHttpTests.cs", """
                    using System.Net.Http;
                    using System.Threading.Tasks;

                    namespace Claimwick.AcceptanceTests.Spending;

                    public sealed class ExpenseHttpTests
                    {
                        public async Task CallAsync(HttpClient client)
                        {
                            await {|LS4011:client.GetAsync("/api/expenses")|};

                            // Malformed payload cannot be expressed through the typed client.
                            await client.PostAsync("/api/expenses", content: null);
                        }
                    }
                    """),
                ("Claimwick.AcceptanceTests/Support/RawDriver.cs", """
                    using System.Net.Http;
                    using System.Threading.Tasks;

                    namespace Claimwick.AcceptanceTests.Support;

                    public sealed class RawDriver
                    {
                        public Task CallAsync(HttpClient client) => client.GetAsync("/api/expenses");
                    }
                    """),
            ],
            assemblyName: "Claimwick.AcceptanceTests");
}
