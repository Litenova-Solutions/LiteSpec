namespace Library.Lending.Ports.LoanClock;

public interface ILoanClockPort
{
    DateTimeOffset UtcNow();
}
