using System;

namespace LiteSpec.Model;

/// <summary>
///     One mark read from text: the verb it was written with, the record
///     identifier it names, the offset where the mark starts, and whether it
///     was written as an attribute rather than a tag. The caller assigns the
///     style from the language it reads: a tag in C# is <see cref="MarkStyle.Xml" />,
///     a tag in an operations comment is <see cref="MarkStyle.Comment" />, and an
///     attribute is <see cref="MarkStyle.Attribute" />.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
public sealed class ParsedMark : IEquatable<ParsedMark>
{
    /// <summary>Initializes a new instance of the <see cref="ParsedMark"/> class.Creates a parsed mark.</summary>
    /// <param name="verb">The verb the mark was written with.</param>
    /// <param name="recordId">The record identifier as written, trimmed and non-empty, with any facet split out.</param>
    /// <param name="index">The offset where the mark starts.</param>
    /// <param name="fromAttribute">True for an attribute, false for a tag.</param>
    /// <exception cref="ArgumentNullException">The record identifier is null.</exception>
    public ParsedMark(MarkVerb verb, string recordId, int index, bool fromAttribute)
    {
        if (recordId is null)
        {
            throw new ArgumentNullException(nameof(recordId));
        }

        var valid = Identifiers.TrySplitFacet(recordId, verb, out var baseId, out var facet);
        Verb = verb;
        RawId = recordId;
        RecordId = valid ? baseId : recordId;
        Facet = facet;
        HasMalformedFacet = !valid;
        Index = index;
        FromAttribute = fromAttribute;
    }

    /// <summary>Gets the verb the mark was written with.</summary>
    public MarkVerb Verb { get; }

    /// <summary>
    ///     Gets the bare record identifier: for a valid <c>implements</c> facet the
    ///     identifier without its facet, otherwise the identifier as written, so a
    ///     malformed facet still fails the unknown-record checks.
    /// </summary>
    public string RecordId { get; }

    /// <summary>Gets the record identifier exactly as written in the mark, facet included.</summary>
    public string RawId { get; }

    /// <summary>
    ///     Gets the facet of an <c>implements</c> mark, or the proof plane of a
    ///     <c>proves</c> mark on a scenario or rule, or null when the mark is
    ///     bare or its verb carries no facet. On a method, an
    ///     <c>external-system/&lt;id&gt;#&lt;op&gt;</c> facet names the operation the
    ///     method serves, not a type-level facet of the system record.
    /// </summary>
    public string? Facet { get; }

    /// <summary>
    ///     Gets the proof plane of a <c>proves</c> mark on a scenario or rule:
    ///     the facet after the number sign when it splits cleanly, or null for a
    ///     bare mark and every other verb. The mark rules judge whether the
    ///     plane belongs to the closed proof-plane vocabulary.
    /// </summary>
    public string? Plane => Verb == MarkVerb.Proves ? Facet : null;

    /// <summary>Gets a value indicating whether an <c>implements</c> mark carried a number sign that failed the facet grammar.</summary>
    public bool HasMalformedFacet { get; }

    /// <summary>Gets a value indicating whether the mark proves the implementation: a bare mark with no malformed facet.</summary>
    public bool ProvesImplementation => Facet is null && !HasMalformedFacet;

    /// <summary>Gets the offset where the mark starts.</summary>
    public int Index { get; }

    /// <summary>Gets a value indicating whether true for an attribute, false for a tag.</summary>
    public bool FromAttribute { get; }

    /// <inheritdoc />
    public bool Equals(ParsedMark? other)
    {
        if (other is null)
        {
            return false;
        }

        return Verb == other.Verb
            && string.Equals(RecordId, other.RecordId, StringComparison.Ordinal)
            && string.Equals(RawId, other.RawId, StringComparison.Ordinal)
            && Index == other.Index
            && FromAttribute == other.FromAttribute;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ParsedMark other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            hash = hash * 31 + Verb.GetHashCode();
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(RecordId);
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(RawId);
            hash = hash * 31 + Index.GetHashCode();
            hash = hash * 31 + FromAttribute.GetHashCode();
            return hash;
        }
    }

    /// <inheritdoc />
    public override string ToString() =>
        Verb.ToTagName() + " " + RawId + " (at " + Index + ")";
}
