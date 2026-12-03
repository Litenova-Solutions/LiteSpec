using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the placement of domain services: a type in a module Domain Services folder with no consumer, or consumed by only one use case, belongs in that use case folder or not at all.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every type in a module Domain Services folder with no consumer, or consumed by only one use case: a service that spans no second use case belongs in the use case folder that uses it.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="domain">The absolute Domain folder of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckSharedTypePlacement(ConsumerConfig config, string domain, List<Finding> findings)
    {
        var services = Path.Combine(domain, "Services");

        if (!Directory.Exists(services))
        {
            return;
        }

        var declared = ServiceTypesOf(services);

        if (declared.Count == 0)
        {
            return;
        }

        var module = Directory.GetParent(domain)?.FullName;

        if (module is not { Length: > 0 } || !Directory.Exists(module))
        {
            return;
        }

        var consumers = ConsumerIdentifiersOf(module, services);

        foreach (var service in declared.OrderBy(candidate => candidate.File, StringComparer.Ordinal).ThenBy(candidate => candidate.Line).ThenBy(candidate => candidate.Name, StringComparer.Ordinal))
        {
            var usingFiles = consumers
                .Where(consumer => consumer.Names.Contains(service.Name))
                .Select(consumer => consumer.File)
                .Order(StringComparer.Ordinal)
                .ToList();

            if (usingFiles.Count == 0)
            {
                findings.Add(new Finding("shared-type-unused", $"Type '{service.Name}' in '{PathText.Relative(config.Root, service.File)}' has no consumer; delete it or move it into the use case folder that needs it.", service.File, service.Line, null));
                continue;
            }

            var homes = usingFiles
                .Select(file => UseCaseHomeOf(module, file))
                .Where(home => home is not null)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();

            if (homes.Count <= 1)
            {
                findings.Add(new Finding("shared-type-placement-wide", SharedTypeMessage(config, service, homes), service.File, service.Line, null));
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
            return $"Type '{service.Name}' in '{relative}' is consumed only by use case '{homes[0]}'; move it into that use case's folder.";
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
    /// <returns>The identifier names of each file; a file that cannot be read reads as empty.</returns>
    private static List<(string File, HashSet<string> Names)> ConsumerIdentifiersOf(string module, string services)
    {
        var consumers = new List<(string File, HashSet<string> Names)>();
        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(module, "*.cs", SearchOption.AllDirectories)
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
            consumers.Add((file, FileIdentifiersOf(file)));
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
    /// <returns>The identifier names; a file that cannot be read reads as empty.</returns>
    private static HashSet<string> FileIdentifiersOf(string file)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (!File.Exists(file))
        {
            return names;
        }

        SyntaxTree tree;

        try
        {
            tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file));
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

    /// <summary>The types the C# files directly in one Services folder declare, in no fixed order.</summary>
    /// <param name="services">The absolute Services folder under Domain.</param>
    /// <returns>Each declared type with its file and line; a file that cannot be read reads as empty.</returns>
    private static List<ServiceType> ServiceTypesOf(string services)
    {
        var types = new List<ServiceType>();

        foreach (var file in ChildFiles(services))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
            {
                continue;
            }

            SyntaxTree tree;

            try
            {
                tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var declared in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declared.Identifier.IsMissing || declared.Identifier.Span.Length == 0)
                {
                    continue;
                }

                var line = tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
                types.Add(new ServiceType(declared.Identifier.ValueText, file, line));
            }

            foreach (var declared in tree.GetRoot().DescendantNodes().OfType<EnumDeclarationSyntax>())
            {
                if (declared.Identifier.IsMissing || declared.Identifier.Span.Length == 0)
                {
                    continue;
                }

                var line = tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
                types.Add(new ServiceType(declared.Identifier.ValueText, file, line));
            }
        }

        return types;
    }
}
