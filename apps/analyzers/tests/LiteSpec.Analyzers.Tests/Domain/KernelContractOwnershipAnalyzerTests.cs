using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1026, shared Kernel contract ownership.</summary>
public sealed class KernelContractOwnershipAnalyzerTests
{
    /// <summary>LS1026 reports an AggregateRoot redeclaration in a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</proves>
    [Fact(DisplayName = "LS1026 reports an AggregateRoot redeclaration in a module")]
    public Task ReportsAnAggregateRootRedeclaration() =>
        Verify.AnalyzerAsync<KernelContractOwnershipAnalyzer>("""
            namespace Claimwick.Spending.Domain;

            public abstract class {|LS1026:AggregateRoot|}<TId>
            {
                protected AggregateRoot(TId id)
                {
                    Id = id;
                }

                public TId Id { get; }
            }
            """, path: "Claimwick.Spending/Domain/AggregateRoot.cs");

    /// <summary>LS1026 reports an Entity redeclaration in a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</proves>
    [Fact(DisplayName = "LS1026 reports an Entity redeclaration in a module")]
    public Task ReportsAnEntityRedeclaration() =>
        Verify.AnalyzerAsync<KernelContractOwnershipAnalyzer>("""
            namespace Claimwick.Spending.Domain;

            public abstract class {|LS1026:Entity|}<TId>
            {
                protected Entity(TId id)
                {
                    Id = id;
                }

                public TId Id { get; }
            }
            """, path: "Claimwick.Spending/Domain/Entity.cs");

    /// <summary>LS1026 reports an IDomainEvent redeclaration in a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</proves>
    [Fact(DisplayName = "LS1026 reports an IDomainEvent redeclaration in a module")]
    public Task ReportsAnIDomainEventRedeclaration() =>
        Verify.AnalyzerAsync<KernelContractOwnershipAnalyzer>("""
            namespace Claimwick.Spending.Domain;

            public interface {|LS1026:IDomainEvent|};
            """, path: "Claimwick.Spending/Domain/IDomainEvent.cs");

    /// <summary>LS1026 reports a DomainException redeclaration in a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</proves>
    [Fact(DisplayName = "LS1026 reports a DomainException redeclaration in a module")]
    public Task ReportsADomainExceptionRedeclaration() =>
        Verify.AnalyzerAsync<KernelContractOwnershipAnalyzer>("""
            using System;

            namespace Claimwick.Spending.Domain;

            public abstract class {|LS1026:DomainException|} : Exception
            {
                protected DomainException(string message) : base(message)
                {
                }
            }
            """, path: "Claimwick.Spending/Domain/DomainException.cs");

    /// <summary>LS1026 reports a Money redeclaration in a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</proves>
    [Fact(DisplayName = "LS1026 reports a Money redeclaration in a module")]
    public Task ReportsAMoneyRedeclaration() =>
        Verify.AnalyzerAsync<KernelContractOwnershipAnalyzer>("""
            namespace Claimwick.Spending.Domain;

            public readonly record struct {|LS1026:Money|}(decimal Amount, string Currency);
            """, path: "Claimwick.Spending/Domain/Money.cs");

    /// <summary>LS1026 accepts every shared contract declared in the Kernel assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</proves>
    [Fact(DisplayName = "LS1026 accepts the shared contracts in the Kernel assembly")]
    public Task AcceptsTheSharedContractsInTheKernel() =>
        Verify.AnalyzerAsync<KernelContractOwnershipAnalyzer>("""
            using System;

            namespace Claimwick.Kernel.Domain;

            public interface IDomainEvent;

            public abstract class DomainException : Exception
            {
                protected DomainException(string message) : base(message)
                {
                }
            }

            public abstract class AggregateRoot<TId>
            {
                protected AggregateRoot(TId id)
                {
                    Id = id;
                }

                public TId Id { get; }
            }

            public abstract class Entity<TId>
            {
                protected Entity(TId id)
                {
                    Id = id;
                }

                public TId Id { get; }
            }

            public readonly record struct Money(decimal Amount, string Currency);
            """,
            assemblyName: "Claimwick.Kernel",
            path: "Claimwick.Kernel/Domain/Contracts.cs");

    /// <summary>LS1026 ignores a redeclaration in a test project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</proves>
    [Fact(DisplayName = "LS1026 ignores a redeclaration in a test project")]
    public Task IgnoresARedeclarationInATestProject() =>
        Verify.AnalyzerAsync<KernelContractOwnershipAnalyzer>("""
            namespace Claimwick.Spending.Domain;

            public readonly record struct Money(decimal Amount, string Currency);
            """,
            assemblyName: "Claimwick.Spending.Tests",
            path: "Claimwick.Spending.Tests/Domain/Money.cs");
}
