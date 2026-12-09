using Claimwick.Kernel.Domain;

namespace Claimwick.Spending.Domain.Policies.Exceptions;

/// <summary>The threshold is negative.</summary>
/// <implements>rule/policy.threshold-never-negative</implements>
internal sealed class PolicyNegativeThresholdDomainException : DomainException
{
    /// <summary>Creates the rejection.</summary>
    public PolicyNegativeThresholdDomainException()
        : base("The threshold is negative.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => SpendingRefusalCodes.NegativeThreshold;
}
