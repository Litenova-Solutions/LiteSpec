using System.Collections.Concurrent;
using System.Net;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Verify.Probes;

/// <summary>
///     The sign-in cookie snapshots one verify run shares across its probes: each cast person signs in at most
///     once per base address, however many concurrent workers ask, and every worker seeds its own fresh session
///     from the one snapshot. A failed sign-in is cached too, so concurrent probes of that person report the
///     same failure without signing in again.
/// </summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
internal sealed class ProbeSignInCache
{
    /// <summary>The cookie snapshot of each cast person and base address, built once on first use.</summary>
    private readonly ConcurrentDictionary<string, Lazy<IReadOnlyList<Cookie>>> _snapshots = new(StringComparer.Ordinal);

    /// <summary>Signs one cast person in once and seeds a fresh session from the cached snapshot.</summary>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <param name="baseUrl">The API host address the requests run against.</param>
    /// <param name="signIn">The sign-in requests, run in order on the one sign-in of the run.</param>
    /// <param name="values">The fixed values a path or body names as {name}.</param>
    /// <param name="headers">The headers sent on every request of the session.</param>
    /// <returns>A fresh isolated session carrying copies of the cached sign-in cookies.</returns>
    /// <exception cref="ProbeUnreachableException">The host or the sign-in could not be reached.</exception>
    public ProbeSession SignInCached(
        string? person,
        string baseUrl,
        IReadOnlyList<VerifyRequest> signIn,
        IReadOnlyDictionary<string, string> values,
        IReadOnlyDictionary<string, string> headers)
    {
        var key = (person ?? string.Empty) + "\u001f" + baseUrl;
        var snapshot = _snapshots.GetOrAdd(
            key,
            _ => new Lazy<IReadOnlyList<Cookie>>(
                () => Capture(person, baseUrl, signIn, values, headers),
                LazyThreadSafetyMode.ExecutionAndPublication)).Value;

        return ProbeSession.FromCookieSnapshot(person, baseUrl, headers, snapshot);
    }

    /// <summary>Signs one cast person in and clones the cookies the sign-in set.</summary>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="signIn">The sign-in requests, run in order.</param>
    /// <param name="values">The fixed values a path or body names as {name}.</param>
    /// <param name="headers">The headers sent on every request of the session.</param>
    /// <returns>Copies of the cookies the sign-in set.</returns>
    /// <exception cref="ProbeUnreachableException">The host or the sign-in could not be reached.</exception>
    private static IReadOnlyList<Cookie> Capture(
        string? person,
        string baseUrl,
        IReadOnlyList<VerifyRequest> signIn,
        IReadOnlyDictionary<string, string> values,
        IReadOnlyDictionary<string, string> headers)
    {
        using var session = ProbeSession.SignIn(person, baseUrl, signIn, values, headers);

        return ProbeSession.SnapshotCookiesOf(session);
    }
}
