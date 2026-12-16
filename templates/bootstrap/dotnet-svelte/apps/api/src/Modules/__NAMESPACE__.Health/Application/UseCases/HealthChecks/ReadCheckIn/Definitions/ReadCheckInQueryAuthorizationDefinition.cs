using LiteBus.Messaging.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Inputs;
using __NAMESPACE__.Platform.Access;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Definitions;

/// <summary>
/// Declares who may read a check-in: the signed-in person.
/// </summary>
/// <implements>use-case/health.read-check-in#authorization</implements>
internal sealed class ReadCheckInQueryAuthorizationDefinition : IAuthorizationDefinition<ReadCheckInQuery>
{
    /// <inheritdoc />
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.SignedIn);
}
