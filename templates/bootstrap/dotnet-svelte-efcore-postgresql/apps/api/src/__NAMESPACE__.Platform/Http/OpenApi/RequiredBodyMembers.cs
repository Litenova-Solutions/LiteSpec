using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace __NAMESPACE__.Platform.Http;

/// <summary>Marks every non-nullable positional record constructor parameter as a required JSON member, so an omitted required field fails binding instead of reaching the handler unset.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
public static class RequiredBodyMembers
{
    /// <summary>Applies required-body-member marking to one serializer options instance.</summary>
    /// <param name="options">The options to configure; an existing type-info resolver stays behind the required-members resolver.</param>
    public static void Configure(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var existing = options.TypeInfoResolver;
        options.TypeInfoResolver = existing is null
            ? Create()
            : JsonTypeInfoResolver.Combine(Create(), existing);
    }

    /// <summary>Creates the type-info resolver that marks required body members.</summary>
    /// <returns>The resolver that sets <c>IsRequired</c> on each non-nullable primary-constructor parameter.</returns>
    public static IJsonTypeInfoResolver Create()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(Apply);
        return resolver;
    }

    /// <summary>Sets <c>IsRequired</c> on each JSON property the primary constructor declares as a non-nullable parameter.</summary>
    /// <param name="info">The type information being built.</param>
    private static void Apply(JsonTypeInfo info)
    {
        var constructor = PrimaryConstructorOf(info.Type);
        if (constructor is null)
        {
            return;
        }

        foreach (var parameter in constructor.GetParameters())
        {
            if (parameter.Name is null || IsNullable(parameter))
            {
                continue;
            }

            var property = info.Properties.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, parameter.Name, StringComparison.OrdinalIgnoreCase));
            if (property is not null && !property.IsRequired)
            {
                property.IsRequired = true;
            }
        }
    }

    /// <summary>The primary constructor of one type: its public constructor with the most parameters that each name a public property.</summary>
    /// <param name="type">The type to read.</param>
    /// <returns>The primary constructor, or null when the type declares none.</returns>
    private static ConstructorInfo? PrimaryConstructorOf(Type type)
    {
        ConstructorInfo? best = null;

        foreach (var candidate in type.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
        {
            var parameters = candidate.GetParameters();
            if (parameters.Length == 0
                || (best is not null && parameters.Length <= best.GetParameters().Length))
            {
                continue;
            }

            if (parameters.All(parameter => parameter.Name is not null
                && type.GetProperty(parameter.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase) is not null))
            {
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>Whether one constructor parameter accepts null: a nullable value type, or a reference type the compiler annotates as nullable.</summary>
    /// <param name="parameter">The parameter to read.</param>
    /// <returns>True when the parameter accepts null.</returns>
    private static bool IsNullable(ParameterInfo parameter)
    {
        if (Nullable.GetUnderlyingType(parameter.ParameterType) is not null)
        {
            return true;
        }

        if (parameter.ParameterType.IsValueType)
        {
            return false;
        }

        var attribute = parameter.CustomAttributes.FirstOrDefault(candidate =>
            candidate.AttributeType.FullName == "System.Runtime.CompilerServices.NullableAttribute");
        if (attribute is null || attribute.ConstructorArguments.Count == 0)
        {
            return false;
        }

        // The attribute carries one nullability flag byte per type argument: 2 means nullable.
        return attribute.ConstructorArguments[0].Value switch
        {
            byte value => value == 2,
            IEnumerable<CustomAttributeTypedArgument> items => items.FirstOrDefault().Value is byte flag && flag == 2,
            _ => false,
        };
    }
}
