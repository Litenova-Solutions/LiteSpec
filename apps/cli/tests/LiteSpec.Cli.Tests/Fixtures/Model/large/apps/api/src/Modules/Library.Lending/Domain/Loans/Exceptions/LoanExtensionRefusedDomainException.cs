namespace Library.Lending.Domain.Loans.Exceptions;

/// <summary>The loan extension is refused.</summary>
/// <implements>rule/loan.extended-before-due</implements>
public sealed class LoanExtensionRefusedDomainException()
    : DomainException("The loan extension is refused.")
{
    /// <summary>The stable failure code.</summary>
    public override string Code => "lending.extension-refused";
}
