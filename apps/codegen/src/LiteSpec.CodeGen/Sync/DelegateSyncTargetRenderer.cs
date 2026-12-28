namespace LiteSpec.Cli.Sync;

/// <summary>Adapts a target-rendering delegate into an <see cref="ISyncTargetRenderer"/>.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
/// <param name="kind">The canonical sync target kind.</param>
/// <param name="render">The render action invoked for the target.</param>
internal sealed class DelegateSyncTargetRenderer(string kind, Action<SyncRenderContext> render) : ISyncTargetRenderer
{
    /// <summary>Gets the canonical sync target kind handled by this renderer.</summary>
    public string Kind { get; } = kind;

    /// <summary>Invokes the underlying render delegate.</summary>
    /// <param name="context">The render context.</param>
    public void Render(SyncRenderContext context) => render(context);
}
