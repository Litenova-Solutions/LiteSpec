using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using TodoReference.Kernel.Values;

namespace TodoReference.Platform.Persistence;

/// <summary>
/// Stores every typed identifier as its bare GUID. A JSON null and the empty GUID
/// read as the default identifier, so a document or an outbox envelope staged
/// before its identifier exists deserializes cleanly.
/// </summary>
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

        /// <summary>Finds how to build the typed identifier: its public static <c>From(Guid)</c> factory when it declares one, otherwise its GUID constructor.</summary>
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

/// <summary>
/// Converts one typed identifier to and from one database value. The GUID form
/// stores the bare GUID a query compares, and the empty GUID reads back as the
/// default identifier.
/// </summary>
/// <typeparam name="TId">The typed identifier.</typeparam>
/// <typeparam name="TDbValue">The stored database value.</typeparam>
public sealed class SingleValueConverter<TId, TDbValue>
    where TId : struct, ITypedId
    where TDbValue : struct
{
    /// <summary>Builds the typed identifier from its GUID value.</summary>
    private static readonly Func<Guid, TId> CreateId = CreateFactory();

    private readonly Func<TId, TDbValue> _toDatabase;
    private readonly Func<TDbValue, TId> _fromDatabase;

    /// <summary>Creates the converter between a typed identifier and its stored value.</summary>
    /// <param name="toDatabase">Writes the typed identifier as its stored value.</param>
    /// <param name="fromDatabase">Reads the typed identifier from its stored value.</param>
    public SingleValueConverter(Func<TId, TDbValue> toDatabase, Func<TDbValue, TId> fromDatabase)
    {
        _toDatabase = toDatabase ?? throw new ArgumentNullException(nameof(toDatabase));
        _fromDatabase = fromDatabase ?? throw new ArgumentNullException(nameof(fromDatabase));
    }

    /// <summary>Creates the converter between a typed identifier and its stored GUID.</summary>
    /// <returns>The converter for the typed identifier.</returns>
    public static SingleValueConverter<TId, Guid> Create() =>
        new(id => id.Value, stored => FromDatabaseValue(stored));

    /// <summary>Writes one typed identifier as its stored value.</summary>
    /// <param name="value">The typed identifier.</param>
    /// <returns>The stored database value.</returns>
    public TDbValue ConvertToDatabase(TId value) => _toDatabase(value);

    /// <summary>Reads one typed identifier from its stored value, reading the empty GUID as the default identifier.</summary>
    /// <param name="value">The stored database value.</param>
    /// <returns>The typed identifier, or the default identifier for the empty GUID.</returns>
    public TId ConvertFromDatabase(TDbValue value)
    {
        if (typeof(TDbValue) == typeof(Guid)
            && EqualityComparer<TDbValue>.Default.Equals(value, default))
        {
            return default;
        }

        return _fromDatabase(value);
    }

    /// <summary>Reads one stored GUID as its typed identifier, reading the empty GUID as the default identifier.</summary>
    /// <param name="stored">The stored GUID value.</param>
    /// <returns>The typed identifier, or the default identifier for the empty GUID.</returns>
    internal static TId FromDatabaseValue(Guid stored) =>
        stored == Guid.Empty ? default : CreateId(stored);

    /// <summary>Finds how to build the typed identifier: its public static <c>From(Guid)</c> factory when it declares one, otherwise its GUID constructor.</summary>
    /// <returns>The builder of the typed identifier.</returns>
    private static Func<Guid, TId> CreateFactory()
    {
        var from = typeof(TId).GetMethod(
            "From",
            BindingFlags.Public | BindingFlags.Static,
            null,
            [typeof(Guid)],
            null);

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
                    throw new InvalidOperationException(
                        $"A stored '{typeof(TId).Name}' holds no usable GUID value.",
                        exception.InnerException);
                }
            };
        }

        var constructor = typeof(TId).GetConstructor(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            [typeof(Guid)],
            null)
            ?? throw new InvalidOperationException(
                $"The typed identifier '{typeof(TId).Name}' has no 'From(Guid)' factory and no constructor taking its GUID value.");

        return value => (TId)constructor.Invoke([value]);
    }
}
