using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>
///     The cross-file names one read collects, keyed by namespace-qualified type name
///     including the containing type for a nested type, so two types with the same
///     simple name in different namespaces never share a kind, a helper or a port.
///     The marked ports of the read live here, so no read shares mutable static state.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
sealed class QualifiedKinds
{
    /// <summary>Initializes a new instance of the <see cref="QualifiedKinds"/> class for one read.</summary>
    /// <param name="bySimple">Every declared type by simple name, each with its qualified name.</param>
    public QualifiedKinds(IReadOnlyDictionary<string, List<DeclaredType>> bySimple)
    {
        BySimple = bySimple;
    }

    /// <summary>Gets every declared type by simple name, each with its qualified name.</summary>
    public IReadOnlyDictionary<string, List<DeclaredType>> BySimple { get; }

    /// <summary>Gets the resolved base names by namespace-qualified type name.</summary>
    public Dictionary<string, List<string>> Bases { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of interfaces carrying an external-system mark.</summary>
    public HashSet<string> MarkedPorts { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of technical classes found through another partial part.</summary>
    public HashSet<string> TechnicalClasses { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of known aggregate roots.</summary>
    public HashSet<string> AggregateRoots { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the namespace-qualified names of aggregate roots found by their aggregate mark and their state
    ///     record, for a project that claims Implementation or Proof and keeps its own aggregate base.
    /// </summary>
    public HashSet<string> MarkedAggregateRoots { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of known domain exceptions.</summary>
    public HashSet<string> DomainExceptions { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to carry <c>ICommandHandler</c>.</summary>
    public HashSet<string> CommandHandlers { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to carry <c>IQueryHandler</c>.</summary>
    public HashSet<string> QueryHandlers { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to carry an event-handler contract.</summary>
    public HashSet<string> EventHandlers { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to be job hosts.</summary>
    public HashSet<string> JobHosts { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to carry <c>IDomainEvent</c>.</summary>
    public HashSet<string> DomainEvents { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to carry a validator contract.</summary>
    public HashSet<string> Validators { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to be use-case parsers.</summary>
    public HashSet<string> Parsers { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to be pipeline definitions.</summary>
    public HashSet<string> PipelineDefinitions { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to carry the MCP tool contract.</summary>
    public HashSet<string> McpTools { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to be repositories or repository interfaces.</summary>
    public HashSet<string> Repositories { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Gets the namespace-qualified names of types known to be aggregate state types.</summary>
    public HashSet<string> StateTypes { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Closes the collected base names over inheritance.</summary>
    public void Complete()
    {
        AggregateRoots = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent).StartsWith("AggregateRoot", StringComparison.Ordinal)));
        DomainExceptions = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) == "DomainException"));
        CommandHandlers = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) == "ICommandHandler"));
        QueryHandlers = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) == "IQueryHandler"));
        EventHandlers = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) == "IEventHandler" || DotnetNames.SimpleName(parent) == "IDomainEventReaction"));
        JobHosts = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) == "BackgroundService" || DotnetNames.SimpleName(parent) == "IHostedService"));
        DomainEvents = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) == "IDomainEvent"));
        Validators = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) is "IValidator" or "IMessageValidator"));
        Parsers = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) is "IParser" or "IMessageParser"));
        PipelineDefinitions = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) is "IAuthorizationDefinition" or "IAuditDefinition"
                or "IAuditTargetDefinition" or "ITenancyDefinition" or "IIdempotencyDefinition" or "IHoldDefinition"));
        McpTools = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent) == "IMcpTool"));
        Repositories = Fixpoint(Bases, parents => parents.Any(parent => IsRepositoryInterfaceName(DotnetNames.SimpleName(parent))));
        StateTypes = Fixpoint(Bases, parents => parents.Any(parent =>
            DotnetNames.SimpleName(parent).EndsWith("State", StringComparison.Ordinal)));
    }

    /// <summary>Whether a simple name is a repository interface name: <c>I</c> followed by a name ending in <c>Repository</c>.</summary>
    /// <param name="name">The simple name.</param>
    /// <returns>True for a repository interface name.</returns>
    private static bool IsRepositoryInterfaceName(string name) =>
        name.Length > "IRepository".Length
        && name.StartsWith('I')
        && name.EndsWith("Repository", StringComparison.Ordinal);

    /// <summary>
    ///     The resolved base names of one declaration: each base name resolved to the
    ///     namespace-qualified name of the declared type it names, or the simple name
    ///     it was written with when no declared type carries it.
    /// </summary>
    /// <param name="declared">The type declaration.</param>
    /// <returns>The resolved base names of the declaration.</returns>
    public IReadOnlyList<string> ResolvedBases(TypeDeclarationSyntax declared) =>
        declared.BaseList is null
            ? []
            : [.. declared.BaseList.Types.Select(baseType => ResolveName(declared, DotnetNames.SimpleName(DotnetNames.KindOf(DotnetNames.BaseName(baseType.Type)))))];

    /// <summary>
    ///     Resolves a simple type name written in one scope to the namespace-qualified
    ///     name of the declared type it names: the one in the scope's namespace wins,
    ///     then the one in the scope's file, then the only candidate. An ambiguous or
    ///     undeclared name stays simple, so it matches no qualified name of another type.
    /// </summary>
    /// <param name="scope">The scope the name is written in.</param>
    /// <param name="simple">The simple type name.</param>
    /// <returns>The namespace-qualified name the simple name resolves to.</returns>
    public string ResolveName(SyntaxNode scope, string simple)
    {
        if (simple.Length == 0 || !BySimple.TryGetValue(simple, out var candidates))
        {
            return simple;
        }

        if (candidates.Count == 1)
        {
            return candidates[0].Qualified;
        }

        var space = NamespaceOfNode(scope);

        foreach (var candidate in candidates)
        {
            if (string.Equals(candidate.Namespace, space, StringComparison.Ordinal))
            {
                return candidate.Qualified;
            }
        }

        foreach (var candidate in candidates)
        {
            if (string.Equals(candidate.File, scope.SyntaxTree.FilePath, StringComparison.Ordinal))
            {
                return candidate.Qualified;
            }
        }

        return simple;
    }

    /// <summary>Whether the simple receiver type written in the scope names a marked port of this read.</summary>
    /// <param name="scope">The scope the name is written in.</param>
    /// <param name="simple">The simple type name.</param>
    /// <returns>True when the simple receiver type names a marked port of this read.</returns>
    public bool IsExternalPort(SyntaxNode scope, string simple) =>
        MarkedPorts.Contains(ResolveName(scope, simple));

    /// <summary>The namespace holding a syntax node, or empty in the global namespace.</summary>
    /// <param name="node">The syntax node.</param>
    /// <returns>The namespace holding the syntax node, or empty in the global namespace.</returns>
    private static string NamespaceOfNode(SyntaxNode node)
    {
        for (var current = node; current is not null; current = current.Parent)
        {
            if (current is BaseNamespaceDeclarationSyntax space)
            {
                return space.Name.ToString();
            }
        }

        return "";
    }

    /// <summary>Closes the seeded names over direct inheritance: a type deriving a known name is known.</summary>
    /// <param name="bases">The resolved base names by namespace-qualified type name.</param>
    /// <param name="seeds">Whether a type's direct bases seed it as known.</param>
    /// <returns>The namespace-qualified names closed over inheritance.</returns>
    private static HashSet<string> Fixpoint(
        Dictionary<string, List<string>> bases,
        Func<List<string>, bool> seeds)
    {
        var known = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (name, parents) in bases)
        {
            if (seeds(parents))
            {
                known.Add(name);
            }
        }

        var changed = true;

        while (changed)
        {
            changed = false;

            foreach (var (name, parents) in bases)
            {
                if (!known.Contains(name) && parents.Any(known.Contains))
                {
                    known.Add(name);
                    changed = true;
                }
            }
        }

        return known;
    }
}
