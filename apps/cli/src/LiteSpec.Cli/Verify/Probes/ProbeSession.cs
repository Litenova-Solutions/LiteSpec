using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Verify.Probes;

/// <summary>
///     One signed-in cast person: the cookie container the sign-in requests fill
///     and the HTTP client that sends the probe with those cookies.
/// </summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
internal sealed class ProbeSession : IDisposable
{
    /// <summary>Shared keep-alive HTTP clients keyed by base address and default headers, because cookies live on each session.</summary>
    private static readonly ConcurrentDictionary<string, HttpClient> SharedClients = new(StringComparer.Ordinal);

    /// <summary>Guards reads and writes on the session cookie container across concurrent probe repeats.</summary>
    private readonly Lock _cookieGate = new();

    /// <summary>Initializes a new instance of the <see cref="ProbeSession"/> class.</summary>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <param name="client">The HTTP client sending with the session cookies.</param>
    /// <param name="cookies">The cookie container holding the session.</param>
    /// <param name="cookieUri">The address the session keeps its cookies under.</param>
    private ProbeSession(string? person, HttpClient client, CookieContainer cookies, Uri cookieUri)
    {
        Person = person;
        Client = client;
        Cookies = cookies;
        CookieUri = cookieUri;
    }

    /// <summary>Gets the cast person id, or null for anonymous.</summary>
    public string? Person { get; }

    /// <summary>Gets the HTTP client sending with the session cookies.</summary>
    public HttpClient Client { get; }

    /// <summary>Gets the cookie container holding the session.</summary>
    public CookieContainer Cookies { get; }

    /// <summary>
    ///     Gets the address the session keeps its cookies under: the base address, with the https scheme for a
    ///     loopback host, because a browser treats localhost as a secure context and sends it a secure cookie.
    /// </summary>
    public Uri CookieUri { get; }

    /// <summary>Signs one cast person in through the verify sign-in requests.</summary>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <param name="baseUrl">The API host address the requests run against.</param>
    /// <param name="signIn">The sign-in requests, run in order.</param>
    /// <param name="values">The fixed values a path or body names as {name}.</param>
    /// <param name="headers">The headers sent on every request of the session.</param>
    /// <returns>The signed-in session.</returns>
    /// <exception cref="ProbeUnreachableException">The host or the sign-in could not be reached.</exception>
    public static ProbeSession SignIn(
        string? person,
        string baseUrl,
        IReadOnlyList<VerifyRequest> signIn,
        IReadOnlyDictionary<string, string> values,
        IReadOnlyDictionary<string, string> headers)
    {
        var cookies = new CookieContainer();
        var baseUri = new Uri(EnsureSlash(baseUrl));
        var session = new ProbeSession(person, NewClient(baseUri, headers), cookies, CookieUriOf(baseUri));

        try
        {
            if (person is null || person.Length == 0)
            {
                return session;
            }

            var shortName = ShortNameOf(person);

            foreach (var request in signIn)
            {
                var path = ResolvedProbeRequest.ResolvePath(request.Path, values, shortName);
                var bodyJson = ResolvedProbeRequest.ResolveBody(request.Body, values, shortName);
                using var message = new HttpRequestMessage(new HttpMethod(request.Method), path);

                if (bodyJson is not null)
                {
                    message.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");
                }

                HttpResponseMessage response;

                try
                {
                    response = session.Exchange(message);
                }
                catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
                {
                    throw new ProbeUnreachableException($"Could not sign '{person}' in: {exception.Message}.", exception);
                }

                using (response)
                {
                    if ((int)response.StatusCode is < 200 or >= 400)
                    {
                        throw new ProbeUnreachableException($"Could not sign '{person}' in: the host answered {(int)response.StatusCode}.");
                    }
                }
            }

            return session;
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    /// <summary>Creates a fresh session seeded with the cookies of one cached sign-in snapshot.</summary>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <param name="baseUrl">The API host address the requests run against.</param>
    /// <param name="headers">The headers sent on every request of the session.</param>
    /// <param name="snapshot">The cookies the one sign-in of this person set.</param>
    /// <returns>An isolated session carrying copies of the snapshot cookies.</returns>
    internal static ProbeSession FromCookieSnapshot(
        string? person,
        string baseUrl,
        IReadOnlyDictionary<string, string> headers,
        IReadOnlyList<Cookie> snapshot)
    {
        var baseUri = new Uri(EnsureSlash(baseUrl));
        var cookieUri = CookieUriOf(baseUri);
        var cookies = new CookieContainer();

        foreach (var cookie in snapshot)
        {
            try
            {
                cookies.Add(cookieUri, CloneCookie(cookie));
            }
            catch (CookieException)
            {
                // A cookie the container cannot hold under the cookie address is not this session's.
            }
        }

        return new ProbeSession(person, NewClient(baseUri, headers), cookies, cookieUri);
    }

    /// <summary>Clones the cookies one signed-in session holds, as a snapshot later sessions seed from.</summary>
    /// <param name="session">The signed-in session.</param>
    /// <returns>Copies of the session cookies, safe to seed other containers from.</returns>
    internal static IReadOnlyList<Cookie> SnapshotCookiesOf(ProbeSession session) =>
        [.. session.Cookies.GetCookies(session.CookieUri).Cast<Cookie>().Select(CloneCookie)];

    /// <summary>Whether a probe may reuse a cached sign-in and run beside other read probes.</summary>
    /// <param name="probe">The probe to classify.</param>
    /// <returns>
    ///     True for a read method probe, or for a non-auth probe that expects a refusal status, because neither
    ///     changes the cookies or the host state a sibling probe reads. False for a multi-step probe, for a
    ///     mutating probe and for any probe whose path targets sign-in or sessions, which always get a fresh
    ///     sign-in and run alone in declared order.
    /// </returns>
    public static bool IsReadOnlyOrStatelessRefusal(ProbeCase probe)
    {
        if (probe.Steps.Count > 1)
        {
            return false;
        }

        if (IsAuthPath(probe.Path))
        {
            return false;
        }

        return IsReadMethod(probe.Method) || probe.Status is >= 400 and <= 499;
    }

    /// <summary>Whether an HTTP method reads without changing host state.</summary>
    /// <param name="method">The HTTP method, such as GET.</param>
    /// <returns>True for GET, HEAD and OPTIONS.</returns>
    internal static bool IsReadMethod(string method) =>
        method.Equals("GET", StringComparison.OrdinalIgnoreCase)
        || method.Equals("HEAD", StringComparison.OrdinalIgnoreCase)
        || method.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a request path targets sign-in, sessions or logout.</summary>
    /// <param name="path">The request path template.</param>
    /// <returns>True when the path names an auth, sessions, sign-in or logout endpoint.</returns>
    internal static bool IsAuthPath(string path) =>
        path.Contains("/auth/", StringComparison.OrdinalIgnoreCase)
        || path.Contains("/sessions", StringComparison.OrdinalIgnoreCase)
        || path.Contains("/sign-in", StringComparison.OrdinalIgnoreCase)
        || path.Contains("/logout", StringComparison.OrdinalIgnoreCase);

    /// <summary>Sends one resolved probe request through the session.</summary>
    /// <param name="request">The resolved method, path and body.</param>
    /// <returns>The status code and the response body text.</returns>
    /// <exception cref="ProbeUnreachableException">The host could not be reached.</exception>
    public (int Status, string Body) Send(ResolvedProbeRequest request)
    {
        using var message = new HttpRequestMessage(new HttpMethod(request.Method), request.Path);

        if (request.BodyJson is not null)
        {
            message.Content = new StringContent(request.BodyJson, Encoding.UTF8, "application/json");
        }

        HttpResponseMessage response;

        try
        {
            response = Exchange(message);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
        {
            throw new ProbeUnreachableException($"Could not reach the host at '{Client.BaseAddress}{request.Path.TrimStart('/')}': {exception.Message}.", exception);
        }

        using (response)
        {
            var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return ((int)response.StatusCode, body);
        }
    }

    /// <summary>No-op: the pooled HTTP client stays alive for connection reuse across sessions.</summary>
    public void Dispose()
    {
    }

    /// <summary>Sends one request with the session cookies and keeps the cookies the answer sets.</summary>
    /// <param name="message">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Exchange(HttpRequestMessage message)
    {
        string header;

        lock (_cookieGate)
        {
            header = Cookies.GetCookieHeader(CookieUri);
        }

        if (header.Length > 0)
        {
            message.Headers.TryAddWithoutValidation("Cookie", header);
        }

        // Buffer the full response body before returning so callers that inspect only the status
        // code (such as sign-in) still drain the HTTP/1.1 keep-alive connection cleanly back to the pool.
        var response = Client.Send(message, HttpCompletionOption.ResponseContentRead);

        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            lock (_cookieGate)
            {
                foreach (var setCookie in setCookies)
                {
                    try
                    {
                        Cookies.SetCookies(CookieUri, setCookie);
                    }
                    catch (CookieException)
                    {
                        // A cookie the container cannot read is not this session's; the probe answer shows its effect.
                    }
                }
            }
        }

        return response;
    }

    /// <summary>Returns a shared keep-alive HTTP client for the base address and default verify headers.</summary>
    /// <param name="baseUri">The base address of the host.</param>
    /// <param name="headers">The headers sent on every request of the session.</param>
    /// <returns>The pooled client.</returns>
    private static HttpClient NewClient(Uri baseUri, IReadOnlyDictionary<string, string> headers)
    {
        var key = baseUri.AbsoluteUri
            + "|"
            + string.Join('\n', headers.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}"));

        return SharedClients.GetOrAdd(key, _ =>
        {
            // The session never follows a redirect: a sign-in that redirects has set its cookie, and a probe sees the
            // answer the host gave, not the page a redirect leads to. Cookies live on each ProbeSession instance.
            var handler = new SocketsHttpHandler
            {
                UseCookies = false,
                AllowAutoRedirect = false,
                MaxConnectionsPerServer = 64,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            };
            var client = new HttpClient(handler) { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(10) };

            foreach (var (name, value) in headers)
            {
                client.DefaultRequestHeaders.TryAddWithoutValidation(name, value);
            }

            return client;
        });
    }

    /// <summary>Copies one cookie so seeding a container never shares the snapshot instance.</summary>
    /// <param name="cookie">The cookie to copy.</param>
    /// <returns>The copy.</returns>
    private static Cookie CloneCookie(Cookie cookie) => new(cookie.Name, cookie.Value, cookie.Path, cookie.Domain)
    {
        Expires = cookie.Expires,
        Secure = cookie.Secure,
        HttpOnly = cookie.HttpOnly,
    };

    /// <summary>The address the session keeps its cookies under, with the https scheme for a loopback host.</summary>
    /// <param name="baseUri">The base address of the host.</param>
    /// <returns>The cookie address.</returns>
    private static Uri CookieUriOf(Uri baseUri) =>
        baseUri.IsLoopback && baseUri.Scheme == Uri.UriSchemeHttp
            ? new UriBuilder(baseUri) { Scheme = Uri.UriSchemeHttps, Port = baseUri.Port }.Uri
            : baseUri;

    /// <summary>The short person name without the person/ prefix.</summary>
    /// <param name="person">The cast person id, such as person/ava.</param>
    /// <returns>The name without the prefix, or the id when it carries none.</returns>
    private static string ShortNameOf(string person) =>
        person.StartsWith("person/", StringComparison.Ordinal) ? person["person/".Length..] : person;

    /// <summary>The base address with a trailing slash, so relative paths resolve under it.</summary>
    /// <param name="baseUrl">The configured base address.</param>
    /// <returns>The address with a trailing slash.</returns>
    private static string EnsureSlash(string baseUrl) =>
        baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/";
}
