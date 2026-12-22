namespace Library.AcceptanceTests.Lending.Copies.RegisterCopy;

public sealed class RegisterCopyScenarioTests
{
    public Task Registering_a_new_copy_succeeds() => Runner.RunScenarioAsync(
        when => new RegisterCopySteps().RegisterACopy("copy-1"),
        then => new RegisterCopySteps().TheCopyIsRegistered());
}
