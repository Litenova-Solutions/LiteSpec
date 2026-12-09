namespace Library.Lending.Domain.Loans.Exceptions;

/// <summary>The copy is not available.</summary>
/// <implements>rule/loan.has-one-borrower</implements>
public sealed class LoanCopyNotAvailableDomainException()
    : DomainException("The copy is not available.")
{
    /// <summary>The stable failure code.</summary>
    public override string Code => "lending.copy-not-available";
}
