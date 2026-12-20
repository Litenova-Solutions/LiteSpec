using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Sync;

/// <summary>The scenario harness part of the sync plan: collects the generated harness files, one per top-level type, per target, with the outbox store delegates in the OutboxDelegates folder.</summary>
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
            var fileFolder = IsOutboxDelegateFile(harnessFile.FileName)
                ? Path.Combine(folder, "OutboxDelegates")
                : folder;
            files.Add(new SyncedFile(Path.Combine(fileFolder, harnessFile.FileName), harnessFile.Content));
        }
    }

    /// <summary>Whether one harness file is an outbox store delegate that belongs in the OutboxDelegates folder.</summary>
    /// <param name="fileName">The generated harness file name.</param>
    /// <returns>True when the file is one of the five outbox store delegate files.</returns>
    private static bool IsOutboxDelegateFile(string fileName) =>
        fileName is "StagedRead.generated.cs"
            or "DeadLetterRead.generated.cs"
            or "StagedTypeRead.generated.cs"
            or "HopDelivery.generated.cs"
            or "EnvelopeRedelivery.generated.cs";
}
#pragma warning restore SA1649
