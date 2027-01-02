using Microsoft.AspNetCore.Routing;

namespace __NAMESPACE__.Ordering.WebApi;

/// <summary>
///     Contract implemented by each vertical-slice HTTP endpoint in the Ordering module.
/// </summary>
internal interface IOrderingEndpoint
{
    /// <summary>
    ///     Maps this endpoint onto <paramref name="routes" />.
    /// </summary>
    /// <param name="routes">The ASP.NET Core endpoint route builder.</param>
    void MapEndpoint(IEndpointRouteBuilder routes);
}
