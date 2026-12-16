using LiteBus.Messaging.Abstractions.Authorization;

namespace __NAMESPACE__.Platform.Access;

/// <summary>
/// The authorization policies every use case declares. A declaration names one
/// policy through <c>AuthorizationDeclaration.Authorized(string)</c>; the platform
/// registers the policy object behind each name it offers here. A product adds
/// its own policies beside this one and registers them in its composition.
/// </summary>
/// <follows>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</follows>
public static class AccessPolicies
{
    /// <summary>The policy a signed-in person satisfies.</summary>
    public const string SignedIn = "SignedIn";

    /// <summary>The policy a system run satisfies and no caller with a principal does.</summary>
    public const string System = "System";

    /// <summary>The refusal code of a caller with no sign-in. Mapped to 401.</summary>
    public const string SignInRequiredCode = "__SCOPE__.sign-in-required";

    /// <summary>The recent sign-in window the starter policy binds.</summary>
    public static readonly TimeSpan RecentSignInWindow = TimeSpan.FromMinutes(15);

    /// <summary>The name of the permission policy a declaration for one permission names.</summary>
    /// <param name="name">The permission the caller must hold, in the product's own vocabulary.</param>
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
