namespace LiteSpec.Model;

/// <summary>
///     The kind of a code element that carries a mark: what the element is,
///     recognized from the code itself, never from the mark.
/// </summary>
public enum CodeKind
{
    /// <summary>An aggregate root class, marked with one <c>aggregate/</c> record.</summary>
    AggregateRoot = 0,

    /// <summary>
    ///     A public aggregate root method that changes state, marked with one
    ///     <c>use-case/</c> record: the use case whose act it performs.
    /// </summary>
    AggregateMethod = 1,

    /// <summary>A domain event, marked with one <c>event/</c> record.</summary>
    DomainEvent = 2,

    /// <summary>
    ///     A domain exception for one rejected rule, marked with one <c>rule/</c> record.
    /// </summary>
    RuleException = 3,

    /// <summary>
    ///     A command or query handler, marked with one <c>use-case/</c> record.
    /// </summary>
    Handler = 4,

    /// <summary>An event handler, marked with one <c>reaction/</c> record.</summary>
    EventHandler = 5,

    /// <summary>A job host, marked with one <c>job/</c> record.</summary>
    Job = 6,

    /// <summary>
    ///     A port for an external system, marked with one or more
    ///     <c>external-system/</c> records.
    /// </summary>
    Port = 7,

    /// <summary>
    ///     An adapter implementing a port, marked with one or more
    ///     <c>external-system/</c> records.
    /// </summary>
    Adapter = 8,

    /// <summary>An endpoint, marked with one <c>use-case/</c> record.</summary>
    Endpoint = 9,

    /// <summary>
    ///     A frontend use-case module folder, marked with one <c>use-case/</c> record.
    /// </summary>
    FrontendModule = 10,

    /// <summary>
    ///     A test method, marked with one or more <c>scenario/</c> or <c>rule/</c> records.
    /// </summary>
    Test = 11,

    /// <summary>A domain service holding one rule calculation, recognized by its <c>rule/</c> mark.</summary>
    DomainService = 12,

    /// <summary>
    ///     A technical class: a top-level class in an outer layer that takes no other kind
    ///     and declares a method, marked with one or more Behavior records in
    ///     <c>implements</c> or choices in <c>follows</c>.
    /// </summary>
    Technical = 13,

    /// <summary>A frontend route entry, marked with one <c>screen/</c> record.</summary>
    FrontendRoute = 14,

    /// <summary>A browser test, marked with one or more proof targets in <c>proves</c> annotations.</summary>
    BrowserTest = 15,

    /// <summary>
    ///     A pipeline definition class beside a message, marked with one
    ///     <c>use-case/</c> record under an authorization, audit, tenancy,
    ///     idempotency, or hold facet.
    /// </summary>
    PipelineDefinition = 16,

    /// <summary>A use-case validator, marked with one <c>use-case/</c> record under the <c>validation</c> facet.</summary>
    Validator = 17,

    /// <summary>A use-case parser, marked with one <c>use-case/</c> record under the <c>parser</c> facet.</summary>
    Parser = 18,

    /// <summary>A use-case mappings class, marked with one <c>use-case/</c> record under the <c>mappings</c> facet.</summary>
    Mappings = 19,

    /// <summary>A use-case message input part, marked with one <c>use-case/</c> record under the <c>inputs</c> facet.</summary>
    InputPart = 20,

    /// <summary>A use-case result output part, marked with one <c>use-case/</c> record under the <c>outputs</c> facet.</summary>
    OutputPart = 21,

    /// <summary>
    ///     A transport request or response part, marked with one <c>use-case/</c>
    ///     record under a request, response, route, or query-string facet.
    /// </summary>
    TransportPart = 22,

    /// <summary>An MCP tool adapter, marked with one <c>use-case/</c> record.</summary>
    McpTool = 23,

    /// <summary>A contract event, marked with one <c>module-event/</c> or <c>integration-event/</c> record.</summary>
    ContractEvent = 24,

    /// <summary>A read-model document, marked with one bare <c>read-model/</c> record.</summary>
    ReadModelDocument = 25,

    /// <summary>
    ///     A read-model part such as its key, reader, projection, or persistence
    ///     mapping, marked with one <c>read-model/</c> record under that facet.
    /// </summary>
    ReadModelPart = 26,

    /// <summary>A process orchestrator, marked with one bare <c>process/</c> record.</summary>
    ProcessOrchestrator = 27,

    /// <summary>A process part such as its state, marked with one <c>process/</c> record under the <c>state</c> facet.</summary>
    ProcessPart = 28,

    /// <summary>
    ///     A job part such as its schedule or selection, marked with one
    ///     <c>job/</c> record under that facet.
    /// </summary>
    JobPart = 29,

    /// <summary>An aggregate typed identifier, marked with one <c>aggregate/</c> record under the <c>identifier</c> facet.</summary>
    TypedIdentifier = 30,

    /// <summary>An aggregate state type, marked with one <c>aggregate/</c> record under the <c>state</c> facet.</summary>
    AggregateState = 31,

    /// <summary>
    ///     An aggregate part such as an entity, value, or closed set, marked with
    ///     one <c>aggregate/</c> record under that facet.
    /// </summary>
    AggregatePart = 32,

    /// <summary>An aggregate repository, marked with one <c>aggregate/</c> record under the <c>repository</c> facet.</summary>
    Repository = 33,

    /// <summary>
    ///     An aggregate persistence part, marked with one <c>aggregate/</c> record
    ///     under a persistence or snapshot facet.
    /// </summary>
    PersistencePart = 34,

    /// <summary>
    ///     A port part such as a model, options, or exception type, marked with
    ///     one <c>external-system/</c> record under that facet.
    /// </summary>
    PortPart = 35,

    /// <summary>A rule table or rulebook catalog, marked with one bare <c>rule-table/</c> or <c>rulebook/</c> record.</summary>
    RuleTable = 36,

    /// <summary>A rule table row, marked with one <c>rule-table/</c> or <c>rulebook/</c> record under the <c>row</c> facet.</summary>
    RuleTableRow = 37,

    /// <summary>A module entry type, marked with one bare <c>module/</c> record.</summary>
    ModuleEntry = 38,

    /// <summary>A pipeline handler serving one use case, marked with one <c>use-case/</c> record.</summary>
    PipelineHandler = 39,

    /// <summary>
    ///     A domain event translator implementing <c>IDomainEventTranslator&lt;T&gt;</c>, marked with one
    ///     <c>domain-event/</c> record under the <c>translation</c> facet.
    /// </summary>
    EventTranslator = 40,

    /// <summary>
    ///     A hand-written module store class such as a <c>DbContext</c>, marked with one
    ///     <c>module/</c> record under the <c>context</c> facet.
    /// </summary>
    ModulePart = 41,

    /// <summary>
    ///     A hand-written frontend slice file marked with a <c>use-case/</c> or <c>screen/</c>
    ///     record under a frontend facet.
    /// </summary>
    FrontendPart = 42,
}
