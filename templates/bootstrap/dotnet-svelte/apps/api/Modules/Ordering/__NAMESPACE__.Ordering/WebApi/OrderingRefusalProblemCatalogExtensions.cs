using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Http;
using __NAMESPACE__.Ordering.Contracts;

namespace __NAMESPACE__.Ordering.WebApi;

/// <summary>
///     Registers all Ordering module refusal codes in LiteBus's <see cref="IRefusalProblemCatalog" />.
/// </summary>
/// <implements>module/ordering</implements>
internal static class OrderingRefusalProblemCatalogExtensions
{
    private const string Contributor = "__NAMESPACE__.Ordering";

    /// <summary>
    ///     Maps every Ordering refusal code to its canonical HTTP status code and RFC 9457 problem title.
    /// </summary>
    /// <param name="catalog">The shared LiteBus refusal problem catalog.</param>
    /// <returns>The catalog for chaining.</returns>
    public static IRefusalProblemCatalog MapOrderingRefusals(this IRefusalProblemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return catalog
            .Map(OrderingRefusalCodes.OrderNotFound, StatusCodes.Status404NotFound, "Order not found", Contributor)
            .Map(OrderingRefusalCodes.OrderReferenceInvalid, StatusCodes.Status422UnprocessableEntity, "Invalid order reference", Contributor)
            .Map(OrderingRefusalCodes.OrderAmountInvalid, StatusCodes.Status422UnprocessableEntity, "Invalid order monetary amount", Contributor)
            .Map(OrderingRefusalCodes.OrderRefundExceedsTotal, StatusCodes.Status422UnprocessableEntity, "Refund exceeds order total", Contributor)
            .Map(OrderingRefusalCodes.OrderStateTransitionInvalid, StatusCodes.Status409Conflict, "Invalid order state transition", Contributor);
    }
}
