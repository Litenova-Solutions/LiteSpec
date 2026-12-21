using System.Collections.Generic;

namespace __NAMESPACE__.Platform.Messaging;

/// <summary>
/// One typed notification ready to send: its template key, its delivery channels, its consent rule,
/// its locale, its deduplication key, its audience identifiers and its formatted template parameters.
/// </summary>
public sealed class NotificationEnvelope
{
    /// <summary>Creates a new <see cref="NotificationEnvelope"/>.</summary>
    /// <param name="templateKey">The message template the delivery channel renders.</param>
    /// <param name="channels">The delivery channels the message goes through.</param>
    /// <param name="consentRule">The consent rule identifier, or null when no consent rule applies.</param>
    /// <param name="locale">The locale the message renders in.</param>
    /// <param name="deduplicationKey">The key that stops a second send of the same message.</param>
    /// <param name="audience">The audience identifiers the message goes to.</param>
    /// <param name="parameters">The formatted template parameters by name.</param>
    public NotificationEnvelope(
        string templateKey,
        IReadOnlyList<string> channels,
        string? consentRule,
        string locale,
        string deduplicationKey,
        IReadOnlyList<string> audience,
        IReadOnlyDictionary<string, string> parameters)
    {
        TemplateKey = templateKey;
        Channels = channels;
        ConsentRule = consentRule;
        Locale = locale;
        DeduplicationKey = deduplicationKey;
        Audience = audience;
        Parameters = parameters;
    }

    /// <summary>The message template the delivery channel renders.</summary>
    public string TemplateKey { get; init; }

    /// <summary>The delivery channels the message goes through.</summary>
    public IReadOnlyList<string> Channels { get; init; }

    /// <summary>The consent rule identifier, or null when no consent rule applies.</summary>
    public string? ConsentRule { get; init; }

    /// <summary>The locale the message renders in.</summary>
    public string Locale { get; init; }

    /// <summary>The key that stops a second send of the same message.</summary>
    public string DeduplicationKey { get; init; }

    /// <summary>The audience identifiers the message goes to.</summary>
    public IReadOnlyList<string> Audience { get; init; }

    /// <summary>The formatted template parameters by name.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; init; }
}
