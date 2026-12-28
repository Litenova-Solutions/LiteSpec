using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the infrastructure: the module Infrastructure folder with its persistence, messaging, pipeline, readers and adapter folders, and each adapter folder with its models and collaborators.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>The file count past which an adapter root groups its collaborators into 1-level concept subfolders.</summary>
    const int AdapterConceptThreshold = 10;

    /// <summary>Reports every folder under a module Pipeline folder outside one folder per protocol, every file directly beside them, and every protocol folder that breaks its shape. Each protocol folder holds its pipeline pieces with an optional Models folder for the wire types only that protocol shapes.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="pipeline">The absolute Pipeline folder of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPipelineLevel(ConsumerConfig config, string pipeline, List<Finding> findings)
    {
        var children = ChildFolders(pipeline, findings);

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
        foreach (var child in ChildFolders(protocol, findings))
        {
            if (string.Equals(Path.GetFileName(child), "Models", StringComparison.OrdinalIgnoreCase))
            {
                CheckUseCaseFilesOnly(config, child, "protocol", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in protocol '{Path.GetFileName(protocol)}', which holds only its pieces with its 'Models/'.", child, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Infrastructure folder that names no Persistence folder, no Messaging folder, no Pipeline folder, no Readers folder and no port folder of the module, and every file directly in Infrastructure/: each adapter folder pairs with one port folder of the same name, and the Readers folder holds one folder per read model with its generated reader. An adapter folder naming a provider module is drift: a module reaches another module through its Contracts, not an adapter.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="infrastructure">The absolute Infrastructure folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="portNames">The port folder names under the module Ports folder.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
    private static void CheckInfrastructureLevel(ConsumerConfig config, string infrastructure, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<string> portNames, List<string> modules, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(infrastructure, findings))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Persistence", StringComparison.OrdinalIgnoreCase))
            {
                CheckPersistenceLevel(config, child, moduleName, aggregates, homes, findings, model);
                continue;
            }

            if (string.Equals(name, "Messaging", StringComparison.OrdinalIgnoreCase))
            {
                // Files only: the generated wiring files sit here beside the hand-written
                // message pipeline pieces: '{Module}OutboxWiring.generated.cs',
                // '{Module}RecurringJobWiring.generated.cs', '{Module}EventDecisions.generated.cs'
                // and the standalone records '{Module}OutboxHarvestEntry.generated.cs',
                // '{Module}ReactionFailurePolicyEntry.generated.cs' and
                // '{Module}RecurringJobPolicyEntry.generated.cs'.
                CheckUseCaseFilesOnly(config, child, "folder", findings);
                continue;
            }

            if (string.Equals(name, "Pipeline", StringComparison.OrdinalIgnoreCase))
            {
                CheckPipelineLevel(config, child, findings);
                continue;
            }

            if (string.Equals(name, "Readers", StringComparison.OrdinalIgnoreCase))
            {
                CheckReadersLevel(config, child, moduleName, homes, findings);
                continue;
            }

            if (modules.Count > 0 && modules.FirstOrDefault(declared => SameName(name, declared)) is { } provider)
            {
                findings.Add(new Finding("code-placement-drift", $"Adapter folder '{PathText.Relative(config.Root, child)}' names the module '{provider}'; a module reaches another module through its Contracts, not an adapter.", child, 1, null));
            }

            CheckAdapterFolder(config, child, findings, model);

            if (portNames.Any(port => SameName(name, port)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Adapter folder '{PathText.Relative(config.Root, child)}' names no port folder; its port sits in 'Ports/{name}/'.", child, 1, null));
        }

        foreach (var file in ChildFiles(infrastructure, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Infrastructure/, which holds only 'Persistence/', 'Messaging/', 'Pipeline/' and one adapter folder per port. Its 'Readers/' folder holds one folder per read model with its reader files.", file, 1, null));
        }
    }

    /// <summary>
    ///     Reports the shape of one adapter folder: a Parts/ subfolder, a subfolder outside Models/ and the
    ///     allowed concept groupings, a type beside the adapter class instead of Models/, and a Models/ type
    ///     no adapter file names. The top keeps the adapter class with its options class and its adapter
    ///     exceptions with the collaborators the adapter calls; the external system's wire types sit in
    ///     Models/. Several adapters of one port sit side by side.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="adapter">The absolute adapter folder under Infrastructure.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
    private static void CheckAdapterFolder(ConsumerConfig config, string adapter, List<Finding> findings, ProjectModel? model = null)
    {
        var directCount = ChildFiles(adapter, findings).Count(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));

        foreach (var child in ChildFolders(adapter, findings))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Models", StringComparison.OrdinalIgnoreCase))
            {
                CheckUseCaseFilesOnly(config, child, "grouping", findings);
                continue;
            }

            if (string.Equals(name, "Parts", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' is a 'Parts/' folder in adapter '{Path.GetFileName(adapter)}'; the adapter holds its collaborators beside it with only 'Models/' for grouping, without 'Parts/'.", child, 1, null));
                continue;
            }

            if (directCount > AdapterConceptThreshold && Naming.Pascal(name).Equals(name, StringComparison.Ordinal))
            {
                CheckUseCaseFilesOnly(config, child, "grouping", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in adapter '{Path.GetFileName(adapter)}', which holds only its Models/ grouping with collaborators beside the adapter.", child, 1, null));
        }

        var adapterName = Path.GetFileName(adapter);
        var relative = PathText.Relative(config.Root, adapter);
        var types = AdapterTypesOf(adapter, model);

        // A named type keeps its own parts: the check follows the adapter files one level
        // into the types they name, so a wire part the adapter names only through its response stays.
        var named = AdapterFileIdentifiers(adapter, model);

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
                var fileName = Path.GetFileName(type.File);
                if (IsAdapterType(type, adapterName)
                    || fileName.EndsWith("Options.cs", StringComparison.Ordinal)
                    || fileName.EndsWith("Options.generated.cs", StringComparison.Ordinal)
                    || fileName.EndsWith("AdapterException.cs", StringComparison.Ordinal)
                    || fileName.EndsWith("AdapterException.generated.cs", StringComparison.Ordinal)
                    || fileName.EndsWith("HttpClientRegistration.cs", StringComparison.Ordinal)
                    || fileName.EndsWith("HttpClientRegistration.generated.cs", StringComparison.Ordinal)
                    || named.Contains(type.Name))
                {
                    continue;
                }

                findings.Add(new Finding("code-placement-drift", $"Type '{type.Name}' in adapter folder '{relative}' sits beside the adapter; it belongs in 'Models/' when the external system shapes it.", type.File, type.Line, null));
            }
            else if (!named.Contains(type.Name) && !IsGeneratedWireModel(adapter, type))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{type.Name}' in adapter folder '{relative}' is named by no adapter file; move it to Domain/{{Aggregates}}/ or the use case folder that uses it.", type.File, type.Line, null));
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

    /// <summary>Whether a declared type is one of the generated wire records the external-systems renderer emits into the adapter Models folder: a <c>*WireRequest.generated.cs</c> or <c>*WireResponse.generated.cs</c> file beside no other placement the adapter files name. A hand-written adapter that carries its own wire shapes names none of them, so the generated records stand by their generated names alone.</summary>
    /// <param name="adapter">The absolute adapter folder under Infrastructure.</param>
    /// <param name="type">The declared type under test.</param>
    /// <returns>True when the type sits in the adapter Models folder in a generated wire file; otherwise false.</returns>
    private static bool IsGeneratedWireModel(string adapter, PortDeclaredType type)
    {
        var models = Path.Combine(adapter, "Models");
        var fileName = Path.GetFileName(type.File);

        return string.Equals(Path.GetDirectoryName(type.File), models, StringComparison.OrdinalIgnoreCase)
            && (fileName.EndsWith("WireRequest.generated.cs", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith("WireResponse.generated.cs", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The simple type names the C# files directly in one adapter folder name anywhere in their text: the names the adapter and options files state.</summary>
    /// <param name="adapter">The absolute adapter folder under Infrastructure.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The identifier names; a file that cannot be read reads as empty.</returns>
    private static HashSet<string> AdapterFileIdentifiers(string adapter, ProjectModel? model = null)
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
                tree = TreeOf(model, file);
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

    /// <summary>Reports every folder under a module Persistence folder that names no declared aggregate of the module and no declared read model of the module under ReadModelMappings, every file directly at the root outside module-wide store setup, the module DbContext, the generated Marten document store base files and the standalone persistence registry record files, at any count, every use case message, result or transport model under it, and every adapter file under it. The Persistence root holds only module-wide store setup, the module DbContext, the Marten document store base files, the standalone registry records and one Upgrades folder; each aggregate's repository implementation, entity configuration, stored documents and hybrid row mappings sit in its own aggregate folder, and each read model's table mapping, SQL indexes and optional reader or backfill source sit in its own folder under ReadModelMappings.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="persistence">The absolute Persistence folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckPersistenceLevel(ConsumerConfig config, string persistence, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(persistence, findings))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Maps", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Repositories", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' uses retired technical-bucket name 'Persistence/{name}/'; co-locate each aggregate's DocumentMap/TableMap and Repository under 'Persistence/<Aggregate>/'.", child, 1, null));
                continue;
            }

            if (string.Equals(name, "ReadModelMappings", StringComparison.OrdinalIgnoreCase))
            {
                CheckPersistenceReadModelMappingsLevel(config, child, moduleName, homes, findings);
                continue;
            }

            if (string.Equals(name, "Upgrades", StringComparison.OrdinalIgnoreCase))
            {
                CheckUseCaseFilesOnly(config, child, "folder", findings);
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

        CheckPersistenceReadModelReferences(config, persistence, moduleName, homes, findings, model);
        CheckPersistenceAggregateConfigurationReferences(config, persistence, moduleName, aggregates, findings, model);

        var storeSetup = moduleName + "StoreConfiguration.cs";
        var modelSetup = moduleName + "ModelConfiguration.cs";
        var dbContext = moduleName + "DbContext.cs";
        var persistenceRegistry = moduleName + "PersistenceRegistry.generated.cs";
        var storeJsonConfiguration = moduleName + "StoreJsonConfiguration.generated.cs";
        var expectedSetup = $"'{storeSetup}' and '{modelSetup}'";

        foreach (var file in ChildFiles(persistence, findings))
        {
            var fileName = Path.GetFileName(file);
            var checkedName = fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                ? fileName[..^".generated.cs".Length] + ".cs"
                : fileName;

            // A use case model or adapter file at the root is reported by the scan
            // below with its own remedy, so the root stays silent for those shapes.
            if (string.Equals(checkedName, storeSetup, StringComparison.OrdinalIgnoreCase)
                || string.Equals(checkedName, modelSetup, StringComparison.OrdinalIgnoreCase)
                || string.Equals(checkedName, dbContext, StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, persistenceRegistry, StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, storeJsonConfiguration, StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "IChangedAggregateCollector.generated.cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "ChangedAggregateCollector.generated.cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "MartenDocumentRepository.generated.cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "MartenDocumentRepositoryBase.generated.cs", StringComparison.OrdinalIgnoreCase)
                || IsOrganizerDataEraserFile(fileName, moduleName)
                || fileName.EndsWith("StoredType.generated.cs", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith("HierarchyCase.generated.cs", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith("Hierarchy.generated.cs", StringComparison.OrdinalIgnoreCase)
                || IsProjectBuildFile(fileName)
                || MessageUseCaseModelSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal))
                || AdapterSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                continue;
            }

            if (fileName.EndsWith("Contribution.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' uses the retired 'Contribution' suffix; it belongs as '{storeSetup}' or '{modelSetup}' in 'Persistence/'.", file, 1, null));
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Persistence/, which holds only module-wide store setup ('{expectedSetup}'), the generated module eraser and one folder per aggregate.", file, 1, null));
        }

        List<string> files;

        try
        {
            files = CsFilesUnder(model, persistence)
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

        CheckPersistenceAggregateLevel(config, persistence, moduleName, aggregates, findings);
    }

    /// <summary>Reports every subfolder under one declared aggregate folder in Persistence, which holds files only, and every C# file in it outside the aggregate's configuration, store configuration, repository, document, row, stored type, scope lookup, eraser, scope owner and sweep selection reader files: each aggregate folder holds its own persistence files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="persistence">The absolute Persistence folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPersistenceAggregateLevel(ConsumerConfig config, string persistence, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, List<Finding> findings)
    {
        if (aggregates.Count == 0)
        {
            return;
        }

        foreach (var child in ChildFolders(persistence, findings))
        {
            var name = Path.GetFileName(child);

            if (!aggregates.Any(aggregate => SameName(moduleName, aggregate.Module) && SameName(name, aggregate.Expected)))
            {
                continue;
            }

            var root = SingularOf(name);

            foreach (var subfolder in ChildFolders(child, findings))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, subfolder)}' sits in 'Persistence/{name}/', which holds files only.", subfolder, 1, null));
            }

            foreach (var file in ChildFiles(child, findings))
            {
                var fileName = Path.GetFileName(file);

                if (!fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || IsPersistenceAggregateFile(fileName, root))
                {
                    continue;
                }

                // A file the checks above already reported with its own remedy stays single.
                if (findings.Any(finding => finding.Code == "code-placement-drift" && string.Equals(finding.Path, file, StringComparison.Ordinal)))
                {
                    continue;
                }

                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Persistence/{name}/', which holds only '{root}Configuration(.generated).cs', '{root}StoreConfiguration(.generated).cs', '{root}Repository(.generated).cs', 'Marten{root}Repository(.generated).cs', 'EfCore{root}Repository(.generated).cs', 'InMemory{root}Repository(.generated).cs', '{root}Document(.generated).cs', '{root}DocumentRow(.generated).cs', '{root}Row(.generated).cs', '{root}StoredType.generated.cs', '{root}ScopeLookup(.generated).cs', '{root}Eraser(.generated).cs', '(EfCore|Marten){root}ScopeOwner(.generated).cs' and '(EfCore|Marten)*SelectionReader(.generated).cs' files.", file, 1, null));
            }
        }
    }

    /// <summary>Whether a file name is one of the persistence files of its aggregate: the configuration, store configuration, repository, document, document row, row, stored type, scope lookup, eraser, scope owner or sweep selection reader file of the aggregate root, hand-written or generated.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <returns>True when the file is a persistence file of the aggregate; otherwise false.</returns>
    private static bool IsPersistenceAggregateFile(string fileName, string root)
    {
        if (string.Equals(fileName, root + "StoredType.generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IsSelectionReaderFile(fileName))
        {
            return true;
        }

        string[] stems =
        [
            root + "Configuration",
            root + "StoreConfiguration",
            root + "DocumentMap",
            root + "TableMap",
            root + "Repository",
            "Marten" + root + "Repository",
            "EfCore" + root + "Repository",
            "InMemory" + root + "Repository",
            root + "Document",
            root + "DocumentRow",
            root + "Row",
            root + "ScopeLookup",
            root + "Eraser",
            "EfCore" + root + "ScopeOwner",
            "Marten" + root + "ScopeOwner",
        ];

        if (string.Equals(fileName, "EfCore" + root + "Repository.Queries.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return stems.Any(stem => string.Equals(fileName, stem + ".cs", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fileName, stem + ".generated.cs", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a file name is the generated organizer data eraser of its module: an <c>(EfCore|Marten)&lt;Module&gt;OrganizerDataEraser</c> file, hand-written or generated, at the Persistence root.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <returns>True when the file is the module organizer data eraser file; otherwise false.</returns>
    private static bool IsOrganizerDataEraserFile(string fileName, string moduleName)
    {
        if (StemOf(fileName) is not { } stem
            || !stem.EndsWith("OrganizerDataEraser", StringComparison.Ordinal))
        {
            return false;
        }

        var head = stem[..^"OrganizerDataEraser".Length];

        if (head.StartsWith("EfCore", StringComparison.Ordinal))
        {
            head = head["EfCore".Length..];
        }
        else if (head.StartsWith("Marten", StringComparison.Ordinal))
        {
            head = head["Marten".Length..];
        }
        else
        {
            return false;
        }

        return head.Length > 0 && SameName(head, moduleName);
    }

    /// <summary>Whether a file name is a sweep selection reader file: an <c>(EfCore|Marten)*SelectionReader</c> file, hand-written or generated.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <returns>True when the file is a sweep selection reader file; otherwise false.</returns>
    private static bool IsSelectionReaderFile(string fileName)
    {
        if (StemOf(fileName) is not { } stem
            || !stem.EndsWith("SelectionReader", StringComparison.Ordinal))
        {
            return false;
        }

        var head = stem[..^"SelectionReader".Length];

        if (head.StartsWith("EfCore", StringComparison.Ordinal))
        {
            head = head["EfCore".Length..];
        }
        else if (head.StartsWith("Marten", StringComparison.Ordinal))
        {
            head = head["Marten".Length..];
        }
        else
        {
            return false;
        }

        return head.Length > 0;
    }

    /// <summary>The stem of one C# file name, without its <c>.cs</c> or <c>.generated.cs</c> suffix, or null when the name carries neither.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <returns>The stem, or null.</returns>
    private static string? StemOf(string fileName)
    {
        if (fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return fileName[..^".generated.cs".Length];
        }

        return fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            ? fileName[..^".cs".Length]
            : null;
    }

    /// <summary>Reports every folder under one Persistence Settings folder, which holds the dated settings store entities only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="settings">The absolute Settings folder under Persistence of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPersistenceSettingsLevel(ConsumerConfig config, string settings, List<Finding> findings)
    {
        foreach (var child in ChildFolders(settings, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Persistence/Settings/', which holds files only.", child, 1, null));
        }
    }

    /// <summary>Reports every read model entity configuration outside its Persistence ReadModelMappings folder: each read model table mapping sits in its own plural folder under ReadModelMappings/.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="persistence">The absolute Persistence folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckPersistenceReadModelReferences(ConsumerConfig config, string persistence, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings, ProjectModel? model = null)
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
            files = CsFilesUnder(model, persistence)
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

            if (segments.Length > 0 && string.Equals(segments[0], "ReadModelMappings", StringComparison.OrdinalIgnoreCase))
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

                text = TextOf(model, file);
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
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' configures the read model '{plural}' outside 'Persistence/ReadModelMappings/{plural}/'.", file, 1, null));
                    break;
                }
            }
        }
    }

    /// <summary>Reports every per-aggregate EF Core configuration file under a module Persistence folder that names another file than the aggregate root configuration: a configuration of the aggregate root sits in {Root}Configuration.cs, or its generated sync file, in the aggregate folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="persistence">The absolute Persistence folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckPersistenceAggregateConfigurationReferences(ConsumerConfig config, string persistence, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, List<Finding> findings, ProjectModel? model = null)
    {
        List<string> files;

        try
        {
            files = CsFilesUnder(model, persistence)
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
            var folder = segments.Length > 1 ? segments[0] : null;

            if (folder is null
                || !aggregates.Any(aggregate => SameName(moduleName, aggregate.Module) && SameName(folder, aggregate.Expected)))
            {
                continue;
            }

            var rootName = SingularOf(folder);
            var fileName = Path.GetFileName(file);

            if (string.Equals(fileName, rootName + "Configuration.cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, rootName + "Configuration.generated.cs", StringComparison.OrdinalIgnoreCase))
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

                text = TextOf(model, file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (text.Contains("IEntityTypeConfiguration<" + rootName + ">", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds the EF Core configuration of '{rootName}' under another name; it belongs in '{rootName}Configuration.cs' in 'Persistence/{folder}/'.", file, 1, null));
            }
        }
    }

    /// <summary>
    ///     Reports every folder under a module Persistence ReadModelMappings folder that names no declared read model of
    ///     the module, every file directly beside them, every handler under a named read model folder, and every
    ///     folder under a named read model folder, which holds files only. Each read model's table mapping sits in
    ///     its own plural folder as a read model configuration with its optional reader; event handlers never sit
    ///     under Persistence/.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="mappings">The absolute ReadModelMappings folder under Persistence of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
    private static void CheckPersistenceReadModelMappingsLevel(ConsumerConfig config, string mappings, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        foreach (var child in ChildFolders(mappings, findings))
        {
            var name = Path.GetFileName(child);

            if (homes.Any(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "ReadModels", StringComparison.OrdinalIgnoreCase) && SameName(name, home.Folder)))
            {
                CheckPersistenceReadModelLevel(config, child, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no read model of module '{moduleName}'.", child, 1, null));
        }

        foreach (var file in ChildFiles(mappings, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Persistence/ReadModelMappings/, which holds only one folder per read model.", file, 1, null));
        }
    }

    /// <summary>Reports every event handler under one Persistence read model folder and every subfolder under it, which holds files only: each read model folder holds its read model configuration with its optional reader.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute read model folder under Persistence ReadModelMappings.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPersistenceReadModelLevel(ConsumerConfig config, string folder, List<Finding> findings)
    {
        foreach (var child in ChildFolders(folder, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in read model '{Path.GetFileName(folder)}', which holds files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(folder, findings))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("EventHandler.cs", StringComparison.Ordinal) || fileName.EndsWith("Handler.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' is an event handler under 'Persistence/ReadModelMappings/'; projections sit under 'ReadModels/<Plural>/Projections/'.", file, 1, null));
                continue;
            }

            if (!fileName.EndsWith("Configuration.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("Configuration.generated.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("ReadModelReader.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("ReadModelReader.generated.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in Persistence read model '{Path.GetFileName(folder)}', which holds only '*Configuration.cs', '*Configuration.generated.cs', or optional '*ReadModelReader.cs'.", file, 1, null));
            }
        }
    }

    /// <summary>
    ///     Reports every folder under a module Infrastructure Readers folder that names no declared read model of
    ///     the module, and every file directly beside them outside the reader files: each read model's generated
    ///     cross-module reader sits in its own plural folder as an EF Core or Marten reader file.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="readers">The absolute Readers folder under Infrastructure of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckReadersLevel(ConsumerConfig config, string readers, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        foreach (var child in ChildFolders(readers, findings))
        {
            var name = Path.GetFileName(child);

            if (homes.Any(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "ReadModels", StringComparison.OrdinalIgnoreCase) && SameName(name, home.Folder)))
            {
                CheckReadersReadModelLevel(config, child, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no read model of module '{moduleName}'.", child, 1, null));
        }

        foreach (var file in ChildFiles(readers, findings))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("Reader.cs", StringComparison.Ordinal)
                || fileName.EndsWith("Reader.generated.cs", StringComparison.Ordinal))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Infrastructure/Readers/, which holds only one folder per read model with its reader files.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one Infrastructure Readers read model folder outside Models and every file under it outside its reader files: each read model folder holds its generated EF Core or Marten reader with its optional Models folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute read model folder under Infrastructure Readers.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckReadersReadModelLevel(ConsumerConfig config, string folder, List<Finding> findings)
    {
        foreach (var child in ChildFolders(folder, findings))
        {
            if (string.Equals(Path.GetFileName(child), "Models", StringComparison.OrdinalIgnoreCase))
            {
                CheckUseCaseFilesOnly(config, child, "read model", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in read model '{Path.GetFileName(folder)}' under Infrastructure/Readers/, which holds only its reader files with its 'Models/'.", child, 1, null));
        }

        foreach (var file in ChildFiles(folder, findings))
        {
            var fileName = Path.GetFileName(file);

            if (!fileName.EndsWith("Reader.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("Reader.generated.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in Infrastructure Readers read model '{Path.GetFileName(folder)}', which holds only '*Reader.cs' and '*Reader.generated.cs' files.", file, 1, null));
            }
        }
    }
}
