namespace LiteSpec.Cli.Model.Ui;

/// <summary>
///     The pure casing rule the copy check reads: title-case and sentence-case for interface labels.
/// </summary>
/// <follows>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</follows>
static class CopyCasing
{
    /// <summary>Locales whose orthography uses sentence case rather than English title case.</summary>
    static readonly HashSet<string> SentenceCaseOnlyLocales = new(StringComparer.OrdinalIgnoreCase)
    {
        "nl", "fr", "es", "it", "pt", "sv", "da", "nb",
    };

    /// <summary>Returns true when the locale's primary subtag does not use title case.</summary>
    /// <param name="language">The BCP 47 locale tag.</param>
    /// <returns>True when title case is orthographically invalid for this locale.</returns>
    public static bool IsSentenceCaseOnlyLocale(string language)
    {
        var primary = PrimarySubtag(language);
        return SentenceCaseOnlyLocales.Contains(primary);
    }

    /// <summary>The primary language subtag of a BCP 47 tag in lower case.</summary>
    /// <param name="language">The locale tag.</param>
    /// <returns>The primary subtag.</returns>
    public static string PrimarySubtag(string language) =>
        (language ?? string.Empty).Split('-', '_')[0].ToLowerInvariant();

    /// <summary>The minor words English title-case lowers when neither first nor last.</summary>
    static readonly HashSet<string> EnglishMinor = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "as", "at", "by", "for", "from", "in", "into", "of", "on",
        "or", "per", "the", "to", "with", "via",
    };

    /// <summary>The minor words Dutch title-case lowers when neither first nor last.</summary>
    static readonly HashSet<string> DutchMinor = new(StringComparer.Ordinal)
    {
        "de", "het", "een", "en", "of", "van", "voor", "op", "in", "met", "aan",
        "bij", "uit", "tot", "te", "per", "naar", "over", "om",
    };

    /// <summary>The minor words German title-case lowers when neither first nor last.</summary>
    static readonly HashSet<string> GermanMinor = new(StringComparer.Ordinal)
    {
        "der", "die", "das", "ein", "eine", "und", "oder", "von", "zu", "mit",
        "fur", "auf", "im", "in", "am",
    };

    /// <summary>The minor words French title-case lowers when neither first nor last.</summary>
    static readonly HashSet<string> FrenchMinor = new(StringComparer.Ordinal)
    {
        "le", "la", "les", "un", "une", "et", "ou", "de", "du", "des",
        "en", "a", "au", "aux", "pour", "par", "sur",
    };

    /// <summary>
    ///     Whether a label value fits its casing: title-case capitalizes every word except the
    ///     language minor words when neither first nor last, and sentence-case capitalizes only
    ///     the first word. Acronyms, all-caps words, words holding a digit and placeholder tokens
    ///     are skipped, as is text that is empty, over 50 characters, ends in a sentence mark,
    ///     holds a comma followed by a space, or holds no letter.
    /// </summary>
    /// <param name="text">The label value.</param>
    /// <param name="casing">The casing to check: title-case or sentence-case.</param>
    /// <param name="language">The dictionary locale, such as en or nl.</param>
    /// <param name="acronyms">The acronyms the check keeps as stated.</param>
    /// <param name="offendingWord">The first word that breaks the casing, or null when the text fits.</param>
    /// <returns>True when the text fits its casing.</returns>
    public static bool Fits(string text, string casing, string language, IReadOnlyCollection<string> acronyms, out string? offendingWord)
    {
        offendingWord = null;

        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        if (text.Length > 50)
        {
            return true;
        }

        var trimmed = text.Trim();

        if (trimmed.Length == 0)
        {
            return true;
        }

        if (trimmed.EndsWith('.')
            || trimmed.EndsWith('?')
            || trimmed.EndsWith('!'))
        {
            return true;
        }

        if (text.Contains(", ", StringComparison.Ordinal))
        {
            return true;
        }

        if (!text.Any(char.IsLetter))
        {
            return true;
        }

        if (!string.Equals(casing, "title-case", StringComparison.Ordinal)
            && !string.Equals(casing, "sentence-case", StringComparison.Ordinal))
        {
            return true;
        }

        var kept = new HashSet<string>(acronyms ?? [], StringComparer.OrdinalIgnoreCase);
        var words = EffectiveWords(text, kept);

        if (words.Count == 0)
        {
            return true;
        }

        if (string.Equals(casing, "title-case", StringComparison.Ordinal))
        {
            return FitsTitleCase(words, language, out offendingWord);
        }

        return FitsSentenceCase(words, language, out offendingWord);
    }

    /// <summary>One checked word of a label with its place among every word of the label.</summary>
    /// <param name="Text">The word without surrounding punctuation.</param>
    /// <param name="First">Whether the word opens the label.</param>
    /// <param name="Last">Whether the word closes the label.</param>
    readonly record struct Word(string Text, bool First, bool Last);

    /// <summary>
    ///     The checked words of a label: placeholder tokens, words with a digit, stated acronyms and
    ///     all-caps words are removed. Each kept word carries its
    ///     place among every word of the label, so a word after a skipped acronym is not read as
    ///     the first word.
    /// </summary>
    /// <param name="text">The label value.</param>
    /// <param name="kept">The acronyms the check keeps.</param>
    /// <returns>The words the casing rule reads, in order.</returns>
    static List<Word> EffectiveWords(string text, HashSet<string> kept)
    {
        var parts = text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(raw => raw.Trim().Trim('\'', '"', '(', ')', '[', ']', ':', ';', ',', '.', '?', '!', '`'))
            .Where(token => token.Length > 0)
            .ToList();
        var words = new List<Word>();

        for (var index = 0; index < parts.Count; index++)
        {
            var token = parts[index];

            if ((token.Contains('{') && token.Contains('}'))
                || !char.IsLetter(token[0])
                || token.Any(char.IsDigit)
                || kept.Contains(token)
                || IsAllCaps(token))
            {
                continue;
            }

            words.Add(new Word(token, index == 0, index == parts.Count - 1));
        }

        return words;
    }

    /// <summary>
    ///     Whether a title-case label fits: every word capitalized, while a minor word that is neither
    ///     first nor last may stay lower case. A capitalized minor word fits, because a phrasal-verb
    ///     particle such as the "In" of "Sign In Again" is capitalized in title case. A hyphenated
    ///     word fits when its first part is capitalized or an acronym, whatever the case of the
    ///     parts after it, so "Check-In", "Check-in" and "QR-code" all fit.
    /// </summary>
    /// <param name="words">The checked words.</param>
    /// <param name="language">The dictionary locale.</param>
    /// <param name="offendingWord">The first word that breaks title-case, or null.</param>
    /// <returns>True when every word fits title-case.</returns>
    static bool FitsTitleCase(List<Word> words, string language, out string? offendingWord)
    {
        offendingWord = null;
        var minor = MinorFor(language);

        foreach (var word in words)
        {
            if (minor.Contains(word.Text.ToLowerInvariant()) && !word.First && !word.Last)
            {
                continue;
            }

            var head = word.Text.Split('-', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? word.Text;

            if (!IsCapitalized(head) && !IsAllCaps(head))
            {
                offendingWord = word.Text;
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Whether a sentence-case label fits: the opening word capitalized and every later word lower
    ///     case unless it holds a capital after its first letter. In German (<c>de</c>), nouns are
    ///     capitalized by orthography, so non-initial capitalized words are accepted. When the label
    ///     opens with a skipped word, such as an acronym, no checked word opens it and every checked
    ///     word is lower case.
    /// </summary>
    /// <param name="words">The checked words.</param>
    /// <param name="language">The dictionary locale.</param>
    /// <param name="offendingWord">The first word that breaks sentence-case, or null.</param>
    /// <returns>True when the words fit sentence-case.</returns>
    static bool FitsSentenceCase(List<Word> words, string language, out string? offendingWord)
    {
        offendingWord = null;
        var german = string.Equals(PrimarySubtag(language), "de", StringComparison.Ordinal);

        foreach (var word in words)
        {
            if (word.First)
            {
                if (!IsCapitalized(word.Text.Split('-')[0]))
                {
                    offendingWord = word.Text;
                    return false;
                }

                continue;
            }

            if (german || word.Text.Skip(1).Any(char.IsUpper))
            {
                continue;
            }

            if (!string.Equals(word.Text, word.Text.ToLowerInvariant(), StringComparison.Ordinal))
            {
                offendingWord = word.Text;
                return false;
            }
        }

        return true;
    }

    /// <summary>The minor words one locale lowers in title-case: Dutch, German or French, else English.</summary>
    /// <param name="language">The dictionary locale, such as en or nl-BE.</param>
    /// <returns>The minor words for the locale.</returns>
    static HashSet<string> MinorFor(string language)
    {
        var primary = PrimarySubtag(language);

        return primary switch
        {
            "nl" => DutchMinor,
            "de" => GermanMinor,
            "fr" => FrenchMinor,
            _ => EnglishMinor,
        };
    }

    /// <summary>Whether a word is capitalized: an uppercase first letter with every later letter lower case.</summary>
    /// <param name="word">The word.</param>
    /// <returns>True when the word is capitalized.</returns>
    static bool IsCapitalized(string word) =>
        word.Length > 0
        && char.IsUpper(word[0])
        && word.Skip(1).Where(char.IsLetter).All(char.IsLower);

    /// <summary>Whether a word is all caps: at least two characters with every letter upper case.</summary>
    /// <param name="word">The word.</param>
    /// <returns>True when the word is all caps.</returns>
    static bool IsAllCaps(string word) =>
        word.Length > 1
        && word.Any(char.IsLetter)
        && word.Where(char.IsLetter).All(char.IsUpper);
}
