using LiteBus.Commands;
using LiteBus.Extensions.AspNetCore;
using LiteBus.Messaging.Abstractions;
using LiteBus.Queries;
using LitePersist.Abstractions.Composition;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;
using __NAMESPACE__.Spending.Infrastructure.Persistence.ExpenseClaims;
using __NAMESPACE__.Spending.Options;
using __NAMESPACE__.Spending.WebApi;

namespace __NAMESPACE__.Spending;

/// <summary>
///     Composition entry point wiring the Spending module onto LiteBus, LitePersist, and ASP.NET Core.
/// </summary>
/// <implements>module/spending</implements>
public static class SpendingModule
{
    /// <summary>
    ///     Registers Spending repositories, refusal classifiers, and startup-validated policy options.
    /// </summary>
    /// <param name="services">The target service collection.</param>
    /// <param name="configureOptions">Optional callback configuring <see cref="SpendingOptions" />.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddSpendingModule(
        this IServiceCollection services,
        Action<SpendingOptions>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var optionsBuilder = services.AddOptions<SpendingOptions>()
            .Validate(
                static options => options.IsValid(),
                $"{SpendingOptions.SectionName} requires a non-negative ReceiptRequiredAboveEur threshold.")
            .ValidateOnStart();

        if (configureOptions is not null)
        {
            optionsBuilder.Configure(configureOptions);
        }

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFaultRefusalClassifier, SpendingDomainExceptionRefusalClassifier>());
        services.AddScoped<IExpenseClaimRepository, ExpenseClaimRepository>();

        return services;
    }

    /// <summary>
    ///     Maps all Spending vertical-slice HTTP endpoints onto <paramref name="routes" />.
    /// </summary>
    /// <param name="routes">The ASP.NET Core endpoint route builder.</param>
    /// <returns>The route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapSpendingEndpoints(this IEndpointRouteBuilder routes) =>
        SpendingEndpoints.MapSpendingEndpoints(routes);

    /// <summary>
    ///     Maps all Spending refusal codes onto LiteBus's HTTP ProblemDetails refusal catalog.
    /// </summary>
    /// <param name="catalog">The shared LiteBus refusal problem catalog.</param>
    /// <returns>The catalog for chaining.</returns>
    public static IRefusalProblemCatalog ConfigureSpendingRefusalProblems(IRefusalProblemCatalog catalog) =>
        catalog.MapSpendingRefusals();

    /// <summary>
    ///     Registers Spending document maps with LitePersist.
    /// </summary>
    /// <param name="builder">The LitePersist model builder.</param>
    public static void RegisterSpendingPersistence(ILitePersistBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddDocumentMap<ExpenseClaim, ExpenseClaimDocumentMap>();
    }

    /// <summary>
    ///     Registers all Spending command handlers and validators with LiteBus.
    /// </summary>
    /// <param name="commands">The LiteBus command module builder.</param>
    public static void RegisterSpendingCommands(CommandModuleBuilder commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        commands.RegisterFromAssembly(typeof(SpendingModule).Assembly);
    }

    /// <summary>
    ///     Registers all Spending query and stream-query handlers with LiteBus.
    /// </summary>
    /// <param name="queries">The LiteBus query module builder.</param>
    public static void RegisterSpendingQueries(QueryModuleBuilder queries)
    {
        ArgumentNullException.ThrowIfNull(queries);
        queries.RegisterFromAssembly(typeof(SpendingModule).Assembly);
    }

    /// <summary>
    ///     Registers all durable Spending message contracts with the LiteBus contract registry.
    /// </summary>
    /// <param name="contracts">The durable contract registry.</param>
    public static void RegisterSpendingContracts(IMessageContractRegistry contracts)
    {
        ArgumentNullException.ThrowIfNull(contracts);
        contracts.RegisterFromAssembly(typeof(SpendingModule).Assembly);
    }
}
