using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes money as an amount and a three-letter currency, with the amount in its configurable wire shape.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class MoneySchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>Creates the transformer with the amount as a decimal string.</summary>
    public MoneySchemaTransformer()
        : this(MoneyAmountWire.String)
    {
    }

    /// <summary>Creates the transformer with one amount wire shape.</summary>
    /// <param name="amountWire">The wire shape of the amount member.</param>
    public MoneySchemaTransformer(MoneyAmountWire amountWire) => AmountWire = amountWire;

    /// <summary>Gets the wire shape of the amount member.</summary>
    public MoneyAmountWire AmountWire { get; }

    /// <summary>Sets the amount and currency object shape on each money schema.</summary>
    /// <param name="schema">The schema to transform.</param>
    /// <param name="context">The transformer context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the transform is done.</returns>
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var type = context.JsonTypeInfo?.Type;
        var underlying = type is null ? null : Nullable.GetUnderlyingType(type) ?? type;
        if (underlying != typeof(Money))
        {
            return Task.CompletedTask;
        }

        schema.Type = JsonSchemaType.Object;
        schema.Format = null;
        schema.Enum = null;
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal);
        schema.Properties.Clear();
        schema.Properties["amount"] = new OpenApiSchema
        {
            Type = AmountWire == MoneyAmountWire.Number ? JsonSchemaType.Number : JsonSchemaType.String,
        };
        schema.Properties["currency"] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            MinLength = 3,
            MaxLength = 3,
            Pattern = "^[A-Z]{3}$",
        };
        schema.Required ??= new HashSet<string>(StringComparer.Ordinal);
        schema.Required.Clear();
        schema.Required.Add("amount");
        schema.Required.Add("currency");
        return Task.CompletedTask;
    }
}
