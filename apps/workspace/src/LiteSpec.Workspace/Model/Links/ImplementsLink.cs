namespace LiteSpec.Cli.Model.Links;

/// <summary>
///     One computed implements link: code to a record. To is the bare record
///     identifier; Facet carries the mark's facet when it has one.
/// </summary>
sealed record ImplementsLink(string Path, string To, string Kind, string? Facet = null)
{
    /// <summary>Gets a value indicating whether the link proves the implementation: a bare primary mark with no facet.</summary>
    public bool ProvesImplementation => Facet is null;
}
