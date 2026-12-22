using System.Security.Claims;
using System.Text.Encodings.Web;
using LiteBus.Messaging.Abstractions;
using LiteBus.Messaging.Abstractions.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TodoReference.Platform.Modules;

namespace TodoReference.Platform.Http
{
    /// <summary>The endpoint metadata every generated route attaches: the use case it runs and the refusals its contract publishes.</summary>
    /// <param name="UseCaseId">The canonical identifier of the use case the endpoint runs.</param>
    /// <param name="Kind">The use-case kind, such as <c>command</c> or <c>query</c>.</param>
    /// <param name="Permissions">The permission identifiers the operation requires.</param>
    /// <param name="Refusals">The refusals the operation declares.</param>
    /// <param name="Invalidates">The query use-case identifiers the operation invalidates on success.</param>
    public sealed record LiteSpecEndpointMetadata(
        string UseCaseId,
        string Kind,
        IReadOnlyList<string> Permissions,
        IReadOnlyList<LiteSpecRefusal> Refusals,
        IReadOnlyList<string> Invalidates);

    /// <summary>One refusal a published operation declares: its wire code, HTTP status and category.</summary>
    /// <param name="Code">The wire refusal code.</param>
    /// <param name="Status">The HTTP status code mapped for the refusal.</param>
    /// <param name="Category">The refusal category.</param>
    public sealed record LiteSpecRefusal(string Code, int Status, string Category);

    /// <summary>
    /// The verified session the shared binder supplies to a generated endpoint:
    /// the acting account the authentication scheme proved for this request.
    /// The host registers one session per request from the signed-in principal.
    /// </summary>
    /// <param name="ActingAccountId">The identifier of the acting account, or the empty identifier when the principal carries none.</param>
    /// <param name="UserName">The display name of the signed-in person, when the principal carries one.</param>
    public sealed record VerifiedSession(Guid ActingAccountId, string? UserName)
    {
        /// <summary>Reads the verified session from a signed-in principal.</summary>
        /// <param name="principal">The signed-in principal, or null when the request carries none.</param>
        /// <returns>The verified session the principal proves.</returns>
        public static VerifiedSession FromPrincipal(ClaimsPrincipal? principal)
        {
            if (principal is null)
            {
                return new VerifiedSession(Guid.Empty, null);
            }

            Guid actingAccountId = Guid.Empty;
            var identifierClaim = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
            if (!string.IsNullOrWhiteSpace(identifierClaim))
            {
                Guid.TryParse(identifierClaim, out actingAccountId);
            }

            return new VerifiedSession(actingAccountId, principal.Identity?.Name);
        }
    }

    /// <summary>
    /// The smoke authentication scheme: every request is signed in as the smoke
    /// account with a fresh sign-in moment, so the signed-in and recent-sign-in
    /// policies answer the same in the smoke suite as a real sign-in answers in
    /// a product host. The scheme exists only for this reference host.
    /// </summary>
    internal sealed class SmokeAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly TimeProvider _timeProvider;

        /// <summary>The name of the smoke authentication scheme.</summary>
        public const string SchemeName = "Smoke";

        /// <summary>The acting account identifier the smoke scheme signs every request in as.</summary>
        public static readonly Guid ActingAccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        /// <summary>Creates the smoke authentication handler.</summary>
        /// <param name="options">The options monitor.</param>
        /// <param name="logger">The logger factory.</param>
        /// <param name="encoder">The URL encoder.</param>
        /// <param name="timeProvider">The time provider the scheme reads the sign-in moment from.</param>
        public SmokeAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            TimeProvider timeProvider)
            : base(options, logger, encoder)
        {
            _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        }

        /// <inheritdoc />
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var now = _timeProvider.GetUtcNow();
            var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, ActingAccountId.ToString()),
                new Claim("sub", ActingAccountId.ToString()),
                new Claim(ClaimTypes.Name, "smoke-user"),
                new Claim("auth_time", now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim("iat", now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ],
            Scheme.Name);
            var ticket = new AuthenticationTicket(
                new ClaimsPrincipal(identity),
                new AuthenticationProperties
                {
                    IssuedUtc = now,
                    ExpiresUtc = now.AddHours(8),
                },
                Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}

namespace TodoReference.Platform.Http.Endpoints
{
    /// <summary>
    /// One HTTP endpoint of one use case. The platform discovers every
    /// implementation in a module assembly and maps it in deterministic
    /// type-name order, so a module declares no endpoint registration of its own.
    /// </summary>
    public interface IEndpoint
    {
        /// <summary>Maps the endpoint routes on the given builder.</summary>
        /// <param name="group">The route builder the endpoint maps on.</param>
        void Map(IEndpointRouteBuilder group);
    }

    /// <summary>Maps the module endpoints onto the host route builder.</summary>
    public static class EndpointMappingExtensions
    {
        /// <summary>Maps every endpoint the module assemblies declare, in deterministic type-name order.</summary>
        /// <param name="endpoints">The endpoint route builder of the host.</param>
        /// <param name="modules">The modules that run in this host.</param>
        public static void MapEndpoints(this IEndpointRouteBuilder endpoints, params IModule[] modules)
        {
            ArgumentNullException.ThrowIfNull(endpoints);
            ArgumentNullException.ThrowIfNull(modules);

            foreach (var type in modules.Select(module => module.GetType().Assembly).Distinct()
                .SelectMany(assembly => assembly.GetTypes())
                .Where(candidate => !candidate.IsAbstract && typeof(IEndpoint).IsAssignableFrom(candidate))
                .OrderBy(candidate => candidate.FullName, StringComparer.Ordinal))
            {
                var endpoint = (IEndpoint)Activator.CreateInstance(type, nonPublic: true)!;
                endpoint.Map(endpoints);
            }
        }
    }
}

namespace TodoReference.Platform.Access
{
    /// <summary>
    /// The authorization policies every use case declares. A declaration names one
    /// policy through <c>AuthorizationDeclaration.Authorized(string)</c>; the platform
    /// registers the policy object behind each name it offers here.
    /// </summary>
    public static class AccessPolicies
    {
        /// <summary>The policy a signed-in person satisfies.</summary>
        public const string SignedIn = "SignedIn";

        /// <summary>The policy a system run satisfies and no caller with a principal does.</summary>
        public const string System = "System";

        /// <summary>The refusal code of a caller with no sign-in. Mapped to 401.</summary>
        public const string SignInRequiredCode = "todo-reference.sign-in-required";

        /// <summary>The recent sign-in window the starter policy binds.</summary>
        public static readonly TimeSpan RecentSignInWindow = TimeSpan.FromMinutes(15);

        /// <summary>The name of the permission policy a declaration for one permission names.</summary>
        /// <param name="name">The permission the caller must hold.</param>
        /// <returns>The policy name the declaration authorizes against.</returns>
        public static string Permission(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            return name;
        }

        /// <summary>The name of the self policy a declaration for one self-scoped permission names.</summary>
        /// <param name="name">The permission the self policy requires beside subject identity.</param>
        /// <returns>The policy name the declaration authorizes against.</returns>
        public static string Self(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            return name;
        }

        /// <summary>Creates the self policy of one message type: the caller must be the subject the message names.</summary>
        /// <typeparam name="TMessage">The message type the policy evaluates.</typeparam>
        /// <param name="subjectId">Reads the subject identifier the message names.</param>
        /// <returns>The self policy.</returns>
        public static MessagePolicy Self<TMessage>(Func<TMessage, string> subjectId)
            where TMessage : notnull
        {
            ArgumentNullException.ThrowIfNull(subjectId);
            return MessagePolicy.Self(subjectId);
        }

        /// <summary>The name of the recent sign-in policy for one window.</summary>
        /// <param name="window">The longest sign-in age the policy accepts.</param>
        /// <returns>The policy name the declaration authorizes against.</returns>
        public static string RecentSignIn(TimeSpan window)
        {
            if (window <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(window), "The recent sign-in window must be positive.");
            }

            return $"RecentSignIn:{window}";
        }

        /// <summary>The name of the recent sign-in policy for one window setting.</summary>
        /// <param name="setting">The setting identifier that states the window.</param>
        /// <returns>The policy name the declaration authorizes against.</returns>
        public static string RecentSignIn(string setting)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(setting);
            return $"RecentSignIn:{setting}";
        }

        /// <summary>The name of the policy that admits a system run or the named policy.</summary>
        /// <param name="policy">The policy a non-system caller must satisfy.</param>
        /// <returns>The policy name the declaration authorizes against.</returns>
        public static string SystemOr(string policy)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(policy);
            return $"SystemOr:{policy}";
        }
    }

    /// <summary>
    /// Answers permission policies from the caller's permission claims: the identity
    /// holds a permission when a claim of type <c>permission</c> carries its name.
    /// </summary>
    public sealed class ClaimsPermissionLookup : IPermissionLookup
    {
        /// <summary>The claim type that carries a held permission.</summary>
        private const string PermissionClaimType = "permission";

        /// <inheritdoc />
        public ValueTask<bool> HasPermissionAsync(
            ExecutionIdentity identity,
            string permission,
            AuthorizationContext context,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(identity);
            ArgumentException.ThrowIfNullOrWhiteSpace(permission);
            ArgumentNullException.ThrowIfNull(context);

            var holds = identity.Principal?.HasClaim(claim =>
                string.Equals(claim.Type, PermissionClaimType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(claim.Value, permission, StringComparison.Ordinal)) == true;

            return ValueTask.FromResult(holds);
        }
    }
}
