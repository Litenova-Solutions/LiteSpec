using LiteBus.Messaging.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;
using __NAMESPACE__.Platform.Access;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Definitions;

/// <summary>
/// Declares who may record a check-in: the signed-in person.
/// </summary>
/// <implements>use-case/health.record-check-in#authorization</implements>
internal sealed class RecordCheckInCommandAuthorizationDefinition : IAuthorizationDefinition<RecordCheckInCommand>
{
    /// <inheritdoc />
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.SignedIn);
}
