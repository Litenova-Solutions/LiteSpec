using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     The names and C# shapes every scaffold renderer shares: the use case, message,
///     result and definition names from the record id, and the C# type of each record field.
/// </summary>
/// <follows>litespec/core/backend-application#organize-application-by-use-case</follows>
static class ScaffoldNaming
{
    /// <summary>The entry point kinds scaffold treats as web: the HTTP-served browser and API surfaces.</summary>
    public static readonly IReadOnlySet<string> WebKinds =
        new HashSet<string>(StringComparer.Ordinal) { "api", "browser" };

    /// <summary>The use case stem, such as BorrowCopy for borrow-copy.</summary>
    /// <param name="useCaseName">The name part of the use case id.</param>
    /// <returns>The stem in PascalCase.</returns>
    public static string Stem(string useCaseName) => Naming.Pascal(Naming.UseCaseStem(useCaseName));

    /// <summary>The aggregate act scaffold expects on the aggregate root: the full use case stem, BorrowCopy for borrow-copy.</summary>
    /// <param name="useCaseName">The name part of the use case id.</param>
    /// <returns>The act name in PascalCase.</returns>
    public static string ActName(string useCaseName) => Naming.Pascal(Naming.UseCaseStem(useCaseName));

    /// <summary>The C# property name of a record field, such as CopyId for copyId.</summary>
    /// <param name="fieldName">The field name as written.</param>
    /// <returns>The property name in PascalCase.</returns>
    public static string PropertyName(string fieldName) => Naming.Pascal(fieldName);

    /// <summary>Formats a documentation implements mark line, with an optional facet suffix.</summary>
    /// <param name="recordId">The bare record identifier.</param>
    /// <param name="facet">The optional facet name without leading hash.</param>
    /// <returns>The formatted XML documentation implements tag.</returns>
    internal static string ImplementsLine(string recordId, string? facet = null) =>
        facet is { Length: > 0 }
            ? $"/// <implements>{recordId}#{facet}</implements>"
            : $"/// <implements>{recordId}</implements>";

    /// <summary>The singular of a list field name, so the row reads LoanRow for loans.</summary>
    /// <param name="fieldName">The field name as written.</param>
    /// <returns>The singular name in kebab case.</returns>
    public static string Singular(string fieldName) => Naming.Singular(fieldName);

    /// <summary>The C# type of an identity: the typed identifier for an aggregate or an actor, Guid otherwise.</summary>
    /// <param name="identifies">The identifies value the record states, or null.</param>
    /// <returns>The C# type name.</returns>
    public static string IdType(string? identifies)
    {
        if (identifies is not null)
        {
            var clean = Naming.StripFragment(identifies);

            if (clean.StartsWith("aggregate/", StringComparison.Ordinal) || clean.StartsWith("actor/", StringComparison.Ordinal))
            {
                var name = Naming.UseCaseStem(clean);

                if (name.Length > 0)
                {
                    return Naming.Pascal(name) + "Id";
                }
            }
        }

        return "Guid";
    }

    /// <summary>The C# type of a record contract type, such as Guid for id and string for text.</summary>
    /// <param name="recordType">The record field type.</param>
    /// <param name="required">Whether the field is required; an optional field is nullable.</param>
    /// <param name="itemType">The element type of a list field.</param>
    /// <returns>The C# type name.</returns>
    public static string FieldType(string recordType, bool required, string? itemType = null)
    {
        var body = recordType switch
        {
            "text" or "email" or "choice" => "string",
            "integer" => "int",
            "decimal" => "decimal",
            "money" => "Money",
            "boolean" => "bool",
            "date" => "DateOnly",
            "date-time" => "DateTimeOffset",
            "duration" => "TimeSpan",
            "id" => "Guid",
            "file" => "byte[]",
            "list" => $"IReadOnlyList<{itemType ?? "string"}>",
            _ => "string",
        };

        return required ? body : body + "?";
    }

    /// <summary>Escapes a value for a C# double-quoted string literal.</summary>
    /// <param name="text">The value text.</param>
    /// <returns>The escaped literal body.</returns>
    public static string Escape(string text)
    {
        var escaped = text
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);

        var built = new System.Text.StringBuilder(escaped.Length);

        foreach (var character in escaped)
        {
            if (char.IsControl(character))
            {
                built.Append("\\u");
                built.Append(((int)character).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                built.Append(character);
            }
        }

        return built.ToString();
    }
}
