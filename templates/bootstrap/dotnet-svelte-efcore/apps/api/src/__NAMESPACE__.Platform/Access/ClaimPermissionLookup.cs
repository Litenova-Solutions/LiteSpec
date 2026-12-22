using LiteBus.Messaging.Abstractions;
using LiteBus.Messaging.Abstractions.Authorization;

namespace __NAMESPACE__.Platform.Access;

/// <summary>
/// Decides permission policies from the caller's claims: a permission policy
/// allows when the principal carries a <c>permission</c> claim naming the
/// required permission. A product with its own grant store registers its own
/// lookup in place of this one.
/// </summary>
/// <follows>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</follows>
public sealed class ClaimPermissionLookup : IPermissionLookup
{
    /// <summary>The claim type that carries a granted permission.</summary>
    public const string PermissionClaimType = "permission";

    /// <inheritdoc />
    public ValueTask<bool> HasPermissionAsync(ExecutionIdentity identity, string permission, AuthorizationContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(identity.Principal?.HasClaim(PermissionClaimType, permission) == true);
    }
}
