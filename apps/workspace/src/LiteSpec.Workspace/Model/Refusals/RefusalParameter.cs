namespace LiteSpec.Cli.Model.Refusals;

/// <summary>One value a refusal message varies by: its constructor parameter.</summary>
/// <param name="Name">The parameter name, a C# identifier named in the meaning as <c>{name}</c>.</param>
/// <param name="Meaning">What the value says, in one sentence.</param>
/// <param name="Type">The optional contract scalar type of the parameter, defaulting to <c>text</c>.</param>
/// <param name="Required">Whether the parameter is required; defaults to <c>true</c>.</param>
sealed record RefusalParameter(string Name, string Meaning, string Type = "text", bool Required = true);
