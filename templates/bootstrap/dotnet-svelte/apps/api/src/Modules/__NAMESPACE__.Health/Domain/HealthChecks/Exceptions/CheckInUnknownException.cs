using __NAMESPACE__.Kernel.Domain;

namespace __NAMESPACE__.Health.Domain.HealthChecks.Exceptions;

/// <summary>
/// The check-in the caller named is unknown.
/// </summary>
/// <implements>rule/health.check-in-known</implements>
internal sealed class CheckInUnknownException : DomainException
{
    /// <summary>Creates the rejection for an unknown check-in.</summary>
    public CheckInUnknownException()
        : base(HealthRefusalCodes.CheckInUnknown, "The check-in is unknown.")
    {
    }
}
