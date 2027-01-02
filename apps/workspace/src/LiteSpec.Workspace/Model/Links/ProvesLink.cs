namespace LiteSpec.Cli.Model.Links;

/// <summary>One computed proves link: a test to the record it claims, with an optional proof plane.</summary>
sealed record ProvesLink(string Scenario, string Claim, bool Confirmed, bool? Passing, bool Indirect, string? Plane = null);
