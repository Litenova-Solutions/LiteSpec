using LiteBus.Queries.Abstractions;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.ListExpenseClaims;

/// <summary>
///     Query streaming all expense claims ordered newest first.
/// </summary>
internal sealed class ListExpenseClaimsQuery : IStreamQuery<ListExpenseClaimsQueryResult>
{
}
