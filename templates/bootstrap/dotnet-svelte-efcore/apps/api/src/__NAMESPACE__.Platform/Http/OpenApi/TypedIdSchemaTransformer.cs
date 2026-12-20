namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>
/// The registered name of the strongly typed identifier schema transformer. The
/// implementation lives in <see cref="StronglyTypedIdSchemaTransformer" />; hosts
/// keep registering this type so the published wire shape has one registration point.
/// </summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class TypedIdSchemaTransformer : StronglyTypedIdSchemaTransformer
{
    /// <summary>Creates the transformer.</summary>
    public TypedIdSchemaTransformer()
    {
    }
}
