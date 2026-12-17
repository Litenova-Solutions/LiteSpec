namespace LiteSpec.Cli.Book.Details;

/// <summary>
///     The closed set of implementation entry kinds the book writes in
///     <c>impl[].kind</c>. The writer adds <c>route</c> itself from the
///     screen's route entry; every other kind arrives on an implements link.
///     The client types them as one union.
/// </summary>
static class BookImplKinds
{
    /// <summary>Gets the <c>handler</c> implementation kind: a command or query handler.</summary>
    public const string Handler = "handler";

    /// <summary>Gets the <c>endpoint</c> implementation kind: an endpoint serving a use case.</summary>
    public const string Endpoint = "endpoint";

    /// <summary>Gets the <c>aggregate-root</c> implementation kind: an aggregate root class.</summary>
    public const string AggregateRoot = "aggregate-root";

    /// <summary>Gets the <c>aggregate-method</c> implementation kind: an aggregate state-changing method.</summary>
    public const string AggregateMethod = "aggregate-method";

    /// <summary>Gets the <c>automation</c> implementation kind: a frontend automation.</summary>
    public const string Automation = "automation";

    /// <summary>Gets the <c>reaction</c> implementation kind: an event handler.</summary>
    public const string Reaction = "reaction";

    /// <summary>Gets the <c>job</c> implementation kind: a job host.</summary>
    public const string Job = "job";

    /// <summary>Gets the <c>port</c> implementation kind: a port for an external system.</summary>
    public const string Port = "port";

    /// <summary>Gets the <c>adapter</c> implementation kind: an adapter implementing a port.</summary>
    public const string Adapter = "adapter";

    /// <summary>Gets the <c>event</c> implementation kind: a domain event class.</summary>
    public const string Event = "event";

    /// <summary>Gets the <c>rule-exception</c> implementation kind: a domain exception for a rejected rule.</summary>
    public const string RuleException = "rule-exception";

    /// <summary>Gets the <c>result</c> implementation kind: a result code literal.</summary>
    public const string Result = "result";

    /// <summary>Gets the <c>domain-service</c> implementation kind: a domain service holding a rule calculation.</summary>
    public const string DomainService = "domain-service";

    /// <summary>Gets the <c>route</c> implementation kind: a screen's route entry.</summary>
    public const string Route = "route";

    /// <summary>Gets the <c>pipeline-definition</c> implementation kind: a pipeline definition class.</summary>
    public const string PipelineDefinition = "pipeline-definition";

    /// <summary>Gets the <c>validator</c> implementation kind: a use-case validator.</summary>
    public const string Validator = "validator";

    /// <summary>Gets the <c>parser</c> implementation kind: a use-case parser.</summary>
    public const string Parser = "parser";

    /// <summary>Gets the <c>mappings</c> implementation kind: a use-case mappings class.</summary>
    public const string Mappings = "mappings";

    /// <summary>Gets the <c>input-part</c> implementation kind: a use-case message input part.</summary>
    public const string InputPart = "input-part";

    /// <summary>Gets the <c>output-part</c> implementation kind: a use-case result output part.</summary>
    public const string OutputPart = "output-part";

    /// <summary>Gets the <c>transport-part</c> implementation kind: a transport request or response part.</summary>
    public const string TransportPart = "transport-part";

    /// <summary>Gets the <c>mcp-tool</c> implementation kind: an MCP tool adapter.</summary>
    public const string McpTool = "mcp-tool";

    /// <summary>Gets the <c>contract-event</c> implementation kind: a contract event.</summary>
    public const string ContractEvent = "contract-event";

    /// <summary>Gets the <c>read-model-document</c> implementation kind: a read-model document.</summary>
    public const string ReadModelDocument = "read-model-document";

    /// <summary>Gets the <c>read-model-part</c> implementation kind: a read-model part.</summary>
    public const string ReadModelPart = "read-model-part";

    /// <summary>Gets the <c>process-orchestrator</c> implementation kind: a process orchestrator.</summary>
    public const string ProcessOrchestrator = "process-orchestrator";

    /// <summary>Gets the <c>process-part</c> implementation kind: a process part.</summary>
    public const string ProcessPart = "process-part";

    /// <summary>Gets the <c>job-part</c> implementation kind: a job part.</summary>
    public const string JobPart = "job-part";

    /// <summary>Gets the <c>typed-identifier</c> implementation kind: an aggregate typed identifier.</summary>
    public const string TypedIdentifier = "typed-identifier";

    /// <summary>Gets the <c>aggregate-state</c> implementation kind: an aggregate state type.</summary>
    public const string AggregateState = "aggregate-state";

    /// <summary>Gets the <c>aggregate-part</c> implementation kind: an aggregate part.</summary>
    public const string AggregatePart = "aggregate-part";

    /// <summary>Gets the <c>repository</c> implementation kind: an aggregate repository.</summary>
    public const string Repository = "repository";

    /// <summary>Gets the <c>persistence-part</c> implementation kind: an aggregate persistence part.</summary>
    public const string PersistencePart = "persistence-part";

    /// <summary>Gets the <c>port-part</c> implementation kind: a port part.</summary>
    public const string PortPart = "port-part";

    /// <summary>Gets the <c>rule-table</c> implementation kind: a rule table or rulebook catalog.</summary>
    public const string RuleTable = "rule-table";

    /// <summary>Gets the <c>rule-table-row</c> implementation kind: a rule table row.</summary>
    public const string RuleTableRow = "rule-table-row";

    /// <summary>Gets the <c>module-entry</c> implementation kind: a module entry type.</summary>
    public const string ModuleEntry = "module-entry";

    /// <summary>Gets the <c>pipeline-handler</c> implementation kind: a pipeline handler.</summary>
    public const string PipelineHandler = "pipeline-handler";

    /// <summary>Every implementation kind the writer emits.</summary>
    public static readonly HashSet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Handler, Endpoint, AggregateRoot, AggregateMethod, Automation, Reaction, Job,
        Port, Adapter, Event, RuleException, Result, DomainService, Route,
        PipelineDefinition, Validator, Parser, Mappings, InputPart, OutputPart, TransportPart,
        McpTool, ContractEvent, ReadModelDocument, ReadModelPart, ProcessOrchestrator, ProcessPart,
        JobPart, TypedIdentifier, AggregateState, AggregatePart, Repository, PersistencePart,
        PortPart, RuleTable, RuleTableRow, ModuleEntry, PipelineHandler,
    };
}
