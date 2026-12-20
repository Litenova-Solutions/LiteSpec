namespace Library.Lending.Copies.RegisterCopy;

public sealed class RegisterCopyScenarioTests
{
    /// <proves>scenario/register-copy.registering-a-new-copy-succeeds</proves>
    [Fact]
    public Task Registering_a_new_copy_succeeds() => Runner.RunScenarioAsync(
        when => new RegisterCopySteps().RegisterACopy("copy-1"),
        then => new RegisterCopySteps().TheCopyIsRegistered());
}
