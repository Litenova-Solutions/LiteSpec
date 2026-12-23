using LiteBus.Messaging.Abstractions.Authorization;

namespace __NAMESPACE__.Platform.Access;

/// <summary>
/// The authorization policies every use case declares. The platform signs people in
/// through the development route and authorizes the signed-in person; a product
/// adds its own policies beside this one. A definition names a policy through
/// <c>AuthorizationDeclaration.Authorized</c> with one of these names, and the
/// platform composition registers each name against its policy.
/// </summary>
/// <follows>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</follows>
public static class AccessPolicies
{
    /// <summary>The policy a signed-in person satisfies.</summary>
    public const string SignedIn = "SignedIn";

    /// <summary>The policy a system run satisfies: work the library starts itself, with no caller.</summary>
    public const string System = "System";

    /// <summary>The policy a caller whose sign-in is recent satisfies.</summary>
    public const string RecentSignIn = "RecentSignIn";

    /// <summary>The sign-in window the recent sign-in policy accepts.</summary>
    public static readonly TimeSpan RecentSignInWindow = TimeSpan.FromMinutes(15);

    /// <summary>The refusal code of a caller with no sign-in. Mapped to 401.</summary>
    public const string SignInRequiredCode = "__SCOPE__.sign-in-required";

    /// <summary>The name of the policy that requires one permission: the permission itself, in the application's vocabulary.</summary>
    /// <param name="permission">The permission the caller must hold.</param>
    /// <returns>The policy name a definition declares.</returns>
    public static string Permission(string permission)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        return permission;
    }

    /// <summary>The name of the policy that requires the caller to be the subject the message names, holding one permission.</summary>
    /// <param name="permission">The permission the caller must hold.</param>
    /// <returns>The policy name a definition declares.</returns>
    public static string Self(string permission)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        return $"self:{Permission(permission)}";
    }

    /// <summary>The name of the policy that allows a system run or a caller holding one permission.</summary>
    /// <param name="permission">The permission a non-system caller must hold.</param>
    /// <returns>The policy name a definition declares.</returns>
    public static string SystemOr(string permission)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        return $"system-or:{Permission(permission)}";
    }

    /// <summary>The policy that allows a system run or any caller the given policy allows.</summary>
    /// <param name="policy">The policy a non-system caller must satisfy.</param>
    /// <returns>The combined policy.</returns>
    public static MessagePolicy SystemOr(MessagePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return MessagePolicy.Any(MessagePolicy.System(), policy);
    }
}
