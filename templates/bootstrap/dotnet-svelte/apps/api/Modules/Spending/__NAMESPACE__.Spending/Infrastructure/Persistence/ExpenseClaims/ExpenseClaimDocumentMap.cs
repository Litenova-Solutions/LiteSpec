using LitePersist.Abstractions.Documents;
using LitePersist.Abstractions.Mapping;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;

namespace __NAMESPACE__.Spending.Infrastructure.Persistence.ExpenseClaims;

/// <summary>
///     LitePersist document mapping for <see cref="ExpenseClaim" /> with indexed columns for
///     compile-time LINQ queries and automatic domain event collection.
/// </summary>
internal sealed partial class ExpenseClaimDocumentMap : IDocumentMap<ExpenseClaim>
{
    /// <inheritdoc />
    public void Configure(DocumentBuilder<ExpenseClaim> claim)
    {
        claim.ToTable("expense_claims", schema: "spending")
            .Global()
            .Id(static c => c.Id.Value)
            .Column("state_code", static c => c.State.Code, out var stateCode)
            .Column("drafted_at", static c => c.DraftedAt, out var draftedAt)
            .Index("ix_expense_claims_state_drafted", stateCode.Asc(), draftedAt.Desc())
            .DomainEvents(static c => c.DomainEvents, static c => c.ClearDomainEvents());
    }
}
