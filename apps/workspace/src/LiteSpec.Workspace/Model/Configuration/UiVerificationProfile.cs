namespace LiteSpec.Cli.Model.Configuration;

/// <summary>The density profile the route checks read.</summary>
enum UiVerificationProfile
{
    /// <summary>The compact density: tight gaps, small controls, warnings by default.</summary>
    Compact,

    /// <summary>The standard density: the default gaps, controls and blocking level.</summary>
    Standard,

    /// <summary>The spacious density: wide gaps, large controls and the blocking level.</summary>
    Spacious,

    /// <summary>A project-tuned density: the standard measures, with the differences carried by its checks.</summary>
    Custom,
}
