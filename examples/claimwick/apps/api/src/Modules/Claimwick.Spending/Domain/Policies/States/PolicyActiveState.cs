using Claimwick.Kernel.Values;

namespace Claimwick.Spending.Domain.Policies.States;

/// <summary>The policy holds with its threshold.</summary>
internal sealed record PolicyActiveState(Money Threshold) : PolicyState;
