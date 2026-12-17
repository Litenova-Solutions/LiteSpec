using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LiteSpec.Model;

/// <summary>
///     Identifier shapes and citation matching.
/// </summary>
/// <follows>litespec/core/language#use-the-declared-record-identifier-grammar</follows>
/// <follows>litespec/core/language#resolve-every-identifier-citation</follows>
public static class Identifiers
{
    /// <summary>A citation of a project record.</summary>
    public static readonly Regex Citation = BuildCitation();

    /// <summary>The pattern of a shared standards provision citation.</summary>
    private static readonly Regex SharedCitationRegex = new Regex(
        @"\blitespec/[a-z0-9]+(?:-[a-z0-9]+)*(?:/[a-z0-9]+(?:-[a-z0-9]+)*)*#[a-z0-9]+(?:-[a-z0-9]+)*",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The pattern of a whole domain event record id, such as <c>domain-event/expense.submitted</c>.</summary>
    public static readonly Regex DomainEventId = new Regex(
        @"^domain-event/[a-z0-9]+(?:-[a-z0-9]+)*\.[a-z0-9]+(?:-[a-z0-9]+)*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The pattern of an implements anchor on a reaction or job.</summary>
    public static readonly Regex ImplementsTag = new Regex(
        @"<implements>\s*(?<id>use-case/[A-Za-z0-9][A-Za-z0-9._-]*)\s*</implements>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The pattern of a test's proves claim, with its optional proof-plane facet.</summary>
    public static readonly Regex ProvesTag = new Regex(
        @"<proves>\s*(?<id>(?:scenario|rule)/[A-Za-z0-9][A-Za-z0-9._-]*(?:#[a-z][a-z0-9-]*)?)\s*</proves>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    ///     The closed proof-plane vocabulary of a <c>proves</c> mark on a scenario or rule,
    ///     from the narrowest plane to the widest: the Domain plane proves a rule from
    ///     explicit inputs alone, the Integration plane proves through the real mediator
    ///     and database, the HTTP Contract plane proves through the real host, and the
    ///     Live plane proves against the running product.
    /// </summary>
    private static readonly string[] ProofPlaneVocabulary = ["domain", "integration", "http", "live"];

    /// <summary>Gets the closed proof-plane vocabulary of a <c>proves</c> mark, narrowest plane first.</summary>
    public static IReadOnlyList<string> ProofPlanes => ProofPlaneVocabulary;

    /// <summary>The pattern of a provision heading line, which holds no ID text.</summary>
    public static readonly Regex ProvisionHeading = new Regex(
        @"^###\s+(?<heading>.+?)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The pattern of a refusal code in identifier form.</summary>
    private static readonly Regex RefusalCodeRegex = new Regex(
        @"\b[a-z0-9]+(?:-[a-z0-9]+)*\.[a-z0-9]+(?:-[a-z0-9]+)*\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>A citation of a shared standards provision: litespec/&lt;page&gt;#&lt;slug&gt;.</summary>
    /// <returns>The shared-citation pattern.</returns>
    public static Regex SharedCitation() => SharedCitationRegex;

    /// <summary>A refusal code in identifier form: module and name in kebab-case.</summary>
    /// <returns>The refusal-code pattern.</returns>
    public static Regex RefusalCode() => RefusalCodeRegex;

    /// <summary>Builds the record-citation pattern from every record type.</summary>
    /// <returns>The record-citation pattern.</returns>
    private static Regex BuildCitation()
    {
        var kinds = string.Join(
            "|",
            RecordTypes.All.OrderBy(kind => kind, StringComparer.Ordinal).Select(Regex.Escape));

        return new Regex(
            $@"(?<![A-Za-z0-9_./-])(?:{kinds})/[A-Za-z0-9][A-Za-z0-9._-]*",
            RegexOptions.Compiled);
    }

    /// <summary>
    ///     Splits an identifier into its prefix, home and name.
    /// </summary>
    /// <param name="id">The identifier to split.</param>
    /// <param name="prefix">The record type before the first slash.</param>
    /// <param name="home">The segment between the slash and the dot, or null when the remainder holds no dot.</param>
    /// <param name="name">The name after the home, or the whole remainder when it holds no dot.</param>
    /// <returns>True when the identifier splits into a prefix and a name.</returns>
    public static bool TrySplit(string id, out string prefix, out string? home, out string name)
    {
        prefix = "";
        home = null;
        name = "";

        var slash = id.IndexOf('/');

        if (slash <= 0 || slash == id.Length - 1)
        {
            return false;
        }

        prefix = id.Substring(0, slash);

        var rest = id.Substring(slash + 1);
        var dot = rest.IndexOf('.');

        if (dot < 0)
        {
            name = rest;
            return true;
        }

        home = rest.Substring(0, dot);
        name = rest.Substring(dot + 1);

        return home.Length > 0 && name.Length > 0 && name.IndexOf('.') < 0;
    }

    /// <summary>
    ///     Whether the name follows the name rules: one to six lowercase words,
    ///     digits allowed inside a word or as a word, never as the whole name.
    ///     A decision name opens with its four-digit number.
    /// </summary>
    /// <param name="name">The name to test.</param>
    /// <param name="decision">Whether the name belongs to a decision record.</param>
    /// <returns>True when the name follows the name rules.</returns>
    public static bool ValidName(string name, bool decision)
    {
        var words = name.Split(['-'], StringSplitOptions.RemoveEmptyEntries);

        if (words.Length < 1 || words.Length > 6 || string.Join("-", words) != name)
        {
            return false;
        }

        if (decision)
        {
            if (words.Length < 2 || words[0].Length != 4 || !AllDigits(words[0]))
            {
                return false;
            }
        }

        foreach (var word in words)
        {
            if (word.Length == 0 || !AsciiWord(word))
            {
                return false;
            }
        }

        if (!decision)
        {
            return true;
        }

        for (var index = 1; index < words.Length; index++)
        {
            if (!AllDigits(words[index]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the whole name is digits, which no name may be.</summary>
    /// <param name="name">The name to test.</param>
    /// <returns>True when the whole name is digits.</returns>
    public static bool AllDigitsName(string name) =>
        name.Length > 0 && name.Replace("-", "").All(char.IsDigit);

    /// <summary>Whether the word is all digits.</summary>
    /// <param name="word">The word to test.</param>
    /// <returns>True when the word is non-empty and all digits.</returns>
    private static bool AllDigits(string word) =>
        word.Length > 0 && word.All(char.IsDigit);

    /// <summary>Whether the word is a lowercase ASCII word: letters and digits, no uppercase.</summary>
    /// <param name="word">The word to test.</param>
    /// <returns>True when the word is a lowercase ASCII word.</returns>
    private static bool AsciiWord(string word)
    {
        foreach (var character in word)
        {
            if (!AsciiLetterOrDigit(character) || char.IsUpper(character))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether the character is an ASCII letter or digit.</summary>
    /// <param name="character">The character to test.</param>
    /// <returns>True when the character is an ASCII letter or digit.</returns>
    private static bool AsciiLetterOrDigit(char character) =>
        (character >= 'a' && character <= 'z')
        || (character >= 'A' && character <= 'Z')
        || (character >= '0' && character <= '9');

    /// <summary>
    ///     Splits a step citation of the old form flow/name#step into the flow id
    ///     and the step. Steps are cited by their step identifier; this split finds
    ///     the citations that still use the old form so the link checks report them.
    /// </summary>
    /// <param name="id">The step citation to split.</param>
    /// <param name="flow">The flow id before the number sign.</param>
    /// <param name="step">The step after the number sign.</param>
    /// <returns>True when the citation splits into a flow id and a step.</returns>
    public static bool TrySplitStep(string id, out string flow, out string step)
    {
        flow = "";
        step = "";

        var hash = id.IndexOf('#');

        if (hash <= 0 || hash == id.Length - 1)
        {
            return false;
        }

        flow = id.Substring(0, hash);
        step = id.Substring(hash + 1);

        return flow.StartsWith("flow/", StringComparison.Ordinal) && step.Length > 0;
    }

    /// <summary>
    ///     The link without its number-sign fragment: an external-system operation
    ///     resolves through its system.
    /// </summary>
    /// <param name="id">The link to read.</param>
    /// <returns>The link without its fragment.</returns>
    public static string BaseId(string id)
    {
        var hash = id.IndexOf('#');

        return hash < 0 ? id : id.Substring(0, hash);
    }

    /// <summary>Whether the text is one of the closed proof planes: <c>domain</c>, <c>integration</c>, <c>http</c>, or <c>live</c>.</summary>
    /// <param name="plane">The text to test, or null.</param>
    /// <returns>True when the text is a proof plane.</returns>
    public static bool IsProofPlane(string? plane) => ProofPlaneRank(plane) >= 0;

    /// <summary>
    ///     Whether the identifier names a scenario or rule record, the two record
    ///     types whose <c>proves</c> marks carry a proof plane after the number sign.
    /// </summary>
    /// <param name="id">The identifier to test.</param>
    /// <returns>True when the identifier names a scenario or a rule.</returns>
    public static bool IsProofPlaneTarget(string id) =>
        (id.StartsWith("scenario/", StringComparison.Ordinal) && id.Length > "scenario/".Length)
        || (id.StartsWith("rule/", StringComparison.Ordinal) && id.Length > "rule/".Length);

    /// <summary>
    ///     Whether a proof at the given plane meets a scenario's declared
    ///     <c>minPlane</c>: a scenario with no declared minimum reads met by any
    ///     proof, and a declared minimum reads met only by a proof at that plane
    ///     or a wider one. A minimum outside the closed vocabulary reads unmet,
    ///     since no plane can show it was reached.
    /// </summary>
    /// <param name="plane">The plane the confirming proof ran at, or null for a bare proves mark.</param>
    /// <param name="minPlane">The lowest plane the scenario declares, or null when it declares none.</param>
    /// <returns>True when the proof plane reaches the declared minimum.</returns>
    public static bool MeetsMinimumPlane(string? plane, string? minPlane)
    {
        if (string.IsNullOrEmpty(minPlane))
        {
            return true;
        }

        var minimum = ProofPlaneRank(minPlane);
        var reached = ProofPlaneRank(plane);

        return minimum >= 0 && reached >= minimum;
    }

    /// <summary>The rank of a proof plane in the closed vocabulary, narrowest first; -1 when the text is no plane.</summary>
    /// <param name="plane">The text to rank, or null.</param>
    /// <returns>The plane rank, or -1.</returns>
    private static int ProofPlaneRank(string? plane)
    {
        for (var index = 0; index < ProofPlaneVocabulary.Length; index++)
        {
            if (string.Equals(ProofPlaneVocabulary[index], plane, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Splits the facet of an <c>implements</c> or <c>proves</c> mark identifier:
    ///     the bare record identifier and the facet after the number sign, when the
    ///     facet follows the kebab-case grammar. An <c>implements</c> facet names the
    ///     record part the code implements. A <c>proves</c> facet names the proof
    ///     plane the test proves at, and only a scenario or rule claim carries one;
    ///     every other <c>proves</c> target keeps its whole text, number sign
    ///     included, as the base. A <c>follows</c> or <c>seeds</c> identifier likewise
    ///     keeps its whole text. A shared provision citation
    ///     (<c>litespec/&lt;page&gt;#&lt;slug&gt;</c>) and a project convention
    ///     (<c>&lt;project&gt;/conventions#&lt;slug&gt;</c>) always keep their number
    ///     sign whole, whatever the verb. Whether a split facet belongs to the
    ///     closed vocabulary of its kind is the mark rules' verdict, not this split's.
    /// </summary>
    /// <param name="raw">The identifier as written in the mark.</param>
    /// <param name="verb">The verb of the mark.</param>
    /// <param name="baseId">The bare record identifier, or the raw text when the facet is malformed.</param>
    /// <param name="facet">The facet after the number sign, or null when the mark carries none.</param>
    /// <returns>
    ///     True when the identifier splits cleanly; false when an
    ///     <c>implements</c> or <c>proves</c> facet is malformed.
    /// </returns>
    /// <exception cref="ArgumentNullException">The raw identifier is null.</exception>
    public static bool TrySplitFacet(string raw, MarkVerb verb, out string baseId, out string? facet)
    {
        if (raw is null)
        {
            throw new ArgumentNullException(nameof(raw));
        }

        baseId = raw;
        facet = null;

        if (verb != MarkVerb.Implements && verb != MarkVerb.Proves)
        {
            return true;
        }

        if (raw.StartsWith("litespec/", StringComparison.Ordinal) || ConventionIds.IsConventionId(raw))
        {
            return true;
        }

        if (verb == MarkVerb.Proves && !IsProofPlaneTarget(raw))
        {
            return true;
        }

        var hash = raw.IndexOf('#');

        if (hash < 0)
        {
            return true;
        }

        var suffix = raw.Substring(hash + 1);

        if (hash == 0
            || raw.IndexOf('#', hash + 1) >= 0
            || !IsFacetWord(suffix))
        {
            return false;
        }

        baseId = raw.Substring(0, hash);
        facet = suffix;

        return true;
    }

    /// <summary>Whether the text is a facet word: one lowercase letter, then lowercase letters, digits, or hyphens.</summary>
    /// <param name="text">The text to test.</param>
    /// <returns>True when the text follows the facet grammar.</returns>
    private static bool IsFacetWord(string text)
    {
        if (text.Length == 0 || text[0] < 'a' || text[0] > 'z')
        {
            return false;
        }

        foreach (var character in text)
        {
            if (!((character >= 'a' && character <= 'z')
                || (character >= '0' && character <= '9')
                || character == '-'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Trims prose punctuation from a matched citation.
    /// </summary>
    /// <param name="match">The matched citation text.</param>
    /// <returns>The citation without trailing prose punctuation.</returns>
    public static string TrimCitation(string match) =>
        match.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '"', '\'', '`');
}
