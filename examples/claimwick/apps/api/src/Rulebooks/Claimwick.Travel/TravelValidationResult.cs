using System.Collections.Generic;

namespace Claimwick.Travel;

/// <summary>One travel validation outcome: the errors that stop serving and the warnings operators read.</summary>
public sealed record TravelValidationResult(IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings)
{
    /// <summary>States whether the sets serve: true when no error stops them.</summary>
    public bool IsValid => Errors.Count == 0;
}
