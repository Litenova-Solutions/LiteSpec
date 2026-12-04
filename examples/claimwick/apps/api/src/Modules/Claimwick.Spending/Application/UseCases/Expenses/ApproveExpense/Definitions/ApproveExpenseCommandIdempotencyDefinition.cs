using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Definitions;

/// <summary>Declares that approve expense needs no idempotency key: the command recognizes a repeat by state, since a stored key would outlive that state.</summary>
internal sealed class ApproveExpenseCommandIdempotencyDefinition : IIdempotencyDefinition<ApproveExpenseCommand>
{
    public IdempotencyDeclaration Idempotency =>
        IdempotencyDeclaration.Exempt("recognized by state: the aggregate state already holds the outcome this command sets");
}
