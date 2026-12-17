using LiteBus.Messaging.Abstractions.Tenancy;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Inputs;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.ListCheckIns.Definitions;

/// <summary>
/// Declares the tenancy of listing check-ins: the health sample runs with
/// no tenant split, so the query carries none.
/// </summary>
/// <implements>use-case/health.list-check-ins#tenancy</implements>
internal sealed class ListCheckInsQueryTenancyDefinition : ITenancyDefinition<ListCheckInsQuery>
{
    /// <inheritdoc />
    public TenancyDeclaration Tenancy => TenancyDeclaration.None("The Health sample is a single-tenant starter with no tenant split.");
}
