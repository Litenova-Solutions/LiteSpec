using LiteSpec.Model;

namespace LiteSpec.Cli.Model;

/// <summary>A single closed-world specification check executed against a built <see cref="ProjectModel"/>.</summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
internal interface IModelCheck
{
    /// <summary>Gets the human-readable check name used in timing reports.</summary>
    string Name { get; }

    /// <summary>Gets the record layer required for this check to run.</summary>
    RecordLayer Layer { get; }

    /// <summary>Evaluates the model and appends any findings to <paramref name="findings"/>.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="findings">The list receiving raised findings.</param>
    void Run(ProjectModel model, List<Finding> findings);
}
