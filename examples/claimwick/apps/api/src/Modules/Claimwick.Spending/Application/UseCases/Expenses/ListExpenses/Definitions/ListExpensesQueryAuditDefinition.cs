using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Definitions;

/// <summary>Declares the list-expenses query exempt from auditing.</summary>
internal sealed class ListExpensesQueryAuditDefinition : IAuditDefinition<ListExpensesQuery>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("Reads trail nothing.");
}
