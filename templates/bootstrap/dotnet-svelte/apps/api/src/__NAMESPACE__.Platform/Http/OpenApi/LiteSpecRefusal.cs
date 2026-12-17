namespace __NAMESPACE__.Platform.Http;

/// <summary>One refusal a published operation declares: its wire code, HTTP status and category.</summary>
/// <param name="Code">The wire refusal code.</param>
/// <param name="Status">The HTTP status code mapped for the refusal.</param>
/// <param name="Category">The refusal category.</param>
public sealed record LiteSpecRefusal(string Code, int Status, string Category);
