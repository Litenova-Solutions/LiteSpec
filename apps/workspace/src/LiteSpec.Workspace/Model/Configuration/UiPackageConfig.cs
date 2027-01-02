namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     The shared UI package declared under <c>ui.package</c> in the consumer configuration.
/// </summary>
/// <param name="Name">The package name, such as <c>@storefront/ui</c>.</param>
/// <param name="Path">The resolved absolute package directory, or empty when omitted.</param>
/// <param name="PublicExports">The declared <c>publicExports</c> entry points.</param>
sealed record UiPackageConfig(
    string Name,
    string Path,
    IReadOnlyList<string> PublicExports);
