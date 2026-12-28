using Microsoft.AspNetCore.Routing;
using __NAMESPACE__.Spending.WebApi.ExpenseClaims.ApproveExpenseClaim;
using __NAMESPACE__.Spending.WebApi.ExpenseClaims.DraftExpenseClaim;
using __NAMESPACE__.Spending.WebApi.ExpenseClaims.ListExpenseClaims;
using __NAMESPACE__.Spending.WebApi.ExpenseClaims.SubmitExpenseClaim;

namespace __NAMESPACE__.Spending.WebApi;

/// <summary>
///     Explicit, reflection-free registration for all Spending HTTP endpoints.
/// </summary>
/// <implements>module/spending</implements>
internal static class SpendingEndpoints
{
    private static readonly ISpendingEndpoint[] All =
    [
        new DraftExpenseClaimEndpoint(),
        new SubmitExpenseClaimEndpoint(),
        new ApproveExpenseClaimEndpoint(),
        new ListExpenseClaimsEndpoint(),
    ];

    /// <summary>
    ///     Maps all Spending vertical-slice HTTP endpoints onto <paramref name="routes" />.
    /// </summary>
    /// <param name="routes">The ASP.NET Core endpoint route builder.</param>
    /// <returns>The route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapSpendingEndpoints(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        for (var i = 0; i < All.Length; i++)
        {
            All[i].MapEndpoint(routes);
        }

        return routes;
    }
}
