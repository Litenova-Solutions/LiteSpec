using System.Text.Json.Serialization;
using LiteBus.Extensions.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TodoReference.Platform.Http;
using TodoReference.Platform.Persistence;

namespace TodoReference.WebApi.Composition;

/// <summary>
/// Registers the web services: the fallback authorization policy, the LiteBus
/// exception handler, problem details, the smoke authentication scheme, the
/// verified session binder, and the JSON converters the HTTP layer shares with
/// the store. The hosting order lives in Program.cs.
/// </summary>
/// <follows>litespec/packs/dotnet/api#map-failures-to-statuses-in-the-global-exception-handler</follows>
public static class WebApiComposition
{
    /// <summary>Adds the web services.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddWeb(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddLiteBusExceptionHandler(_ => { });
        services.AddProblemDetails();
        services.AddAuthentication(SmokeAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SmokeAuthenticationHandler>(SmokeAuthenticationHandler.SchemeName, _ => { });
        services.AddHttpContextAccessor();
        services.AddScoped(sp => VerifiedSession.FromPrincipal(sp.GetService<IHttpContextAccessor>()?.HttpContext?.User));
        services.ConfigureHttpJsonOptions(json =>
        {
            json.SerializerOptions.Converters.Add(new TypedIdJsonConverterFactory());
            json.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });
        return services;
    }
}
