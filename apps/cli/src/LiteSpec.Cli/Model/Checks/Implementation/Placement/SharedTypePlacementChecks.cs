using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the placement of domain services: a type in a module Domain Services folder with no consumer, or consumed by only one use case while naming the types of one aggregate at most, belongs in that use case folder or not at all.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every type in a module Domain Services folder with no consumer, or consumed by only one use case, directly or through another service, while naming the types of one aggregate at most: a service that spans no second use case and no second aggregate belongs in the use case folder that uses it.</summary>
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
        var aggregateTypes = AggregateTypesOf(domain, model);
        var reach = new ServiceReach(module, declared, consumers, serviceFiles);

        foreach (var service in declared.OrderBy(candidate => candidate.File, StringComparer.Ordinal).ThenBy(candidate => candidate.Line).ThenBy(candidate => candidate.Name, StringComparer.Ordinal))
        {
            if (!reach.IsConsumed(service))
            {
                findings.Add(new Finding("shared-type-unused", $"Type '{service.Name}' in '{PathText.Relative(config.Root, service.File)}' has no consumer; delete it or move it into the use case folder that needs it.", service.File, service.Line, null));
                continue;
            }

            if (reach.SpansAggregates(service, aggregateTypes))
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

    /// <summary>Whether a service file names the types of two or more aggregates of its module: its rule spans aggregates, and Domain/Services/ is the one Domain folder that may build the values and refusals of each.</summary>
    /// <param name="names">The identifier names the service file states.</param>
    /// <param name="aggregateTypes">The aggregate folder of each type the module's aggregate folders declare.</param>
    /// <returns>True when the file names types of at least two aggregates; otherwise false.</returns>
    private static bool SpansAggregates(HashSet<string> names, Dictionary<string, string> aggregateTypes) =>
        names
            .Select(name => aggregateTypes.TryGetValue(name, out var aggregate) ? aggregate : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Skip(1)
            .Any();

    /// <summary>The aggregate folder of each type the module Domain's aggregate folders declare; a name two aggregates declare keeps neither, since it names no single aggregate.</summary>
    /// <param name="domain">The absolute Domain folder of one module.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The aggregate folder name by declared type name.</returns>
    private static Dictionary<string, string> AggregateTypesOf(string domain, ProjectModel? model = null)
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        var shared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var aggregate in ChildFolders(domain))
        {
            var name = Path.GetFileName(aggregate);

            if (string.Equals(name, "Services", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Rulebooks", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Values", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var file in SourceFilesUnder(aggregate, model))
            {
                foreach (var type in DeclaredTypeNamesOf(file, model))
                {
                    if (owners.TryGetValue(type, out var owner) && !string.Equals(owner, name, StringComparison.Ordinal))
                    {
                        shared.Add(type);
                    }

                    owners[type] = name;
                }
            }
        }

        foreach (var type in shared)
        {
            owners.Remove(type);
        }

        return owners;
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

    /// <summary>The names of the types and enums one C# file declares.</summary>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The declared names; a file that cannot be read reads as empty.</returns>
    private static List<string> DeclaredTypeNamesOf(string file, ProjectModel? model = null)
    {
        SyntaxTree tree;

        try
        {
            tree = TreeOf(model, file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        return tree.GetRoot().DescendantNodes()
            .OfType<BaseTypeDeclarationSyntax>()
            .Where(declared => !declared.Identifier.IsMissing && declared.Identifier.Span.Length > 0)
            .Select(declared => declared.Identifier.ValueText)
            .ToList();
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
    private sealed class ServiceReach(string module, List<ServiceType> declared, List<(string File, HashSet<string> Names)> consumers, Dictionary<string, HashSet<string>> serviceFiles)
    {
        /// <summary>Whether any module file names the service type, a second Services file or its own file included.</summary>
        /// <param name="service">The service type under test.</param>
        /// <returns>True when a file names the type; otherwise false.</returns>
        public bool IsConsumed(ServiceType service) =>
            IsConsumedCore(service, new HashSet<string>(StringComparer.Ordinal) { service.File + "#" + service.Name });

        /// <summary>Whether the service type or any Services type that consumes it spans two or more aggregates.</summary>
        /// <param name="service">The service type under test.</param>
        /// <param name="aggregateTypes">The aggregate folder of each type the module's aggregate folders declare.</param>
        /// <returns>True when the type or a consuming service spans two or more aggregates; otherwise false.</returns>
        public bool SpansAggregates(ServiceType service, Dictionary<string, string> aggregateTypes) =>
            SpansAggregatesCore(service, aggregateTypes, new HashSet<string>(StringComparer.Ordinal) { service.File + "#" + service.Name });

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

        /// <summary>Whether the service file or any consuming Services file names types of at least two aggregates.</summary>
        /// <param name="service">The service type under test.</param>
        /// <param name="aggregateTypes">The aggregate folder of each type the module's aggregate folders declare.</param>
        /// <param name="visited">The service types already checked, by file and name.</param>
        /// <returns>True when the type or a consuming service spans two or more aggregates; otherwise false.</returns>
        private bool SpansAggregatesCore(ServiceType service, Dictionary<string, string> aggregateTypes, HashSet<string> visited)
        {
            if (ClosedFolderChecks.SpansAggregates(serviceFiles[service.File], aggregateTypes))
            {
                return true;
            }

            foreach (var file in serviceFiles.Where(file => file.Value.Contains(service.Name)).Select(file => file.Key))
            {
                foreach (var passing in declared.Where(other => string.Equals(other.File, file, StringComparison.Ordinal)))
                {
                    if (visited.Add(passing.File + "#" + passing.Name) && SpansAggregatesCore(passing, aggregateTypes, visited))
                    {
                        return true;
                    }
                }
            }

            return false;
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
            return $"Type '{service.Name}' in '{relative}' is consumed only by use case '{homes[0]}' and names the types of one aggregate at most; move it into that aggregate's Domain UseCases folder for the use case when it holds a Domain rule, or into the use case's Application folder when it holds none.";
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
