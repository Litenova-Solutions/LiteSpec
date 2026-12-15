using Microsoft.AspNetCore.Routing;

namespace __NAMESPACE__.Platform.Http;

/// <summary>
/// One HTTP endpoint of one use case. The platform discovers every
/// implementation in a module assembly and maps it in deterministic
/// type-name order, so a module declares no endpoint registration of its own.
/// </summary>
/// <follows>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</follows>
public interface IEndpoint
{
    /// <summary>Maps the endpoint routes on the given builder.</summary>
    /// <param name="group">The route builder the endpoint maps on.</param>
    void Map(IEndpointRouteBuilder group);
}
