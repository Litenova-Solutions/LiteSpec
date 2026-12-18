using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Sync;

/// <summary>The scenario harness part of the sync plan: collects the one generated harness file per target.</summary>
#pragma warning disable SA1649 // The partial sync plan hook lives in its own file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects the generated scenario harness file when linked.</summary>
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

        files.Add(new SyncedFile(
            Path.Combine(folder, "ScenarioHarness.generated.cs"),
            ScenarioHarnessRenderer.RenderDotnet(harnessNamespace, target.AssertionScope, useWebApplicationFactory)));
    }
}
#pragma warning restore SA1649
