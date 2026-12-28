using Microsoft.AspNetCore.Routing;

namespace __NAMESPACE__.Spending.WebApi;

/// <summary>
///     Contract implemented by each vertical-slice Spending HTTP endpoint.
/// </summary>
internal interface ISpendingEndpoint
{
    /// <summary>
    ///     Registers this endpoint's route and OpenAPI metadata onto <paramref name="routes" />.
    /// </summary>
    /// <param name="routes">The ASP.NET Core endpoint route builder.</param>
    void MapEndpoint(IEndpointRouteBuilder routes);
}
