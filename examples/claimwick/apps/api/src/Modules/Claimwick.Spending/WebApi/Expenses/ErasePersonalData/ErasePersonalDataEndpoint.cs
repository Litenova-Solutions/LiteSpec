using Claimwick.Platform.Http;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Inputs;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData;
using Claimwick.Spending.Contracts.Expenses;
using LiteBus.Commands.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Claimwick.Spending.WebApi.Expenses.ErasePersonalData;

/// <implements>use-case/spending.erase-personal-data</implements>
internal sealed class ErasePersonalDataEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/expenses/{expenseId}:erase", HandleAsync)
            .WithName("ErasePersonalData")
            .WithSummary("Erase the personal data of a decided expense.")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<NoContent> HandleAsync(
        ExpenseId expenseId,
        ICommandMediator mediator,
        CancellationToken cancellationToken)
    {
        await mediator.SendAsync(new ErasePersonalDataCommand(expenseId), cancellationToken);

        return TypedResults.NoContent();
    }
}
