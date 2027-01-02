using Microsoft.CodeAnalysis;

namespace LiteSpec.Analyzers.Rules;

/// <summary>
///     Every diagnostic the package reports. LS1xxx check Domain, LS2xxx the outer layers,
///     LS3xxx code style in every production layer, LS4xxx test projects, and LS5xxx layer
///     classification and generator contracts. Each rule points directly to its published Rules Explorer entry and owning architecture guide.
/// </summary>
internal static class Descriptors
{
    /// <summary>The diagnostic category name for domain diagnostics.</summary>
    private const string DomainCategory = "LiteSpec.Domain";
    /// <summary>The diagnostic category name for layers diagnostics.</summary>
    private const string LayersCategory = "LiteSpec.Layers";
    /// <summary>The diagnostic category name for style diagnostics.</summary>
    private const string StyleCategory = "LiteSpec.Style";
    /// <summary>The diagnostic category name for tests diagnostics.</summary>
    private const string TestsCategory = "LiteSpec.Tests";
    /// <summary>The diagnostic category name for traceability diagnostics.</summary>
    private const string TraceabilityCategory = "LiteSpec.Traceability";

    /// <summary>Guide page for Domain rules.</summary>
    private static readonly RuleGuide DomainGuide = RuleGuide.Of("architecture/domain");
    /// <summary>Guide page for Application and module-boundary rules.</summary>
    private static readonly RuleGuide ApplicationGuide = RuleGuide.Of("architecture/application");
    /// <summary>Guide page for Persistence rules.</summary>
    private static readonly RuleGuide PersistenceGuide = RuleGuide.Of("architecture/persistence");
    /// <summary>Guide page for WebApi and transport rules.</summary>
    private static readonly RuleGuide WebApiGuide = RuleGuide.Of("architecture/webapi");
    /// <summary>Guide page for style, naming, and traceability analyzer rules.</summary>
    private static readonly RuleGuide AnalyzersGuide = RuleGuide.Of("architecture/analyzers");
    /// <summary>Guide page for LiteVerify verification rules.</summary>
    private static readonly RuleGuide VerificationGuide = RuleGuide.Of("architecture/verification");

    /// <summary>The LS1001 descriptor: Domain references an outer-layer concern.</summary>
    public static readonly DiagnosticDescriptor LS1001 = Create("LS1001", DomainCategory, DomainGuide,
        "Domain references an outer-layer concern",
        "Domain uses '{0}' from '{1}', an outer-layer concern",
        "Domain references only the .NET base class library and project-owned Domain types: no persistence, web, messaging, mediator, logging, configuration, dependency injection, serialization, or Application, Ports, Infrastructure or WebApi type.");

    /// <summary>The LS1002 descriptor: Domain declares an enum.</summary>
    public static readonly DiagnosticDescriptor LS1002 = Create("LS1002", DomainCategory, DomainGuide,
        "Domain declares an enum",
        "Enum '{0}' models a closed set; use an abstract record with sealed cases and a stable Code",
        "A closed set of domain values is an abstract record base with one sealed record per case, exposing a stable Code and converting labels through FromCode.");

    /// <summary>The LS1003 descriptor: Stateful aggregate has no abstract record State property.</summary>
    public static readonly DiagnosticDescriptor LS1003 = Create("LS1003", DomainCategory, DomainGuide,
        "Aggregate has no State record",
        "Aggregate '{0}' exposes no State property typed as an abstract record",
        "Every stateful aggregate exposes its lifecycle only through one State property backed by an abstract {Aggregate}State record. Stateless counter or ledger aggregates with no State property and no States folder stay exempt.",
        compilationEnd: true);

    /// <summary>The LS1004 descriptor: State case is not sealed.</summary>
    public static readonly DiagnosticDescriptor LS1004 = Create("LS1004", DomainCategory, DomainGuide,
        "State case is not sealed",
        "State case '{0}' derives from '{1}' but is not sealed",
        "Each per-state record is sealed, so the set of states is closed; a switch over the states keeps a discard arm because the compiler does not check that it covers every sealed case.",
        compilationEnd: true);

    /// <summary>The LS1005 descriptor: Domain throws a non-Domain exception.</summary>
    public static readonly DiagnosticDescriptor LS1005 = Create("LS1005", DomainCategory, DomainGuide,
        "Domain throws a non-Domain exception",
        "Domain throws '{0}'; reject a business violation with a DomainException subclass",
        "A rejected business rule throws a DomainException subclass named {DomainType}{Reason}DomainException with a stable code. Argument guards may throw ArgumentException and its subclasses.");

    /// <summary>The LS1006 descriptor: Domain exception is open, lacks Code, is nested, is outside a flat aggregate/concept Exceptions folder, or declares HTTP status properties.</summary>
    public static readonly DiagnosticDescriptor LS1006 = Create("LS1006", DomainCategory, DomainGuide,
        "Domain exception violates DomainException contract",
        "Domain exception '{0}' must be sealed, non-partial, inherit DomainException, carry a stable Code property, declare no HTTP status properties, be top-level, and sit directly in Domain/{{AggregateOrConcept}}/Exceptions/ (or Kernel/Domain/Exceptions/ for kernel projects)",
        "A DomainException subclass is sealed, non-partial, inherits DomainException, exposes its stable refusal Code property, declares no HTTP transport status properties (IsNotFound, IsUnprocessable, StatusCode, HttpStatusCode) on bases or subclasses, is declared top-level, and sits directly in Domain/{AggregateOrConcept}/Exceptions/ (module-root Domain/Exceptions/ is banned). Kernel projects may place exceptions in Kernel/Domain/Exceptions/. LS1024 owns the DomainException suffix.");

    /// <summary>The LS1007 descriptor: Domain event is not an immutable sealed class.</summary>
    public static readonly DiagnosticDescriptor LS1007 = Create("LS1007", DomainCategory, DomainGuide,
        "Domain event is not an immutable sealed class",
        "Domain event '{0}' must be a sealed immutable class implementing IDomainEvent with no primary constructor and no settable members",
        "A domain event is a sealed immutable class (no record, no primary constructor) with init-only or get-only properties and no mutable fields, implementing IDomainEvent and carrying business data only. LS2031 owns the event name suffix.");

    /// <summary>The LS1008 descriptor: Domain uses binary floating point.</summary>
    public static readonly DiagnosticDescriptor LS1008 = Create("LS1008", DomainCategory, DomainGuide,
        "Domain uses binary floating point",
        "'{0}' is typed '{1}'; use decimal or a value object for exact quantities",
        "A Domain type keeps double and float out of monetary amounts, rates applied to them, and quantities compared for exact equality.");

    /// <summary>The LS1009 descriptor: Domain reads a nondeterministic value.</summary>
    public static readonly DiagnosticDescriptor LS1009 = Create("LS1009", DomainCategory, DomainGuide,
        "Domain reads a nondeterministic value",
        "Domain reads '{0}'; pass time, randomness and new identifiers in as arguments",
        "Domain behavior receives time, randomness and new identifiers as arguments and reads no clock.");

    /// <summary>The LS1010 descriptor: Repository exposes a query surface.</summary>
    public static readonly DiagnosticDescriptor LS1010 = Create("LS1010", DomainCategory, DomainGuide,
        "Repository exposes a query surface",
        "Repository '{0}' exposes '{1}'; return aggregates and Domain types only",
        "A repository interface exposes only aggregate and Domain types for one aggregate root, without IQueryable, a session, or a generic CRUD surface.");

    /// <summary>The LS1011 descriptor: Domain contract is undocumented.</summary>
    public static readonly DiagnosticDescriptor LS1011 = Create("LS1011", DomainCategory, DomainGuide,
        "Domain contract is undocumented",
        "Domain contract member '{0}' has no XML documentation",
        "Every public Domain type and every internal module Domain contract (aggregate root, entity, value object, state, event, domain exception, and repository port) carries XML documentation on the type and its non-private members.");

    /// <summary>The LS1012 descriptor: Identifier is not a strongly typed value.</summary>
    public static readonly DiagnosticDescriptor LS1012 = Create("LS1012", DomainCategory, DomainGuide,
        "Identifier is not a strongly typed value",
        "Identifier '{0}' must be a readonly record struct wrapping one Guid, implementing ITypedId and ISpanParsable, with static New() and From(Guid) factories, only a private constructor, a Guid.Empty guard, and no implicit conversion",
        "An aggregate identity is a readonly record struct wrapping one version 7 Guid, implementing ITypedId and ISpanParsable<TId> (for example via IEntityId<TId>), with static New() and From(Guid) factories, only a private constructor, a Guid.Empty guard, and no implicit conversion, primitive alias, or public parameterless creation path.");

    /// <summary>The LS1013 descriptor: Switch leaves a sealed case to its discard arm or uses a non-throwing fallback.</summary>
    public static readonly DiagnosticDescriptor LS1013 = Create("LS1013", DomainCategory, DomainGuide,
        "Switch leaves a sealed case to its discard arm",
        "Switch on '{0}' {1}",
        "A switch over an abstract state or closed-set record gives every sealed case its own arm and throws (for example UnreachableException) in the discard arm instead of returning a fallback value. Switches in any production layer over closed abstract records implementing IDomainState or IValueObject are checked.",
        compilationEnd: false);

    /// <summary>The LS1014 descriptor: Aggregate part constructed outside its Domain folder.</summary>
    public static readonly DiagnosticDescriptor LS1014 = Create("LS1014", DomainCategory, DomainGuide,
        "Aggregate part constructed outside its Domain folder",
        "'{0}' belongs to the '{1}' aggregate; construct it through the root instead of here",
        "Outside the aggregate's Domain folder, callers reach the aggregate only through the root's named factories and methods with plain inputs and never construct its AggregateRoot or Entity types. A same-module Application handler or validator may construct and throw a declared DomainException type from the aggregate's Exceptions folder, and the aggregate's own repository may throw its not-found refusal.");

    /// <summary>The LS1015 descriptor: Aggregate or value object type exposes public mutation or a public constructor.</summary>
    public static readonly DiagnosticDescriptor LS1015 = Create("LS1015", DomainCategory, DomainGuide,
        "Aggregate or value object exposes public mutation",
        "'{0}' belongs to '{1}'; {2}",
        "Aggregate roots, child entities, and IValueObject types expose no public or internal setters, no public constructors (use private constructors with named static factories), and no mutable collections. Lifecycle state records stay exempt.");

    /// <summary>The LS1016 descriptor: Aggregate or value object references an aggregate root or entity by object.</summary>
    public static readonly DiagnosticDescriptor LS1016 = Create("LS1016", DomainCategory, DomainGuide,
        "Aggregate references another aggregate by object",
        "'{0}' is typed as '{1}' of the '{2}' aggregate; reference it by its typed id",
        "An aggregate references another aggregate by its typed id only, never by object reference. An IValueObject never holds an AggregateRoot or IEntity reference (directly or inside a collection).");

    /// <summary>The LS1018 descriptor: Static helper class in Domain.</summary>
    public static readonly DiagnosticDescriptor LS1018 = Create("LS1018", DomainCategory, DomainGuide,
        "Static helper class in Domain",
        "'{0}' holds only static members in Domain; make it a value object method, a closed set, a method on the aggregate root, an injected Domain service, or move it out of Domain",
        "Domain holds no procedural static class. A single-value check or calculation is a method or factory of a value object, a set of named constants is a closed set, a rule over one aggregate is a method on its root, a rule over several aggregates is an injected Domain service, and a report shaper or cross-aggregate read moves to Application.");

    /// <summary>The LS1019 descriptor: Asynchronous method in Domain.</summary>
    public static readonly DiagnosticDescriptor LS1019 = Create("LS1019", DomainCategory, DomainGuide,
        "Asynchronous method in Domain",
        "'{0}' returns a task in Domain; only repository interfaces declare asynchronous members",
        "Domain decides from values already loaded, so no Domain method returns Task, ValueTask or IAsyncEnumerable or is marked async. Only a repository interface named I*Repository declares asynchronous members.");

    /// <summary>The LS1022 descriptor: Domain aggregate type lacks its aggregate root prefix.</summary>
    public static readonly DiagnosticDescriptor LS1022 = Create("LS1022", DomainCategory, DomainGuide,
        "Domain aggregate type lacks its aggregate root prefix",
        "Type '{0}' sits under aggregate '{1}' and must start with '{2}'",
        "Every type declared under a Domain aggregate folder Domain/{Plural}/ starts with the aggregate root name (or I{AggregateRoot} for its repository interface). Module-shared Domain concept folders without an AggregateRoot stay module-scoped.");

    /// <summary>The LS1023 descriptor: Domain/Services/ folder and *DomainService suffix are forbidden.</summary>
    public static readonly DiagnosticDescriptor LS1023 = Create("LS1023", DomainCategory, DomainGuide,
        "Domain service folder or suffix is forbidden",
        "'{0}' {1}",
        "The Domain/Services/ folder and *DomainService type suffix are forbidden. Place behavior on the owning aggregate root, or extract a stateless *Policy, *Calculator, *Factory, *Resolver, or *Evaluator inside Domain/<PluralOfAggregateRoot>/ or Domain/<Concept>/.");

    /// <summary>The LS1024 descriptor: Domain exception lacks DomainException suffix.</summary>
    public static readonly DiagnosticDescriptor LS1024 = Create("LS1024", DomainCategory, DomainGuide,
        "Domain exception lacks DomainException suffix",
        "Domain exception '{0}' must inherit DomainException and end in 'DomainException'",
        "Every exception in Domain inherits DomainException and is named {AggregateRootOrConcept}{Refusal}DomainException.");

    /// <summary>The LS1025 descriptor: Scalar closed-set record lacks Code property or FromCode factory.</summary>
    public static readonly DiagnosticDescriptor LS1025 = Create("LS1025", DomainCategory, DomainGuide,
        "Closed-set record lacks Code or FromCode contract",
        "Closed-set record '{0}' must expose a string Code property and a static FromCode or TryFromCode factory",
        "Every scalar (payload-free) abstract closed-set record in Domain exposes a string Code property and a static FromCode or TryFromCode factory returning the closed-set type. Aggregate lifecycle states and polymorphic unions carrying per-case payload fields stay exempt.");

    /// <summary>The LS1026 descriptor: Shared Kernel contract redeclared outside the Kernel assembly.</summary>
    public static readonly DiagnosticDescriptor LS1026 = Create("LS1026", DomainCategory, DomainGuide,
        "Shared Domain contract declared outside Kernel",
        "Type '{0}' redeclares a shared Kernel contract outside the Kernel assembly",
        "AggregateRoot<T>, Entity<T>, IDomainEvent, DomainException, and Money are declared once in the Kernel assembly and referenced by modules.");

    /// <summary>The LS1028 descriptor: Aggregate root exceeds cohesion budget.</summary>
    public static readonly DiagnosticDescriptor LS1028 = Create("LS1028", DomainCategory, DomainGuide,
        "Aggregate root exceeds cohesion budget",
        "Aggregate root '{0}' {1}",
        "An aggregate root stays within 500 executable lines and 25 public members summed across all partial declarations. Extract domain policies, value objects, or a separate aggregate boundary when a root outgrows its cohesion budget.",
        compilationEnd: true);

    /// <summary>The LS1029 descriptor: Domain or Contracts declares bare System.DateTime.</summary>
    public static readonly DiagnosticDescriptor LS1029 = Create("LS1029", DomainCategory, DomainGuide,
        "Domain or Contracts declares bare System.DateTime",
        "'{0}' is typed '{1}'; use DateTimeOffset for UTC instants, DateOnly for calendar dates, or TimeOnly for wall-clock times",
        "Domain and Contracts code never declares bare System.DateTime on properties, fields, variables, parameters, return types, or nested type arguments. Use DateTimeOffset for UTC instants, DateOnly for calendar dates, and TimeOnly (with an explicit IANA timezone value object when needed) for wall-clock times. Static helper calls such as DateTime.DaysInMonth and DateTime.IsLeapYear remain allowed.");

    /// <summary>The LS1030 descriptor: Domain model type declares a nullable property.</summary>
    public static readonly DiagnosticDescriptor LS1030 = Create("LS1030", DomainCategory, DomainGuide,
        "Domain type declares a nullable property",
        "Property '{0}' on '{1}' is nullable; model optionality with a closed union or explicit state",
        "Properties on AggregateRoot, IEntity, IValueObject, and IDomainState types are never typed Nullable<T> or T?. Model optional state and absent concepts with a closed polymorphic union or explicit lifecycle state.");

    /// <summary>The LS1031 descriptor: IValueObject record breaks structural equality.</summary>
    public static readonly DiagnosticDescriptor LS1031 = Create("LS1031", DomainCategory, DomainGuide,
        "Value object record breaks structural equality",
        "'{0}.{1}' {2}",
        "IValueObject records holding collection properties must override Equals and GetHashCode explicitly. IValueObject records must not hold concrete non-record classes that do not override Equals(object?).");

    /// <summary>The LS1032 descriptor: Domain or Application inspects closed-code .Code with raw string checks.</summary>
    public static readonly DiagnosticDescriptor LS1032 = Create("LS1032", DomainCategory, DomainGuide,
        "Raw string check on closed-code property",
        "Raw string check '{1}' on '{0}.Code'; match the closed type directly with pattern matching or typed members",
        "Domain and Application code never calls Contains, StartsWith, or EndsWith on a closed-code .Code property and never compares .Code to a string literal outside the closed type itself.");

    /// <summary>The LS1033 descriptor: Domain primitive obsession or Regex inside an aggregate root.</summary>
    public static readonly DiagnosticDescriptor LS1033 = Create("LS1033", DomainCategory, DomainGuide,
        "Format-invariant string or Regex in Domain model",
        "'{0}' {1}",
        "Raw string properties matching format-invariant concepts (Iban, Email, EmailAddress, VatNumber, Currency, CurrencyCode, CountryCode, PostalCode, PhoneNumber, Url, Uri, Hash, Sha256, Sha256Hex, KvkNumber, Scope, ContentType, MediaType) belong in dedicated value objects. Move Regex and [GeneratedRegex] validation out of aggregate roots into IValueObject types.",
        severity: DiagnosticSeverity.Warning);

    /// <summary>The LS1034 descriptor: Domain type accumulates stored boolean auto-properties.</summary>
    public static readonly DiagnosticDescriptor LS1034 = Create("LS1034", DomainCategory, DomainGuide,
        "Domain type declares too many boolean properties",
        "'{0}' declares {1} stored boolean auto-properties on a {2}; model distinct modes with a closed union or state",
        "Avoid flag bags in Domain: IValueObject types warn at 2 or more stored boolean auto-properties, and AggregateRoot or IEntity types warn at 3 or more. Pure expression-bodied computed getters remain exempt.",
        severity: DiagnosticSeverity.Warning);

    /// <summary>The LS1035 descriptor: Domain folder violates recursive concept-folder organization.</summary>
    public static readonly DiagnosticDescriptor LS1035 = Create("LS1035", DomainCategory, DomainGuide,
        "Domain concept folder structure is invalid",
        "{0}",
        "Organize Domain recursively by business concept: avoid 1-file concept folders outside fixed folders, move polymorphic IValueObject unions out of aggregate root folders into their own concept subfolder, keep at most one polymorphic IValueObject union per folder, and group indirect sub-value objects with their owning concept folder.",
        compilationEnd: true);

    /// <summary>The LS1036 descriptor: Aggregate root has an LSP-violating discriminator guard or passive entity-type discriminator.</summary>
    public static readonly DiagnosticDescriptor LS1036 = Create("LS1036", DomainCategory, DomainGuide,
        "Aggregate root declares a discriminator smell",
        "'{0}' {1}",
        "Do not merge distinct aggregate roots behind a Kind, Type, Role, Category, or LegalForm discriminator. Split aggregates when a method throws on one variant or when a discriminator property is never read inside any behavioral or invariant method.");

    /// <summary>The LS1037 descriptor: Single command handler mutates two or more distinct aggregate types.</summary>
    public static readonly DiagnosticDescriptor LS1037 = Create("LS1037", LayersCategory, ApplicationGuide,
        "Command handler mutates multiple aggregate types",
        "Command handler '{0}' mutates multiple aggregate types ({1}); keep one mutated aggregate root type per command handler",
        "Each ICommandHandler mutates at most one aggregate root type. Atomic multi-instance writes of the same root type remain allowed; coordinate distinct aggregates with reactions or process orchestrators.");

    /// <summary>The LS1038 descriptor: Domain type references an external non-BCL enum.</summary>
    public static readonly DiagnosticDescriptor LS1038 = Create("LS1038", DomainCategory, DomainGuide,
        "Domain references an external non-BCL enum",
        "'{0}' references external enum '{1}' from namespace '{2}'; replace it with a Domain closed value object",
        "Domain types and non-private signatures never expose raw enums from non-BCL namespaces. Model external closed sets as Domain IValueObject types.");

    /// <summary>The LS1039 descriptor: Aggregate root mutating method has no caller in Application or ModuleApi.</summary>
    public static readonly DiagnosticDescriptor LS1039 = Create("LS1039", DomainCategory, DomainGuide,
        "Aggregate mutating method is unreachable from Application or ModuleApi",
        "Mutating method '{0}.{1}' is never invoked from Application or ModuleApi",
        "Every public or internal mutating method on an AggregateRoot must be wired to an Application use-case handler or ModuleApi operation, or removed.",
        compilationEnd: true);

    /// <summary>The LS1040 descriptor: Aggregate folder name or HTTP endpoint placement is invalid.</summary>
    public static readonly DiagnosticDescriptor LS1040 = Create("LS1040", DomainCategory, DomainGuide,
        "Aggregate folder name or HTTP endpoint placement is invalid",
        "'{0}' sits in '{1}' but must live in '{2}'",
        "Every AggregateRoot<T> lives directly in Domain/{PluralOfAggregateRoot}/, and matching persistence maps/repositories, single-aggregate Application/ModuleApi slices, and module WebApi endpoints use that same plural folder name. Module HTTP endpoints live under WebApi/.",
        compilationEnd: true);

    /// <summary>The LS2001 descriptor: Implementation type is not internal sealed.</summary>
    public static readonly DiagnosticDescriptor LS2001 = Create("LS2001", LayersCategory, ApplicationGuide,
        "Implementation type is not internal sealed",
        "'{0}' is an implementation type and must be declared internal sealed",
        "A handler, validator, definition, persistence implementation, or endpoint implementation is declared internal sealed.");

    /// <summary>The LS2003 descriptor: WebApi uses an MVC controller.</summary>
    public static readonly DiagnosticDescriptor LS2003 = Create("LS2003", LayersCategory, WebApiGuide,
        "WebApi uses an MVC controller",
        "'{0}' derives from '{1}'; map one IEndpoint per operation instead",
        "A WebApi project never routes requests through MVC controllers or ControllerBase.");

    /// <summary>The LS2004 descriptor: Command handler writes through a persistence session directly.</summary>
    public static readonly DiagnosticDescriptor LS2004 = Create("LS2004", LayersCategory, PersistenceGuide,
        "Command handler writes through a persistence session directly",
        "Command handler '{0}' uses '{1}'; stage aggregate writes through a Domain repository",
        "A command handler reaches persistence only through a Domain repository, never through a write session or database context directly.");

    /// <summary>The LS2005 descriptor: Handler name lacks its command or query suffix.</summary>
    public static readonly DiagnosticDescriptor LS2005 = Create("LS2005", LayersCategory, ApplicationGuide,
        "Handler name lacks its command or query suffix",
        "'{0}' implements '{1}' and must end in '{2}'",
        "A command handler is named {UseCase}CommandHandler and a query handler {UseCase}QueryHandler, so the model builder discovers each handler from its file name.");

    /// <summary>The LS2006 descriptor: Endpoint name lacks its suffix.</summary>
    public static readonly DiagnosticDescriptor LS2006 = Create("LS2006", LayersCategory, ApplicationGuide,
        "Endpoint name lacks its suffix",
        "'{0}' implements 'IEndpoint' and must end in 'Endpoint'",
        "An endpoint is named {UseCase}Endpoint and names its operation in PascalCase matching its stem.");

    /// <summary>The LS2007 descriptor: Reaction or job name hides its kind.</summary>
    public static readonly DiagnosticDescriptor LS2007 = Create("LS2007", LayersCategory, ApplicationGuide,
        "Reaction or job name hides its kind",
        "'{0}' is a {1} and must be named '{2}'",
        "A reaction is named {Action}On{Fact}EventHandler and a job is named {Job}Job, so the model builder discovers each reaction or job by name.");

    /// <summary>The LS2009 descriptor: Message part not named after its owner.</summary>
    public static readonly DiagnosticDescriptor LS2009 = Create("LS2009", LayersCategory, ApplicationGuide,
        "Message part not named after its owner",
        "'{0}' belongs to '{1}' and must start with '{1}'",
        "A type declared in the namespace of a message, read model or transport model, or in its Inputs, Outputs, Requests, Responses or Models child namespace, is named after that owner, as {Owner}{Part}. Typed aggregate identifiers implementing ITypedId keep their aggregate identity name.");

    /// <summary>The LS2012 descriptor: Handler authorizes itself.</summary>
    public static readonly DiagnosticDescriptor LS2012 = Create("LS2012", LayersCategory, ApplicationGuide,
        "Handler authorizes itself",
        "Handler '{0}' authorizes itself with '{1}'; the authorization guard authorizes every message",
        "A command or query handler never throws the forbidden refusal itself and never takes the authorization guard; the authorization guard authorizes every message from the access its record declares.");

    /// <summary>The LS2016 descriptor: Handler takes a pipeline-owned collaborator.</summary>
    public static readonly DiagnosticDescriptor LS2016 = Create("LS2016", LayersCategory, ApplicationGuide,
        "Handler takes a pipeline-owned collaborator",
        "Handler '{0}' takes '{1}', which the pipeline owns",
        "A command or query handler takes no pipeline-owned collaborator through its constructor; the unit of work, idempotency store, outbox, and uniqueness claim service belong to the pipeline.");

    /// <summary>The LS2018 descriptor: Application, Ports, WebApi, ModuleApi, or Mcp names a type outside its layer.</summary>
    public static readonly DiagnosticDescriptor LS2018 = Create("LS2018", LayersCategory, ApplicationGuide,
        "File names a type outside its layer",
        "{0} uses '{1}', {2}",
        "An Application file names no Infrastructure or WebApi type, no ASP.NET Core type, and no HttpContext. A Ports file names no Application, Infrastructure or WebApi type, no ASP.NET Core type, and no HttpContext. A WebApi, ModuleApi, or Mcp file names no Infrastructure, Ports, Rulebooks, Domain, Kernel, ITypedId, IValueObject, or closed-code type, and no Application result type.");

    /// <summary>The LS2019 descriptor: Use case names a type of another use case.</summary>
    public static readonly DiagnosticDescriptor LS2019 = Create("LS2019", LayersCategory, ApplicationGuide,
        "Use case names a type of another use case",
        "'{0}' lives in use case folder '{1}', which this use case may not name",
        "A use case folder names no type declared in another use case folder, the message and result of another use case included. Inbound webhook endpoints, reactions, and jobs may dispatch target use-case commands.");

    /// <summary>The LS2020 descriptor: Module names a type outside another module's Contracts.</summary>
    public static readonly DiagnosticDescriptor LS2020 = Create("LS2020", LayersCategory, ApplicationGuide,
        "Module names a type outside another module's Contracts",
        "'{0}' lives in module '{1}' outside its Contracts folder",
        "A module names another module's types only through its Contracts folder, including through global using directives.");

    /// <summary>The LS2021 descriptor: A type holds a mediator its role may not hold.</summary>
    public static readonly DiagnosticDescriptor LS2021 = Create("LS2021", LayersCategory, ApplicationGuide,
        "Message Sent Outside an Entry Point",
        "'{0}' holds '{1}', {2}",
        "A command or query handler holds the query or message mediator to invoke another module's read-only operation. A reaction, a job, or a process orchestrator holds the command, command-batch, query, and message mediators. Entry layers (WebApi, ModuleApi, Mcp) coordinate mediation. No module type holds the event mediator: only the pipeline publishes events.");

    /// <summary>The LS2022 descriptor: User code publishes an event.</summary>
    public static readonly DiagnosticDescriptor LS2022 = Create("LS2022", LayersCategory, ApplicationGuide,
        "Event Published by User Code",
        "'{0}' publishes events from user code; the pipeline publishes the integration event a raised domain event translates",
        "Only the pipeline publishes an outbound integration event. A use case raises a domain event, and the pipeline stages each integration event that translates it in the same commit.");

    /// <summary>The LS2027 descriptor: Application does infrastructure work.</summary>
    public static readonly DiagnosticDescriptor LS2027 = Create("LS2027", LayersCategory, ApplicationGuide,
        "Application does infrastructure work",
        "'{0}' from '{1}' does file, archive or document work in Application; move it behind a port into Infrastructure",
        "Producing a file format, rendering and parsing are Infrastructure behind an Application port, even when they use only the base class library.");

    /// <summary>The LS2028 descriptor: Module exposes a public type outside Contracts, Options, WebApi transport models, and the module entry point.</summary>
    public static readonly DiagnosticDescriptor LS2028 = Create("LS2028", LayersCategory, ApplicationGuide,
        "Module exposes a public type outside its allowed public surface",
        "'{0}' is public outside Contracts, Options, and WebApi transport contracts; keep internal module types behind '{1}'",
        "In one project per module only the Contracts project, the module entry type, module-root Options classes, and WebApi transport request/response models are public. Every Domain, Infrastructure, and internal Application type stays internal.");

    /// <summary>The LS2029 descriptor: File names a contract type outside its layer.</summary>
    public static readonly DiagnosticDescriptor LS2029 = Create("LS2029", LayersCategory, ApplicationGuide,
        "File names a contract type outside its layer",
        "{0} uses '{1}', {2}",
        "A handler, a reaction, a job, or a process orchestrator names another module's read-only operation or public query, and only a reaction, a job, or a process orchestrator names another module's write operation or public command. A Platform file names no module identifier.");

    /// <summary>The LS2030 descriptor: Contracts project declares an interface.</summary>
    public static readonly DiagnosticDescriptor LS2030 = Create("LS2030", LayersCategory, ApplicationGuide,
        "Contracts project declares an interface",
        "'{0}' is an interface in a Contracts project; a Contracts project publishes data only",
        "A Contracts project publishes data only: identifiers, refusal codes, permissions, events, and module operation contracts grouped by aggregate. It declares no interface.");

    /// <summary>The LS2031 descriptor: Event name lacks its kind suffix.</summary>
    public static readonly DiagnosticDescriptor LS2031 = Create("LS2031", LayersCategory, ApplicationGuide,
        "Event name lacks its kind suffix",
        "'{0}' is a {1} and must end in '{2}'",
        "A domain event ends in DomainEvent, a module event in ModuleEvent, and an integration event in IntegrationEvent, so the name states which contract the type carries.");

    /// <summary>The LS2035 descriptor: Unknown record thrown as a generic exception.</summary>
    public static readonly DiagnosticDescriptor LS2035 = Create("LS2035", LayersCategory, WebApiGuide,
        "Unknown record thrown as a generic exception",
        "'{0}' returned no record; refuse the unknown record instead of throwing '{1}'",
        "A null check on a value returned by a load, find or lookup call on a repository or session refuses the unknown record with its not-found refusal, never with a generic exception.");

    /// <summary>The LS2036 descriptor: Production code reads the clock directly.</summary>
    public static readonly DiagnosticDescriptor LS2036 = Create("LS2036", LayersCategory, ApplicationGuide,
        "Production code reads the clock directly",
        "'{0}' reads the clock directly; read the pipeline timestamp instead",
        "Production code outside Domain reads time from the pipeline timestamp or an injected clock, never from the static clock, so one message answers to one time.");

    /// <summary>The LS2038 descriptor: Module references a variant set.</summary>
    public static readonly DiagnosticDescriptor LS2038 = Create("LS2038", LayersCategory, ApplicationGuide,
        "Module references a variant set",
        "'{0}' lives in variant set '{1}'; read rules through the rulebook model",
        "A module reads rules through the rulebook model, never by naming a type of a variant set project. Only hosts reference a set, to register it.");

    /// <summary>The LS2039 descriptor: Variant set declares logic.</summary>
    public static readonly DiagnosticDescriptor LS2039 = Create("LS2039", LayersCategory, ApplicationGuide,
        "Variant set declares logic",
        "'{0}' declares logic; a variant set holds only rows built through its model's constructors",
        "A variant set holds only rows built through its model's constructors: no branches, loops, switches, calls, or throws.");

    /// <summary>The LS2040 descriptor: Rulebook key built from a string literal.</summary>
    public static readonly DiagnosticDescriptor LS2040 = Create("LS2040", LayersCategory, ApplicationGuide,
        "Rulebook key built from a string literal",
        "'{0}' builds a rulebook key from a string literal; read rules by role and date",
        "Code outside a variant set reads rules by role and date through the model; it never builds a rulebook key from a string literal.");

    /// <summary>The LS2042 descriptor: Result not named after its use case and message kind.</summary>
    public static readonly DiagnosticDescriptor LS2042 = Create("LS2042", LayersCategory, ApplicationGuide,
        "Result not named after its use case and message kind",
        "'{0}' is the result of '{1}' and must be named '{2}'",
        "The result of a command named {UseCase}Command is named {UseCase}CommandResult, the result of a query named {UseCase}Query is named {UseCase}QueryResult, and the result of a module operation named {UseCase}Operation is named {UseCase}OperationResult.");

    /// <summary>The LS2043 descriptor: Handler exceeds constructor dependency budget.</summary>
    public static readonly DiagnosticDescriptor LS2043 = Create("LS2043", LayersCategory, ApplicationGuide,
        "Handler exceeds constructor dependency budget",
        "Handler '{0}' injects {1} dependencies, exceeding the maximum of {2}",
        "Keep handlers focused by injecting at most the configured maximum number of business dependencies.");

    /// <summary>The LS2045 descriptor: Procedural static class in Application.</summary>
    public static readonly DiagnosticDescriptor LS2045 = Create("LS2045", LayersCategory, ApplicationGuide,
        "Procedural static class in Application",
        "Static class '{0}' in Application is not an allowed role (*Mappings, *Cursor, *Schedule, *Permissions, *RefusalCodes, or extensions); move pure business logic to Domain",
        "Pure business rules and calculations belong in Domain value objects, aggregates, or injected Domain services, not static Application helper classes.");

    /// <summary>The LS2052 descriptor: Repository crosses aggregate root boundary.</summary>
    public static readonly DiagnosticDescriptor LS2052 = Create("LS2052", LayersCategory, PersistenceGuide,
        "Repository crosses its aggregate root boundary",
        "Repository '{0}' {1}; a repository touches only its own aggregate root",
        "Keep each aggregate repository focused on its own aggregate root and auxiliary persistence rows, without querying sibling aggregates or calling Domain services.");

    /// <summary>The LS2053 descriptor: Unfiltered full-table load.</summary>
    public static readonly DiagnosticDescriptor LS2053 = Create("LS2053", LayersCategory, ApplicationGuide,
        "Unfiltered full-table load",
        "'{0}' calls '{1}' directly on an unfiltered table query; add a .Where(...) predicate before loading",
        "Filter persisted sets with an indexed .Where(...) predicate before calling LoadListAsync or LoadListForWriteAsync to prevent multi-tenant full-table scans.");

    /// <summary>The LS2055 descriptor: Platform names a module.</summary>
    public static readonly DiagnosticDescriptor LS2055 = Create("LS2055", LayersCategory, ApplicationGuide,
        "Platform names a module",
        "Platform file '{0}' names module '{1}'; let the module contribute it through its entry point",
        "Platform code references no module namespace and hard-codes no declared module's name in a table, constraint or map; each module contributes its own entries through its entry point.");

    /// <summary>The LS2056 descriptor: MCP tool adapter in WebApi.</summary>
    public static readonly DiagnosticDescriptor LS2056 = Create("LS2056", LayersCategory, WebApiGuide,
        "MCP tool adapter in WebApi",
        "'{0}' is an MCP tool adapter or MCP transport type under WebApi/; move it to the module's Mcp/ folder",
        "MCP tool adapters and their input and output types live in the module's Mcp/ folder, never under WebApi/.");

    /// <summary>The LS2061 descriptor: Architectural suffix placed in the wrong layer folder.</summary>
    public static readonly DiagnosticDescriptor LS2061 = Create("LS2061", LayersCategory, ApplicationGuide,
        "Architectural suffix placed in the wrong folder",
        "'{0}' in layer '{1}' uses architectural suffix '{2}'; expected home '{3}' (allowed suffixes for {1}: {4})",
        "Every architectural suffix belongs to one fixed folder: driven port interfaces I{Capability}{Role} in Ports/{Capability}{Role}/, *Adapter in Infrastructure/{Port}/, *EventHandler in Application/Reactions/On{Event}/, and *ProcessOrchestrator/*ProcessState in Application/Processes/{Process}/.");

    /// <summary>The LS2062 descriptor: Handler or repository calls SaveChanges directly.</summary>
    public static readonly DiagnosticDescriptor LS2062 = Create("LS2062", LayersCategory, PersistenceGuide,
        "Handler or repository commits directly",
        "'{0}' calls '{1}'; leave persistence commits to the command pipeline post-handler",
        "Handlers and repositories stage changes only; the command pipeline post-handler commits once per command.");

    /// <summary>The LS2064 descriptor: Input validator holds outer-layer dependencies or declares no rules.</summary>
    public static readonly DiagnosticDescriptor LS2064 = Create("LS2064", LayersCategory, ApplicationGuide,
        "Input validator is impure or empty",
        "Validator '{0}' {1}",
        "An Application input validator checks message shape in memory with zero repository, session, mediator, rulebook, or port dependencies and declares at least one validation rule.");

    /// <summary>The LS2066 descriptor: Aggregate persistence map disables optimistic concurrency.</summary>
    public static readonly DiagnosticDescriptor LS2066 = Create("LS2066", LayersCategory, PersistenceGuide,
        "Aggregate persistence map disables optimistic concurrency",
        "Persistence map '{0}' for aggregate '{1}' must keep optimistic concurrency enabled",
        "Every stored aggregate LitePersist IDocumentMap<T> or ITableMap<T> keeps optimistic concurrency enabled and never disables version checking.");

    /// <summary>The LS2067 descriptor: SaveChanges called outside the single Platform commit post-handler.</summary>
    public static readonly DiagnosticDescriptor LS2067 = Create("LS2067", LayersCategory, PersistenceGuide,
        "Commit called outside the single Platform commit post-handler",
        "'{0}' calls '{1}' outside the single Platform commit post-handler",
        "Only the single designated Platform commit post-handler commits the scoped persistence session once per command pipeline.");

    /// <summary>The LS2068 descriptor: Production code creates raw HttpClient or omits HTTP client resilience.</summary>
    public static readonly DiagnosticDescriptor LS2068 = Create("LS2068", LayersCategory, ApplicationGuide,
        "HTTP client lacks explicit timeout and resilience policy",
        "'{0}' {1}",
        "Production code never constructs raw HttpClient instances directly; every AddHttpClient registration configures an explicit Timeout and resilience policy.");

    /// <summary>The LS2076 descriptor: Imperative leak in Application.</summary>
    public static readonly DiagnosticDescriptor LS2076 = Create("LS2076", LayersCategory, ApplicationGuide,
        "Imperative leak in Application",
        "'{0}' {1}",
        "Application code resolves no service through a service provider, parses no hard-coded identity literal, reads no random generator or system time zone directly, writes no permission literal outside a permissions class, and throws no InvalidOperationException from a handler or mapping.");

    /// <summary>The LS2080 descriptor: Domain code references a clock port or reads system time directly.</summary>
    public static readonly DiagnosticDescriptor LS2080 = Create("LS2080", DomainCategory, DomainGuide,
        "Domain code references a clock port or reads system time",
        "'{0}' references '{1}'; pass the instant into Domain from the handler instead",
        "Domain types receive instants as values from handlers and never depend on TimeProvider, IHandledClock, or DateTime/DateTimeOffset Now/UtcNow.");

    /// <summary>The LS2083 descriptor: Domain type models an append-only history or audit entry.</summary>
    public static readonly DiagnosticDescriptor LS2083 = Create("LS2083", DomainCategory, DomainGuide,
        "Domain type models a history or audit entry",
        "Domain type '{0}' ends in HistoryEntry or AuditEntry; move history tracking to projections or audit logs",
        "Write-model aggregates never store append-only history or audit entry collections inside the Domain.");

    /// <summary>The LS2084 descriptor: Domain type leaks persistence revision or version conflicts.</summary>
    public static readonly DiagnosticDescriptor LS2084 = Create("LS2084", DomainCategory, DomainGuide,
        "Domain type leaks persistence revision or version conflict",
        "Domain member '{0}' {1}",
        "Domain methods take no expectedVersion/expectedRevision parameter, aggregate bases own no Version/CreatedAt/UpdatedAt property, and Domain exceptions name no VersionConflict or ConcurrencyConflict.");

    /// <summary>The LS2086 descriptor: Handler injects pipeline-owned authorization or audit trail collaborator.</summary>
    public static readonly DiagnosticDescriptor LS2086 = Create("LS2086", LayersCategory, ApplicationGuide,
        "Handler injects pipeline-owned authorization or audit collaborator",
        "Handler '{0}' injects '{1}'; keep authorization and audit trail writes in the pipeline stages",
        "Command and query handlers never inject IAccessAuthorizer or IAuditTrail directly.");

    /// <summary>The LS2089 descriptor: Integration event exposes a Domain type or personal data field.</summary>
    public static readonly DiagnosticDescriptor LS2089 = Create("LS2089", LayersCategory, ApplicationGuide,
        "Integration event exposes a Domain type or personal data field",
        "Integration event '{0}.{1}' {2}",
        "Contracts integration events never expose Domain types or personal data fields (Email, PhoneNumber, Address, HolderName, BuyerName, AttendeeName).");

    /// <summary>The LS2090 descriptor: Raw storage table literal or raw SQL outside sanctioned Persistence slots.</summary>
    public static readonly DiagnosticDescriptor LS2090 = Create("LS2090", LayersCategory, PersistenceGuide,
        "Raw storage access outside sanctioned Persistence slot",
        "'{0}' accesses raw storage '{1}' outside a sanctioned Persistence slot",
        "Bans raw Postgres and SQLite storage literals (mt_doc_, sqlite_master, PRAGMA ) and FromSql/ExecuteSql/NpgsqlCommand/SqliteCommand/SqliteConnection outside sanctioned Infrastructure/Persistence and Platform/Persistence slots.");

    /// <summary>The LS2093 descriptor: Hand-written BackgroundService or IHostedService polling loop in a module.</summary>
    public static readonly DiagnosticDescriptor LS2093 = Create("LS2093", LayersCategory, ApplicationGuide,
        "Hand-written hosted background loop in module project",
        "Type '{0}' implements a hosted background loop in a module project; declare a recurring job instead",
        "Refuses hand-written BackgroundService or IHostedService timer and polling loops inside module projects.");

    /// <summary>The LS2095 descriptor: Serialization or persistence attribute in Domain.</summary>
    public static readonly DiagnosticDescriptor LS2095 = Create("LS2095", DomainCategory, DomainGuide,
        "Serialization or persistence attribute in Domain",
        "Domain declaration '{0}' carries forbidden outer-layer attribute '{1}'",
        "Refuses Json*, Bson*, Column, Table, Key, and Serializable attributes inside Domain code.");

    /// <summary>The LS2098 descriptor: File-scoped helper type smuggled into Application or Domain.</summary>
    public static readonly DiagnosticDescriptor LS2098 = Create("LS2098", LayersCategory, ApplicationGuide,
        "File-scoped type smuggled into Application or Domain",
        "Type '{0}' uses the 'file' modifier in '{1}'; place each type in its own file or remove the unnecessary helper",
        "Bans file-scoped classes, records, and structs inside Application and Domain files so hidden loaders and cursors cannot bypass one-type-per-file discipline.");

    /// <summary>The LS2099 descriptor: Nested type declared inside a handler or repository interface.</summary>
    public static readonly DiagnosticDescriptor LS2099 = Create("LS2099", LayersCategory, ApplicationGuide,
        "Nested type declared inside a handler or repository",
        "'{0}' declares nested type '{1}'; keep handlers and repository interfaces free of nested types",
        "Handlers stay thin orchestrators and repository interfaces stay pure persistence contracts with zero nested contexts, cursors, or domain value objects.");

    /// <summary>The LS2100 descriptor: Handler exceeds thin orchestration complexity budget.</summary>
    public static readonly DiagnosticDescriptor LS2100 = Create("LS2100", LayersCategory, ApplicationGuide,
        "Handler exceeds thin orchestration budget",
        "Handler '{0}' {1}; move business logic into Domain aggregates/policies or read projections",
        "Command and query handlers stay thin: at most 20 executable statements, cyclomatic complexity at most 4, zero imperative loops across entry and helper methods, and no private Domain-assembly helpers smuggled into ICommandHandler.");

    /// <summary>The LS2101 descriptor: Query handler injects a write-side repository.</summary>
    public static readonly DiagnosticDescriptor LS2101 = Create("LS2101", LayersCategory, ApplicationGuide,
        "Query handler injects a write-side repository",
        "Query handler '{0}' injects repository '{1}'; read directly through IReadSession or a read model instead",
        "Query handlers project directly through the read session (such as LitePersist IReadSession) and never inject write-side I*Repository contracts.");

    /// <summary>The LS2102 descriptor: Retired ContextLoader or IMessageContext pattern used.</summary>
    public static readonly DiagnosticDescriptor LS2102 = Create("LS2102", LayersCategory, ApplicationGuide,
        "ContextLoader or IMessageContext pattern used",
        "Type '{0}' uses banned '{1}'; use a thin handler with direct repositories or IReadSession and LiteBus guards instead",
        "ICommandContextLoader, IQueryContextLoader, IMessageContextLoader, and IMessageContext are banned because they hide multi-repository orchestration and business branching outside handlers.");

    /// <summary>The LS2103 descriptor: Module code placed in a retired technical bucket folder.</summary>
    public static readonly DiagnosticDescriptor LS2103 = Create("LS2103", LayersCategory, ApplicationGuide,
        "Type placed in a banned technical bucket folder",
        "'{0}' sits in banned folder '{1}'; {2}",
        "Module code organizes by business concept and aggregate rather than technical buckets: Domain uses concept-first folders instead of ValueObjects/, Values/, or Entities/; module options live in root Options/ instead of Application/Settings/; and persistence maps and repositories sit together in Infrastructure/Persistence/{Aggregate}/.");

    /// <summary>The LS2104 descriptor: Module options class violates the Options contract.</summary>
    public static readonly DiagnosticDescriptor LS2104 = Create("LS2104", LayersCategory, ApplicationGuide,
        "Module options class violates the Options contract",
        "Options class '{0}' {1}",
        "Every *Options class under module-root Options/ is declared public sealed and defines a non-empty public const string SectionName so hosts bind and ValidateOnStart consistently.");

    /// <summary>The LS2105 descriptor: Payment processor vendor name leaked into Domain or Application.</summary>
    public static readonly DiagnosticDescriptor LS2105 = Create("LS2105", LayersCategory, ApplicationGuide,
        "Payment processor vendor leaked into Domain or Application",
        "'{0}' names payment processor vendor '{1}' inside Domain or Application; keep vendor SDKs and brand names in Infrastructure adapters and WebApi webhooks",
        "Domain and Application model abstract PaymentProvider values and provider-agnostic external references; concrete payment processor brands stay isolated to Infrastructure adapters and WebApi/Webhooks endpoints.");

    /// <summary>The LS2106 descriptor: Host project declares a persistence map or domain entity.</summary>
    public static readonly DiagnosticDescriptor LS2106 = Create("LS2106", LayersCategory, ApplicationGuide,
        "Host project declares a persistence map or domain entity",
        "Host type '{0}' implements '{1}'; move persistence maps and domain entities into their owning module",
        "Host composition projects (*.WebApi, *.Api, *.Host, *.Worker) wire modules together and never declare IDocumentMap<T>, ITableMap<T>, IAggregateRoot, or IEntity types.");

    /// <summary>The LS2107 descriptor: Command handler dispatches across multiple aggregate mutations using a discriminator.</summary>
    public static readonly DiagnosticDescriptor LS2107 = Create("LS2107", LayersCategory, ApplicationGuide,
        "Command handler dispatches across multiple aggregate mutations by discriminator",
        "Command handler '{0}' switches on discriminator '{1}' across {2} distinct aggregate mutations; split into explicit vertical-slice commands",
        "Avoid status-dispatcher command bags that switch on *Status, *Kind, *Action, *Mode, *Operation, or *Type to call 3 or more distinct mutating aggregate methods. Create one command per business action.");

    /// <summary>The LS2108 descriptor: Persistence map uses inline string literals instead of schema constants.</summary>
    public static readonly DiagnosticDescriptor LS2108 = Create("LS2108", LayersCategory, PersistenceGuide,
        "Persistence map uses inline string literal instead of constant",
        "Persistence map '{0}' passes inline string literal '{2}' to '{1}'; reference a shared schema constant or static readonly field",
        "IDocumentMap<T> and ITableMap<T> classes reference constants or static readonly fields (TableName, SchemaName, Columns.*, Indexes.*, ConstraintName, UniqueScope) in ToTable, Column, GeneratedColumn, Index, UniqueIndex, Unique, PrimaryKey, and HasConstraintName calls so physical names never drift from refusal mappings or migrations.");

    /// <summary>The LS2109 descriptor: Command handler enforces a Domain invariant directly by throwing a DomainException.</summary>
    public static readonly DiagnosticDescriptor LS2109 = Create("LS2109", LayersCategory, ApplicationGuide,
        "Command handler throws Domain invariant exception directly",
        "Command handler '{0}' throws '{1}' directly; enforce this invariant inside a Domain aggregate, value object factory, or port adapter",
        "ICommandHandler classes orchestrate repositories and Domain calls rather than validating Domain invariants inline. Only lookup and conflict guards (*NotFoundDomainException, *AlreadyExists*, *AlreadySubmitted*, *Duplicate*, *Conflict*) may be thrown directly from a command handler.");

    /// <summary>The LS2110 descriptor: Command handler invokes multiple distinct mutating methods on the same aggregate instance.</summary>
    public static readonly DiagnosticDescriptor LS2110 = Create("LS2110", LayersCategory, ApplicationGuide,
        "Command handler invokes multiple distinct mutating methods on one aggregate",
        "Command handler '{0}' invokes multiple distinct mutating methods ({2}) on aggregate '{1}'; combine them into one cohesive atomic aggregate method",
        "Calling two or more distinct mutating methods on the same aggregate instance inside one ICommandHandler risks partial in-memory mutation if a later invariant fails. Expose one cohesive aggregate method that validates all invariants before mutating state.");

    /// <summary>The LS2111 descriptor: Boundary carrier or HTTP wire DTO leaks a Domain, Kernel, Rulebooks, ValueObject, or TypedId type.</summary>
    public static readonly DiagnosticDescriptor LS2111 = Create("LS2111", LayersCategory, WebApiGuide,
        "Carrier or wire DTO leaks Domain, Kernel, Rulebooks, ValueObject, or TypedId type",
        "Carrier '{0}' property '{1}' exposes '{2}', {3}; use CLR wire primitives or plain carrier DTOs instead",
        "WebApi requests, responses, and DTOs, Application commands, queries, and results, and Contracts operations, operation results, and integration events carry CLR primitives and plain carrier DTOs only. Never expose aggregates, entities, domain states, value objects, closed codes, typed identifiers, Kernel types, or Rulebooks types across Application, Contracts, or HTTP wire boundaries.");

    /// <summary>The LS3001 descriptor: Asynchronous method name lacks Async.</summary>
    public static readonly DiagnosticDescriptor LS3001 = Create("LS3001", StyleCategory, AnalyzersGuide,
        "Asynchronous method name lacks Async",
        "Method '{0}' returns '{1}' and must end in 'Async'",
        "A method returning Task or ValueTask ends in Async.");

    /// <summary>The LS3002 descriptor: CancellationToken is not the last parameter.</summary>
    public static readonly DiagnosticDescriptor LS3002 = Create("LS3002", StyleCategory, AnalyzersGuide,
        "CancellationToken is not the last parameter",
        "Method '{0}' must take 'CancellationToken cancellationToken' as its last parameter",
        "A CancellationToken parameter sits last, or second to last before a params array, named cancellationToken.");

    /// <summary>The LS3003 descriptor: File does not match its primary type.</summary>
    public static readonly DiagnosticDescriptor LS3003 = Create("LS3003", StyleCategory, AnalyzersGuide,
        "File does not match its primary type",
        "Type '{0}' is not the primary type of file '{1}'",
        "A C# file contains one primary top-level type and takes that type's exact name.");

    /// <summary>The LS3004 descriptor: Concrete class is not sealed.</summary>
    public static readonly DiagnosticDescriptor LS3004 = Create("LS3004", StyleCategory, AnalyzersGuide,
        "Concrete class is not sealed",
        "Class '{0}' has no derived type and must be sealed",
        "Production C# seals every concrete class that nothing derives from.",
        compilationEnd: true);

    /// <summary>The LS3005 descriptor: Type declares a primary constructor.</summary>
    public static readonly DiagnosticDescriptor LS3005 = Create("LS3005", StyleCategory, AnalyzersGuide,
        "Type declares a primary constructor",
        "'{0}' declares a primary constructor; declare explicit properties or private readonly fields and an explicit constructor",
        "Classes, structs, records, and record structs do not declare primary constructors across production or verification code; use explicit properties or private readonly fields and an explicit constructor.");

    /// <summary>The LS3006 descriptor: Member or record exceeds parameter budget.</summary>
    public static readonly DiagnosticDescriptor LS3006 = Create("LS3006", StyleCategory, AnalyzersGuide,
        "Member or record exceeds parameter budget",
        "'{0}' declares {1} parameters, exceeding the maximum of {2}; group related values into cohesive sub-records or value objects",
        "Ordinary methods and non-DI constructors take at most 5 parameters (excluding CancellationToken), waived positional records at most 6, and AggregateRoot static creation factories at most 9.");

    /// <summary>The LS3007 descriptor: Member exceeds nullable parameter budget.</summary>
    public static readonly DiagnosticDescriptor LS3007 = Create("LS3007", StyleCategory, AnalyzersGuide,
        "Member exceeds nullable parameter budget",
        "'{0}' declares {1} nullable parameters, exceeding the maximum of 2; group optional fields into a cohesive optional record or closed set",
        "Avoid flat bags of nullable parameters by grouping optional inputs into cohesive records or closed-set unions.");

    /// <summary>The LS3008 descriptor: Member declares boolean trap parameters.</summary>
    public static readonly DiagnosticDescriptor LS3008 = Create("LS3008", StyleCategory, AnalyzersGuide,
        "Member declares boolean trap parameters",
        "'{0}' declares {1} boolean parameters; use a closed set, enum, or distinct named methods",
        "Avoid passing multiple boolean flags into one method or constructor; name the modes explicitly.");

    /// <summary>The LS3010 descriptor: Production type or folder uses a banned vague name.</summary>
    public static readonly DiagnosticDescriptor LS3010 = Create("LS3010", StyleCategory, AnalyzersGuide,
        "Production type or folder uses a banned vague name",
        "'{0}' uses banned vague name '{1}'; name the type or folder for its domain or architectural role",
        "Production classes, interfaces, records, and folders outside the Kernel avoid vague names such as Helper, Manager, Util, Utility, Common, Shared, Misc, Coordinator, Engine, Facade, Wrapper, BaseService, DataService, and Factory suffixes.");

    /// <summary>The LS3011 descriptor: Non-generated C# file declares no types.</summary>
    public static readonly DiagnosticDescriptor LS3011 = Create("LS3011", StyleCategory, AnalyzersGuide,
        "Comment-only code file declares no types",
        "File '{0}' declares zero types and is not an assembly-attribute or global-using file; delete the husk file or restore its type declaration",
        "Non-generated C# source files in claimed layers declare at least one type, except AssemblyInfo.cs, GlobalUsings.cs, and files containing only assembly attributes or global using directives.");

    /// <summary>The LS3012 descriptor: DateTimeOffset member or parameter includes a Utc token.</summary>
    public static readonly DiagnosticDescriptor LS3012 = Create("LS3012", StyleCategory, AnalyzersGuide,
        "DateTimeOffset identifier includes redundant Utc token",
        "'{0}' is typed DateTimeOffset and includes a 'Utc' token; name instants without a 'Utc' suffix (such as '*At')",
        "Every DateTimeOffset in LiteSpec represents a UTC instant by convention, so properties, fields, and parameters typed DateTimeOffset or DateTimeOffset? omit redundant 'Utc' word tokens (for example CreatedAt instead of CreatedAtUtc).");

    /// <summary>The LS4001 descriptor: Test contains no assertion.</summary>
    public static readonly DiagnosticDescriptor LS4001 = Create("LS4001", TestsCategory, VerificationGuide,
        "Test contains no assertion",
        "Test '{0}' contains no assertion",
        "A test calls the behavior it proves and asserts the result, so a passing test proves something.");

    /// <summary>The LS4002 descriptor: Verification assembly uses a mocking framework or fake repository.</summary>
    public static readonly DiagnosticDescriptor LS4002 = Create("LS4002", TestsCategory, VerificationGuide,
        "Verification assembly uses a mocking framework or fake repository",
        "'{0}' introduces a {1}; prove real domain, LiteBus, and PostgreSQL 18 boundaries instead of mocks or fake repositories",
        "Verification assemblies never reference mocking frameworks (Moq, NSubstitute, FakeItEasy) or declare hand-rolled InMemory/Fake/Stub repositories; verify real domain types, deterministic simulations, and pre-baked PostgreSQL 18 templates.");

    /// <summary>The LS4003 descriptor: Proof exercises a shadow model or lacks a paired real-code property.</summary>
    public static readonly DiagnosticDescriptor LS4003 = Create("LS4003", TestsCategory, VerificationGuide,
        "Proof exercises a shadow model or lacks a paired real-code property",
        "Verification '{0}' fails production-code binding: {1}",
        "Every [Simulation] and [Property] exercises real production types from the module under verification rather than private test-local fake classes, and every assembly declaring Z3 [Theorem] proofs pairs them with real-code [Property] proofs.");

    /// <summary>The LS4004 descriptor: Verification method uses non-deterministic clock, sleep, or random APIs.</summary>
    public static readonly DiagnosticDescriptor LS4004 = Create("LS4004", TestsCategory, VerificationGuide,
        "Verification method uses non-deterministic time, sleep, or randomness",
        "Verification method '{0}' calls non-deterministic API '{1}'; use DeterministicClock, SimulatedClock, PropertyContext.Random, or OutboxDriver instead",
        "Verification methods stay deterministic across every run by reading virtual clocks, seeded PRNGs, and synchronous outbox drivers instead of DateTime.UtcNow, Task.Delay, Thread.Sleep, or Random.Shared.");

    /// <summary>The LS4005 descriptor: Verification class builds an ad-hoc container outside PostgresTemplate.</summary>
    public static readonly DiagnosticDescriptor LS4005 = Create("LS4005", TestsCategory, VerificationGuide,
        "Verification constructs an ad-hoc container outside PostgresTemplate",
        "'{0}' constructs '{1}' outside a shared PostgresTemplate<TState> fixture; lease Savepoint or ClonedDatabase templates instead",
        "Database containers are provisioned once through LiteVerify PostgresTemplate<TState> fixtures so verification suites isolate in milliseconds via Savepoint and FILE_COPY ClonedDatabase leases.");

    /// <summary>The LS4007 descriptor: Test contains a tautological or negated refusal assertion.</summary>
    public static readonly DiagnosticDescriptor LS4007 = Create("LS4007", TestsCategory, VerificationGuide,
        "Test contains a tautological or negated refusal assertion",
        "Test '{0}' uses a tautological or negated refusal assertion '{1}'",
        "Assert real observable outputs with Expect.That(...) and assert refusal codes positively rather than with constant tautologies or negated refusal comparisons.");

    /// <summary>The LS5011 descriptor: Message maps to two use cases.</summary>
    public static readonly DiagnosticDescriptor LS5011 = Create("LS5011", TraceabilityCategory, AnalyzersGuide,
        "Message maps to two use cases",
        "Message '{0}' is handled by both '{1}' and '{2}' with different use cases",
        "One message maps to one use case, so the pipeline reads the permission and the audit identity from the message; a message two handlers serve with different use cases maps to neither.");

    /// <summary>The LS5015 descriptor: Source file inside a claimed root could not be classified to an architecture layer.</summary>
    public static readonly DiagnosticDescriptor LS5015 = Create("LS5015", TraceabilityCategory, AnalyzersGuide,
        "Source file could not be classified to an architecture layer",
        "File '{0}' in assembly '{1}' resolved to no architecture layer; place it under a declared layer folder, name the assembly by convention, or declare LiteSpecLayer",
        "Every non-generated C# file inside a claimed codebase root must resolve to a concrete architecture layer so analyzers never silently skip it.");

    /// <summary>The LS5017 descriptor: Application type has no recognized role.</summary>
    public static readonly DiagnosticDescriptor LS5017 = Create("LS5017", TraceabilityCategory, AnalyzersGuide,
        "Application type has no recognized role",
        "'{0}' has no recognized Application role; name it with a role suffix or move it into an exempt folder",
        "Every top-level type in a claimed Application-classified file plays a recognized role: a command, query or event handler, a job, a schedule, a selection, a validator, a parser, a projection, a state, options, an options validator, or a startup check.");

    /// <summary>Creates a diagnostic descriptor.</summary>
    /// <param name="id">The diagnostic identifier, such as LS1001.</param>
    /// <param name="category">The diagnostic category name.</param>
    /// <param name="guide">The owning architecture guide page for the diagnostic.</param>
    /// <param name="title">The short title shown in diagnostic listings.</param>
    /// <param name="message">The message format, with placeholders for the reported names.</param>
    /// <param name="description">The full description of the rule the diagnostic enforces.</param>
    /// <param name="compilationEnd">Whether the diagnostic reports at compilation end instead of per element.</param>
    /// <param name="severity">The severity the diagnostic reports with.</param>
    /// <returns>The diagnostic descriptor.</returns>
    private static DiagnosticDescriptor Create(
        string id, string category, RuleGuide guide, string title, string message, string description, bool compilationEnd = false, DiagnosticSeverity severity = DiagnosticSeverity.Error) =>
        new(
            id,
            title,
            message,
            category,
            severity,
            isEnabledByDefault: true,
            description: description,
            helpLinkUri: RuleGuide.RuleLink(id),
            customTags: compilationEnd ? [guide.DocPage, WellKnownDiagnosticTags.CompilationEnd] : [guide.DocPage]);
}
