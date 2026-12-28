using LiteSpec.Maintain.Validate.Repository;

namespace LiteSpec.Maintain.Validate;

/// <summary>
///     The shared state one validation run carries: the repository root, the
///     diagnostic sink, and the focused contract validators that share them.
/// </summary>
internal sealed class ValidationContext
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ValidationContext"/> class.
    /// </summary>
    /// <param name="root">The resolved repository root.</param>
    /// <param name="add">The diagnostic sink, taking the relative path, line, code, and message.</param>
    public ValidationContext(string root, Action<string, int, string, string> add)
    {
        Root = root;
        Add = add;
        Manifest = new ManifestValidator(this);
        Links = new LinkValidator(this);
        Registry = new RegistryValidator(this);
        SkillSurface = new SkillSurfaceValidator(this);
        Residue = new ResidueValidator(this);
        BootstrapContract = new BootstrapContractValidator(this);
    }

    /// <summary>Gets the resolved repository root.</summary>
    public string Root { get; }

    /// <summary>Gets the diagnostic sink, taking the relative path, line, code, and message.</summary>
    public Action<string, int, string, string> Add { get; }

    /// <summary>Gets the manifest and schema validator.</summary>
    public ManifestValidator Manifest { get; }

    /// <summary>Gets the Markdown link and anchor validator.</summary>
    public LinkValidator Links { get; }

    /// <summary>Gets the published UI Registry validator.</summary>
    public RegistryValidator Registry { get; }

    /// <summary>Gets the CLI command and MCP skill surface parity validator.</summary>
    public SkillSurfaceValidator SkillSurface { get; }

    /// <summary>Gets the zero-residue and zero-leak validator.</summary>
    public ResidueValidator Residue { get; }

    /// <summary>Gets the bootstrap starter contract validator.</summary>
    public BootstrapContractValidator BootstrapContract { get; }
}
