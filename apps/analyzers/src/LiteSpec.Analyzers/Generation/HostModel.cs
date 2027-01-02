using System;
using LiteSpec.Model;

namespace LiteSpec.Analyzers.Generation;

/// <summary>
/// The compilation facts the generator reads beside the records and the marks: the project layer
/// and whether the compilation is a module project or a module host.
/// The layer follows the assembly name suffix: a module project names no layer.
/// The Kernel and Platform assemblies are product-wide projects and generate nothing.
/// </summary>
internal sealed class HostModel : IEquatable<HostModel>
{
    /// <summary>Initializes a new instance of the <see cref="HostModel"/> class.</summary>
    /// <param name="layer">The project layer.</param>
    /// <param name="moduleProject">Whether the compilation is a module project.</param>
    /// <param name="moduleHost">Whether the compilation is a host beside a module project.</param>
    public HostModel(ArchitectureLayer layer, bool moduleProject, bool moduleHost = false)
    {
        ModuleHost = moduleHost;
        Layer = layer;
        ModuleProject = moduleProject;
    }

    /// <summary>Gets the project layer.</summary>
    public ArchitectureLayer Layer { get; }

    /// <summary>Gets a value indicating whether the compilation is a module project.</summary>
    public bool ModuleProject { get; }

    /// <summary>
    ///     Gets a value indicating whether the compilation is a host beside a module
    ///     project: its layer comes from its assembly name, and the module project generates the
    ///     values it uses.
    /// </summary>
    public bool ModuleHost { get; }

    /// <summary>Creates a host model from the assembly name.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>The host model.</returns>
    public static HostModel Create(string assemblyName)
    {
        var layer = ArchitectureLayerResolver.FromAssemblyName(assemblyName);

        // A module project names no layer and generates the registry, the permissions and
        // the roles. The Kernel and Platform assemblies are neither a module project nor a
        // host (their names map to the Domain and Infrastructure layers), so they generate nothing.
        var productWide = IsProductWideAssembly(assemblyName);
        var moduleProject = layer == ArchitectureLayer.None && !productWide;
        var moduleHost = layer != ArchitectureLayer.None && !productWide;

        return new HostModel(layer, moduleProject, moduleHost);
    }

    /// <summary>
    ///     Returns true when the assembly is a product-wide project, the Kernel or the Platform; otherwise false.
    ///     Neither is a module, so its layer folders (the Kernel's <c>Domain/</c>) never open module detection.
    /// </summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>True when the assembly name ends with the Kernel or Platform segment; otherwise false.</returns>
    private static bool IsProductWideAssembly(string assemblyName) =>
        assemblyName.Equals("Kernel", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal)
        || assemblyName.Equals("Platform", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Platform", StringComparison.Ordinal);

    /// <inheritdoc />
    public bool Equals(HostModel? other) =>
        other is not null && Layer == other.Layer
        && ModuleProject == other.ModuleProject && ModuleHost == other.ModuleHost;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is HostModel other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            hash = hash * 31 + Layer.GetHashCode();
            hash = hash * 31 + ModuleProject.GetHashCode();
            hash = hash * 31 + ModuleHost.GetHashCode();

            return hash;
        }
    }
}
