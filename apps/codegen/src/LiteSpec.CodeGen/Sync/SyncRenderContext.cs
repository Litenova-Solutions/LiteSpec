using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Sync;

/// <summary>Execution context passed to an <see cref="ISyncTargetRenderer"/> during a sync plan build.</summary>
/// <param name="model">The built project model.</param>
/// <param name="target">The validated sync target being rendered.</param>
/// <param name="files">The destination list receiving generated files.</param>
/// <param name="errors">The destination list receiving blocking contract errors.</param>
/// <param name="warnings">The destination list receiving non-blocking warnings.</param>
internal sealed class SyncRenderContext(
    ProjectModel model,
    SyncTarget target,
    List<SyncPlan.SyncedFile> files,
    List<string> errors,
    List<string> warnings)
{
    /// <summary>Gets the built project model.</summary>
    public ProjectModel Model { get; } = model;

    /// <summary>Gets the validated sync target being rendered.</summary>
    public SyncTarget Target { get; } = target;

    /// <summary>Gets the destination list receiving generated files.</summary>
    public List<SyncPlan.SyncedFile> Files { get; } = files;

    /// <summary>Gets the destination list receiving blocking contract errors.</summary>
    public List<string> Errors { get; } = errors;

    /// <summary>Gets the destination list receiving non-blocking warnings.</summary>
    public List<string> Warnings { get; } = warnings;
}
