using __NAMESPACE__.Kernel.Domain;

namespace __NAMESPACE__.Health.Domain.HealthChecks.Exceptions;

/// <summary>
/// The check-in the caller named is unknown.
/// </summary>
/// <implements>rule/health.check-in-known</implements>
internal sealed partial class HealthCheckUnknownDomainException : DomainException
{
    /// <summary>Creates the rejection for an unknown check-in.</summary>
    public HealthCheckUnknownDomainException()
        : base("health.check-in-unknown", "The check-in is unknown.")
    {
    }
}
