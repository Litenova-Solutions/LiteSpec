using LiteSpec.Cli.Model.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>
///     Indexes declared C# record and class member types across the parsed backend files so
///     aggregate call analysis resolves property types without full compilation.
/// </summary>
sealed class MessageContextIndex
{
    /// <summary>Declared properties and primary-constructor parameters keyed by declaring type simple name.</summary>
    private readonly Dictionary<string, Dictionary<string, string>> _typeProperties;

    /// <summary>Initializes a new instance of the <see cref="MessageContextIndex" /> class.</summary>
    /// <param name="typeProperties">The declared properties by type simple name.</param>
    private MessageContextIndex(Dictionary<string, Dictionary<string, string>> typeProperties)
    {
        _typeProperties = typeProperties;
    }

    /// <summary>Gets an empty context index for isolated syntax-only unit tests.</summary>
    public static MessageContextIndex Empty { get; } = new([]);

    /// <summary>Builds a property-only context index from parsed syntax roots when no full backend read is active.</summary>
    /// <param name="roots">The syntax roots to index.</param>
    /// <returns>The property-only context index.</returns>
    public static MessageContextIndex BuildPropertiesOnly(IEnumerable<SyntaxNode> roots)
    {
        var typeProperties = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var root in roots)
        {
            foreach (var declared in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                var typeName = declared.Identifier.ValueText;
                if (typeName.Length > 0)
                {
                    CollectTypeProperties(declared, typeName, typeProperties);
                }
            }
        }

        return new MessageContextIndex(typeProperties);
    }

    /// <summary>Builds the member-property index across all parsed backend files.</summary>
    /// <param name="trees">The parsed syntax trees keyed by file path.</param>
    /// <param name="summaries">The file summaries keyed by file path.</param>
    /// <param name="files">The ordered file list.</param>
    /// <param name="helpers">The called-method helper index.</param>
    /// <param name="qualified">The namespace-qualified kinds of this read.</param>
    /// <returns>The populated type-property index.</returns>
    public static MessageContextIndex Build(
        IReadOnlyDictionary<string, SyntaxTree> trees,
        IReadOnlyDictionary<string, SyntaxTreeCache.FileSummary> summaries,
        IReadOnlyList<string> files,
        Dictionary<string, List<CalledMethod>> helpers,
        QualifiedKinds qualified)
    {
        _ = helpers;
        _ = qualified;
        var typeProperties = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        foreach (var file in files)
        {
            if (!summaries.TryGetValue(file, out var summary) || !trees.ContainsKey(file))
            {
                continue;
            }

            foreach (var declared in summary.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                var typeName = declared.Identifier.ValueText;
                if (typeName.Length == 0)
                {
                    continue;
                }

                CollectTypeProperties(declared, typeName, typeProperties);
            }
        }

        return new MessageContextIndex(typeProperties);
    }

    /// <summary>Resolves the simple type name of property <paramref name="propertyName" /> on <paramref name="declaringTypeName" />, or null when unknown.</summary>
    /// <param name="declaringTypeName">The simple or generic declaring type name.</param>
    /// <param name="propertyName">The member name accessed on an instance of that type.</param>
    /// <returns>The simple property type (preserving generic arguments), or null.</returns>
    public string? PropertyTypeOf(string declaringTypeName, string propertyName)
    {
        var simple = DotnetNames.SimpleName(declaringTypeName.TrimEnd('?'));
        return _typeProperties.TryGetValue(simple, out var props)
            && props.TryGetValue(propertyName, out var propType)
                ? propType
                : null;
    }

    /// <summary>Extracts the first generic type argument simple name from a generic type text.</summary>
    /// <param name="type">The type text.</param>
    /// <returns>The simple name of the first type argument, or null.</returns>
    public static string? ExtractFirstGenericArgument(string type)
    {
        var open = type.IndexOf('<');
        var close = type.LastIndexOf('>');
        if (open < 0 || close <= open + 1)
        {
            return null;
        }

        var arg = type[(open + 1)..close].Split(',')[0].Trim().TrimEnd('?');
        return DotnetNames.SimpleName(arg);
    }

    /// <summary>Collects the primary-constructor parameters and declared properties of one type declaration.</summary>
    /// <param name="declared">The type declaration to inspect.</param>
    /// <param name="typeName">The simple type name.</param>
    /// <param name="typeProperties">The destination map of properties by type name.</param>
    private static void CollectTypeProperties(
        TypeDeclarationSyntax declared,
        string typeName,
        Dictionary<string, Dictionary<string, string>> typeProperties)
    {
        if (!typeProperties.TryGetValue(typeName, out var props))
        {
            props = new Dictionary<string, string>(StringComparer.Ordinal);
            typeProperties[typeName] = props;
        }

        if (declared.ParameterList is not null)
        {
            foreach (var parameter in declared.ParameterList.Parameters)
            {
                if (parameter.Type is not null && parameter.Identifier.ValueText.Length > 0)
                {
                    props.TryAdd(parameter.Identifier.ValueText, DotnetNames.SimpleTypeName(parameter.Type));
                }
            }
        }

        foreach (var property in declared.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (property.Identifier.ValueText.Length > 0)
            {
                props.TryAdd(property.Identifier.ValueText, DotnetNames.SimpleTypeName(property.Type));
            }
        }
    }
}
