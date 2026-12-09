using Claimwick.Platform.Http;
using Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Outputs;
using Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Inputs;
using Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference;
using Claimwick.Spending.Domain.ReminderPreferences.Values;
using LiteBus.Commands.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Claimwick.Spending.WebApi.ReminderPreferences.ChangeReminderPreference;

/// <implements>use-case/spending.change-reminder-preference</implements>
internal sealed class ChangeReminderPreferenceEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPut("/api/reminder-preferences/{managerId}", HandleAsync)
            .WithName("ChangeReminderPreference")
            .WithSummary("Change a manager's reminder preference.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<NoContent> HandleAsync(
        ReminderPreferenceId managerId,
        bool receivesReminders,
        string? reason,
        VerifiedSession session,
        ICommandMediator mediator,
        CancellationToken cancellationToken)
    {
        // The changer and their finance role come from the verified session, never from the request body.
        await mediator.SendAsync(new ChangeReminderPreferenceCommand(managerId, session.EmployeeId, session.IsFinance, receivesReminders, reason, DateTimeOffset.UtcNow), cancellationToken);

        return TypedResults.NoContent();
    }
}
