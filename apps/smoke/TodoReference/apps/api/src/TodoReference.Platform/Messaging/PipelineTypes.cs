using LiteBus.Auditing.Abstractions;
using LiteBus.Extensions.AspNetCore;
using LiteBus.Messaging.Abstractions;
using TodoReference.Kernel.Domain;

namespace TodoReference.Platform.Messaging;

/// <summary>Names the audit actor from the signed-in person; callers with no signed-in person audit as the system.</summary>
internal sealed class ActorResolver : IAuditActorResolver
{
    /// <inheritdoc />
    public AuditActor Resolve(MessageCompletionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var name = context.Identity.Principal?.Identity?.Name;
        return string.IsNullOrWhiteSpace(name) ? AuditActor.System("todo-reference") : AuditActor.User(name);
    }
}

/// <summary>
/// Turns a refused domain operation into the denial it names. The reason is the
/// catalog title, never the exception message, which is for logs only.
/// </summary>
internal sealed class DomainExceptionTranslator : IRefusalExceptionTranslator
{
    private readonly IRefusalProblemCatalog _catalog;

    /// <summary>Creates the translator over the refusal problem catalog.</summary>
    /// <param name="catalog">The refusal problem catalog.</param>
    public DomainExceptionTranslator(IRefusalProblemCatalog catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    /// <inheritdoc />
    public ValueTask<Refusal?> TranslateAsync(Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is not DomainException refusal || string.IsNullOrWhiteSpace(refusal.Code))
        {
            return ValueTask.FromResult<Refusal?>(null);
        }

        var map = _catalog.Resolve(refusal.Code, MediationOutcome.Denied);
        return ValueTask.FromResult<Refusal?>(Refusal.Denied(map.Title, refusal.Code));
    }
}

/// <summary>
/// Remembers applied idempotency keys in process memory for the smoke host.
/// The effective key joins the declared key with the message fingerprint, so a
/// repeat of the same message replays while a different message that declares
/// the same key still runs.
/// </summary>
public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly object _sync = new();
    private readonly Dictionary<string, Entry> _entriesByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _keyByToken = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<IdempotencyClaim> TryClaimAsync(string key, string? fingerprint, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();
        var effectiveKey = fingerprint is null ? key : $"{key}|{fingerprint}";

        lock (_sync)
        {
            if (_entriesByKey.TryGetValue(effectiveKey, out var entry))
            {
                return Task.FromResult(
                    entry.Completed
                        ? IdempotencyClaim.AlreadyCompleted(entry.Payload)
                        : IdempotencyClaim.InFlight);
            }

            var claimToken = Guid.CreateVersion7().ToString("N");
            _entriesByKey[effectiveKey] = new Entry(claimToken);
            _keyByToken[claimToken] = effectiveKey;
            return Task.FromResult(IdempotencyClaim.Granted(claimToken));
        }
    }

    /// <inheritdoc />
    public Task CompleteAsync(string key, string claimToken, string? payload, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(claimToken);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            if (_keyByToken.TryGetValue(claimToken, out var effectiveKey)
                && _entriesByKey.TryGetValue(effectiveKey, out var entry)
                && string.Equals(entry.ClaimToken, claimToken, StringComparison.Ordinal))
            {
                entry.Completed = true;
                entry.Payload = payload;
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ReleaseAsync(string key, string claimToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(claimToken);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            if (_keyByToken.Remove(claimToken, out var effectiveKey)
                && _entriesByKey.TryGetValue(effectiveKey, out var entry)
                && !entry.Completed
                && string.Equals(entry.ClaimToken, claimToken, StringComparison.Ordinal))
            {
                _entriesByKey.Remove(effectiveKey);
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>One claimed idempotency key.</summary>
    private sealed class Entry
    {
        private readonly string _claimToken;
        private string? _payload;
        private bool _completed;

        /// <summary>Creates the entry for one granted claim.</summary>
        /// <param name="claimToken">The token fencing the granted claim.</param>
        public Entry(string claimToken)
        {
            _claimToken = claimToken ?? throw new ArgumentNullException(nameof(claimToken));
        }

        /// <summary>The token fencing the granted claim.</summary>
        public string ClaimToken => _claimToken;

        /// <summary>The serialized result recorded when the key completed.</summary>
        public string? Payload
        {
            get => _payload;
            set => _payload = value;
        }

        /// <summary>Whether the claimed message completed.</summary>
        public bool Completed
        {
            get => _completed;
            set => _completed = value;
        }
    }
}

/// <summary>
/// The smoke unit of work: the in-memory stores are already visible to every
/// reader in the process, so the commit performs no storage operation. The
/// completion stage still runs the commit listeners, which dispatch the staged
/// outbox envelopes after a successful command.
/// </summary>
public sealed class SmokeUnitOfWork : IUnitOfWork
{
    /// <inheritdoc />
    public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
