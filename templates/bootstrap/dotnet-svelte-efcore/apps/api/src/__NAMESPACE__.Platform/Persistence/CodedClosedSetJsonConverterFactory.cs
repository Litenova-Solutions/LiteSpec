using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Stores every closed set that names itself by a code as its bare code string, and reads it back
/// through the set's own <c>FromCode</c>. A closed set is an abstract record with a static
/// <c>FromCode(string)</c> returning the set and a string <c>Code</c> property, such as a
/// check-in state. Without this, a closed set would store as an empty object and fail
/// to load, as an abstract type cannot be created. A state record that declares payload
/// properties beyond <c>Code</c> stores as an object carrying the code and its payload, so
/// reading it back restores the payload instead of the bare code's default state.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</follows>
public sealed class CodedClosedSetJsonConverterFactory : JsonConverterFactory
{
    private const BindingFlags StaticMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags InstanceMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private readonly IReadOnlySet<Type> _mappedElsewhere;

    /// <summary>Creates the factory, skipping the closed sets stored under another mapping.</summary>
    /// <param name="mappedElsewhere">The closed sets a module already stores under a discriminator or its own converter.</param>
    public CodedClosedSetJsonConverterFactory(IReadOnlySet<Type> mappedElsewhere)
    {
        _mappedElsewhere = mappedElsewhere ?? throw new ArgumentNullException(nameof(mappedElsewhere));
    }

    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        ArgumentNullException.ThrowIfNull(typeToConvert);
        return typeToConvert.IsAbstract
            && typeToConvert.IsClass
            && !_mappedElsewhere.Contains(typeToConvert)
            && FromCodeOf(typeToConvert) is not null
            && CodeOf(typeToConvert) is not null;
    }

    /// <inheritdoc />
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(typeToConvert);
        var converterType = typeof(Converter<>).MakeGenericType(typeToConvert);
        return (JsonConverter)Activator.CreateInstance(
            converterType, FromCodeOf(typeToConvert)!, CodeOf(typeToConvert)!)!;
    }

    /// <summary>Finds the static <c>FromCode(string)</c> that returns the closed set.</summary>
    /// <param name="type">The closed-set type.</param>
    /// <returns>The method, or null when the type has none.</returns>
    private static MethodInfo? FromCodeOf(Type type)
    {
        var method = type.GetMethod("FromCode", StaticMembers, [typeof(string)]);
        return method is not null && type.IsAssignableFrom(method.ReturnType) ? method : null;
    }

    /// <summary>Finds the string <c>Code</c> property of the closed set.</summary>
    /// <param name="type">The closed-set type.</param>
    /// <returns>The property, or null when the type has none.</returns>
    private static PropertyInfo? CodeOf(Type type)
    {
        var property = type.GetProperty("Code", InstanceMembers);
        return property is not null && property.PropertyType == typeof(string) ? property : null;
    }

    /// <summary>Reads and writes one closed set as its code, plus its payload when the state declares any.</summary>
    /// <typeparam name="T">The closed-set type.</typeparam>
    private sealed class Converter<T> : JsonConverter<T>
        where T : class
    {
        private readonly MethodInfo _fromCode;
        private readonly PropertyInfo _code;

        /// <summary>Creates the converter over the set's code members.</summary>
        /// <param name="fromCode">The set's <c>FromCode(string)</c>.</param>
        /// <param name="code">The set's <c>Code</c> property.</param>
        public Converter(MethodInfo fromCode, PropertyInfo code)
        {
            _fromCode = fromCode ?? throw new ArgumentNullException(nameof(fromCode));
            _code = code ?? throw new ArgumentNullException(nameof(code));
        }

        /// <inheritdoc />
        public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(typeToConvert);
            ArgumentNullException.ThrowIfNull(options);
            if (reader.TokenType == JsonTokenType.Null)
            {
                return null;
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                var code = reader.GetString()
                    ?? throw new JsonException($"A stored '{typeof(T).Name}' holds no code.");
                return FromCode(code);
            }

            if (reader.TokenType == JsonTokenType.StartObject)
            {
                return ReadObject(ref reader, options);
            }

            throw new JsonException($"A '{typeof(T).Name}' is stored as a code string or a code object.");
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(value);
            ArgumentNullException.ThrowIfNull(options);
            var code = (string)_code.GetValue(value)!;
            var payload = PayloadPropertiesOf(value.GetType());
            if (payload.Count == 0)
            {
                writer.WriteStringValue(code);
                return;
            }

            writer.WriteStartObject();
            writer.WriteString("code", code);
            foreach (var property in payload)
            {
                writer.WritePropertyName(NameOf(property, options));
                JsonSerializer.Serialize(writer, property.GetValue(value), property.PropertyType, options);
            }

            writer.WriteEndObject();
        }

        /// <summary>Reads a code object back: the code names the state through <c>FromCode</c>, and its payload members fill the state the code names.</summary>
        /// <param name="reader">The reader positioned at the object start.</param>
        /// <param name="options">The serializer options.</param>
        /// <returns>The state the object stored.</returns>
        private T ReadObject(ref Utf8JsonReader reader, JsonSerializerOptions options)
        {
            var members = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                var name = reader.GetString()
                    ?? throw new JsonException($"A stored '{typeof(T).Name}' holds a member with no name.");
                reader.Read();
                members[name] = JsonElement.ParseValue(ref reader);
            }

            if (!members.TryGetValue("code", out var codeElement) || codeElement.ValueKind != JsonValueKind.String)
            {
                throw new JsonException($"A stored '{typeof(T).Name}' holds no code.");
            }

            var state = FromCode(codeElement.GetString()!);
            var payload = PayloadPropertiesOf(state.GetType());
            if (payload.Count == 0)
            {
                return state;
            }

            var instance = CreateInstance(state.GetType());
            foreach (var property in payload)
            {
                if (members.TryGetValue(NameOf(property, options), out var element)
                    || members.TryGetValue(property.Name, out element))
                {
                    var payloadValue = JsonSerializer.Deserialize(element, property.PropertyType, options);
                    property.SetValue(instance, payloadValue);
                }
            }

            return (T)instance;
        }

        /// <summary>Reads the state one code names through the set's <c>FromCode</c>.</summary>
        /// <param name="code">The stored code.</param>
        /// <returns>The state the code names.</returns>
        private T FromCode(string code) =>
            (T?)_fromCode.Invoke(null, [code])
                ?? throw new JsonException($"'{code}' is no code of '{typeof(T).Name}'.");

        /// <summary>The payload properties of one concrete state: its readable properties beyond <c>Code</c>.</summary>
        /// <param name="concreteType">The concrete state type.</param>
        /// <returns>The payload properties in declaration order.</returns>
        private static IReadOnlyList<PropertyInfo> PayloadPropertiesOf(Type concreteType) =>
            concreteType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.CanRead
                    && property.GetIndexParameters().Length == 0
                    && !string.Equals(property.Name, "Code", StringComparison.Ordinal))
                .ToList();

        /// <summary>Creates one concrete state, through its parameterless constructor when it declares one.</summary>
        /// <param name="concreteType">The concrete state type.</param>
        /// <returns>The created state, its payload members still to fill.</returns>
        private static object CreateInstance(Type concreteType)
        {
            var constructor = concreteType
                .GetConstructors(InstanceMembers)
                .FirstOrDefault(candidate => candidate.GetParameters().Length == 0);
            return constructor is not null
                ? constructor.Invoke([])!
                : System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(concreteType);
        }

        /// <summary>The JSON name of one payload property under the serializer naming policy.</summary>
        /// <param name="property">The payload property.</param>
        /// <param name="options">The serializer options.</param>
        /// <returns>The property name as stored.</returns>
        private static string NameOf(PropertyInfo property, JsonSerializerOptions options) =>
            options.PropertyNamingPolicy?.ConvertName(property.Name) ?? property.Name;
    }
}
