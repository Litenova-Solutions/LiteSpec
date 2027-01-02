using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Code;

/// <summary>
///     One mark as read from source: its bare record identifier, style and verb,
///     where it sits, its facet when an implements mark carries one, whether it
///     sits in generated code, and whether its facet failed the facet grammar.
/// </summary>
sealed record CodeMark(
    string RecordId,
    MarkStyle Style,
    MarkVerb Verb,
    string File,
    int Line,
    string? Facet = null,
    bool IsGenerated = false,
    bool HasMalformedFacet = false)
{
    /// <summary>Gets the record identifier exactly as written, facet included.</summary>
    public string RawId => Facet is { Length: > 0 } ? $"{RecordId}#{Facet}" : RecordId;

    /// <summary>Gets a value indicating whether the mark proves the implementation: a bare implements mark with no malformed facet.</summary>
    public bool ProvesImplementation => Verb == MarkVerb.Implements && Facet is null && !HasMalformedFacet;
}
