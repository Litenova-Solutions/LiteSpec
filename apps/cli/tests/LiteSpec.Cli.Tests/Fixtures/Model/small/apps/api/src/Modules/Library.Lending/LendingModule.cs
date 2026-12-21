using Library.Platform.Modules;
using LiteBus.Commands;
using LiteBus.Extensions.AspNetCore;
using LiteBus.Messaging.Abstractions;
using LiteBus.Outbox.Abstractions;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace Library.Lending;

/// <summary>
/// Hand-written entry of the Lending module: it registers the module services, store,
/// commands, refusals and outbox decisions through the platform <c>IModule</c> contract,
/// and wires the custom adapters through its custom adapter hook.
/// </summary>
/// <implements>module/lending</implements>
public sealed class LendingModule : IModule
{
    /// <inheritdoc />
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddLendingGeneratedServices();
        ConfigureCustomAdapters(services, configuration);
    }

    /// <summary>Registers the custom adapters wired by this hand-written module file.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    private static void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration)
    {
        _ = services;
        _ = configuration;
    }

    /// <inheritdoc />
    public void ConfigureStore(StoreOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
    }

    /// <inheritdoc />
    public void ContributeCommands(CommandModuleBuilder commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        LendingModuleWiring.AddRecurringJobs(commands);
    }

    /// <inheritdoc />
    public void ContributeRefusals(IRefusalWriter refusals)
    {
        ArgumentNullException.ThrowIfNull(refusals);
        LendingModuleWiring.ContributeGeneratedRefusals(refusals);
    }

    /// <inheritdoc />
    public void ContributeRefusalProblems(IRefusalProblemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        catalog.Replace(LendingRefusalCodes.CopyAlreadyRegistered, 409, "The copy is already registered.", "lending");
        catalog.Replace(LendingRefusalCodes.CopyNotAvailable, 409, "The copy is on loan or on hold for another reader.", "lending");
        catalog.Replace(LendingRefusalCodes.CopyOnLoan, 409, "The copy is on loan.", "lending");
        catalog.Replace(LendingRefusalCodes.ExtensionRefused, 422, "The loan is not due within the extension window.", "lending");
        catalog.Replace(LendingRefusalCodes.HoldAlreadyWaiting, 409, "The copy already has a hold waiting for this reader.", "lending");
        catalog.Replace(LendingRefusalCodes.HoldNotWaiting, 422, "The hold is no longer waiting.", "lending");
        catalog.Replace(LendingRefusalCodes.LoanNotActive, 422, "The loan is already returned.", "lending");
    }

    /// <inheritdoc />
    public void ContributeOutbox(OutboxModuleBuilder outbox)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        LendingModuleWiring.ConfigureGeneratedOutbox(outbox);
    }
}
