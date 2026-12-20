using System.Text.Json;
using LiteBus.Auditing;
using LiteBus.Auditing.Abstractions;
using LiteBus.Auditing.InMemory;
using LiteBus.Commands;
using LiteBus.Commands.Abstractions;
using LiteBus.Events;
using LiteBus.Extensions.AspNetCore;
using LiteBus.Extensions.Microsoft.DependencyInjection;
using LiteBus.Messaging;
using LiteBus.Messaging.Abstractions;
using LiteBus.Messaging.Abstractions.Authorization;
using LiteBus.Messaging.Abstractions.Tenancy;
using LiteBus.Messaging.Authorization;
using LiteBus.Outbox;
using LiteBus.Outbox.Abstractions;
using LiteBus.Outbox.Dispatch.InProcess;
using LiteBus.Outbox.Storage.InMemory;
using LiteBus.Queries;
using LiteBus.Queries.Abstractions;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TodoReference.Platform.Access;
using TodoReference.Platform.Http.OpenApi;
using TodoReference.Platform.Messaging;
using TodoReference.Platform.Persistence;

namespace TodoReference.Platform.Modules;

/// <summary>
/// The host choices the platform builds from: whether the store creates its
/// schema on startup. The smoke host keeps its stores in memory, so the choice
/// is recorded for parity with a product host and creates nothing.
/// </summary>
/// <param name="AutoCreateSchemas">True when the host creates the store schema on startup.</param>
public sealed record BackendHostOptions(bool AutoCreateSchemas);

/// <summary>
/// The platform composition is broken: a required port has no registration.
/// The message names the missing piece.
/// </summary>
public sealed class PlatformCompositionException : Exception
{
    /// <summary>Creates the failure with a message for logs, never for clients.</summary>
    /// <param name="message">The missing piece.</param>
    public PlatformCompositionException(string message)
        : base(message)
    {
    }
}

/// <summary>Answers whether a paced background pass may run now.</summary>
public interface IBackgroundPassGate
{
    /// <summary>Gets whether a pass may run now.</summary>
    bool IsOpen { get; }

    /// <summary>Gets how many passes the gate has admitted so far.</summary>
    int AdmittedPasses { get; }

    /// <summary>Admits the passes that follow and releases every pass waiting at the gate.</summary>
    void Open();

    /// <summary>Suppresses the passes that follow until the gate opens again.</summary>
    void Close();

    /// <summary>Answers whether one paced pass may run now, counting the pass when it may.</summary>
    /// <returns>True when the pass may run; false when the pass must skip its work.</returns>
    bool TryEnter();

    /// <summary>Waits until the gate opens, counting the pass when the gate admits it.</summary>
    /// <param name="cancellationToken">The token that ends the wait when the host shuts the pass down.</param>
    /// <returns>True when the gate admitted the pass; false when the wait ended before the gate opened.</returns>
    Task<bool> WaitAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Suppresses the paced passes of recurring jobs until the caller opens the
/// gate, so a smoke host seeds its data first and then admits exactly the
/// passes it asks for. The gate starts open unless created suppressed.
/// </summary>
public sealed class BackgroundPassGate : IBackgroundPassGate
{
    private readonly object _sync = new();
    private TaskCompletionSource _opened;
    private bool _isOpen;
    private int _admittedPasses;

    /// <summary>Creates the gate, open unless the caller starts it suppressed.</summary>
    /// <param name="isOpen">Whether a pass may run before the caller opens the gate.</param>
    public BackgroundPassGate(bool isOpen = true)
    {
        _isOpen = isOpen;
        _opened = NewSource(isOpen);
    }

    /// <summary>Creates a gate that suppresses every pass until the caller opens it.</summary>
    /// <returns>The suppressed gate to register in the host.</returns>
    public static BackgroundPassGate Suppressed() => new(isOpen: false);

    /// <inheritdoc />
    public bool IsOpen
    {
        get
        {
            lock (_sync)
            {
                return _isOpen;
            }
        }
    }

    /// <inheritdoc />
    public int AdmittedPasses
    {
        get
        {
            lock (_sync)
            {
                return _admittedPasses;
            }
        }
    }

    /// <inheritdoc />
    public void Open()
    {
        lock (_sync)
        {
            if (_isOpen)
            {
                return;
            }

            _isOpen = true;
            _opened.TrySetResult();
        }
    }

    /// <inheritdoc />
    public void Close()
    {
        lock (_sync)
        {
            if (!_isOpen)
            {
                return;
            }

            _isOpen = false;
            _opened = NewSource(isOpen: false);
        }
    }

    /// <inheritdoc />
    public bool TryEnter()
    {
        lock (_sync)
        {
            if (!_isOpen)
            {
                return false;
            }

            _admittedPasses++;
            return true;
        }
    }

    /// <inheritdoc />
    public async Task<bool> WaitAsync(CancellationToken cancellationToken = default)
    {
        Task opened;
        lock (_sync)
        {
            if (_isOpen)
            {
                _admittedPasses++;
                return true;
            }

            opened = _opened.Task;
        }

        try
        {
            await opened.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        lock (_sync)
        {
            _admittedPasses++;
            return true;
        }
    }

    /// <summary>Creates the completion source of one gate state.</summary>
    /// <param name="isOpen">Whether the source starts already opened.</param>
    /// <returns>The source for the gate state.</returns>
    private static TaskCompletionSource NewSource(bool isOpen)
    {
        var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (isOpen)
        {
            source.TrySetResult();
        }

        return source;
    }
}

/// <summary>
/// One business capability of the product: its handlers, endpoints, stored types
/// and refusal codes. The host registers every module it runs, and the platform
/// builds one mediator and one endpoint map from them.
/// </summary>
public interface IModule
{
    /// <summary>Registers the module services beyond the handlers and endpoints the platform scans.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    void AddServices(IServiceCollection services, IConfiguration configuration);

    /// <summary>Registers the module documents and indexes on the shared store.</summary>
    /// <param name="options">The store options.</param>
    void ConfigureStore(StoreOptions options);

    /// <summary>Registers the module message contracts: the durable names of its commands.</summary>
    /// <param name="commands">The command module builder.</param>
    void ContributeCommands(CommandModuleBuilder commands);

    /// <summary>Registers the module recurring jobs on the command builder.</summary>
    /// <param name="commands">The command module builder.</param>
    void ContributeRecurringJobs(CommandModuleBuilder commands)
    {
    }

    /// <summary>Maps the module refusal codes to their transport-neutral kinds.</summary>
    /// <param name="refusals">The refusal registry.</param>
    void ContributeRefusals(IRefusalWriter refusals);

    /// <summary>Maps the module refusal codes to their HTTP statuses.</summary>
    /// <param name="catalog">The refusal problem catalog.</param>
    void ContributeRefusalProblems(IRefusalProblemCatalog catalog);

    /// <summary>Registers the module domain events on the outbox: harvest, translation and ignore decisions.</summary>
    /// <param name="outbox">The outbox builder.</param>
    void ContributeOutbox(OutboxModuleBuilder outbox);

    /// <summary>Registers the module outbox decisions the generated outbox wiring owns.</summary>
    /// <param name="outbox">The outbox builder.</param>
    void ContributeOutboxDecisions(OutboxModuleBuilder outbox)
    {
    }
}

/// <summary>The platform services one host builds its modules on.</summary>
public sealed class PlatformBuilder
{
    /// <summary>Creates the builder over the platform services of one host.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    /// <param name="hostOptions">The host choices.</param>
    public PlatformBuilder(
        IServiceCollection services,
        IConfiguration configuration,
        BackendHostOptions hostOptions)
    {
        Services = services ?? throw new ArgumentNullException(nameof(services));
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        HostOptions = hostOptions ?? throw new ArgumentNullException(nameof(hostOptions));
    }

    /// <summary>The service collection.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The host configuration.</summary>
    public IConfiguration Configuration { get; }

    /// <summary>The host choices.</summary>
    public BackendHostOptions HostOptions { get; }
}

/// <summary>
/// Composes the platform once for each host: LiteBus mediation with the
/// in-memory outbox, in-memory auditing and in-process dispatch, each pipeline
/// position bound to its pinned LiteBus API. Hosts call <see cref="AddPlatform" />
/// and then <see cref="AddModules" />.
/// </summary>
public static class PlatformComposition
{
    /// <summary>Adds the platform services every module uses.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    /// <param name="hostOptions">The host choices: schema creation.</param>
    /// <returns>The builder that adds the modules.</returns>
    public static PlatformBuilder AddPlatform(
        this IServiceCollection services,
        IConfiguration configuration,
        BackendHostOptions hostOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(hostOptions);

        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
        var gate = new BackgroundPassGate();
        services.AddSingleton(gate);
        services.AddSingleton<IBackgroundPassGate>(gate);
        services.AddOpenApi(options => options.AddSchemaTransformer<StronglyTypedIdSchemaTransformer>());
        services.AddLiteBusExecutionIdentity(options =>
        {
            options.TenantClaimTypes = ["tenant"];
        });
        return new PlatformBuilder(services, configuration, hostOptions);
    }

    /// <summary>Adds the modules that run in this host, in the order given, and builds the mediator from them.</summary>
    /// <param name="platform">The platform builder.</param>
    /// <param name="modules">The modules of this host.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddModules(this PlatformBuilder platform, params IModule[] modules)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(modules);

        var services = platform.Services;
        foreach (var module in modules)
        {
            module.AddServices(services, platform.Configuration);
        }

        AddRefusals(services, modules);
        AddLiteBus(services, modules);
        return services;
    }

    private static void AddRefusals(IServiceCollection services, IReadOnlyList<IModule> modules)
    {
        services.AddRefusalProblemCatalog(catalog =>
        {
            catalog.MapInvalid(StatusCodes.Status422UnprocessableEntity, "The input is invalid.");
            catalog.MapDenied(StatusCodes.Status403Forbidden, "The request is refused.");
            catalog.Replace(AccessPolicies.SignInRequiredCode, StatusCodes.Status401Unauthorized, "Sign-in is required.", "todo-reference");
            catalog.Replace("tasks.todo-list-already-exists", StatusCodes.Status409Conflict, "Todo list already exists.", "tasks");
            catalog.Replace("tasks.todo-list-not-found", StatusCodes.Status404NotFound, "Todo list was not found.", "tasks");
            catalog.Replace("tasks.todo-item-not-found", StatusCodes.Status404NotFound, "Todo item was not found.", "tasks");
            catalog.Replace("reminders.reminder-schedule-not-found", StatusCodes.Status404NotFound, "Reminder schedule was not found.", "reminders");
            foreach (var module in modules)
            {
                module.ContributeRefusalProblems(catalog);
            }
        });
    }

    private static void AddLiteBus(IServiceCollection services, IReadOnlyList<IModule> modules)
    {
        services.AddScoped<ITransactionalOutbox, InMemoryTransactionalOutbox>();
        services.AddLiteBus(liteBus =>
        {
            liteBus.AddMessaging(messaging =>
            {
                messaging.AddAuthorizationPolicies(policies =>
                {
                    policies.Add(AccessPolicies.SignedIn, MessagePolicy.SignedIn()
                        .WithRefusal(AccessPolicies.SignInRequiredCode, "Sign-in is required."));
                    policies.Add(AccessPolicies.System, MessagePolicy.System());
                    policies.Add(
                        AccessPolicies.RecentSignIn(AccessPolicies.RecentSignInWindow),
                        MessagePolicy.RecentSignIn(AccessPolicies.RecentSignInWindow));
                    policies.Add(
                        AccessPolicies.SystemOr(AccessPolicies.SignedIn),
                        MessagePolicy.Any(MessagePolicy.System(), MessagePolicy.SignedIn()));
                    policies.UsePermissionLookup<ClaimsPermissionLookup>();
                });
                messaging.UseTenancy(tenancy => tenancy.ValidateTenant(tenantId => Guid.TryParse(tenantId, out _)));
                messaging.UseRefusalExceptionTranslator<DomainExceptionTranslator>();
                var messageJson = new JsonSerializerOptions(JsonSerializerDefaults.Web);
                messageJson.Converters.Add(new TypedIdJsonConverterFactory());
                messaging.UseSerializerOptions(messageJson);
                messaging.UseTimeProvider(TimeProvider.System);
                messaging.RequireDeclaration<AuthorizationDeclaration, ICommand>(DeclarationEnforcement.Fail);
                messaging.RequireDeclaration<AuthorizationDeclaration, IQuery>(DeclarationEnforcement.Fail);
                messaging.RequireDeclaration<AuditDeclaration, ICommand>(DeclarationEnforcement.Fail);
                messaging.RequireDeclaration<TenancyDeclaration, ICommand>(DeclarationEnforcement.Fail);
                messaging.RequireDeclaration<TenancyDeclaration, IQuery>(DeclarationEnforcement.Fail);
                messaging.Refusals
                    .Map(AccessPolicies.SignInRequiredCode, RefusalKind.Denied, "Sign-in is required.", retryable: false, owner: "todo-reference");
                messaging.Refusals
                    .Map("tasks.todo-list-already-exists", RefusalKind.Conflict, "Todo list already exists.", retryable: false, owner: "tasks");
                messaging.Refusals
                    .Map("tasks.todo-list-not-found", RefusalKind.NotFound, "Todo list was not found.", retryable: false, owner: "tasks");
                messaging.Refusals
                    .Map("tasks.todo-item-not-found", RefusalKind.NotFound, "Todo item was not found.", retryable: false, owner: "tasks");
                messaging.Refusals
                    .Map("reminders.reminder-schedule-not-found", RefusalKind.NotFound, "Reminder schedule was not found.", retryable: false, owner: "reminders");
                foreach (var module in modules)
                {
                    module.ContributeRefusals(messaging.Refusals);
                }
            });
            liteBus.AddAuditing(auditing =>
            {
                auditing.ForCommands();
                auditing.RequireUniqueActions();
                auditing.RequireRecord();
                auditing.UseTrailInstance(new InMemoryAuditTrail());
                auditing.UseActorResolverInstance(new ActorResolver());
            });
            liteBus.AddCommands(commands =>
            {
                foreach (var module in modules)
                {
                    commands.RegisterFromAssembly(module.GetType().Assembly);
                    module.ContributeCommands(commands);
                    module.ContributeRecurringJobs(commands);
                }

                commands.ForbidNestedCommands();
                commands.UseUnitOfWork<SmokeUnitOfWork>();
                commands.EnableIdempotency();
            });
            liteBus.AddQueries(queries =>
            {
                foreach (var module in modules)
                {
                    queries.RegisterFromAssembly(module.GetType().Assembly);
                }

                queries.UseNoOpUnitOfWork();
            });
            liteBus.AddEvents(events =>
            {
                foreach (var module in modules)
                {
                    events.RegisterFromAssembly(module.GetType().Assembly);
                }
            });
            liteBus.AddOutbox(outbox =>
            {
                outbox.UseInMemoryStorage(storage => { });
                foreach (var module in modules)
                {
                    module.ContributeOutbox(outbox);
                    module.ContributeOutboxDecisions(outbox);
                }

                outbox.RequireDomainEventDecision();
                outbox.StageCollectedEvents();
                outbox.UseAmbientTrace();
                outbox.UseAmbientTenant();
                outbox.UseInProcessDispatch(dispatch => dispatch.AllowEnvelopesWithoutHandler("The platform stages no event with a local subscriber yet."));
                outbox.EnablePerHandlerDelivery();
                outbox.EnableImmediateDispatch(dispatch =>
                {
                    dispatch.Timeout = TimeSpan.FromSeconds(10);
                    dispatch.FallbackDelay = TimeSpan.FromSeconds(30);
                });
                outbox.EnableOutboxProcessor(_ => { });
                outbox.EnableCleanup(cleanup =>
                {
                    cleanup.Interval = TimeSpan.FromHours(6);
                    cleanup.Retention = TimeSpan.FromDays(7);
                });
            });
        });
    }

    /// <summary>Bridges scoped transactional outbox staging to the in-memory <see cref="IOutbox"/> in the smoke host.</summary>
    private sealed class InMemoryTransactionalOutbox : ITransactionalOutbox
    {
        private readonly IOutbox _outbox;

        /// <summary>Creates the adapter over the host outbox.</summary>
        /// <param name="outbox">The registered in-memory outbox.</param>
        public InMemoryTransactionalOutbox(IOutbox outbox)
        {
            _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        }

        /// <inheritdoc />
        public Task<OutboxReceipt<TEvent>> EnqueueAsync<TEvent>(OutboxEnqueueItem<TEvent> item, CancellationToken cancellationToken = default)
            where TEvent : notnull => _outbox.EnqueueAsync(item, cancellationToken);

        /// <inheritdoc />
        public Task<OutboxReceipt<TEvent>> EnqueueAsync<TEvent>(TEvent message, CancellationToken cancellationToken = default)
            where TEvent : notnull => _outbox.EnqueueAsync(message, cancellationToken);

        /// <inheritdoc />
        public Task<OutboxReceipt> EnqueueAsync(OutboxEnqueueItem item, CancellationToken cancellationToken = default) =>
            _outbox.EnqueueAsync(item, cancellationToken);

        /// <inheritdoc />
        public Task<IReadOnlyList<OutboxReceipt>> EnqueueBatchAsync(IReadOnlyList<OutboxEnqueueItem> items, CancellationToken cancellationToken = default) =>
            _outbox.EnqueueBatchAsync(items, cancellationToken);
    }
}
