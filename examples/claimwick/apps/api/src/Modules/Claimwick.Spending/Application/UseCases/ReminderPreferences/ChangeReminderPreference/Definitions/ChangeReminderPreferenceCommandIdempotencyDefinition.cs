using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Outputs;
using Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Inputs;

namespace Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Definitions;

/// <summary>Declares that change reminder preference needs no idempotency key: the command recognizes a repeat by state, since a stored key would outlive that state.</summary>
internal sealed class ChangeReminderPreferenceCommandIdempotencyDefinition : IIdempotencyDefinition<ChangeReminderPreferenceCommand>
{
    public IdempotencyDeclaration Idempotency =>
        IdempotencyDeclaration.Exempt("recognized by state: the aggregate state already holds the outcome this command sets");
}
