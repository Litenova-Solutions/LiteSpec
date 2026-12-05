using LiteBus.Messaging.Abstractions;
using Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Outputs;
using Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Inputs;

namespace Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Definitions;

/// <summary>Declares the list-reimbursed-expenses query exempt from auditing.</summary>
internal sealed class ListReimbursedExpensesQueryAuditDefinition : IAuditDefinition<ListReimbursedExpensesQuery>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("Reads trail nothing.");
}
