using System;

namespace LiteSpec.Model.Roslyn;

/// <summary>One event type produced in code: raised, translated, staged, harvested, collected, published through the outbox, or bridged between modules.</summary>
/// <follows>litespec/core/outbox#decide-every-domain-event-outcome</follows>
public sealed class EventProducer : IEquatable<EventProducer>
{
    /// <summary>Initializes a new instance of the <see cref="EventProducer"/> class.</summary>
    /// <param name="eventType">The simple name of the produced event type.</param>
    /// <param name="qualifiedEventType">The namespace-qualified produced event type, resolved through the file's using directives and aliases.</param>
    /// <param name="line">The 1-based line of the producing call or construction.</param>
    /// <param name="kind">The producing shape: raise, translator, translate, stage, harvest, collect, outbox or bridge.</param>
    /// <exception cref="ArgumentNullException">The event type, qualified event type or kind is null.</exception>
    public EventProducer(string eventType, string qualifiedEventType, int line, string kind)
    {
        if (eventType is null)
        {
            throw new ArgumentNullException(nameof(eventType));
        }

        if (qualifiedEventType is null)
        {
            throw new ArgumentNullException(nameof(qualifiedEventType));
        }

        if (kind is null)
        {
            throw new ArgumentNullException(nameof(kind));
        }

        EventType = eventType;
        QualifiedEventType = qualifiedEventType;
        Line = line;
        Kind = kind;
    }

    /// <summary>Gets the simple name of the produced event type.</summary>
    public string EventType { get; }

    /// <summary>Gets the namespace-qualified produced event type.</summary>
    public string QualifiedEventType { get; }

    /// <summary>Gets the 1-based line of the producing call or construction.</summary>
    public int Line { get; }

    /// <summary>Gets the producing shape that produced the event type.</summary>
    public string Kind { get; }

    /// <inheritdoc />
    public bool Equals(EventProducer? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(EventType, other.EventType, StringComparison.Ordinal)
            && string.Equals(QualifiedEventType, other.QualifiedEventType, StringComparison.Ordinal)
            && Line == other.Line
            && string.Equals(Kind, other.Kind, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is EventProducer other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(EventType);
            hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(QualifiedEventType);
            hash = (hash * 31) + Line.GetHashCode();
            hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(Kind);
            return hash;
        }
    }

    /// <summary>Whether two producers hold the same event type, qualified name, line and kind.</summary>
    /// <param name="left">The first producer.</param>
    /// <param name="right">The second producer.</param>
    /// <returns>True when both are null or hold the same values.</returns>
    public static bool operator ==(EventProducer? left, EventProducer? right)
    {
        if (left is null)
        {
            return right is null;
        }

        return left.Equals(right);
    }

    /// <summary>Whether two producers differ.</summary>
    /// <param name="left">The first producer.</param>
    /// <param name="right">The second producer.</param>
    /// <returns>True when they hold different values.</returns>
    public static bool operator !=(EventProducer? left, EventProducer? right) => !(left == right);
}
