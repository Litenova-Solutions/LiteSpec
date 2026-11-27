using System.Security.Claims;
using Claimwick.Platform.Http;
using Claimwick.Spending.Application.ReminderPreferences.ChangeReminderPreference;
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
        ClaimsPrincipal user,
        ICommandMediator mediator,
        CancellationToken cancellationToken)
    {
        // The changer is the signed-in caller, read from the verified session, never from the request body.
        // Finance membership still reads the verified roles beside the session, which carries the employee alone.
        var changerId = session.EmployeeId;
        var changerIsFinance = user.IsInRole("finance");
        await mediator.SendAsync(new ChangeReminderPreferenceCommand(managerId, changerId, changerIsFinance, receivesReminders, reason, DateTimeOffset.UtcNow), cancellationToken);

        return TypedResults.NoContent();
    }
}
