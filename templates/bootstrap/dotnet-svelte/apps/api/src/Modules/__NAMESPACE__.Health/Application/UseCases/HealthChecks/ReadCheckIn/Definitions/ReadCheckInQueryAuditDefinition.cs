using LiteBus.Auditing.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Inputs;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Definitions;

/// <summary>
/// Declares how the audit trail records a check-in read: the action with the
/// check-in it read as its target.
/// </summary>
/// <implements>use-case/health.read-check-in#audit</implements>
internal sealed class ReadCheckInQueryAuditDefinition : IAuditDefinition<ReadCheckInQuery>
{
    /// <inheritdoc />
    public AuditDeclaration Audit =>
        AuditDeclaration.Audited("use-case/health.read-check-in", "health-change", "health-check", reasonRequired: false)
            .WithTargetFrom<ReadCheckInQuery>(query => query.CheckInId.Value.ToString());
}
