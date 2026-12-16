using LiteBus.Messaging.Abstractions;
using LiteBus.Messaging.Abstractions.Authorization;

namespace __NAMESPACE__.Platform.Access;

/// <summary>
/// Answers permission policies from the caller's permission claims: the identity
/// holds a permission when a claim of type <c>permission</c> carries its name.
/// A product whose permissions live in roles or rows registers its own lookup
/// instead; the policy vocabulary stays the permission name.
/// </summary>
/// <follows>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</follows>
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
