using Library.Lending.Domain.Copies.Events;
using Library.Lending.Domain.Copies.Exceptions;

namespace Library.Lending.Domain.Copies;

/// <implements>aggregate/lending.copy</implements>
public sealed partial class Copy : AggregateRoot<Guid>
{
    public Guid Id { get; init; }

    /// <implements>use-case/lending.register-copy</implements>
    public void Register()
    {
        RaiseDomainEvent(new CopyRegisteredDomainEvent(Id, "shelf-1"));
    }

    /// <implements>use-case/lending.retire-copy</implements>
    public void Retire(bool onLoan)
    {
        if (onLoan)
            throw new CopyOnLoanDomainException();
        RaiseDomainEvent(new CopyRetiredDomainEvent(Id));
    }
}
