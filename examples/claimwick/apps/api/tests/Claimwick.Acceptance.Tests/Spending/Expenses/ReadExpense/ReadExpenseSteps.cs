using System.Globalization;
using System.Net;
using System.Text.Json;
using Claimwick.Acceptance.Tests.Spending.Expenses.ApproveExpense;
using Claimwick.Acceptance.Tests.Spending.Expenses.ReimburseExpense;
using Claimwick.Acceptance.Tests.Spending.Expenses.SubmitExpense;
using Claimwick.Acceptance.Tests.Support;

namespace Claimwick.Acceptance.Tests.Spending.Expenses.ReadExpense;

public sealed class ReadExpenseSteps
{
    public async Task ReimburseASubmittedExpenseAsync()
    {
        await new SubmitExpenseSteps().SubmitAnExpenseAsync("employee-1");
        await new ApproveExpenseSteps().ApproveAnExpenseAsync("expense-1");
        await new ReimburseExpenseSteps().ReimburseAnExpenseAsync("expense-1");
    }

    public Task ReadAnExpenseAsync(string expense) => ExpensesWorld.GetAsync($"/api/expenses/{ExpensesWorld.IdOf(expense)}");

    public async Task TheExpenseIsReadAsReimbursedAsync()
    {
        Assert.Equal(HttpStatusCode.OK, ExpensesWorld.LastResponse!.StatusCode);
        using var body = JsonDocument.Parse(await ExpensesWorld.LastResponse!.Content.ReadAsStringAsync());
        var expense = body.RootElement;
        Assert.Equal("Reimbursed", expense.GetProperty("state").GetString());

        // The submitted amount is 48.90 EUR, as the submit step sent it.
        var amount = expense.GetProperty("amount");
        Assert.Equal("EUR", amount.GetProperty("currency").GetString());
        Assert.Equal(48.90m, decimal.Parse(amount.GetProperty("amount").GetString()!, CultureInfo.InvariantCulture));

        Assert.True(DateTimeOffset.TryParse(expense.GetProperty("submittedAt").GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out _));
    }

    public Task NoExpenseIsFoundAsync()
    {
        Assert.Equal(HttpStatusCode.NotFound, ExpensesWorld.LastResponse!.StatusCode);
        return Task.CompletedTask;
    }
}
