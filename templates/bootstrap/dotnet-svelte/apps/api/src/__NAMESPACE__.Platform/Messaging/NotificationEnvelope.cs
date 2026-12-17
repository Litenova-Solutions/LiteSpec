using System.Collections.Generic;

namespace __NAMESPACE__.Platform.Messaging;

/// <summary>
/// One typed notification ready to send: its template key, its delivery channels, its consent rule,
/// its locale, its deduplication key, its audience identifiers and its formatted template parameters.
/// </summary>
/// <param name="TemplateKey">The message template the delivery channel renders.</param>
/// <param name="Channels">The delivery channels the message goes through.</param>
/// <param name="ConsentRule">The consent rule identifier, or null when no consent rule applies.</param>
/// <param name="Locale">The locale the message renders in.</param>
/// <param name="DeduplicationKey">The key that stops a second send of the same message.</param>
/// <param name="Audience">The audience identifiers the message goes to.</param>
/// <param name="Parameters">The formatted template parameters by name.</param>
public sealed record NotificationEnvelope(
    string TemplateKey,
    IReadOnlyList<string> Channels,
    string? ConsentRule,
    string Locale,
    string DeduplicationKey,
    IReadOnlyList<string> Audience,
    IReadOnlyDictionary<string, string> Parameters);
