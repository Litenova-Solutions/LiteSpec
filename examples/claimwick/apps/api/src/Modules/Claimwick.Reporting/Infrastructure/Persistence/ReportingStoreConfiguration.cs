using Claimwick.Platform.Persistence;
using Claimwick.Reporting.ReadModels.ReimbursedExpenses;
using Marten;

namespace Claimwick.Reporting.Infrastructure.Persistence;

/// <summary>The reporting read documents as the shared store keeps them.</summary>
/// <follows>litespec/core/backend-persistence#add-read-documents-for-query-shaped-data</follows>
internal sealed class ReportingStoreConfiguration : IStoreConfiguration
{
    public void Configure(StoreOptions options)
    {
        options.Schema.For<ReimbursedExpenseReadModel>().Identity(x => x.Id);
    }
}
