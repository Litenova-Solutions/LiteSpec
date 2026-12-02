using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Definitions;

/// <summary>Declares that reimburse expense needs no idempotency key: the command recognizes a repeat by state, since a stored key would outlive that state.</summary>
internal sealed class ReimburseExpenseCommandIdempotencyDefinition : IIdempotencyDefinition<ReimburseExpenseCommand>
{
    public IdempotencyDeclaration Idempotency =>
        IdempotencyDeclaration.Exempt("recognized by state: the aggregate state already holds the outcome this command sets");
}
