using Claimwick.Spending.Contracts.Expenses.ReadExpense.Inputs;
using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ReadExpense.Definitions;

/// <summary>Declares the read-expense query exempt from auditing.</summary>
internal sealed class ReadExpenseQueryAuditDefinition : IAuditDefinition<ReadExpenseQuery>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("Reads trail nothing.");
}
