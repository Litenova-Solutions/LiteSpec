using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for the LS2015 hardening: the Remove and EraseWorkspaceAsync staging verbs.</summary>
public sealed class HandlerLoopWriteAnalyzerHardeningTests
{
    /// <summary>LS2015 reports a repository remove in a foreach body.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 reports a repository remove in a foreach body")]
    public Task ReportsARemoveInAForeachBody() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                void Remove(Loan loan);
            }

            public sealed record ClearLoansCommand(int Count);

            internal sealed class ClearLoansCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(ClearLoansCommand command, List<Loan> loans)
                {
                    foreach (var loan in loans)
                    {
                        loanRepository.{|LS2015:Remove|}(loan);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2015 reports a workspace erase in a foreach body.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 reports a workspace erase in a foreach body")]
    public Task ReportsAnEraseWorkspaceInAForeachBody() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public interface ITenantWorkspaceStore
            {
                Task EraseWorkspaceAsync(string tenantId);
            }

            public sealed record EraseWorkspacesCommand(int Count);

            internal sealed class EraseWorkspacesCommandHandler(ITenantWorkspaceStore workspaceStore)
            {
                public async Task Handle(EraseWorkspacesCommand command, List<string> tenants)
                {
                    foreach (var tenant in tenants)
                    {
                        await workspaceStore.{|LS2015:EraseWorkspaceAsync|}(tenant);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2015 accepts a repository remove outside a loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 accepts a repository remove outside a loop")]
    public Task AcceptsARemoveOutsideALoop() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface ILoanRepository
            {
                void Remove(Loan loan);
            }

            public sealed record ClearLoanCommand(string LoanId);

            internal sealed class ClearLoanCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(ClearLoanCommand command, Loan loan)
                {
                    loanRepository.Remove(loan);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2015 accepts a workspace erase in a query handler loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2015 accepts a workspace erase in a query handler loop")]
    public Task AcceptsAnEraseWorkspaceInAQueryHandlerLoop() =>
        Verify.AnalyzerAsync<HandlerLoopWriteAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public interface ITenantWorkspaceStore
            {
                Task EraseWorkspaceAsync(string tenantId);
            }

            public sealed record ListWorkspacesQuery(int Page);

            internal sealed class ListWorkspacesQueryHandler(ITenantWorkspaceStore workspaceStore)
            {
                public async Task Handle(ListWorkspacesQuery query, List<string> tenants)
                {
                    foreach (var tenant in tenants)
                    {
                        await workspaceStore.EraseWorkspaceAsync(tenant);
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
