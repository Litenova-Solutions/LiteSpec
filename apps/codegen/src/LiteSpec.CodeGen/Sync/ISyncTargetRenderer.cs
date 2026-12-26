namespace LiteSpec.Cli.Sync;

/// <summary>Renders generated source files for one sync target kind.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal interface ISyncTargetRenderer
{
    /// <summary>Gets the canonical sync target kind handled by this renderer (for example, <c>command-handlers</c>).</summary>
    string Kind { get; }

    /// <summary>Appends generated files, errors, and warnings for the target in <paramref name="context"/>.</summary>
    /// <param name="context">The render context carrying the model, target, and output collections.</param>
    void Render(SyncRenderContext context);
}
