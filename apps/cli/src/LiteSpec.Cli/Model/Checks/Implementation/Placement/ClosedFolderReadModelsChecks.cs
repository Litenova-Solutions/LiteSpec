using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the module read models: the top-level ReadModels folder at the module root with one folder per declared read model.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>
    ///     Reports the module ReadModels folder when the module declares no read model, and every plural folder under
    ///     it that names no declared read model of the module. A ReadModels folder sits at the module root beside
    ///     Ports only in a module that declares at least one read model record; each named plural folder holds its
    ///     read model files only.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="readModels">The absolute ReadModels folder at the module root.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckModuleReadModelsLevel(ConsumerConfig config, string readModels, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        if (!homes.Any(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "ReadModels", StringComparison.OrdinalIgnoreCase)))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, readModels)}' names no read model of the module; only a module declaring a read model keeps a ReadModels/ folder.", readModels, 1, null));
        }

        CheckHomeLevel(config, readModels, moduleName, "ReadModels", homes, findings);
    }
}
