using LiteBus.Messaging.Abstractions.Tenancy;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Definitions;

/// <summary>
/// Declares the tenancy of recording a check-in: the health sample runs with
/// no tenant split, so the command carries none.
/// </summary>
/// <implements>use-case/health.record-check-in#tenancy</implements>
internal sealed class RecordCheckInCommandTenancyDefinition : ITenancyDefinition<RecordCheckInCommand>
{
    /// <inheritdoc />
    public TenancyDeclaration Tenancy => TenancyDeclaration.None("The Health sample is a single-tenant starter with no tenant split.");
}
