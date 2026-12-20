using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the module read models: the top-level ReadModels folder at the module root with one folder per declared read model, each holding its root files with its projections.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Allowed subfolders of one read model folder: its projections.</summary>
    static readonly HashSet<string> ReadModelSubFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Projections",
    };

    /// <summary>
    ///     Reports the module ReadModels folder when the module declares no read model, and every plural folder under
    ///     it that names no declared read model of the module. A ReadModels folder sits at the module root beside
    ///     Ports only in a module that declares at least one read model record; each named plural folder holds its
    ///     read model files only.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="readModels">The absolute ReadModels folder at the module root.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckModuleReadModelsLevel(ConsumerConfig config, string readModels, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings, ProjectModel? model = null)
    {
        if (!homes.Any(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "ReadModels", StringComparison.OrdinalIgnoreCase)))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, readModels)}' names no read model of the module; only a module declaring a read model keeps a ReadModels/ folder.", readModels, 1, null));
        }

        foreach (var child in ChildFolders(readModels, findings))
        {
            var name = Path.GetFileName(child);

            if (homes.Any(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "ReadModels", StringComparison.OrdinalIgnoreCase) && SameName(name, home.Folder)))
            {
                CheckReadModelLevel(config, child, findings, model);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no read model of the module.", child, 1, null));
        }

        foreach (var file in ChildFiles(readModels, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in ReadModels/, which holds only one folder per read model.", file, 1, null));
        }
    }

    /// <summary>Reports the layout of one read model folder: any subfolder outside Projections, each projection file outside the projection suffix, each root file outside the read model, its key and its reader, and each nested record inside its files. Projections is the only allowed home for projections, and it exists only when it holds a part.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="readModel">The absolute plural folder of one read model under ReadModels.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</follows>
    private static void CheckReadModelLevel(ConsumerConfig config, string readModel, List<Finding> findings, ProjectModel? model = null)
    {
        var plural = Path.GetFileName(readModel);
        var singular = SingularOf(plural);

        foreach (var child in ChildFolders(readModel, findings))
        {
            var part = Path.GetFileName(child);

            if (!ReadModelSubFolders.Contains(part))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in read model '{plural}', which holds only 'Projections/'.", child, 1, null));
                continue;
            }

            CheckReadModelProjectionsLevel(config, child, findings, model);
        }

        var modelFile = singular + "ReadModel.cs";
        var key = singular + "ReadModelKey.cs";
        var reader = "I" + singular + "ReadModelReader.cs";
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in ChildFiles(readModel, findings))
        {
            var fileName = Path.GetFileName(file);
            seen.Add(fileName);

            if (!string.Equals(fileName, modelFile, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, key, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, reader, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in read model '{plural}', which holds only '{modelFile}', '{key}' and '{reader}'.", file, 1, null));
                continue;
            }

            foreach (var nested in ReadModelNestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Projections/' under its read model name.", file, 1, null));
            }
        }

        if (!seen.Contains(modelFile))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, readModel)}' holds no '{modelFile}' file for its read model.", readModel, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one read model Projections folder, which holds files only, every non-C# file under it, and every projection file that names no projection suffix: a projection, its generated projection, or its generated event handler.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="projections">The absolute Projections folder under one read model.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckReadModelProjectionsLevel(ConsumerConfig config, string projections, List<Finding> findings, ProjectModel? model = null)
    {
        CheckUseCaseFilesOnly(config, projections, "read model subfolder", findings);
        CheckCodeFilesOnly(config, projections, findings);

        foreach (var file in ChildFiles(projections, findings))
        {
            var fileName = Path.GetFileName(file);

            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                && !fileName.EndsWith("Projection.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("Projection.generated.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("EventHandler.generated.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Projections/', which holds only '*Projection.cs' files, '*Projection.generated.cs' files and '*EventHandler.generated.cs' files.", file, 1, null));
            }

            foreach (var nested in ReadModelNestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Projections/' under its read model name.", file, 1, null));
            }
        }
    }

    /// <summary>The nested type names one C# file declares inside another type: each record a read model file nests instead of placing in its Models folder.</summary>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>Each nested type name in file order; a file that cannot be read reads as empty.</returns>
    private static List<string> ReadModelNestedTypesOf(string file, ProjectModel? model = null)
    {
        var nested = new List<string>();

        if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
        {
            return nested;
        }

        Microsoft.CodeAnalysis.SyntaxTree tree;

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
}
