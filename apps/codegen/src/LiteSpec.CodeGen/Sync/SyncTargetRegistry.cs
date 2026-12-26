using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Sync;

/// <summary>Registry dispatching sync target kinds to their <see cref="ISyncTargetRenderer"/> implementations in O(1).</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed class SyncTargetRegistry
{
    /// <summary>Lookup table of renderers keyed by canonical target kind.</summary>
    private readonly Dictionary<string, ISyncTargetRenderer> _renderers;

    /// <summary>Initializes a new instance of the <see cref="SyncTargetRegistry"/> class.</summary>
    /// <param name="renderers">The renderers to register.</param>
    public SyncTargetRegistry(IEnumerable<ISyncTargetRenderer> renderers)
    {
        _renderers = new Dictionary<string, ISyncTargetRenderer>(StringComparer.Ordinal);

        foreach (var renderer in renderers)
        {
            _renderers[renderer.Kind] = renderer;
        }
    }

    /// <summary>Renders the given target using the matching registered renderer, or returns an empty list when none is registered.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="errors">The error collector.</param>
    /// <param name="warnings">The warning collector.</param>
    /// <returns>The rendered files for the target.</returns>
    public List<SyncPlan.SyncedFile> Render(ProjectModel model, SyncTarget target, List<string> errors, List<string> warnings)
    {
        var files = new List<SyncPlan.SyncedFile>();

        if (_renderers.TryGetValue(target.Kind, out var renderer))
        {
            renderer.Render(new SyncRenderContext(model, target, files, errors, warnings));
        }

        return files;
    }
}
