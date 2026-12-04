using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the infrastructure: the module Infrastructure folder with its persistence, messaging, pipeline and adapter folders, and each adapter folder with its models and parts.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Marker texts of an Entity Framework reference, which never sits in an adapter Parts folder: parts collaborate with the external system in plain types.</summary>
    static readonly string[] InfrastructurePartsBannedTexts = ["IEntityTypeConfiguration", "DbContext", "ModelBuilder", "EntityTypeBuilder"];

    /// <summary>Reports every folder under a module Pipeline folder outside one folder per protocol, every file directly beside them, and every protocol folder that breaks its shape. Each protocol folder holds its pipeline pieces with an optional Models folder for the wire types only that protocol shapes.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="pipeline">The absolute Pipeline folder of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPipelineLevel(ConsumerConfig config, string pipeline, List<Finding> findings)
    {
        var children = ChildFolders(pipeline);

        foreach (var child in children)
        {
            CheckPipelineProtocolLevel(config, child, findings);
        }

        CheckUngrouped(config, pipeline, children, "group them into one folder per protocol", findings, [".cs"]);
    }

    /// <summary>Reports every subfolder under one Pipeline protocol folder outside Models, and every folder under Models, which holds the protocol wire types only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="protocol">The absolute protocol folder under Pipeline.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPipelineProtocolLevel(ConsumerConfig config, string protocol, List<Finding> findings)
    {
        foreach (var child in ChildFolders(protocol))
        {
            if (string.Equals(Path.GetFileName(child), "Models", StringComparison.OrdinalIgnoreCase))
            {
                CheckUseCaseFilesOnly(config, child, "protocol", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in protocol '{Path.GetFileName(protocol)}', which holds only its pieces with its 'Models/'.", child, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Infrastructure folder that names no Persistence folder, no Messaging folder, no Pipeline folder and no port folder of the module: each adapter folder pairs with one port folder of the same name. An adapter folder naming a provider module is drift: a module reaches another module through its Contracts, not an adapter.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="infrastructure">The absolute Infrastructure folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="portNames">The port folder names under the module Ports folder.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
    private static void CheckInfrastructureLevel(ConsumerConfig config, string infrastructure, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<string> portNames, List<string> modules, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        foreach (var child in ChildFolders(infrastructure))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Persistence", StringComparison.OrdinalIgnoreCase))
            {
                CheckPersistenceLevel(config, child, moduleName, aggregates, homes, findings);
                continue;
            }

            if (string.Equals(name, "Messaging", StringComparison.OrdinalIgnoreCase))
            {
                CheckUseCaseFilesOnly(config, child, "folder", findings);
                continue;
            }

            if (string.Equals(name, "Pipeline", StringComparison.OrdinalIgnoreCase))
            {
                CheckPipelineLevel(config, child, findings);
                continue;
            }

            if (modules.Count > 0 && modules.FirstOrDefault(declared => SameName(name, declared)) is { } provider)
            {
                findings.Add(new Finding("code-placement-drift", $"Adapter folder '{PathText.Relative(config.Root, child)}' names the module '{provider}'; a module reaches another module through its Contracts, not an adapter.", child, 1, null));
            }

            CheckAdapterFolder(config, child, findings);

            if (portNames.Any(port => SameName(name, port)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Adapter folder '{PathText.Relative(config.Root, child)}' names no port folder; its port sits in 'Ports/{name}/'.", child, 1, null));
        }
    }

    /// <summary>
    ///     Reports the shape of one adapter folder: a subfolder outside Models/ and Parts/, a type beside the
    ///     adapter class instead of Models/ or Parts/, and a Models/ or Parts/ type no adapter file names. The top
    ///     keeps the adapter class with its options class; the external system's wire types sit in Models/, and the
    ///     collaborators the adapter needs sit in Parts/. Several adapters of one port sit side by side.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="adapter">The absolute adapter folder under Infrastructure.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
    private static void CheckAdapterFolder(ConsumerConfig config, string adapter, List<Finding> findings)
    {
        foreach (var child in ChildFolders(adapter))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Models", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Parts", StringComparison.OrdinalIgnoreCase))
            {
                CheckUseCaseFilesOnly(config, child, "grouping", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in adapter '{Path.GetFileName(adapter)}', which holds only its Models/ and Parts/ groupings.", child, 1, null));
        }

        var adapterName = Path.GetFileName(adapter);
        var relative = PathText.Relative(config.Root, adapter);
        var types = AdapterTypesOf(adapter);

        // A named type keeps its own parts: the check follows the adapter files one level
        // into the types they name, so a wire part the adapter names only through its response stays.
        var named = AdapterFileIdentifiers(adapter);

        foreach (var type in types)
        {
            if (!IsDirectChild(adapter, type.File) && named.Contains(type.Name))
            {
                named.UnionWith(type.SignatureNames);
            }
        }

        foreach (var type in types.OrderBy(candidate => candidate.File, StringComparer.Ordinal).ThenBy(candidate => candidate.Line))
        {
            if (IsDirectChild(adapter, type.File))
            {
                if (!IsAdapterType(type, adapterName) && !Path.GetFileName(type.File).EndsWith("Options.cs", StringComparison.Ordinal))
                {
                    findings.Add(new Finding("code-placement-drift", $"Type '{type.Name}' in adapter folder '{relative}' sits beside the adapter; it belongs in 'Models/' when the external system shapes it, or in 'Parts/' when the adapter calls it.", type.File, type.Line, null));
                }
            }
            else if (!named.Contains(type.Name))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{type.Name}' in adapter folder '{relative}' is named by no adapter file; move it to Domain/{{Aggregates}}/ or the use case folder that uses it.", type.File, type.Line, null));
            }
        }

        CheckAdapterPartsLevel(config, adapter, findings);
    }

    /// <summary>Reports every Entity Framework reference inside one adapter Parts folder: parts collaborate with the external system in plain types, and persistence mapping sits under Persistence/.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="adapter">The absolute adapter folder under Infrastructure.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAdapterPartsLevel(ConsumerConfig config, string adapter, List<Finding> findings)
    {
        var parts = ChildFolders(adapter).FirstOrDefault(child => string.Equals(Path.GetFileName(child), "Parts", StringComparison.OrdinalIgnoreCase));

        if (parts is null)
        {
            return;
        }

        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(parts, "*.cs", SearchOption.AllDirectories)
                .Where(file => !PathText.Relative(parts, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files)
        {
            string text;

            try
            {
                if (!File.Exists(file))
                {
                    continue;
                }

                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (InfrastructurePartsBannedTexts.Any(marker => text.Contains(marker, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' maps persistence inside an adapter 'Parts/' folder; it belongs under 'Persistence/'.", file, 1, null));
            }
        }
    }

    /// <summary>Whether a declared type is one of its adapter folder's adapters: a class implementing the port interface, or a class named for an adapter. Several adapters of one port sit side by side.</summary>
    /// <param name="type">The declared type under test.</param>
    /// <param name="port">The adapter folder name as written on disk.</param>
    /// <returns>True for a class implementing the port interface or named with the Adapter suffix; otherwise false.</returns>
    private static bool IsAdapterType(PortDeclaredType type, string port) =>
        !type.IsInterface
        && (type.Name.EndsWith("Adapter", StringComparison.Ordinal)
            || type.BaseNames.Any(baseName => string.Equals(baseName, "I" + port, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The simple type names the C# files directly in one adapter folder name anywhere in their text: the names the adapter and options files state.</summary>
    /// <param name="adapter">The absolute adapter folder under Infrastructure.</param>
    /// <returns>The identifier names; a file that cannot be read reads as empty.</returns>
    private static HashSet<string> AdapterFileIdentifiers(string adapter)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in ChildFiles(adapter))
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

            foreach (var identifier in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
            {
                if (!identifier.Identifier.IsMissing && identifier.Identifier.Span.Length > 0)
                {
                    names.Add(identifier.Identifier.ValueText);
                }
            }
        }

        return names;
    }

    /// <summary>Reports every folder under a module Persistence folder that names no declared aggregate of the module and no declared read model of the module under ReadModels, every file directly at the root outside module-wide store or model setup, at any count, every use case message, result or transport model under it, and every adapter file under it. The Persistence root holds only module-wide store or model setup; each aggregate's repository implementation, entity configuration, stored documents and hybrid row mappings sit in its own aggregate folder, and each read model's table mapping, SQL indexes and optional reader or backfill source sit in its own folder under ReadModels.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="persistence">The absolute Persistence folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPersistenceLevel(ConsumerConfig config, string persistence, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        foreach (var child in ChildFolders(persistence))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "ReadModels", StringComparison.OrdinalIgnoreCase))
            {
                CheckPersistenceReadModelsLevel(config, child, moduleName, homes, findings);
                continue;
            }

            if (string.Equals(name, "Settings", StringComparison.OrdinalIgnoreCase))
            {
                CheckPersistenceSettingsLevel(config, child, findings);
                continue;
            }

            if (aggregates.Count > 0 && !aggregates.Any(aggregate => SameName(moduleName, aggregate.Module) && SameName(name, aggregate.Expected)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared aggregate of module '{moduleName}'.", child, 1, null));
            }
        }

        CheckPersistenceReadModelReferences(config, persistence, moduleName, homes, findings);

        var storeSetup = moduleName + "StoreContribution.cs";
        var modelSetup = moduleName + "ModelContribution.cs";
        var expectedSetup = string.Equals(config.DotnetPersistenceOrm, "efcore", StringComparison.OrdinalIgnoreCase)
            ? $"{storeSetup}' or '{modelSetup}"
            : storeSetup;

        foreach (var file in ChildFiles(persistence))
        {
            var fileName = Path.GetFileName(file);

            // A use case model or adapter file at the root is reported by the scan
            // below with its own remedy, so the root stays silent for those shapes.
            if (string.Equals(fileName, storeSetup, StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, modelSetup, StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                || MessageUseCaseModelSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal))
                || AdapterSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Persistence/, which holds only module-wide store setup ('{expectedSetup}') and one folder per aggregate.", file, 1, null));
        }

        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(persistence, "*.cs", SearchOption.AllDirectories)
                .Where(file => !PathText.Relative(persistence, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            if (MessageUseCaseModelSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds a message, result or transport model, which sits in its use case folder, not in Persistence/.", file, 1, null));
            }
            else if (AdapterSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an adapter, which sits in its Infrastructure/{{Port}}/ folder, not in Persistence/.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every folder under one Persistence Settings folder, which holds the dated settings store entities only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="settings">The absolute Settings folder under Persistence of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPersistenceSettingsLevel(ConsumerConfig config, string settings, List<Finding> findings)
    {
        foreach (var child in ChildFolders(settings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Persistence/Settings/', which holds files only.", child, 1, null));
        }
    }

    /// <summary>Reports every read model entity configuration outside its Persistence ReadModels folder: each read model table mapping sits in its own plural folder under ReadModels/.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="persistence">The absolute Persistence folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPersistenceReadModelReferences(ConsumerConfig config, string persistence, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        var plurals = homes
            .Where(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "ReadModels", StringComparison.OrdinalIgnoreCase))
            .Select(home => home.Folder)
            .ToList();

        if (plurals.Count == 0)
        {
            return;
        }

        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(persistence, "*.cs", SearchOption.AllDirectories)
                .Where(file => !PathText.Relative(persistence, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files)
        {
            var relative = PathText.Relative(persistence, file);
            var segments = relative.Split('/');

            if (segments.Length > 0 && string.Equals(segments[0], "ReadModels", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string text;

            try
            {
                if (!File.Exists(file))
                {
                    continue;
                }

                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (!text.Contains("IEntityTypeConfiguration<", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var plural in plurals)
            {
                var singular = PlacementPath.SingularOf(plural);

                if (text.Contains("IEntityTypeConfiguration<" + singular, StringComparison.Ordinal)
                    || text.Contains("IEntityTypeConfiguration<" + plural, StringComparison.Ordinal))
                {
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' configures the read model '{plural}' outside 'Persistence/ReadModels/{plural}/'.", file, 1, null));
                    break;
                }
            }
        }
    }

    /// <summary>
    ///     Reports every folder under a module Persistence ReadModels folder that names no declared read model of
    ///     the module, every file directly beside them, and every folder under a named read model folder, which
    ///     holds files only. Each read model's table mapping, SQL indexes and optional reader or backfill source
    ///     sit in its own plural folder.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="readModels">The absolute ReadModels folder under Persistence of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
    private static void CheckPersistenceReadModelsLevel(ConsumerConfig config, string readModels, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        foreach (var child in ChildFolders(readModels))
        {
            var name = Path.GetFileName(child);

            if (homes.Any(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "ReadModels", StringComparison.OrdinalIgnoreCase) && SameName(name, home.Folder)))
            {
                CheckUseCaseFilesOnly(config, child, "read model", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no read model of module '{moduleName}'.", child, 1, null));
        }

        foreach (var file in ChildFiles(readModels))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Persistence/ReadModels/, which holds only one folder per read model.", file, 1, null));
        }
    }
}
