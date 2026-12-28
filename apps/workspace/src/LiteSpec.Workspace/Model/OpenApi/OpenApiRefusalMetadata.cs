namespace LiteSpec.Cli.Model.OpenApi;

/// <summary>One structured refusal entry read from an OpenAPI operation's <c>x-litespec-refusals</c> extension.</summary>
/// <param name="Code">The stable refusal wire code, such as <c>ordering.order-refund-exceeds-total</c>.</param>
/// <param name="Status">The HTTP status code, or 422 when omitted.</param>
/// <param name="Category">The refusal category, or <c>business</c> when omitted.</param>
internal sealed record OpenApiRefusalMetadata(string Code, int Status, string Category);
