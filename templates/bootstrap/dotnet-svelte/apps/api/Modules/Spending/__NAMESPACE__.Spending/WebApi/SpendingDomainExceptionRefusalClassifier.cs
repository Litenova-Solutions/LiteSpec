using LiteBus.Messaging.Abstractions;
using __NAMESPACE__.Kernel.Domain;

namespace __NAMESPACE__.Spending.WebApi;

/// <summary>
///     Classifies Spending <see cref="DomainException" /> rejections into LiteBus <see cref="Refusal" />
///     outcomes so HTTP endpoints return RFC 9457 ProblemDetails without leaking domain exceptions.
/// </summary>
/// <implements>module/spending</implements>
internal sealed class SpendingDomainExceptionRefusalClassifier : IFaultRefusalClassifier
{
    /// <inheritdoc />
    public bool TryClassify(Exception exception, out Refusal refusal)
    {
        if (exception is DomainException domainException)
        {
            refusal = Refusal.Denied(domainException.Message, domainException.Code);
            return true;
        }

        refusal = default;
        return false;
    }
}
