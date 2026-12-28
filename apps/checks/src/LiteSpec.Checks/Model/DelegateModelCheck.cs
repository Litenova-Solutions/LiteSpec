using LiteSpec.Model;

namespace LiteSpec.Cli.Model;

/// <summary>Adapts a static check delegate into an <see cref="IModelCheck"/>.</summary>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
/// <param name="run">The check delegate.</param>
/// <param name="layer">The record layer required for this check to run.</param>
/// <param name="name">Optional explicit display name; defaults to the delegate's declaring type and method.</param>
internal sealed class DelegateModelCheck(
    Action<ProjectModel, List<Finding>> run,
    RecordLayer layer,
    string? name = null) : IModelCheck
{
    /// <summary>Gets the human-readable check name.</summary>
    public string Name { get; } = name ?? FormatDelegateName(run);

    /// <summary>Gets the record layer required for this check to run.</summary>
    public RecordLayer Layer { get; } = layer;

    /// <summary>Evaluates the model using the wrapped delegate.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="findings">The list receiving raised findings.</param>
    public void Run(ProjectModel model, List<Finding> findings) => run(model, findings);

    /// <summary>Formats a delegate's declaring type and method name for diagnostics.</summary>
    /// <param name="action">The check delegate.</param>
    /// <returns>The formatted check name.</returns>
    private static string FormatDelegateName(Action<ProjectModel, List<Finding>> action)
    {
        var method = action.Method;
        var type = method.DeclaringType?.Name ?? "Check";
        return $"{type}.{method.Name}";
    }
}
