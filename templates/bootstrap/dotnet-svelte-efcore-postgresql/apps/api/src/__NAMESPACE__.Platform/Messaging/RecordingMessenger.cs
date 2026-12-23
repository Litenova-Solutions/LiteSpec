using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace __NAMESPACE__.Platform.Messaging;

/// <summary>
/// Records sent notification envelopes in memory for starter runs and tests until a delivery transport replaces it.
/// </summary>
/// <follows>litespec/packs/dotnet/architecture#keep-technical-capabilities-in-the-platform</follows>
public sealed class RecordingMessenger : IMessenger
{
    private readonly ConcurrentQueue<NotificationEnvelope> _sent = new();

    /// <summary>The notification envelopes sent through this messenger in send order.</summary>
    public IReadOnlyList<NotificationEnvelope> Sent => [.. _sent];

    /// <inheritdoc />
    public Task SendAsync(NotificationEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        cancellationToken.ThrowIfCancellationRequested();
        _sent.Enqueue(envelope);
        return Task.CompletedTask;
    }
}
