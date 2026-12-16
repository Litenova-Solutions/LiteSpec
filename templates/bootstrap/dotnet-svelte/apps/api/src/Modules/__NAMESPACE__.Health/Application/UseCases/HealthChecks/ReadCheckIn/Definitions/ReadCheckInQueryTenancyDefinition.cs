using LiteBus.Messaging.Abstractions.Tenancy;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Inputs;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ReadCheckIn.Definitions;

/// <summary>
/// Declares the tenancy of reading a check-in: the health sample runs with
/// no tenant split, so the query carries none.
/// </summary>
/// <implements>use-case/health.read-check-in#tenancy</implements>
internal sealed class ReadCheckInQueryTenancyDefinition : ITenancyDefinition<ReadCheckInQuery>
{
    /// <inheritdoc />
    public TenancyDeclaration Tenancy => TenancyDeclaration.None("The Health sample is a single-tenant starter with no tenant split.");
}
