using LiteBus.Auditing.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Definitions;

/// <summary>
/// Declares how the audit trail records a check-in: the action with the
/// check-in it wrote as its target.
/// </summary>
/// <implements>use-case/health.record-check-in#audit</implements>
internal sealed class RecordCheckInCommandAuditDefinition : IAuditDefinition<RecordCheckInCommand>
{
    /// <inheritdoc />
    public AuditDeclaration Audit =>
        AuditDeclaration.Audited("use-case/health.record-check-in", "health-change", "health-check", reasonRequired: false)
            .WithTargetFrom<RecordCheckInCommand>(command => command.CheckInId.Value.ToString());
}
