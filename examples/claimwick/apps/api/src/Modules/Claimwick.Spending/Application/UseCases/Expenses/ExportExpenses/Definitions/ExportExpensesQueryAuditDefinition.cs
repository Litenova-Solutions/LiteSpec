using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Definitions;

/// <summary>Declares the export-expenses query exempt from auditing.</summary>
internal sealed class ExportExpensesQueryAuditDefinition : IAuditDefinition<ExportExpensesQuery>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("Reads trail nothing.");
}
