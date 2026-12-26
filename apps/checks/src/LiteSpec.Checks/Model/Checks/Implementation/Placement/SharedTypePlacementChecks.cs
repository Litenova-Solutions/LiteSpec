using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the placement of domain services: a type in a module Domain Services folder with no consumer, or consumed by only one use case while operating on at most one aggregate root, belongs in that use case folder or not at all.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every type in a module Domain Services folder with no consumer, or consumed by only one use case, directly or through another service, while operating on at most one aggregate root: a service that spans no second use case and no second aggregate root belongs in the use case folder that uses it.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="domain">The absolute Domain folder of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckSharedTypePlacement(ConsumerConfig config, string domain, List<Finding> findings, ProjectModel? model = null)
    {
        var services = Path.Combine(domain, "Services");

        if (!Directory.Exists(services))
        {
            return;
        }

        var declared = ServiceTypesOf(services, model);

        if (declared.Count == 0)
        {
            return;
        }

        var module = Directory.GetParent(domain)?.FullName;

        if (module is not { Length: > 0 } || !Directory.Exists(module))
        {
            return;
        }

        var consumers = ConsumerIdentifiersOf(module, services, model);
        var serviceFiles = declared.Select(service => service.File).Distinct(StringComparer.Ordinal).ToDictionary(file => file, file => FileIdentifiersOf(file, model), StringComparer.Ordinal);
        var rootIndex = AggregateRootIndexOf(domain, model);
        var serviceRoots = serviceFiles.Keys.ToDictionary(file => file, file => ReferencedRootsOf(file, rootIndex, model), StringComparer.Ordinal);
        var reach = new ServiceReach(module, declared, consumers, serviceFiles, serviceRoots);

        foreach (var service in declared.OrderBy(candidate => candidate.File, StringComparer.Ordinal).ThenBy(candidate => candidate.Line).ThenBy(candidate => candidate.Name, StringComparer.Ordinal))
        {
            if (!reach.IsConsumed(service))
            {
                findings.Add(new Finding("shared-type-unused", $"Type '{service.Name}' in '{PathText.Relative(config.Root, service.File)}' has no consumer; delete it or move it into the use case folder that needs it.", service.File, service.Line, null));
                continue;
            }

            if (reach.SpansAggregates(service))
            {
                continue;
            }

            var homes = reach.HomesOf(service);

            if (homes.Count <= 1)
            {
                findings.Add(new Finding("shared-type-placement-wide", SharedTypeMessage(config, service, homes), service.File, service.Line, null));
            }
        }
    }

    /// <summary>The resolved aggregate root types of one module Domain: every type under an aggregate folder that derives an AggregateRoot base, proven by its Roslyn symbol when the model holds a compilation and by the closed base lists of its syntax trees otherwise, plus every type the model marks as an aggregate root and the root type each aggregate folder declares directly.</summary>
    /// <param name="domain">The absolute Domain folder of one module.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees and, when semantic mode ran, their compilation.</param>
    /// <returns>The qualified names of the aggregate root types and, by simple name, the qualified names each simple name resolves to.</returns>
    private static (HashSet<string> Qualified, Dictionary<string, HashSet<string>> BySimple) AggregateRootIndexOf(string domain, ProjectModel? model = null)
    {
        var qualified = new HashSet<string>(StringComparer.Ordinal);
        var declared = new List<(TypeDeclarationSyntax Node, SyntaxTree Tree, string Simple, string Name, List<string> Bases, string Folder, bool Direct)>();

        foreach (var aggregate in ChildFolders(domain))
        {
            var folder = Path.GetFileName(aggregate);

            if (string.Equals(folder, "Services", StringComparison.OrdinalIgnoreCase)
                || string.Equals(folder, "Rulebooks", StringComparison.OrdinalIgnoreCase)
                || string.Equals(folder, "Values", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var file in SourceFilesUnder(aggregate, model))
            {
                SyntaxTree tree;

                try
                {
                    tree = TreeOf(model, file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                var direct = string.Equals(Path.GetDirectoryName(file), aggregate, StringComparison.OrdinalIgnoreCase);

                foreach (var node in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (node.Identifier.IsMissing || node.Identifier.Span.Length == 0)
                    {
                        continue;
                    }

                    var bases = node.BaseList is null
                        ? []
                        : node.BaseList.Types.Select(baseType => SimpleNameOfType(baseType.Type)).Where(baseName => baseName.Length > 0).ToList();
                    declared.Add((node, tree, node.Identifier.ValueText, QualifiedNameOf(node), bases, folder, direct));
                }
            }
        }

        if (model?.BackendSemantics is { } semantics)
        {
            foreach (var candidate in declared)
            {
                if (semantics.ModelFor(candidate.Tree)?.GetDeclaredSymbol(candidate.Node) is INamedTypeSymbol symbol && IsAggregateRootSymbol(symbol))
                {
                    qualified.Add(symbol.ToDisplayString());
                }
            }
        }

        var rootSimples = new HashSet<string>(StringComparer.Ordinal);
        var changed = true;

        while (changed)
        {
            changed = false;

            foreach (var candidate in declared)
            {
                if (!rootSimples.Contains(candidate.Simple)
                    && candidate.Bases.Any(baseName => baseName.StartsWith("AggregateRoot", StringComparison.Ordinal) || rootSimples.Contains(baseName)))
                {
                    rootSimples.Add(candidate.Simple);
                    changed = true;
                }
            }
        }

        foreach (var candidate in declared)
        {
            if (rootSimples.Contains(candidate.Simple)
                || (candidate.Direct && string.Equals(candidate.Simple, SingularOf(candidate.Folder), StringComparison.Ordinal)))
            {
                qualified.Add(candidate.Name);
            }
        }

        if (model is not null)
        {
            foreach (var element in model.Code.Elements.Where(element => element.Kind == CodeKind.AggregateRoot))
            {
                qualified.Add(element.QualifiedName ?? element.Class);
            }
        }

        var bySimple = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var name in qualified)
        {
            var simple = name[(name.LastIndexOf('.') + 1)..];

            if (!bySimple.TryGetValue(simple, out var held))
            {
                held = [];
                bySimple[simple] = held;
            }

            held.Add(name);
        }

        return (qualified, bySimple);
    }

    /// <summary>Whether a type symbol derives an AggregateRoot base anywhere in its base chain, generic definitions included.</summary>
    /// <param name="symbol">The declared type symbol to inspect.</param>
    /// <returns>True when a base type is an AggregateRoot type; otherwise false.</returns>
    private static bool IsAggregateRootSymbol(INamedTypeSymbol symbol)
    {
        for (var current = symbol.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name.StartsWith("AggregateRoot", StringComparison.Ordinal)
                || current.OriginalDefinition.Name.StartsWith("AggregateRoot", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The distinct aggregate root types one file operates on: every type syntax in the file whose Roslyn symbol is a known aggregate root, or whose simple name resolves to exactly one known aggregate root when no compilation binds the file.</summary>
    /// <param name="file">The absolute C# file to inspect.</param>
    /// <param name="roots">The known aggregate root types by qualified and simple name.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees and, when semantic mode ran, their compilation.</param>
    /// <returns>The qualified names of the aggregate roots the file references; a file that cannot be read reads as empty.</returns>
    private static HashSet<string> ReferencedRootsOf(string file, (HashSet<string> Qualified, Dictionary<string, HashSet<string>> BySimple) roots, ProjectModel? model = null)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        SyntaxTree tree;

        try
        {
            tree = TreeOf(model, file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return found;
        }

        if (model?.BackendSemantics?.ModelFor(tree) is { } semantic)
        {
            foreach (var type in tree.GetRoot().DescendantNodes().OfType<TypeSyntax>())
            {
                if (semantic.GetSymbolInfo(type).Symbol is INamedTypeSymbol symbol)
                {
                    var display = symbol.ToDisplayString();

                    if (roots.Qualified.Contains(display))
                    {
                        found.Add(display);
                    }
                    else if (roots.Qualified.Contains(symbol.OriginalDefinition.ToDisplayString()))
                    {
                        found.Add(symbol.OriginalDefinition.ToDisplayString());
                    }
                }
            }
        }

        foreach (var type in tree.GetRoot().DescendantNodes().OfType<TypeSyntax>())
        {
            var simple = SimpleNameOfType(type);

            if (simple.Length > 0 && roots.BySimple.TryGetValue(simple, out var candidates) && candidates.Count == 1)
            {
                found.UnionWith(candidates);
            }
        }

        return found;
    }

    /// <summary>The simple name the outermost name of one type syntax states: the last segment of a qualified name, the identifier of a generic name without its arguments, and the identifier of a plain name.</summary>
    /// <param name="type">The type syntax to read.</param>
    /// <returns>The simple type name, or empty when the syntax states none.</returns>
    private static string SimpleNameOfType(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleNameOfType(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleNameOfType(alias.Name),
        _ => type.DescendantNodesAndSelf().OfType<SimpleNameSyntax>().LastOrDefault()?.Identifier.ValueText ?? "",
    };

    /// <summary>The namespace-qualified name one type declaration states, containing types included.</summary>
    /// <param name="node">The type declaration to name.</param>
    /// <returns>The qualified name in dotted form.</returns>
    private static string QualifiedNameOf(TypeDeclarationSyntax node)
    {
        var parts = new List<string>();

        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is TypeDeclarationSyntax containing && !containing.Identifier.IsMissing)
            {
                parts.Add(containing.Identifier.ValueText);
            }
            else if (current is BaseNamespaceDeclarationSyntax space)
            {
                parts.Add(space.Name.ToString());
            }
        }

        parts.Reverse();
        parts.Add(node.Identifier.ValueText);

        return string.Join(".", parts);
    }

    /// <summary>The C# files under a folder and its subfolders, skipping build output.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The files in ordinal order; a folder that cannot be read reads as empty.</returns>
    private static List<string> SourceFilesUnder(string folder, ProjectModel? model = null)
    {
        try
        {
            return CsFilesUnder(model, folder)
                .Where(file => !PathText.Relative(folder, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    ///     Who consumes each Domain service type: the module files outside Services that name it, and the Services files
    ///     that name it, which pass on the consumers of the types they declare. A service named only by a second service
    ///     serves the use cases of that service.
    /// </summary>
    /// <param name="module">The absolute module folder.</param>
    /// <param name="declared">Every type the Services folder declares.</param>
    /// <param name="consumers">The identifier names of each module file outside Services.</param>
    /// <param name="serviceFiles">The identifier names of each Services file.</param>
    /// <param name="serviceRoots">The aggregate root types each Services file operates on, by resolved symbol.</param>
    private sealed class ServiceReach(string module, List<ServiceType> declared, List<(string File, HashSet<string> Names)> consumers, Dictionary<string, HashSet<string>> serviceFiles, Dictionary<string, HashSet<string>> serviceRoots)
    {
        /// <summary>Whether any module file names the service type, a second Services file or its own file included.</summary>
        /// <param name="service">The service type under test.</param>
        /// <returns>True when a file names the type; otherwise false.</returns>
        public bool IsConsumed(ServiceType service) =>
            IsConsumedCore(service, new HashSet<string>(StringComparer.Ordinal) { service.File + "#" + service.Name });

        /// <summary>Whether the service type or any Services type that consumes it operates on two or more distinct aggregate roots, proven by the resolved symbols of its file.</summary>
        /// <param name="service">The service type under test.</param>
        /// <returns>True when the type or a consuming service operates on at least two aggregate roots; otherwise false.</returns>
        public bool SpansAggregates(ServiceType service)
        {
            var roots = new HashSet<string>(StringComparer.Ordinal);
            CollectRoots(service, roots, new HashSet<string>(StringComparer.Ordinal) { service.File + "#" + service.Name });

            return roots.Count >= 2;
        }

        /// <summary>The distinct use case homes the service type serves, directly or through the Services files that name it.</summary>
        /// <param name="service">The service type under test.</param>
        /// <returns>The use case homes in ordinal order.</returns>
        public List<string> HomesOf(ServiceType service)
        {
            var homes = new SortedSet<string>(StringComparer.Ordinal);
            Collect(service, homes, new HashSet<string>(StringComparer.Ordinal) { service.File + "#" + service.Name });

            return [.. homes];
        }

        /// <summary>Whether the service type is named outside Services, directly or through another Services file.</summary>
        /// <param name="service">The service type under test.</param>
        /// <param name="visited">The service types already checked, by file and name.</param>
        /// <returns>True when a consumer reaches the type; otherwise false.</returns>
        private bool IsConsumedCore(ServiceType service, HashSet<string> visited)
        {
            if (consumers.Any(consumer => consumer.Names.Contains(service.Name)))
            {
                return true;
            }

            foreach (var file in serviceFiles.Where(file => file.Value.Contains(service.Name)).Select(file => file.Key))
            {
                if (!string.Equals(file, service.File, StringComparison.Ordinal))
                {
                    return true;
                }

                foreach (var other in declared.Where(other => string.Equals(other.File, file, StringComparison.Ordinal) && !string.Equals(other.Name, service.Name, StringComparison.Ordinal)))
                {
                    if (visited.Add(other.File + "#" + other.Name) && IsConsumedCore(other, visited))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Adds the aggregate roots the service file operates on and the roots every consuming Services file operates on, following each naming Services file to the types it declares.</summary>
        /// <param name="service">The service type whose roots are collected.</param>
        /// <param name="roots">The aggregate root types found so far.</param>
        /// <param name="visited">The service types already followed, by file and name.</param>
        private void CollectRoots(ServiceType service, HashSet<string> roots, HashSet<string> visited)
        {
            if (serviceRoots.TryGetValue(service.File, out var own))
            {
                roots.UnionWith(own);
            }

            foreach (var file in serviceFiles.Where(file => file.Value.Contains(service.Name)).Select(file => file.Key))
            {
                foreach (var passing in declared.Where(other => string.Equals(other.File, file, StringComparison.Ordinal)))
                {
                    if (visited.Add(passing.File + "#" + passing.Name))
                    {
                        CollectRoots(passing, roots, visited);
                    }
                }
            }
        }

        /// <summary>Adds the use case homes of every file naming the service, following each naming Services file to the consumers of the types it declares.</summary>
        /// <param name="service">The service type whose consumers are collected.</param>
        /// <param name="homes">The homes found so far.</param>
        /// <param name="visited">The service types already followed, by file and name.</param>
        private void Collect(ServiceType service, SortedSet<string> homes, HashSet<string> visited)
        {
            foreach (var consumer in consumers.Where(consumer => consumer.Names.Contains(service.Name)))
            {
                if (UseCaseHomeOf(module, consumer.File) is string home)
                {
                    homes.Add(home);
                }
            }

            foreach (var file in serviceFiles.Where(file => file.Value.Contains(service.Name)).Select(file => file.Key))
            {
                foreach (var passing in declared.Where(other => string.Equals(other.File, file, StringComparison.Ordinal)))
                {
                    if (visited.Add(passing.File + "#" + passing.Name))
                    {
                        Collect(passing, homes, visited);
                    }
                }
            }
        }
    }

    /// <summary>The message for a service with one or no use case consumer: it names the single use case when one consumes it, and the missing use case consumer otherwise.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="service">The declared service type under test.</param>
    /// <param name="homes">The distinct use case homes of the using files.</param>
    /// <returns>The finding message.</returns>
    private static string SharedTypeMessage(ConsumerConfig config, ServiceType service, List<string> homes)
    {
        var relative = PathText.Relative(config.Root, service.File);

        if (homes.Count == 1)
        {
            return $"Type '{service.Name}' in '{relative}' is consumed only by use case '{homes[0]}' and operates on one aggregate root at most; move it into that aggregate's Domain UseCases folder for the use case when it holds a Domain rule, or into the use case's Application folder when it holds none.";
        }

        return $"Type '{service.Name}' in '{relative}' has no use-case consumer; move it into the use case folder that needs it or delete it.";
    }

    /// <summary>
    ///     The use case home of a module file: its aggregate and use case folders, or null when the file sits in no use
    ///     case folder. Under <c>Application/UseCases/</c> an aggregate folder groups its use cases, so the home is the
    ///     use case folder below it; a module use case sits directly in <c>Application/UseCases/</c> and holds its own
    ///     message file.
    /// </summary>
    /// <param name="module">The absolute module folder.</param>
    /// <param name="file">The absolute file under the module.</param>
    /// <returns>The use case home, or null when the file sits outside every use case folder.</returns>
    private static string? UseCaseHomeOf(string module, string file)
    {
        var segments = PathText.Relative(module, file).Split('/');

        if (segments.Length >= 4
            && string.Equals(segments[0], "Application", StringComparison.OrdinalIgnoreCase)
            && string.Equals(segments[1], "UseCases", StringComparison.OrdinalIgnoreCase))
        {
            return IsModuleUseCaseFolder(Path.Combine(module, "Application", "UseCases", segments[2])) || segments.Length == 4
                ? "Application:UseCases/" + segments[2]
                : "Application:UseCases/" + segments[2] + "/" + segments[3];
        }

        for (var index = 0; index + 2 < segments.Length; index++)
        {
            if (string.Equals(segments[index], "UseCases", StringComparison.OrdinalIgnoreCase))
            {
                return segments[index - 1] + "/UseCases/" + segments[index + 1];
            }
        }

        if (segments.Length >= 3
            && (string.Equals(segments[0], "Application", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segments[0], "WebApi", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segments[0], "Mcp", StringComparison.OrdinalIgnoreCase)))
        {
            return segments[0] + ":" + segments[1] + "/" + segments[2];
        }

        return null;
    }

    /// <summary>Whether a folder directly under <c>Application/UseCases/</c> is a module use case: it holds its own command or query message file.</summary>
    /// <param name="folder">The absolute folder under <c>Application/UseCases/</c>.</param>
    /// <returns>True when the folder holds <c>{Folder}Command.cs</c> or <c>{Folder}Query.cs</c>; otherwise false.</returns>
    private static bool IsModuleUseCaseFolder(string folder)
    {
        var name = Path.GetFileName(folder);

        return File.Exists(Path.Combine(folder, name + "Command.cs")) || File.Exists(Path.Combine(folder, name + "Query.cs"));
    }

    /// <summary>The type names each module file outside Services states anywhere in its text, by file.</summary>
    /// <param name="module">The absolute module folder to read.</param>
    /// <param name="services">The absolute Services folder whose own files never count as consumers.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The identifier names of each file; a file that cannot be read reads as empty.</returns>
    private static List<(string File, HashSet<string> Names)> ConsumerIdentifiersOf(string module, string services, ProjectModel? model = null)
    {
        var consumers = new List<(string File, HashSet<string> Names)>();
        List<string> files;

        try
        {
            files = CsFilesUnder(model, module)
                .Where(file => !IsUnder(file, services))
                .Where(file => !PathText.Relative(module, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return consumers;
        }

        foreach (var file in files)
        {
            consumers.Add((file, FileIdentifiersOf(file, model)));
        }

        return consumers;
    }

    /// <summary>Whether the file sits under the folder.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <param name="folder">The absolute folder path.</param>
    /// <returns>True when the file sits under the folder; otherwise false.</returns>
    private static bool IsUnder(string file, string folder)
    {
        var relative = PathText.Relative(folder, file);

        return !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }

    /// <summary>The identifier names one C# file states anywhere in its text.</summary>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The identifier names; a file that cannot be read reads as empty.</returns>
    private static HashSet<string> FileIdentifiersOf(string file, ProjectModel? model = null)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (!File.Exists(file))
        {
            return names;
        }

        SyntaxTree tree;

        try
        {
            tree = TreeOf(model, file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return names;
        }

        foreach (var identifier in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
        {
            if (!identifier.Identifier.IsMissing && identifier.Identifier.Span.Length > 0)
            {
                names.Add(identifier.Identifier.ValueText);
            }
        }

        return names;
    }

    /// <summary>One type a C# file declares: its simple name, file and line.</summary>
    /// <param name="Name">The simple type name as declared.</param>
    /// <param name="File">The file declaring the type.</param>
    /// <param name="Line">The 1-based line of the type name.</param>
    private sealed record ServiceType(string Name, string File, int Line);

    /// <summary>The types the C# files in one Services folder and its concept folders declare, in no fixed order.</summary>
    /// <param name="services">The absolute Services folder under Domain.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>Each declared type with its file and line; a file that cannot be read reads as empty.</returns>
    private static List<ServiceType> ServiceTypesOf(string services, ProjectModel? model = null)
    {
        var types = new List<ServiceType>();

        foreach (var file in SourceFilesUnder(services, model))
        {
            if (!File.Exists(file))
            {
                continue;
            }

            SyntaxTree tree;

            try
            {
                tree = TreeOf(model, file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var declared in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declared.Identifier.IsMissing
                    || declared.Identifier.Span.Length == 0
                    || IsPrivateNested(declared))
                {
                    continue;
                }

                var line = tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
                types.Add(new ServiceType(declared.Identifier.ValueText, file, line));
            }

            foreach (var declared in tree.GetRoot().DescendantNodes().OfType<EnumDeclarationSyntax>())
            {
                if (declared.Identifier.IsMissing
                    || declared.Identifier.Span.Length == 0
                    || IsPrivateNested(declared))
                {
                    continue;
                }

                var line = tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
                types.Add(new ServiceType(declared.Identifier.ValueText, file, line));
            }
        }

        return types;
    }

    /// <summary>Whether a type declaration is nested inside another type and marked private: a private nested helper serves only its enclosing type and is not a shared service type.</summary>
    /// <param name="declared">The type or enum declaration to inspect.</param>
    /// <returns>True when nested inside a type declaration with a private modifier; otherwise false.</returns>
    private static bool IsPrivateNested(BaseTypeDeclarationSyntax declared) =>
        declared.Parent is TypeDeclarationSyntax
        && declared.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PrivateKeyword));
}
