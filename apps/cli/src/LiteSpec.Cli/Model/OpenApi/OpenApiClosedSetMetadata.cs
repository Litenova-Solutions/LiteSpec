namespace LiteSpec.Cli.Model.OpenApi;

/// <summary>Metadata extracted for one closed-set enum schema carrying <c>x-litespec-closed-set</c>.</summary>
/// <param name="SchemaName">The component schema name.</param>
/// <param name="ClosedSetAnchor">The <c>x-litespec-closed-set</c> anchor.</param>
/// <param name="Values">The declared string enum values in document order.</param>
internal sealed record OpenApiClosedSetMetadata(
    string SchemaName,
    string ClosedSetAnchor,
    IReadOnlyList<string> Values);
