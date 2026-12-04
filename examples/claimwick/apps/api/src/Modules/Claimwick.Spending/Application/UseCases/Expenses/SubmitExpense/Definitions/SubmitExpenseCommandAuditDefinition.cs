using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Definitions;

/// <summary>Declares the submit-expense command audited, with the created expense as its target.</summary>
internal sealed class SubmitExpenseCommandAuditDefinition : IAuditDefinition<SubmitExpenseCommand>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Audited("use-case/spending.submit-expense")
        .WithTargetFrom<SubmitExpenseCommand>(command => command.ExpenseId.ToString());
}
