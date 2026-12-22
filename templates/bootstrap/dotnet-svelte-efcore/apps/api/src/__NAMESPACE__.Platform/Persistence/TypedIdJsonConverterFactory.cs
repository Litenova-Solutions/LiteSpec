using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Stores every typed identifier as its bare GUID, the form the store LINQ provider
/// reads when a query compares an identifier member, such as
/// <c>checkIn.HealthCheckId.Value == checkInId.Value</c>. A typed identifier written as
/// an object would make that comparison fail as soon as the table holds a row. A JSON
/// <c>null</c> and the empty GUID both read as the default identifier, the absent
/// value an optional typed identifier carries, instead of failing the read.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</follows>
public sealed class TypedIdJsonConverterFactory : JsonConverterFactory
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        ArgumentNullException.ThrowIfNull(typeToConvert);
        return typeToConvert.IsValueType && typeof(ITypedId).IsAssignableFrom(typeToConvert);
    }

    /// <inheritdoc />
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(typeToConvert);
        var converterType = typeof(TypedIdJsonConverter<>).MakeGenericType(typeToConvert);
        return (JsonConverter)Activator.CreateInstance(converterType)!;
    }

    /// <summary>Reads and writes one typed identifier type as its bare GUID.</summary>
    /// <typeparam name="TId">The typed identifier.</typeparam>
    private sealed class TypedIdJsonConverter<TId> : JsonConverter<TId>
        where TId : struct, ITypedId
    {
        /// <summary>Builds the typed identifier from its GUID value.</summary>
        private static readonly Func<Guid, TId> CreateId = CreateFactory();

        /// <inheritdoc />
        public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return default;
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                return Create(reader.GetGuid());
            }

            if (reader.TokenType == JsonTokenType.StartObject)
            {
                Guid? value = null;
                var sawValue = false;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var name = reader.GetString();
                    reader.Read();
                    if (string.Equals(name, nameof(ITypedId.Value), StringComparison.OrdinalIgnoreCase))
                    {
                        sawValue = true;
                        value = reader.TokenType == JsonTokenType.Null ? Guid.Empty : reader.GetGuid();
                    }
                    else
                    {
                        reader.Skip();
                    }
                }

                return sawValue
                    ? Create(value!.Value)
                    : throw new JsonException($"The stored '{typeof(TId).Name}' holds no Value.");
            }

            throw new JsonException($"A '{typeof(TId).Name}' is stored as a GUID string.");
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            writer.WriteStringValue(value.Value);
        }

        /// <inheritdoc />
        public override TId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return Create(Guid.Parse(reader.GetString()!));
        }

        /// <inheritdoc />
        public override void WriteAsPropertyName(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            writer.WritePropertyName(value.Value.ToString());
        }

        /// <summary>Builds the typed identifier from its GUID value, reading the empty value as the default identifier.</summary>
        /// <param name="value">The GUID value.</param>
        /// <returns>The typed identifier, or the default identifier for the empty GUID.</returns>
        private static TId Create(Guid value)
        {
            if (value == Guid.Empty)
            {
                return default;
            }

            return CreateId(value);
        }

        /// <summary>
        /// Finds how to build the typed identifier: its public static <c>From(Guid)</c>
        /// factory when it declares one, otherwise its GUID constructor, public or not.
        /// </summary>
        /// <returns>The builder of the typed identifier.</returns>
        private static Func<Guid, TId> CreateFactory()
        {
            var from = typeof(TId).GetMethod(
                "From",
                BindingFlags.Public | BindingFlags.Static,
                [typeof(Guid)]);

            if (from is not null && typeof(TId).IsAssignableFrom(from.ReturnType))
            {
                return value =>
                {
                    try
                    {
                        return (TId)from.Invoke(null, [value])!;
                    }
                    catch (TargetInvocationException exception) when (exception.InnerException is ArgumentException)
                    {
                        throw new JsonException(
                            $"A stored '{typeof(TId).Name}' holds no usable GUID value.",
                            exception.InnerException);
                    }
                };
            }

            var constructor = typeof(TId).GetConstructor(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                [typeof(Guid)])
                ?? throw new InvalidOperationException(
                    $"The typed identifier '{typeof(TId).Name}' has no 'From(Guid)' factory and no constructor taking its GUID value.");

            return value => (TId)constructor.Invoke([value]);
        }
    }
}
