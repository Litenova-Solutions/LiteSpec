using LiteBus.Commands;
using LiteBus.Extensions.AspNetCore;
using LiteBus.Messaging.Abstractions;
using LiteBus.Queries;
using LitePersist.Abstractions.Composition;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using __NAMESPACE__.Ordering.Domain.Orders;
using __NAMESPACE__.Ordering.Infrastructure.Persistence.Orders;
using __NAMESPACE__.Ordering.Options;
using __NAMESPACE__.Ordering.WebApi;

namespace __NAMESPACE__.Ordering;

/// <summary>
///     Composition entry point wiring the Ordering module onto LiteBus, LitePersist, and ASP.NET Core.
/// </summary>
/// <implements>module/ordering</implements>
public static class OrderingModule
{
    /// <summary>
    ///     Registers Ordering repositories, refusal classifiers, and startup-validated policy options.
    /// </summary>
    /// <param name="services">The target service collection.</param>
    /// <param name="configureOptions">Optional callback configuring <see cref="OrderingOptions" />.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddOrderingModule(
        this IServiceCollection services,
        Action<OrderingOptions>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var optionsBuilder = services.AddOptions<OrderingOptions>()
            .Validate(
                static options => options.IsValid(),
                $"{OrderingOptions.SectionName} requires DefaultVatRatePercent between 0 and 30.")
            .ValidateOnStart();

        if (configureOptions is not null)
        {
            optionsBuilder.Configure(configureOptions);
        }

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFaultRefusalClassifier, OrderingDomainExceptionRefusalClassifier>());
        services.AddScoped<IOrderRepository, OrderRepository>();

        return services;
    }

    /// <summary>
    ///     Maps all Ordering vertical-slice HTTP endpoints onto <paramref name="routes" />.
    /// </summary>
    /// <param name="routes">The ASP.NET Core endpoint route builder.</param>
    /// <returns>The route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapOrderingEndpoints(this IEndpointRouteBuilder routes) =>
        OrderingEndpoints.MapOrderingEndpoints(routes);

    /// <summary>
    ///     Maps all Ordering refusal codes onto LiteBus's HTTP ProblemDetails refusal catalog.
    /// </summary>
    /// <param name="catalog">The shared LiteBus refusal problem catalog.</param>
    /// <returns>The catalog for chaining.</returns>
    public static IRefusalProblemCatalog ConfigureOrderingRefusalProblems(IRefusalProblemCatalog catalog) =>
        catalog.MapOrderingRefusals();

    /// <summary>
    ///     Registers Ordering document maps with LitePersist.
    /// </summary>
    /// <param name="builder">The LitePersist model builder.</param>
    public static void RegisterOrderingPersistence(ILitePersistBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddDocumentMap<Order, OrderDocumentMap>();
    }

    /// <summary>
    ///     Registers all Ordering command handlers and validators with LiteBus.
    /// </summary>
    /// <param name="commands">The LiteBus command module builder.</param>
    public static void RegisterOrderingCommands(CommandModuleBuilder commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        commands.RegisterFromAssembly(typeof(OrderingModule).Assembly);
    }

    /// <summary>
    ///     Registers all Ordering query and stream-query handlers with LiteBus.
    /// </summary>
    /// <param name="queries">The LiteBus query module builder.</param>
    public static void RegisterOrderingQueries(QueryModuleBuilder queries)
    {
        ArgumentNullException.ThrowIfNull(queries);
        queries.RegisterFromAssembly(typeof(OrderingModule).Assembly);
    }

    /// <summary>
    ///     Registers all durable Ordering message contracts with the LiteBus contract registry.
    /// </summary>
    /// <param name="contracts">The durable contract registry.</param>
    public static void RegisterOrderingContracts(IMessageContractRegistry contracts)
    {
        ArgumentNullException.ThrowIfNull(contracts);
        contracts.RegisterFromAssembly(typeof(OrderingModule).Assembly);
    }
}
