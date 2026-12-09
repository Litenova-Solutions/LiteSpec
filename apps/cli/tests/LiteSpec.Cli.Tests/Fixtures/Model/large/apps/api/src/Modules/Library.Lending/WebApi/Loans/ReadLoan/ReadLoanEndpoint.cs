namespace Library.Lending.WebApi.Loans.ReadLoan;

/// <implements>use-case/lending.read-loan</implements>
public static class ReadLoanEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/lending/loans/{loanId}", Handle).WithName("ReadLoan");
    }

    private static void Handle()
    {
    }
}
