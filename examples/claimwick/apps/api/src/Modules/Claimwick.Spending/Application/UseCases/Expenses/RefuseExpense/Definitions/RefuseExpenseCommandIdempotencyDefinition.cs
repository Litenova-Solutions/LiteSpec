using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Definitions;

/// <summary>Declares that refuse expense needs no idempotency key: the command recognizes a repeat by state, since a stored key would outlive that state.</summary>
internal sealed class RefuseExpenseCommandIdempotencyDefinition : IIdempotencyDefinition<RefuseExpenseCommand>
{
    public IdempotencyDeclaration Idempotency =>
        IdempotencyDeclaration.Exempt("recognized by state: the aggregate state already holds the outcome this command sets");
}
