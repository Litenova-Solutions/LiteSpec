using System.Threading;
using System.Threading.Tasks;

namespace __NAMESPACE__.Platform.Messaging;

/// <summary>
/// Sends one typed notification envelope to the audience it names through the configured delivery channel.
/// </summary>
public interface IMessenger
{
    /// <summary>Sends the envelope to every audience member it names.</summary>
    /// <param name="envelope">The envelope carrying the template key, channels, consent rule, locale, deduplication key, audience and parameters.</param>
    /// <param name="cancellationToken">The token to cancel the send.</param>
    /// <returns>The task of the send.</returns>
    Task SendAsync(NotificationEnvelope envelope, CancellationToken cancellationToken = default);
}
