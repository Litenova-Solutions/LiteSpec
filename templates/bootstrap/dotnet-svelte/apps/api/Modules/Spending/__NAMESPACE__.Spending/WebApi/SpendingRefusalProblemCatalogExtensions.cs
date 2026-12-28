using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Http;
using __NAMESPACE__.Spending.Contracts;

namespace __NAMESPACE__.Spending.WebApi;

/// <summary>
///     Registers all Spending module refusal codes in LiteBus's <see cref="IRefusalProblemCatalog" />.
/// </summary>
/// <implements>module/spending</implements>
internal static class SpendingRefusalProblemCatalogExtensions
{
    private const string Contributor = "__NAMESPACE__.Spending";

    /// <summary>
    ///     Maps every Spending refusal code to its canonical HTTP status code and RFC 9457 problem title.
    /// </summary>
    /// <param name="catalog">The shared LiteBus refusal problem catalog.</param>
    /// <returns>The catalog for chaining.</returns>
    public static IRefusalProblemCatalog MapSpendingRefusals(this IRefusalProblemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return catalog
            .Map(SpendingRefusalCodes.ClaimNotFound, StatusCodes.Status404NotFound, "Expense claim not found", Contributor)
            .Map(SpendingRefusalCodes.ClaimTitleInvalid, StatusCodes.Status422UnprocessableEntity, "Invalid expense claim title", Contributor)
            .Map(SpendingRefusalCodes.ClaimAmountInvalid, StatusCodes.Status422UnprocessableEntity, "Invalid expense claim amount", Contributor)
            .Map(SpendingRefusalCodes.ClaimReceiptRequired, StatusCodes.Status422UnprocessableEntity, "Receipt required above threshold", Contributor)
            .Map(SpendingRefusalCodes.ClaimStateTransitionInvalid, StatusCodes.Status409Conflict, "Invalid expense claim state transition", Contributor);
    }
}
