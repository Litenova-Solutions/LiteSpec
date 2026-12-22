namespace LiteSpec.Cli.Model.OpenApi;

/// <summary>
///     Indexed <c>x-litespec-*</c> metadata extracted from one OpenAPI JSON document, keyed by
///     use-case identifier, operation identifier, and component schema name.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed class OpenApiMetadataIndex
{
    /// <summary>An empty index returned when no OpenAPI contract file exists or parses.</summary>
    public static readonly OpenApiMetadataIndex Empty = new(
        [],
        new Dictionary<string, OpenApiOperationMetadata>(StringComparer.Ordinal),
        new Dictionary<string, OpenApiOperationMetadata>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, string>(StringComparer.Ordinal),
        new Dictionary<string, OpenApiClosedSetMetadata>(StringComparer.Ordinal),
        new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>Initializes a new instance of the <see cref="OpenApiMetadataIndex" /> class.</summary>
    /// <param name="operations">All operations in document order.</param>
    /// <param name="operationsByUseCase">Operations indexed by <c>x-litespec-use-case</c>.</param>
    /// <param name="operationsByOperationId">Operations indexed by <c>operationId</c>.</param>
    /// <param name="typedIdSchemas">Component schema names mapped to their <c>x-litespec-id</c> values.</param>
    /// <param name="closedSetSchemas">Component schema names mapped to their <c>x-litespec-closed-set</c> metadata.</param>
    /// <param name="recordSchemas">Component schema names mapped to their <c>x-litespec-record</c> values.</param>
    public OpenApiMetadataIndex(
        IReadOnlyList<OpenApiOperationMetadata> operations,
        IReadOnlyDictionary<string, OpenApiOperationMetadata> operationsByUseCase,
        IReadOnlyDictionary<string, OpenApiOperationMetadata> operationsByOperationId,
        IReadOnlyDictionary<string, string> typedIdSchemas,
        IReadOnlyDictionary<string, OpenApiClosedSetMetadata> closedSetSchemas,
        IReadOnlyDictionary<string, string> recordSchemas)
    {
        Operations = operations;
        OperationsByUseCase = operationsByUseCase;
        OperationsByOperationId = operationsByOperationId;
        TypedIdSchemas = typedIdSchemas;
        ClosedSetSchemas = closedSetSchemas;
        RecordSchemas = recordSchemas;
    }

    /// <summary>Gets every HTTP operation in document order.</summary>
    public IReadOnlyList<OpenApiOperationMetadata> Operations { get; }

    /// <summary>Gets operations keyed by their <c>x-litespec-use-case</c> identifier.</summary>
    public IReadOnlyDictionary<string, OpenApiOperationMetadata> OperationsByUseCase { get; }

    /// <summary>Gets operations keyed by their <c>operationId</c> (case-insensitive).</summary>
    public IReadOnlyDictionary<string, OpenApiOperationMetadata> OperationsByOperationId { get; }

    /// <summary>Gets component schemas carrying <c>x-litespec-id</c>, keyed by schema name.</summary>
    public IReadOnlyDictionary<string, string> TypedIdSchemas { get; }

    /// <summary>Gets component schemas carrying <c>x-litespec-closed-set</c>, keyed by schema name.</summary>
    public IReadOnlyDictionary<string, OpenApiClosedSetMetadata> ClosedSetSchemas { get; }

    /// <summary>Gets component schemas carrying <c>x-litespec-record</c>, keyed by schema name.</summary>
    public IReadOnlyDictionary<string, string> RecordSchemas { get; }
}
