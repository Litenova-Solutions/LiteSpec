namespace Library.AcceptanceTests.Lending.Holds.CancelHold;

public sealed class CancelHoldSteps
{
    public Task CancelAHold(string hold) => Task.CompletedTask;

    public Task TheHoldIsCancelled() => Task.CompletedTask;
}
