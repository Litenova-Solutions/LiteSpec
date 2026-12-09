using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Outputs;
using Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Inputs;

namespace Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Definitions;

/// <summary>Declares the change-reminder-preference command exempt from auditing.</summary>
internal sealed class ChangeReminderPreferenceCommandAuditDefinition : IAuditDefinition<ChangeReminderPreferenceCommand>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("The preference holds its choice; the change trails nothing further.");
}
