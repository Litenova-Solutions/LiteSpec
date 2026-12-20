using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Sync;

/// <summary>The scenario harness part of the sync plan: collects the generated harness files, one per top-level type, per target.</summary>
#pragma warning disable SA1649 // The partial sync plan hook lives in its own file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects the generated scenario harness files, one per top-level type, when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectScenarioHarness(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        var folder = Combine(model.Config.Root, SyncNaming.ResolveModule(target.Path, ""));
        var harnessNamespace = SyncNaming.ResolveModule(target.Namespace, "");
        var useWebApplicationFactory = ScenarioHarnessRenderer.ShouldEmitWebApplicationFactory(
            model.Config.Root,
            folder,
            harnessNamespace);

        foreach (var harnessFile in ScenarioHarnessRenderer.RenderDotnetFiles(
            harnessNamespace,
            assertionScope: true,
            useWebApplicationFactory))
        {
            files.Add(new SyncedFile(Path.Combine(folder, harnessFile.FileName), harnessFile.Content));
        }
    }
}
#pragma warning restore SA1649
