using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the ports: each module Ports folder with one folder per port, each port folder with its interface and models, and the declared types each port folder names.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>
    ///     Reports every file directly in a module Ports folder, which holds only one folder
    ///     per port, every port folder with no adapter folder of the same name, every port
    ///     folder naming a provider module, and every port folder spelling its external-system
    ///     record under another name, reports port folders that share one capability and interfaces declared
    ///     under one name in two port folders, and checks each port folder for its interface and named types.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="ports">The absolute Ports folder of one module.</param>
    /// <param name="adapterNames">The adapter folder names under the module Infrastructure folder, without Persistence.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="portMarks">The external-system marks each port interface carries, by file.</param>
    /// <param name="externalNames">The record name of each declared external system, by identifier.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
    private static void CheckPortsLevel(ConsumerConfig config, string ports, IReadOnlyList<string> adapterNames, List<string> modules, IReadOnlyList<(string File, string RecordId)> portMarks, IReadOnlyDictionary<string, string> externalNames, List<Finding> findings, ProjectModel? model = null)
    {
        var portFolders = ChildFolders(ports, findings);

        foreach (var child in portFolders)
        {
            var name = Path.GetFileName(child);

            if (modules.Count > 0 && modules.FirstOrDefault(declared => SameName(name, declared)) is { } provider)
            {
                findings.Add(new Finding("code-placement-drift", $"Port folder '{PathText.Relative(config.Root, child)}' names the module '{provider}'; a module reaches another module through its Contracts, not a port.", child, 1, null));
            }

            CheckPortNameSuffix(config, child, name, findings);
            CheckPortRecordName(config, child, name, portMarks, externalNames, findings);
            CheckPortFolder(config, child, findings, model);

            if (!adapterNames.Any(adapter => SameName(name, adapter)))
            {
                findings.Add(new Finding("code-placement-drift", $"Port folder '{PathText.Relative(config.Root, child)}' names no adapter folder; its adapter sits in 'Infrastructure/{name}/'.", child, 1, null));
            }
        }

        CheckDuplicatePortCapabilities(config, portFolders, findings);
        CheckDuplicatePortInterfaces(config, portFolders, findings, model);

        foreach (var file in ChildFiles(ports, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Ports/, which holds only one folder per port.", file, 1, null));
        }
    }

    /// <summary>Reports port folders that share one capability stem after the closed singular role suffix is stripped: a module holds one port folder per capability, so a bare capability folder beside its roled folder, or two roled folders for one capability, is drift.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="portFolders">The absolute port folders under one module Ports folder, in ordinal order.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDuplicatePortCapabilities(ConsumerConfig config, List<string> portFolders, List<Finding> findings)
    {
        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in portFolders)
        {
            var stem = PortCapabilityStem(Path.GetFileName(folder));

            if (!groups.TryGetValue(stem, out var group))
            {
                group = [];
                groups[stem] = group;
            }

            group.Add(folder);
        }

        foreach (var folder in portFolders)
        {
            var stem = PortCapabilityStem(Path.GetFileName(folder));
            var group = groups[stem];

            if (group.Count < 2)
            {
                continue;
            }

            var held = string.Join(", ", group
                .Where(other => !string.Equals(other, folder, StringComparison.Ordinal))
                .Select(other => $"'{PathText.Relative(config.Root, other)}'"));
            findings.Add(new Finding("code-placement-drift", $"Port folder '{PathText.Relative(config.Root, folder)}' duplicates the capability '{stem}' of port folder {held}; a module holds one port folder per capability.", folder, 1, null));
        }
    }

    /// <summary>The capability stem of one port folder name: the name with its one closed singular role suffix stripped, or the name itself when it carries no closed role suffix.</summary>
    /// <param name="name">The port folder name as written on disk.</param>
    /// <returns>The capability stem the name states.</returns>
    private static string PortCapabilityStem(string name)
    {
        foreach (var role in ClosedPortRoles)
        {
            if (name.Length > role.Length && name.EndsWith(role, StringComparison.Ordinal))
            {
                return name[..^role.Length];
            }
        }

        return name;
    }

    /// <summary>Reports an interface declared in one port folder when an interface of the same name is already declared in another port folder of the same module: a module holds one port interface per name across all its Ports folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="portFolders">The absolute port folders under one module Ports folder, in ordinal order.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckDuplicatePortInterfaces(ConsumerConfig config, List<string> portFolders, List<Finding> findings, ProjectModel? model = null)
    {
        var firstByName = new Dictionary<string, (string Folder, PortDeclaredType Type)>(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in portFolders)
        {
            foreach (var type in PortTypesOf(folder, model)
                .Where(candidate => candidate.IsInterface)
                .OrderBy(candidate => candidate.File, StringComparer.Ordinal)
                .ThenBy(candidate => candidate.Line))
            {
                if (firstByName.TryGetValue(type.Name, out var first))
                {
                    if (!string.Equals(first.Folder, folder, StringComparison.OrdinalIgnoreCase))
                    {
                        findings.Add(new Finding("code-placement-drift", $"Interface '{type.Name}' in port folder '{PathText.Relative(config.Root, folder)}' duplicates the interface of the same name in port folder '{PathText.Relative(config.Root, first.Folder)}'; a module holds one port interface per name.", type.File, type.Line, null));
                    }

                    continue;
                }

                firstByName[type.Name] = (folder, type);
            }
        }
    }

    /// <summary>Reports the port folder whose name is not a capability with one closed singular role suffix: a name ending in Port, a bare noun, and a plural role suffix are forbidden, and a '*ScopeLookup' name carries no closed role.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="port">The absolute port folder under Ports.</param>
    /// <param name="name">The port folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPortNameSuffix(ConsumerConfig config, string port, string name, List<Finding> findings)
    {
        if (PortSuffixProblem(name) is not { } problem)
        {
            return;
        }

        findings.Add(new Finding("code-placement-drift", $"Port folder '{PathText.Relative(config.Root, port)}' is named '{name}', which {problem}; a port folder is '{{Capability}}{{Role}}' with one closed singular role ({string.Join(", ", ClosedPortRoles)}), and its interface file is 'I{name}.generated.cs'.", port, 1, null));
    }

    /// <summary>The closed singular port roles of the Ports suffix table, in declaration order.</summary>
    static readonly string[] ClosedPortRoles = ["Gateway", "Client", "Store", "Reader", "Writer", "Sender", "Parser", "Renderer", "Scanner", "Registry", "Provider"];

    /// <summary>Reports why a port name sits outside the closed suffix table, or null when the name is a capability with one closed singular role suffix.</summary>
    /// <param name="name">The port folder or interface stem name to read.</param>
    /// <returns>The problem the name states, or null when the name carries one closed singular role suffix after a capability.</returns>
    private static string? PortSuffixProblem(string name)
    {
        if (name.EndsWith("ScopeLookup", StringComparison.Ordinal))
        {
            return "is a '*ScopeLookup' name with no closed singular role suffix";
        }

        if (name.EndsWith("Port", StringComparison.Ordinal))
        {
            return "ends in 'Port', a forbidden *Port suffix";
        }

        foreach (var role in ClosedPortRoles)
        {
            var plural = string.Equals(role, "Registry", StringComparison.Ordinal) ? "Registries" : role + "s";

            if (name.Length > plural.Length && name.EndsWith(plural, StringComparison.Ordinal))
            {
                return $"ends in the plural suffix '{plural}', which is not the closed singular role '{role}'";
            }
        }

        foreach (var role in ClosedPortRoles)
        {
            if (name.Length > role.Length && name.EndsWith(role, StringComparison.Ordinal))
            {
                return null;
            }
        }

        return "is a bare noun with no closed singular role suffix";
    }

    /// <summary>Reports the port folder whose interface marks an external-system record the folder spells under another name: the folder spells the record name in PascalCase. An in-process port carries no mark and keeps the name of its capability.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="port">The absolute port folder under Ports.</param>
    /// <param name="name">The port folder name as written on disk.</param>
    /// <param name="portMarks">The external-system marks each port interface carries, by file.</param>
    /// <param name="externalNames">The record name of each declared external system, by identifier.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPortRecordName(ConsumerConfig config, string port, string name, IReadOnlyList<(string File, string RecordId)> portMarks, IReadOnlyDictionary<string, string> externalNames, List<Finding> findings)
    {
        var marked = portMarks
            .Where(mark => SourceRoots.IsUnder(port, mark.File))
            .Select(mark => mark.RecordId)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        if (marked.Count == 0)
        {
            return;
        }

        var allowedSuffixes = ClosedPortRoles;

        foreach (var id in marked)
        {
            if (!externalNames.TryGetValue(id, out var record))
            {
                continue;
            }

            if (SameName(name, record))
            {
                return;
            }

            foreach (var suffix in allowedSuffixes)
            {
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                    && name.Length > suffix.Length)
                {
                    var stripped = name[..^suffix.Length];

                    if (SameName(stripped, record))
                    {
                        return;
                    }
                }
            }
        }

        if (!externalNames.TryGetValue(marked[0], out var first))
        {
            return;
        }

        findings.Add(new Finding("code-placement-drift", $"Port folder '{PathText.Relative(config.Root, port)}' carries the port for '{marked[0]}', so it belongs in 'Ports/{Naming.Pascal(first)}/'.", port, 1, null));
    }

    /// <summary>File count past which a port Models folder groups its types into concept subfolders.</summary>
    const int PortConceptThreshold = 10;

    /// <summary>The simple Entity Framework type names a port never names, read from type syntax or a resolved symbol: a port states its capability, and the adapter maps it.</summary>
    static readonly string[] PortBannedTypeNames = ["DbContext", "DbSet", "IEntityTypeConfiguration", "EntityTypeBuilder", "IReadDbContext", "ModelBuilder"];

    /// <summary>
    ///     Reports the shape of one port folder: a subfolder outside Models/, no interface or more than
    ///     one, an interface whose name is not the folder name with an I prefix or whose file is not
    ///     the exact generated interface file, an interface signature naming an aggregate root,
    ///     a type beside the interface instead of Models/ (a port exception or a scope lookup
    ///     included), a Models/ type no member signature of the interface names through its
    ///     transitive type graph and that derives from no named type, a nested record in Models/,
    ///     and an Entity Framework type symbol anywhere under the port.
    ///     The top keeps only the exact generated interface file; every type its signatures
    ///     name, with every case deriving from one of them, sits in Models/, grouped into concept
    ///     subfolders past ten files.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="port">The absolute port folder under Ports.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
    private static void CheckPortFolder(ConsumerConfig config, string port, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(port, findings))
        {
            if (string.Equals(Path.GetFileName(child), "Models", StringComparison.OrdinalIgnoreCase))
            {
                CheckPortModelsLevel(config, child, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in port '{Path.GetFileName(port)}', which holds only its Models/ grouping.", child, 1, null));
        }

        CheckPortFrameworkReferences(config, port, findings, model);

        var name = Path.GetFileName(port);
        var relative = PathText.Relative(config.Root, port);
        var types = PortTypesOf(port, model);
        var faces = types.Where(type => type.IsInterface && IsDirectChild(port, type.File)).OrderBy(type => type.Name, StringComparer.Ordinal).ToList();

        if (faces.Count == 0)
        {
            var scopeLookup = types.Any(type => type.Name.Contains("ScopeLookup", StringComparison.Ordinal))
                || ChildFiles(port, findings).Any(file => Path.GetFileName(file).Contains("ScopeLookup", StringComparison.Ordinal));
            var message = $"Port folder '{relative}' holds no interface; it holds the interface 'I{name}' with the types its signatures name in Models/. The exact interface file is 'I{name}.generated.cs'.";

            if (scopeLookup)
            {
                message += " A '*ScopeLookup.cs' file without an interface is not a port folder; the port holds only 'I" + name + ".generated.cs' with its signature types in Models/.";
            }

            findings.Add(new Finding("code-placement-drift", message, port, 1, null));
            return;
        }

        if (faces.Count > 1)
        {
            var held = string.Join(", ", faces.Select(face => $"'{face.Name}'"));
            findings.Add(new Finding("code-placement-drift", $"Port folder '{relative}' holds {faces.Count} interfaces ({held}); it holds only the interface 'I{name}' with the types its signatures name in Models/. The exact interface file is 'I{name}.generated.cs'.", port, 1, null));
            return;
        }

        var face = faces[0];

        if (!string.Equals(face.Name, "I" + name, StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new Finding("code-placement-drift", $"Interface '{face.Name}' sits in port folder '{relative}', whose interface is 'I{name}'. The exact interface file is 'I{name}.generated.cs'.", face.File, face.Line, null));
        }
        else if (!string.Equals(Path.GetFileName(face.File), $"I{name}.generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new Finding("code-placement-drift", $"Interface '{face.Name}' sits in port folder '{relative}' in file '{Path.GetFileName(face.File)}', but its exact interface file is 'I{name}.generated.cs': the port folder holds 'I{name}.generated.cs' with the types its signatures name in Models/.", face.File, face.Line, null));
        }

        CheckPortAggregateRootSignatures(face, relative, findings, model);

        // A named type keeps its own parts: the check follows the interface signatures
        // transitively into the types they name, so a part the interface names only
        // through its result and that result's own parts stays. A non-interface type
        // deriving from a named type is one case of the closed set the interface names,
        // so it joins the named set with its own signature names.
        var named = new HashSet<string>(face.SignatureNames, StringComparer.Ordinal);
        var grew = true;

        while (grew)
        {
            grew = false;

            foreach (var type in types)
            {
                if (type.IsInterface || named.Contains(type.Name))
                {
                    if (!type.IsInterface)
                    {
                        foreach (var next in type.SignatureNames)
                        {
                            grew |= named.Add(next);
                        }
                    }

                    continue;
                }

                if (type.BaseNames.Any(named.Contains))
                {
                    named.Add(type.Name);
                    grew = true;

                    foreach (var next in type.SignatureNames)
                    {
                        grew |= named.Add(next);
                    }
                }
            }
        }

        foreach (var type in types.OrderBy(candidate => candidate.File, StringComparer.Ordinal).ThenBy(candidate => candidate.Line))
        {
            if (string.Equals(type.Name, face.Name, StringComparison.Ordinal) && string.Equals(type.File, face.File, StringComparison.Ordinal))
            {
                continue;
            }

            if (IsDirectChild(port, type.File))
            {
                if (type.Name.EndsWith("PortException", StringComparison.Ordinal))
                {
                    findings.Add(new Finding("code-placement-drift", $"Type '{type.Name}' in port folder '{relative}' sits beside the interface '{face.Name}'; no '*PortException.cs' file sits at the port root: the port root holds only 'I{name}.generated.cs'.", type.File, type.Line, null));
                    continue;
                }

                if (type.Name.Contains("ScopeLookup", StringComparison.Ordinal))
                {
                    findings.Add(new Finding("code-placement-drift", $"Type '{type.Name}' in port folder '{relative}' sits beside the interface '{face.Name}'; it belongs in 'Models/', and a '*ScopeLookup.cs' file without an interface is not a port.", type.File, type.Line, null));
                    continue;
                }

                findings.Add(new Finding("code-placement-drift", $"Type '{type.Name}' in port folder '{relative}' sits beside the interface '{face.Name}'; it belongs in 'Models/'.", type.File, type.Line, null));
            }
            else if (!named.Contains(type.Name))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{type.Name}' in port folder '{relative}' is named by no signature of '{face.Name}'; move it to Domain/{{Aggregates}}/ or the use case folder that uses it.", type.File, type.Line, null));
            }
        }

        foreach (var file in PortModelFiles(port).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            foreach (var nested in PortNestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Models/' under its port name.", file, 1, null));
            }
        }
    }

    /// <summary>Reports a port interface whose signatures name an aggregate root type: a port states plain capability types and never takes an AggregateRoot parameter.</summary>
    /// <param name="face">The single interface declared directly in the port folder.</param>
    /// <param name="relative">The port folder path relative to the consumer root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the declared aggregates, or null when the caller holds none.</param>
    private static void CheckPortAggregateRootSignatures(PortDeclaredType face, string relative, List<Finding> findings, ProjectModel? model = null)
    {
        var roots = new HashSet<string>(StringComparer.Ordinal) { "AggregateRoot" };

        if (model is not null)
        {
            foreach (var record in model.RecordsOfType(RecordTypes.Aggregate))
            {
                roots.Add(Naming.Pascal(NameOf(record)));
            }
        }

        var named = face.SignatureNames.Where(roots.Contains).Order(StringComparer.Ordinal).ToList();

        if (named.Count > 0)
        {
            findings.Add(new Finding("code-placement-drift", $"Port interface '{face.Name}' in port folder '{relative}' names the aggregate root type '{named[0]}' (an AggregateRoot) in a signature; a port states plain capability types in Models/, never an AggregateRoot parameter.", face.File, face.Line, null));
        }
    }

    /// <summary>Reports every concept subfolder under one port Models folder while the folder holds no more than ten files directly, and every folder under a concept subfolder, which holds files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="models">The absolute Models folder under a port.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPortModelsLevel(ConsumerConfig config, string models, List<Finding> findings)
    {
        var direct = ChildFiles(models, findings).Count(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));

        foreach (var child in ChildFolders(models, findings))
        {
            var name = Path.GetFileName(child);

            if (direct <= PortConceptThreshold || !Naming.Pascal(name).Equals(name, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Models/', which holds files only until it groups past {PortConceptThreshold} files into concept subfolders.", child, 1, null));
                continue;
            }

            CheckUseCaseFilesOnly(config, child, "grouping", findings);
        }
    }

    /// <summary>Reports every C# file under one port folder that references Entity Framework: a port states its capability in plain types, and the adapter maps it.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="port">The absolute port folder under Ports.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckPortFrameworkReferences(ConsumerConfig config, string port, List<Finding> findings, ProjectModel? model = null)
    {
        List<string> files;

        try
        {
            if (!Directory.Exists(port))
            {
                return;
            }

            files = CsFilesUnder(model, port)
                .Where(file => !PathText.Relative(port, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files)
        {
            SyntaxTree tree;

            try
            {
                if (!File.Exists(file))
                {
                    continue;
                }

                tree = TreeOf(model, file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (UsesEntityFramework(tree, model))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' references Entity Framework under a port; it belongs in the adapter under Infrastructure/.", file, 1, null));
            }
        }
    }

    /// <summary>Whether one C# file references Entity Framework through its syntax: an Entity Framework using directive, a resolved Entity Framework type symbol, or, when no compilation resolves the type, an Entity Framework type name in type syntax. Comments and string literals name no type syntax, so they never count.</summary>
    /// <param name="tree">The parsed tree of the file.</param>
    /// <param name="model">The loaded project model holding the backend compilation, or null when the caller holds none.</param>
    /// <returns>True when a using directive or a type syntax node names Entity Framework.</returns>
    private static bool UsesEntityFramework(SyntaxTree tree, ProjectModel? model = null)
    {
        var root = tree.GetRoot();

        foreach (var usingDirective in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
        {
            if (usingDirective.Name is { } imported && IsEntityFrameworkNamespace(imported.ToString()))
            {
                return true;
            }
        }

        var semantic = model?.BackendSemantics?.ModelFor(tree);

        foreach (var type in root.DescendantNodes().OfType<TypeSyntax>())
        {
            if (IsEntityFrameworkType(type, semantic))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether one type syntax node names Entity Framework: the resolved symbol sits in the Entity Framework namespace when a semantic model resolves it, and otherwise the simple names the type syntax states include a banned Entity Framework type name or the qualified name opens with the Entity Framework namespace.</summary>
    /// <param name="type">The type syntax to read.</param>
    /// <param name="semantic">The semantic model of the file, or null when no compilation was built.</param>
    /// <returns>True when the type is an Entity Framework type.</returns>
    private static bool IsEntityFrameworkType(TypeSyntax type, SemanticModel? semantic = null)
    {
        if (semantic is not null && semantic.GetSymbolInfo(type).Symbol is INamedTypeSymbol named)
        {
            return named.ContainingNamespace is { } owner
                && IsEntityFrameworkNamespace(owner.ToDisplayString());
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        AddSignatureNames(type, names);

        if (names.Overlaps(PortBannedTypeNames))
        {
            return true;
        }

        var written = type.ToString();

        if (written.StartsWith("global::", StringComparison.Ordinal))
        {
            written = written["global::".Length..];
        }

        return IsEntityFrameworkNamespace(written)
            || written.StartsWith("Microsoft.EntityFrameworkCore<", StringComparison.Ordinal)
            || written.StartsWith("Microsoft.EntityFrameworkCore.", StringComparison.Ordinal);
    }

    /// <summary>Whether a namespace name as written is the Entity Framework namespace or one under it.</summary>
    /// <param name="namespaceName">The namespace name as written, with any leading global qualifier dropped by the caller where one is stated.</param>
    /// <returns>True when the name is Microsoft.EntityFrameworkCore or a namespace under it.</returns>
    private static bool IsEntityFrameworkNamespace(string namespaceName)
    {
        var written = namespaceName;

        if (written.StartsWith("global::", StringComparison.Ordinal))
        {
            written = written["global::".Length..];
        }

        return string.Equals(written, "Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
            || written.StartsWith("Microsoft.EntityFrameworkCore.", StringComparison.Ordinal);
    }

    /// <summary>The nested type names one C# file declares inside another type: each record a port Models file nests instead of placing beside its owner.</summary>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>Each nested type name in file order; a file that cannot be read reads as empty.</returns>
    private static List<string> PortNestedTypesOf(string file, ProjectModel? model = null)
    {
        var nested = new List<string>();

        if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
        {
            return nested;
        }

        SyntaxTree tree;

        try
        {
            tree = TreeOf(model, file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return nested;
        }

        foreach (var declared in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declared.Parent is TypeDeclarationSyntax
                && !declared.Identifier.IsMissing
                && declared.Identifier.Span.Length > 0)
            {
                nested.Add(declared.Identifier.ValueText);
            }
        }

        return nested;
    }

    /// <summary>Whether the file sits directly in the folder rather than in one of its groupings.</summary>
    /// <param name="folder">The absolute folder.</param>
    /// <param name="file">The absolute file path.</param>
    /// <returns>True when the file's folder is the folder itself.</returns>
    private static bool IsDirectChild(string folder, string file) =>
        string.Equals(Path.GetDirectoryName(file), folder, StringComparison.OrdinalIgnoreCase);

    /// <summary>One top-level type declared in a port or adapter folder: its name, file, line, whether it is an interface, the simple type names its member signatures name, and the simple names its base list states.</summary>
    /// <param name="Name">The simple type name as declared.</param>
    /// <param name="File">The file declaring the type.</param>
    /// <param name="Line">The 1-based line of the type name.</param>
    /// <param name="IsInterface">Whether the declaration is an interface.</param>
    /// <param name="SignatureNames">The simple type names its members name: parameter and return types with their type arguments, then property, field and event types.</param>
    /// <param name="BaseNames">The simple type names its base list states: base classes and implemented interfaces with their type arguments.</param>
    sealed record PortDeclaredType(string Name, string File, int Line, bool IsInterface, HashSet<string> SignatureNames, HashSet<string> BaseNames);

    /// <summary>The C# files in one port Models folder: its direct files with its concept subfolder files.</summary>
    /// <param name="port">The absolute port folder under Ports.</param>
    /// <returns>The Models files in ordinal order.</returns>
    private static List<string> PortModelFiles(string port)
    {
        var models = ChildFolders(port).FirstOrDefault(child => string.Equals(Path.GetFileName(child), "Models", StringComparison.OrdinalIgnoreCase));

        if (models is null)
        {
            return [];
        }

        var files = ChildFiles(models);

        foreach (var child in ChildFolders(models))
        {
            files.AddRange(ChildFiles(child));
        }

        return files;
    }

    /// <summary>The top-level types each C# file in a port folder declares, in file order, with the simple type names each member signature names: the interface beside its Models/ grouping.</summary>
    /// <param name="port">The absolute port folder under Ports.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The declared types in file order, each with its signature names; a file that cannot be read reads as empty.</returns>
    private static List<PortDeclaredType> PortTypesOf(string port, ProjectModel? model = null)
    {
        var files = ChildFiles(port);
        files.AddRange(PortModelFiles(port));

        return DeclaredTypesOf(files, model);
    }

    /// <summary>The top-level types each C# file in an adapter folder declares, in file order: the adapter, options, exception and collaborator files beside the Models/ grouping with its concept subfolders.</summary>
    /// <param name="adapter">The absolute adapter folder under Infrastructure.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The declared types in file order, each with its signature names; a file that cannot be read reads as empty.</returns>
    private static List<PortDeclaredType> AdapterTypesOf(string adapter, ProjectModel? model = null)
    {
        var files = ChildFiles(adapter);

        foreach (var child in ChildFolders(adapter))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Parts", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(name, "Models", StringComparison.OrdinalIgnoreCase))
            {
                files.AddRange(ChildFiles(child));
                continue;
            }

            foreach (var nested in ChildFolders(child))
            {
                files.AddRange(ChildFiles(nested));
            }

            files.AddRange(ChildFiles(child));
        }

        return DeclaredTypesOf(files, model);
    }

    /// <summary>The top-level types the C# files declare, in file order, with the simple type names each member signature names.</summary>
    /// <param name="files">The absolute files to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The declared types in file order, each with its signature names; a file that cannot be read reads as empty.</returns>
    private static List<PortDeclaredType> DeclaredTypesOf(List<string> files, ProjectModel? model = null)
    {
        var types = new List<PortDeclaredType>();

        foreach (var file in files)
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            SyntaxTree tree;

            try
            {
                if (!File.Exists(file))
                {
                    continue;
                }

                tree = TreeOf(model, file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = tree.GetRoot();

            foreach (var declared in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
            {
                if (declared is not TypeDeclarationSyntax and not EnumDeclarationSyntax and not DelegateDeclarationSyntax)
                {
                    continue;
                }

                if (declared.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                // A C# 14 extension block is a type declaration with no name, so it names no type.
                if (declared is TypeDeclarationSyntax extension
                    && (extension.Identifier.IsMissing || extension.Identifier.Span.Length == 0))
                {
                    continue;
                }

                var names = new HashSet<string>(StringComparer.Ordinal);
                var bases = new HashSet<string>(StringComparer.Ordinal);

                if (declared is TypeDeclarationSyntax type)
                {
                    if (type.BaseList is not null)
                    {
                        foreach (var baseType in type.BaseList.Types)
                        {
                            AddSignatureNames(baseType.Type, bases);
                        }
                    }

                    if (type.ParameterList is not null)
                    {
                        foreach (var parameter in type.ParameterList.Parameters)
                        {
                            AddSignatureNames(parameter.Type, names);
                        }
                    }

                    foreach (var member in type.Members)
                    {
                        AddMemberNames(member, names);
                    }
                }
                else if (declared is DelegateDeclarationSyntax delegateType)
                {
                    AddSignatureNames(delegateType.ReturnType, names);

                    foreach (var parameter in delegateType.ParameterList.Parameters)
                    {
                        AddSignatureNames(parameter.Type, names);
                    }
                }

                var identifier = declared switch
                {
                    TypeDeclarationSyntax named => named.Identifier,
                    EnumDeclarationSyntax named => named.Identifier,
                    DelegateDeclarationSyntax named => named.Identifier,
                    _ => default,
                };
                var line = tree.GetLineSpan(identifier.Span).StartLinePosition.Line + 1;
                types.Add(new PortDeclaredType(identifier.ValueText, file, line, declared is InterfaceDeclarationSyntax, names, bases));
            }
        }

        return types;
    }

    /// <summary>Adds the simple type names one member signature names: a method's return and parameter types, a property, field or event type, or an indexer's type and parameter types.</summary>
    /// <param name="member">The member whose signature is read.</param>
    /// <param name="names">The names collected so far.</param>
    private static void AddMemberNames(MemberDeclarationSyntax member, HashSet<string> names)
    {
        switch (member)
        {
            case MethodDeclarationSyntax method:
                AddSignatureNames(method.ReturnType, names);

                foreach (var parameter in method.ParameterList.Parameters)
                {
                    AddSignatureNames(parameter.Type, names);
                }

                break;
            case PropertyDeclarationSyntax property:
                AddSignatureNames(property.Type, names);
                break;
            case FieldDeclarationSyntax field:
                AddSignatureNames(field.Declaration.Type, names);
                break;
            case EventFieldDeclarationSyntax fieldEvent:
                AddSignatureNames(fieldEvent.Declaration.Type, names);
                break;
            case EventDeclarationSyntax declaredEvent:
                AddSignatureNames(declaredEvent.Type, names);
                break;
            case IndexerDeclarationSyntax indexer:
                AddSignatureNames(indexer.Type, names);

                foreach (var parameter in indexer.ParameterList.Parameters)
                {
                    AddSignatureNames(parameter.Type, names);
                }

                break;
            default:
                break;
        }
    }

    /// <summary>Adds the simple names one type use states: its own name with each nested type argument name, unqualified and without nullability or array ranks.</summary>
    /// <param name="type">The type syntax as written, or null when the signature states none.</param>
    /// <param name="names">The names collected so far.</param>
    private static void AddSignatureNames(TypeSyntax? type, HashSet<string> names)
    {
        switch (type)
        {
            case null:
                break;
            case IdentifierNameSyntax plain:
                names.Add(plain.Identifier.ValueText);
                break;
            case GenericNameSyntax generic:
                names.Add(generic.Identifier.ValueText);

                foreach (var argument in generic.TypeArgumentList.Arguments)
                {
                    AddSignatureNames(argument, names);
                }

                break;
            case QualifiedNameSyntax qualified:
                AddSignatureNames(qualified.Right, names);
                break;
            case AliasQualifiedNameSyntax alias:
                AddSignatureNames(alias.Name, names);
                break;
            case NullableTypeSyntax nullable:
                AddSignatureNames(nullable.ElementType, names);
                break;
            case ArrayTypeSyntax array:
                AddSignatureNames(array.ElementType, names);
                break;
            case TupleTypeSyntax tuple:
                foreach (var element in tuple.Elements)
                {
                    AddSignatureNames(element.Type, names);
                }

                break;
            case PointerTypeSyntax pointer:
                AddSignatureNames(pointer.ElementType, names);
                break;
            case FunctionPointerTypeSyntax pointer:
                // The last function pointer parameter states the return type.
                foreach (var parameter in pointer.ParameterList.Parameters)
                {
                    AddSignatureNames(parameter.Type, names);
                }

                break;
            default:
                break;
        }
    }
}
