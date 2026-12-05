using Claimwick.Platform.Http;
using Claimwick.Platform.Http.OpenApi;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Claimwick.Platform.Modules;

/// <summary>Composes the platform and the modules of one host.</summary>
/// <follows>litespec/packs/dotnet/architecture#keep-composition-in-hosts</follows>
public static class CompositionExtensions
{
    /// <summary>Adds the platform capabilities: persistence, messaging, access, auditing, HTTP, rulebooks and the OpenAPI contract.</summary>
    public static IServiceCollection AddPlatform(this IServiceCollection services)
    {
        services.Configure<JsonOptions>(json => json.SerializerOptions.Converters.Add(new MoneyJsonConverter()));
        services.AddOpenApi(options =>
        {
            options.AddSchemaTransformer<ClosedSetSchemaTransformer>();
            options.AddSchemaTransformer<StronglyTypedIdSchemaTransformer>();
            options.AddSchemaTransformer<DecimalSchemaTransformer>();
        });
        return services;
    }

    /// <summary>Adds the modules that run in this host, in the order given.</summary>
    public static IServiceCollection AddModules(this IServiceCollection services, IConfiguration configuration, params IModule[] modules)
    {
        foreach (var module in modules)
        {
            services.AddSingleton(module);
            module.AddServices(services, configuration);
        }

        return services;
    }
}
