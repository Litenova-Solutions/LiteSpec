using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LiteSpec.Analyzers.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>
///     Resolves the tenancy a message requires: semantically from the tenancy definitions the
///     compilation declares, and, for a message another module owns, from the use-case record
///     the handler marks or names. A message whose sources disagree or stay unreadable resolves
///     to <see cref="Requirement.Unknown" />, so callers never report on it.
/// </summary>
/// <follows>litespec/core/tenancy#scope-tenant-owned-records</follows>
internal sealed class TenancyReach
{
    /// <summary>The tenancy reach a message declares.</summary>
    internal enum Requirement
    {
        /// <summary>No readable tenancy requirement.</summary>
        Unknown,

        /// <summary>The message runs only inside its own tenant.</summary>
        Required,

        /// <summary>The message may run across tenants.</summary>
        CrossTenant,

        /// <summary>The message carries no tenant.</summary>
        NoTenant,
    }

    /// <summary>The requirement each tenancy definition in the compilation declares for its message.</summary>
    private readonly Dictionary<INamedTypeSymbol, Requirement> semanticByMessage;

    /// <summary>The messages whose definitions disagree, which resolve to unknown.</summary>
    private readonly HashSet<INamedTypeSymbol> conflicted;

    /// <summary>The consumer records, loaded lazily on the first cross-module lookup.</summary>
    private readonly Lazy<CompilationRecords?> records;

    /// <summary>Initializes a new instance of the <see cref="TenancyReach"/> class.</summary>
    /// <param name="semanticByMessage">The requirement each tenancy definition declares for its message.</param>
    /// <param name="conflicted">The messages whose definitions disagree.</param>
    /// <param name="records">The consumer records, loaded on first use, or null for semantic lookup only.</param>
    private TenancyReach(
        Dictionary<INamedTypeSymbol, Requirement> semanticByMessage,
        HashSet<INamedTypeSymbol> conflicted,
        Lazy<CompilationRecords?> records)
    {
        this.semanticByMessage = semanticByMessage;
        this.conflicted = conflicted;
        this.records = records;
    }

    /// <summary>Builds the reach resolver for one compilation, with the consumer records in reach.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="options">The analyzer options carrying the additional files.</param>
    /// <param name="cancellationToken">The analysis cancellation token.</param>
    /// <returns>The reach resolver.</returns>
    public static TenancyReach For(Compilation compilation, AnalyzerOptions options, CancellationToken cancellationToken)
    {
        var records = new Lazy<CompilationRecords?>(() => CompilationRecords.Load(options, cancellationToken));
        return ForCore(compilation, records);
    }

    /// <summary>Builds the semantic-only reach resolver for one compilation.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <returns>The reach resolver.</returns>
    public static TenancyReach For(Compilation compilation) =>
        ForCore(compilation, new Lazy<CompilationRecords?>(static () => null));

    /// <summary>Resolves the tenancy requirement a message declares.</summary>
    /// <param name="message">The message type under inspection.</param>
    /// <returns>The resolved requirement, or unknown.</returns>
    public Requirement Resolve(INamedTypeSymbol message) => Resolve(message, null);

    /// <summary>Resolves the tenancy requirement a message declares.</summary>
    /// <param name="message">The message type under inspection.</param>
    /// <param name="contextType">The handler or dispatching type whose marks or name may name the use-case record, or null.</param>
    /// <returns>The resolved requirement, or unknown when the sources disagree or stay unreadable.</returns>
    public Requirement Resolve(INamedTypeSymbol message, INamedTypeSymbol? contextType)
    {
        var semantic = conflicted.Contains(message)
            ? Requirement.Unknown
            : semanticByMessage.TryGetValue(message, out var declared)
                ? declared
                : Requirement.Unknown;
        var fromRecord = ResolveFromRecords(message, contextType);
        if (semantic != Requirement.Unknown && fromRecord != Requirement.Unknown && semantic != fromRecord)
        {
            return Requirement.Unknown;
        }

        return semantic != Requirement.Unknown ? semantic : fromRecord;
    }

    /// <summary>Builds the resolver, walking every type the compilation declares.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="records">The consumer records, loaded on first use.</param>
    /// <returns>The reach resolver.</returns>
    private static TenancyReach ForCore(Compilation compilation, Lazy<CompilationRecords?> records)
    {
        var semanticByMessage = new Dictionary<INamedTypeSymbol, Requirement>(SymbolEqualityComparer.Default);
        var conflicted = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var models = new Dictionary<SyntaxTree, SemanticModel?>();
        WalkNamespace(compilation.Assembly.GlobalNamespace, compilation, models, semanticByMessage, conflicted);
        return new TenancyReach(semanticByMessage, conflicted, records);
    }

    /// <summary>Records a requirement for a message, marking disagreeing declarations as conflicted.</summary>
    /// <param name="message">The message type under inspection.</param>
    /// <param name="requirement">The requirement the declaration states.</param>
    /// <param name="semanticByMessage">The requirement each tenancy definition declares for its message.</param>
    /// <param name="conflicted">The messages whose definitions disagree.</param>
    private static void Record(
        INamedTypeSymbol message,
        Requirement requirement,
        Dictionary<INamedTypeSymbol, Requirement> semanticByMessage,
        HashSet<INamedTypeSymbol> conflicted)
    {
        if (requirement == Requirement.Unknown || conflicted.Contains(message))
        {
            return;
        }

        if (semanticByMessage.TryGetValue(message, out var existing) && existing != requirement)
        {
            conflicted.Add(message);
            semanticByMessage[message] = Requirement.Unknown;
            return;
        }

        semanticByMessage[message] = requirement;
    }

    /// <summary>Walks a namespace and its nested namespaces collecting tenancy definitions.</summary>
    /// <param name="namespaceSymbol">The namespace under inspection.</param>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="models">The semantic models built so far, by syntax tree.</param>
    /// <param name="semanticByMessage">The requirement each tenancy definition declares for its message.</param>
    /// <param name="conflicted">The messages whose definitions disagree.</param>
    private static void WalkNamespace(
        INamespaceSymbol namespaceSymbol,
        Compilation compilation,
        Dictionary<SyntaxTree, SemanticModel?> models,
        Dictionary<INamedTypeSymbol, Requirement> semanticByMessage,
        HashSet<INamedTypeSymbol> conflicted)
    {
        foreach (var member in namespaceSymbol.GetMembers())
        {
            if (member is INamespaceSymbol nested)
            {
                WalkNamespace(nested, compilation, models, semanticByMessage, conflicted);
            }
            else if (member is INamedTypeSymbol type)
            {
                WalkType(type, compilation, models, semanticByMessage, conflicted);
            }
        }
    }

    /// <summary>Walks a type and its nested types collecting tenancy definitions and tenancy attributes.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="models">The semantic models built so far, by syntax tree.</param>
    /// <param name="semanticByMessage">The requirement each tenancy definition declares for its message.</param>
    /// <param name="conflicted">The messages whose definitions disagree.</param>
    private static void WalkType(
        INamedTypeSymbol type,
        Compilation compilation,
        Dictionary<SyntaxTree, SemanticModel?> models,
        Dictionary<INamedTypeSymbol, Requirement> semanticByMessage,
        HashSet<INamedTypeSymbol> conflicted)
    {
        Collect(type, compilation, models, semanticByMessage, conflicted);
        var attributed = RequirementOfAttribute(type);
        if (attributed != Requirement.Unknown)
        {
            Record(type, attributed, semanticByMessage, conflicted);
        }

        foreach (var nested in type.GetTypeMembers())
        {
            WalkType(nested, compilation, models, semanticByMessage, conflicted);
        }
    }

    /// <summary>Records the reach each tenancy definition contract a type implements declares for its message.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="models">The semantic models built so far, by syntax tree.</param>
    /// <param name="semanticByMessage">The requirement each tenancy definition declares for its message.</param>
    /// <param name="conflicted">The messages whose definitions disagree.</param>
    private static void Collect(
        INamedTypeSymbol type,
        Compilation compilation,
        Dictionary<SyntaxTree, SemanticModel?> models,
        Dictionary<INamedTypeSymbol, Requirement> semanticByMessage,
        HashSet<INamedTypeSymbol> conflicted)
    {
        var messages = new List<INamedTypeSymbol>();
        foreach (var contract in type.AllInterfaces)
        {
            var original = contract.OriginalDefinition;
            if (original.Name.Equals("ITenancyDefinition", StringComparison.Ordinal)
                && contract.TypeArguments.Length == 1
                && contract.TypeArguments[0] is INamedTypeSymbol message)
            {
                messages.Add(message);
            }
            else if (original.Name.Equals("IMessageDefinition", StringComparison.Ordinal)
                && contract.TypeArguments.Length == 2
                && contract.TypeArguments[0] is INamedTypeSymbol definitionMessage
                && contract.TypeArguments[1] is INamedTypeSymbol declaration
                && declaration.Name.Equals("TenancyDeclaration", StringComparison.Ordinal))
            {
                messages.Add(definitionMessage);
            }
        }

        if (messages.Count == 0)
        {
            return;
        }

        var requirement = RequirementOfDefinition(type, compilation, models);
        var attributed = RequirementOfAttribute(type);
        if (requirement == Requirement.Unknown)
        {
            requirement = attributed;
        }
        else if (attributed != Requirement.Unknown && attributed != requirement)
        {
            requirement = Requirement.Unknown;
        }

        foreach (var message in messages)
        {
            Record(message, requirement, semanticByMessage, conflicted);
        }
    }

    /// <summary>Returns the requirement the Tenancy member of a definition type declares.</summary>
    /// <param name="type">The tenancy definition type under inspection.</param>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="models">The semantic models built so far, by syntax tree.</param>
    /// <returns>The declared requirement, or unknown when no factory call resolves cleanly.</returns>
    private static Requirement RequirementOfDefinition(
        INamedTypeSymbol type,
        Compilation compilation,
        Dictionary<SyntaxTree, SemanticModel?> models)
    {
        var found = Requirement.Unknown;
        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (!IsTenancyMember(member))
                {
                    continue;
                }

                foreach (var reference in member.DeclaringSyntaxReferences)
                {
                    var syntax = reference.GetSyntax();
                    var scanned = ScanForFactory(syntax, tree => ModelOf(compilation, models, tree), new HashSet<string>(StringComparer.Ordinal), 0);
                    if (scanned == Requirement.Unknown)
                    {
                        continue;
                    }

                    if (found != Requirement.Unknown && found != scanned)
                    {
                        return Requirement.Unknown;
                    }

                    found = scanned;
                }
            }
        }

        return found;
    }

    /// <summary>Returns true when the symbol is the Tenancy property or field a definition declares; otherwise false.</summary>
    /// <param name="member">The symbol under inspection.</param>
    /// <returns>True for a Tenancy member, including an explicit interface implementation of it.</returns>
    private static bool IsTenancyMember(ISymbol member)
    {
        var isTenancy = member switch
        {
            IPropertySymbol property => property.Name.Equals("Tenancy", StringComparison.Ordinal)
                || property.Name.EndsWith("Tenancy", StringComparison.Ordinal)
                || ImplementsTenancy(property),
            IFieldSymbol field => field.Name.Equals("Tenancy", StringComparison.Ordinal)
                || field.Name.EndsWith("Tenancy", StringComparison.Ordinal),
            _ => false,
        };
        return isTenancy;
    }

    /// <summary>Returns true when the property explicitly implements a Tenancy member; otherwise false.</summary>
    /// <param name="property">The property under inspection.</param>
    /// <returns>True when an explicit implementation names Tenancy.</returns>
    private static bool ImplementsTenancy(IPropertySymbol property)
    {
        foreach (var implementation in property.ExplicitInterfaceImplementations)
        {
            if (implementation.Name.Equals("Tenancy", StringComparison.Ordinal)
                || implementation.Name.EndsWith("Tenancy", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the semantic model for a syntax tree in the compilation, building and caching it on first use.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="models">The semantic models built so far, by syntax tree.</param>
    /// <param name="tree">The syntax tree under inspection.</param>
    /// <returns>The semantic model, or null when the tree is not in the compilation.</returns>
    private static SemanticModel? ModelOf(Compilation compilation, Dictionary<SyntaxTree, SemanticModel?> models, SyntaxTree tree)
    {
        if (models.TryGetValue(tree, out var cached))
        {
            return cached;
        }

        SemanticModel? model = null;
        foreach (var candidate in compilation.SyntaxTrees)
        {
            if (ReferenceEquals(candidate, tree))
            {
                model = compilation.GetSemanticModel(tree);
                break;
            }
        }

        models[tree] = model;
        return model;
    }

    /// <summary>Scans a syntax subtree for calls and properties of TenancyDeclaration that resolve to one requirement.</summary>
    /// <param name="node">The syntax under inspection.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null when it cannot resolve symbols.</param>
    /// <param name="visitedHelpers">The helper methods already traced on this path.</param>
    /// <param name="depth">How many helper hops the scan has taken.</param>
    /// <returns>The single requirement every resolved factory names, or unknown.</returns>
    private static Requirement ScanForFactory(
        SyntaxNode node,
        Func<SyntaxTree, SemanticModel?> modelFor,
        HashSet<string> visitedHelpers,
        int depth)
    {
        var found = new HashSet<Requirement>();
        foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
        {
            var helperRequirement = RequirementFromInvocation(invocation, modelFor(invocation.SyntaxTree), modelFor, visitedHelpers, depth);
            if (helperRequirement != Requirement.Unknown)
            {
                found.Add(helperRequirement);
            }

            if (found.Count > 1)
            {
                return Requirement.Unknown;
            }
        }

        foreach (var access in node.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            var model = modelFor(access.SyntaxTree);
            if (model?.GetSymbolInfo(access).Symbol is IPropertySymbol property
                && property.ContainingType?.Name.Equals("TenancyDeclaration", StringComparison.Ordinal) == true)
            {
                var mapped = MapFactoryName(property.Name);
                if (mapped != Requirement.Unknown)
                {
                    found.Add(mapped);
                }
            }
            else if (model is null && access.Name.Identifier.ValueText.Equals("Required", StringComparison.Ordinal)
                && access.Expression.ToString().IndexOf("TenancyDeclaration", StringComparison.Ordinal) >= 0)
            {
                found.Add(Requirement.Required);
            }

            if (found.Count > 1)
            {
                return Requirement.Unknown;
            }
        }

        return found.Count == 1 ? SingleOf(found) : Requirement.Unknown;
    }

    /// <summary>Returns the one requirement in a set holding exactly one value.</summary>
    /// <param name="requirements">The requirements found.</param>
    /// <returns>The single requirement.</returns>
    private static Requirement SingleOf(HashSet<Requirement> requirements)
    {
        foreach (var requirement in requirements)
        {
            return requirement;
        }

        return Requirement.Unknown;
    }

    /// <summary>Returns the requirement an invocation resolves to, tracing a same-compilation helper that returns a tenancy declaration.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="model">The semantic model for the tree, or null when it cannot resolve symbols.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null when it cannot resolve symbols.</param>
    /// <param name="visitedHelpers">The helper methods already traced on this path.</param>
    /// <param name="depth">How many helper hops the scan has taken.</param>
    /// <returns>The requirement the invocation names, or unknown.</returns>
    private static Requirement RequirementFromInvocation(
        InvocationExpressionSyntax invocation,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        HashSet<string> visitedHelpers,
        int depth)
    {
        var method = model?.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        if (method is not null)
        {
            if (method.ContainingType?.Name.Equals("TenancyDeclaration", StringComparison.Ordinal) == true)
            {
                return MapFactoryName(method.Name);
            }

            if (depth < 3
                && method.ReturnType?.Name.Equals("TenancyDeclaration", StringComparison.Ordinal) == true
                && method.DeclaringSyntaxReferences.Length > 0)
            {
                var key = method.ToDisplayString() + "@" + method.Locations[0].SourceSpan.Start;
                if (!visitedHelpers.Add(key))
                {
                    return Requirement.Unknown;
                }

                var syntax = method.DeclaringSyntaxReferences[0].GetSyntax();
                return ScanForFactory(syntax, modelFor, visitedHelpers, depth + 1);
            }

            return Requirement.Unknown;
        }

        var name = InvocationName(invocation);
        if (name is not null && invocation.Expression.ToString().IndexOf("TenancyDeclaration", StringComparison.Ordinal) >= 0)
        {
            return MapFactoryName(name);
        }

        return Requirement.Unknown;
    }

    /// <summary>Returns the invoked method name a syntax expression carries, or null when it carries none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The method name.</returns>
    private static string? InvocationName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Returns the requirement a tenancy attribute on a symbol states.</summary>
    /// <param name="symbol">The symbol under inspection.</param>
    /// <returns>The attributed requirement, or unknown.</returns>
    private static Requirement RequirementOfAttribute(ISymbol symbol)
    {
        var found = Requirement.Unknown;
        foreach (var attribute in symbol.GetAttributes())
        {
            var attributeName = attribute.AttributeClass?.Name ?? string.Empty;
            if (!attributeName.Equals("TenancyAttribute", StringComparison.Ordinal)
                && !attributeName.Equals("Tenancy", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var argument in attribute.ConstructorArguments)
            {
                var mapped = MapTypedConstant(argument);
                if (mapped == Requirement.Unknown)
                {
                    continue;
                }

                if (found != Requirement.Unknown && found != mapped)
                {
                    return Requirement.Unknown;
                }

                found = mapped;
            }

            foreach (var named in attribute.NamedArguments)
            {
                var mapped = MapTypedConstant(named.Value);
                if (mapped != Requirement.Unknown)
                {
                    if (found != Requirement.Unknown && found != mapped)
                    {
                        return Requirement.Unknown;
                    }

                    found = mapped;
                }
            }
        }

        return found;
    }

    /// <summary>Returns the requirement an attribute argument states.</summary>
    /// <param name="argument">The attribute argument under inspection.</param>
    /// <returns>The mapped requirement, or unknown.</returns>
    private static Requirement MapTypedConstant(TypedConstant argument)
    {
        if (argument.Value is string text)
        {
            return MapRequirementName(text);
        }

        if (argument.Kind == TypedConstantKind.Enum && argument.Type is INamedTypeSymbol enumType)
        {
            foreach (var member in enumType.GetMembers())
            {
                if (member is IFieldSymbol { IsConst: true } field
                    && field.ConstantValue is not null
                    && field.ConstantValue.Equals(argument.Value))
                {
                    return MapRequirementName(field.Name);
                }
            }
        }

        return Requirement.Unknown;
    }

    /// <summary>Maps a tenancy factory, attribute, or record name to its requirement.</summary>
    /// <param name="name">The factory, attribute, or record tenant name under inspection.</param>
    /// <returns>The requirement the name states, or unknown.</returns>
    private static Requirement MapFactoryName(string name) => MapRequirementName(name);

    /// <summary>Maps a tenancy name to its requirement.</summary>
    /// <param name="name">The tenancy name under inspection.</param>
    /// <returns>The requirement the name states, or unknown.</returns>
    private static Requirement MapRequirementName(string name) => name switch
    {
        "Required" or "TenantScoped" or "Own" or "OwnTenant" or "RequiredTenant" or "own" => Requirement.Required,
        "CrossTenant" or "Cross" or "Any" or "AnyTenant" or "Optional" or "cross" or "any" => Requirement.CrossTenant,
        "None" or "NoTenant" or "Public" or "Exempt" or "NoTenancy" or "none" or "public" => Requirement.NoTenant,
        _ => Requirement.Unknown,
    };

    /// <summary>Resolves the requirement the consumer records state for a message.</summary>
    /// <param name="message">The message type under inspection.</param>
    /// <param name="contextType">The handler or dispatching type, or null.</param>
    /// <returns>The recorded requirement, or unknown.</returns>
    private Requirement ResolveFromRecords(INamedTypeSymbol message, INamedTypeSymbol? contextType)
    {
        var loaded = records.Value;
        if (loaded is null)
        {
            return Requirement.Unknown;
        }

        var marked = RequirementFromMarks([message, contextType], loaded);
        if (marked != Requirement.Unknown)
        {
            return marked;
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        AddKeys(keys, message.Name);
        if (contextType is not null)
        {
            AddKeys(keys, contextType.Name);
        }

        var found = Requirement.Unknown;
        foreach (var record in loaded.Index.ByType(RecordTypes.UseCase))
        {
            if (record is not IndexRecord page || !keys.Contains(KeyOfUseCase(page.Id)))
            {
                continue;
            }

            var requirement = RequirementFromRecord(page);
            if (requirement == Requirement.Unknown)
            {
                continue;
            }

            if (found != Requirement.Unknown && found != requirement)
            {
                return Requirement.Unknown;
            }

            found = requirement;
        }

        return found;
    }

    /// <summary>Returns the requirement the use-case marks on the given types name.</summary>
    /// <param name="types">The message and context types, either of which may be null.</param>
    /// <param name="loaded">The consumer records.</param>
    /// <returns>The marked requirement, or unknown when the marks disagree or name none.</returns>
    private static Requirement RequirementFromMarks(INamedTypeSymbol?[] types, CompilationRecords loaded)
    {
        var found = Requirement.Unknown;
        foreach (var type in types)
        {
            if (type is null)
            {
                continue;
            }

            foreach (var reference in type.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is not MemberDeclarationSyntax member)
                {
                    continue;
                }

                foreach (var mark in MarkReader.Read(member))
                {
                    if (mark.Verb != MarkVerb.Implements
                        || !mark.RecordId.StartsWith(RecordTypes.UseCase + "/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (loaded.Index.ById(mark.RecordId) is IndexRecord page
                        && page.Type == RecordTypes.UseCase)
                    {
                        var requirement = RequirementFromRecord(page);
                        if (requirement == Requirement.Unknown)
                        {
                            continue;
                        }

                        if (found != Requirement.Unknown && found != requirement)
                        {
                            return Requirement.Unknown;
                        }

                        found = requirement;
                    }
                }
            }
        }

        return found;
    }

    /// <summary>Returns the requirement a use-case record states in its access tenant field.</summary>
    /// <param name="page">The use-case record under inspection.</param>
    /// <returns>The recorded requirement, or unknown.</returns>
    private static Requirement RequirementFromRecord(IndexRecord page)
    {
        if (page.Tree.TryGetProperty(RecordFields.Access, out var access)
            && access.Kind == JsonKind.Object
            && access.TryGetProperty(RecordFields.Tenant, out var tenant)
            && tenant.GetString() is string tenantText)
        {
            return MapRequirementName(tenantText);
        }

        return Requirement.Unknown;
    }

    /// <summary>Adds the normalized name keys a message or handler type name may match a use-case record by.</summary>
    /// <param name="keys">The keys being built.</param>
    /// <param name="typeName">The type name under inspection.</param>
    private static void AddKeys(HashSet<string> keys, string typeName)
    {
        keys.Add(NormalizeKey(typeName));
        var stripped = StripSuffixes(typeName);
        keys.Add(NormalizeKey(stripped));
    }

    /// <summary>Returns the normalized key of a use-case identifier: its name segment without separators or case.</summary>
    /// <param name="id">The use-case identifier under inspection.</param>
    /// <returns>The normalized key.</returns>
    private static string KeyOfUseCase(string id)
    {
        var slash = id.IndexOf('/');
        var name = slash >= 0 ? id.Substring(slash + 1) : id;
        var dot = name.LastIndexOf('.');
        if (dot >= 0)
        {
            name = name.Substring(dot + 1);
        }

        return NormalizeKey(name);
    }

    /// <summary>Returns a name without separators or case, so ListExpenses matches list-expenses.</summary>
    /// <param name="name">The name under inspection.</param>
    /// <returns>The normalized key.</returns>
    private static string NormalizeKey(string name)
    {
        var builder = new System.Text.StringBuilder(name.Length);
        foreach (var character in name)
        {
            if (character is '-' or '_' or '.')
            {
                continue;
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    /// <summary>Strips the message, handler, and definition suffixes a type name carries.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>The name without its suffixes.</returns>
    private static string StripSuffixes(string name)
    {
        var stripped = name;
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var suffix in new[]
            {
                "TenancyDefinition", "QueryHandler", "CommandHandler", "Handler", "Definition", "Query", "Command",
            })
            {
                if (stripped.Length > suffix.Length && stripped.EndsWith(suffix, StringComparison.Ordinal))
                {
                    stripped = stripped.Substring(0, stripped.Length - suffix.Length);
                    changed = true;
                }
            }
        }

        return stripped;
    }
}
