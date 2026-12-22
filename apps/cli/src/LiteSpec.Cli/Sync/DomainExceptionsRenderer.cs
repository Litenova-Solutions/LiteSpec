using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the refusal exceptions the records declare: one sealed exception
///     class per refusal an aggregate declares, cited by a rule or not, in the Domain folder of that
///     aggregate under its Exceptions subfolder. Each exception carries the rule mark of the rule
///     that cites it (or its refusal identifier when no rule does), the
///     refusal meaning on its constructors, and its refusal code as a direct override.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class DomainExceptionsRenderer
{
    /// <summary>One refusal exception a rule declares: its rule, its refusal code and meaning, its class name, its parameterized constructor values, and its optional client-safe message texts.</summary>
    /// <param name="RuleId">The identifier of the rule the exception implements.</param>
    /// <param name="Code">The refusal code the rule names.</param>
    /// <param name="Meaning">What the refusal says to the caller.</param>
    /// <param name="ClassName">The exception class name: the root and the refusal name with the DomainException suffix.</param>
    /// <param name="Parameters">The parameterized constructor values the refusal declares, in declaration order; empty renders no parameterized constructor.</param>
    /// <param name="Message">The optional client-safe message template the refusal declares, or null when it declares none.</param>
    /// <param name="MessageWhenAbsent">The optional client-safe sentence the refusal declares for absent optional values, or null when it declares none.</param>
    public sealed record DomainExceptionShell(
        string RuleId,
        string Code,
        string Meaning,
        string ClassName,
        IReadOnlyList<ExceptionParameter>? Parameters = null,
        string? Message = null,
        string? MessageWhenAbsent = null)
    {
        /// <summary>Gets the parameterized constructor values, empty when the exception declares none.</summary>
        public IReadOnlyList<ExceptionParameter> ParameterList => Parameters ?? [];

        /// <summary>Gets the client-safe sentence the exception carries: the absent-values sentence when declared, otherwise the client-safe message, or null when the refusal declares neither.</summary>
        public string? SentenceText => MessageWhenAbsent ?? Message;
    }

    /// <summary>One value a parameterized domain exception constructor takes: its parameter name as the refusal writes it, the C# type it renders as (suffixed with <c>?</c> when the refusal marks the value optional), whether the value is required, and what the value says.</summary>
    /// <param name="Name">The parameter name, a C# identifier the refusal meaning names as <c>{name}</c>.</param>
    /// <param name="CSharpType">The C# type the parameter renders as, such as string or Guid, or the nullable form such as string? or Guid? when the value is optional.</param>
    /// <param name="Meaning">What the value says, from the refusal.</param>
    /// <param name="Required">Whether the value is required; an optional value renders in the nullable form of its type.</param>
    public sealed record ExceptionParameter(string Name, string CSharpType, string Meaning, bool Required = true);

    /// <summary>
    ///     Renders one exception as C#: an internal sealed class deriving from the
    ///     kernel DomainException the Kernel.Domain using imports, marked with the rule it
    ///     implements, whose constructors pass the refusal meaning to the base and which
    ///     carries its refusal code as a direct override. A refusal declaring a client-safe
    ///     message also carries that sentence as a constant and a <c>Detail()</c> method that
    ///     formats the message with the invariant culture. When any declared value is required
    ///     the exception declares only the parameterized constructor, so no constructor ever
    ///     passes a raw <c>{name}</c> placeholder to the base; when every declared value is
    ///     optional a parameterless constructor carries the fallback sentence instead.
    /// </summary>
    /// <param name="shell">The exception to render.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(DomainExceptionShell shell, string @namespace)
    {
        var parameters = shell.ParameterList;
        var allOptional = parameters.Count > 0 && parameters.All(parameter => !parameter.Required || EffectiveTypeOf(parameter).EndsWith('?'));
        var anyRequired = parameters.Any(parameter => parameter.Required && !EffectiveTypeOf(parameter).EndsWith('?'));
        var sentence = shell.SentenceText is { Length: > 0 } sentenceText ? sentenceText : null;

        var detailExpression = sentence is null
            ? null
            : shell.Message is { Length: > 0 } message
                ? FormattedMessageOf(message, parameters, parameter => SyncNaming.SanitizeConstName(parameter.Name), invariant: true)
                : $"\"{SyncNaming.EscapeLiteral(sentence)}\"";
        var absentExpression = shell.MessageWhenAbsent is { Length: > 0 } whenAbsent
            ? FormattedMessageOf(whenAbsent, parameters, parameter => SyncNaming.SanitizeConstName(parameter.Name), invariant: true)
            : null;
        var absentReturn = absentExpression is null || (sentence is not null && absentExpression == $"\"{SyncNaming.EscapeLiteral(sentence)}\"")
            ? "Sentence"
            : absentExpression;
        var parameterizedBase = parameters.Count > 0
            ? FormattedMessageOf(shell.Meaning, parameters, parameter => SyncNaming.EscapeIdentifier(parameter.Name), invariant: false)
            : null;
        var fallbackBase = "\"" + SyncNaming.EscapeLiteral(FallbackTextOf(shell)) + "\"";
        var needsCulture = (parameterizedBase?.Contains("CultureInfo", StringComparison.Ordinal) ?? false)
            || (detailExpression?.Contains("CultureInfo", StringComparison.Ordinal) ?? false)
            || (absentExpression?.Contains("CultureInfo", StringComparison.Ordinal) ?? false);
        var parameterlessEmitted = parameters.Count == 0 || (allOptional && !anyRequired);
        var needsSystem = parameters.Any(parameter => BaseTypeOf(EffectiveTypeOf(parameter)) is "Guid" or "DateTimeOffset" or "DateOnly" or "TimeSpan" or "DateTime")
            || (detailExpression?.Contains("Convert.", StringComparison.Ordinal) ?? false)
            || (absentExpression?.Contains("Convert.", StringComparison.Ordinal) ?? false)
            || (parameterlessEmitted && parameters.Any(parameter => ParameterlessInitOf(EffectiveTypeOf(parameter))?.Contains("Array.", StringComparison.Ordinal) ?? false));

        var root = @namespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal) { root + ".Kernel.Domain" };

        if (needsSystem)
        {
            usings.Add("System");
        }

        if (needsCulture)
        {
            usings.Add("System.Globalization");
        }

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");

        lines.AddRange(SyncNaming.XmlDocLines(shell.Meaning, ""));
        lines.Add(SyncNaming.ImplementsLine(SyncNaming.EscapeXml(shell.RuleId)));
        var escapedCode = SyncNaming.EscapeXml(shell.Code);

        string BaseCall(string messageExpression) => $"        : base({messageExpression})";

        lines.Add($"internal sealed class {shell.ClassName} : DomainException");
        lines.Add("{");

        if (sentence is not null)
        {
            lines.Add("    /// <summary>The client-safe refusal sentence.</summary>");
            lines.Add($"    public const string Sentence = \"{SyncNaming.EscapeLiteral(sentence)}\";");
            lines.Add("");
        }

        lines.Add("    /// <summary>The refusal code this exception carries.</summary>");
        lines.Add($"    public override string Code => \"{SyncNaming.EscapeLiteral(shell.Code)}\";");

        if (parameters.Count == 0 || (allOptional && !anyRequired))
        {
            lines.Add("");
            lines.Add($"    /// <summary>Creates the rejection for {escapedCode}.</summary>");
            lines.Add($"    public {shell.ClassName}()");
            lines.Add(BaseCall(parameters.Count == 0 ? $"\"{SyncNaming.EscapeLiteral(shell.Meaning)}\"" : fallbackBase));
            lines.Add("    {");

            foreach (var parameter in parameters)
            {
                if (ParameterlessInitOf(EffectiveTypeOf(parameter)) is { } init)
                {
                    lines.Add($"        this.{SyncNaming.SanitizeConstName(parameter.Name)} = {init};");
                }
            }

            lines.Add("    }");
        }

        if (parameters.Count > 0)
        {
            lines.Add("");
            lines.Add($"    /// <summary>Creates the rejection for {escapedCode} from its declared values.</summary>");

            foreach (var parameter in parameters)
            {
                lines.Add($"    /// <param name=\"{SyncNaming.EscapeXml(parameter.Name)}\">{SyncNaming.EscapeXml(parameter.Meaning)}</param>");
            }

            var signature = string.Join(", ", parameters.Select(parameter => $"{EffectiveTypeOf(parameter)} {SyncNaming.EscapeIdentifier(parameter.Name)}"));
            lines.Add($"    public {shell.ClassName}({signature})");
            lines.Add(BaseCall(parameterizedBase!));
            lines.Add("    {");

            foreach (var parameter in parameters)
            {
                lines.Add($"        this.{SyncNaming.SanitizeConstName(parameter.Name)} = {SyncNaming.EscapeIdentifier(parameter.Name)};");
            }

            lines.Add("    }");
        }

        if (sentence is not null && detailExpression is not null)
        {
            lines.Add("");
            lines.Add("    /// <summary>The client-safe refusal detail.</summary>");
            lines.Add("    public string Detail()");
            lines.Add("    {");

            if (shell.MessageWhenAbsent is { Length: > 0 })
            {
                foreach (var parameter in parameters.Where(parameter => !parameter.Required || EffectiveTypeOf(parameter).EndsWith('?')))
                {
                    lines.Add($"        if ({SyncNaming.SanitizeConstName(parameter.Name)} is null)");
                    lines.Add("        {");
                    lines.Add($"            return {absentReturn};");
                    lines.Add("        }");
                }
            }

            lines.Add($"        return {detailExpression};");
            lines.Add("    }");
        }

        if (parameters.Count > 0)
        {
            foreach (var parameter in parameters)
            {
                lines.Add("");
                lines.AddRange(SyncNaming.XmlDocLines(parameter.Meaning.Length > 0 ? parameter.Meaning : parameter.Name, "    "));
                lines.Add($"    public {EffectiveTypeOf(parameter)} {SyncNaming.SanitizeConstName(parameter.Name)} {{ get; init; }}");
            }
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The C# type a parameter renders as: its declared type, with the nullable suffix when the refusal marks the value optional and the declared type is not nullable already.</summary>
    /// <param name="parameter">The declared parameter.</param>
    /// <returns>The rendered C# type text.</returns>
    private static string EffectiveTypeOf(ExceptionParameter parameter) =>
        !parameter.Required && !parameter.CSharpType.EndsWith('?') ? parameter.CSharpType + "?" : parameter.CSharpType;

    /// <summary>The fallback sentence a parameterless constructor of an all-optional refusal passes to the base: the absent-values sentence or the client-safe message when either is declared, otherwise the refusal meaning, with every declared <c>{name}</c> placeholder removed so no raw placeholder reaches the base.</summary>
    /// <param name="shell">The exception to render.</param>
    /// <returns>The fallback sentence text.</returns>
    private static string FallbackTextOf(DomainExceptionShell shell)
    {
        var text = shell.MessageWhenAbsent is { Length: > 0 } absent
            ? absent
            : shell.Message is { Length: > 0 } message
                ? message
                : shell.Meaning;
        var names = new HashSet<string>(shell.ParameterList.Select(parameter => parameter.Name), StringComparer.Ordinal);

        foreach (var name in names)
        {
            text = text.Replace("{" + name + "}", "", StringComparison.Ordinal);
        }

        while (text.Contains("  ", StringComparison.Ordinal))
        {
            text = text.Replace("  ", " ", StringComparison.Ordinal);
        }

        return text.Trim();
    }

    /// <summary>The type text without a trailing nullable suffix, such as Guid for Guid?.</summary>
    /// <param name="csharpType">The C# type text as rendered.</param>
    /// <returns>The type text without the nullable suffix.</returns>
    private static string BaseTypeOf(string csharpType) =>
        csharpType.EndsWith('?') ? csharpType[..^1] : csharpType;

    /// <summary>The initialization expression the parameterless constructor stores in one property: the empty value for a required string or byte array, the suppressed default for any other non-nullable reference type, and nothing when the type already defaults cleanly (a nullable type or a value type).</summary>
    /// <param name="csharpType">The C# type text of the property.</param>
    /// <returns>The initialization expression text, or null when no initialization is needed.</returns>
    private static string? ParameterlessInitOf(string csharpType)
    {
        if (csharpType.EndsWith('?'))
        {
            return null;
        }

        return csharpType switch
        {
            "string" => "string.Empty",
            "byte[]" => "Array.Empty<byte>()",
            "bool" or "byte" or "sbyte" or "short" or "ushort" or "int" or "uint" or "long" or "ulong" or "float" or "double" or "decimal" or "char" or "Guid" or "DateTime" or "DateTimeOffset" or "DateOnly" or "TimeSpan" => null,
            _ => "default!",
        };
    }

    /// <summary>A message template with each declared <c>{name}</c> placeholder replaced by the formatted accessor for its parameter and <c>{{</c> or <c>}}</c> escapes read as literal braces, as one escaped string concatenation.</summary>
    /// <param name="template">The message template naming each parameter as <c>{name}</c>.</param>
    /// <param name="parameters">The declared parameters, by name.</param>
    /// <param name="accessorOf">Reads the value expression of one parameter, a constructor parameter name or a property name.</param>
    /// <param name="invariant">True when non-text values format with <c>CultureInfo.InvariantCulture</c> as the client-safe detail does; false passes constructor values through, formatting only dates.</param>
    /// <returns>The C# message expression text.</returns>
    private static string FormattedMessageOf(string template, IReadOnlyList<ExceptionParameter> parameters, Func<ExceptionParameter, string> accessorOf, bool invariant)
    {
        var byName = parameters.ToDictionary(parameter => parameter.Name, StringComparer.Ordinal);
        var parts = new List<string>();
        var literal = new System.Text.StringBuilder();

        void FlushLiteral()
        {
            if (literal.Length > 0)
            {
                parts.Add($"\"{SyncNaming.EscapeLiteral(literal.ToString())}\"");
                literal.Clear();
            }
        }

        for (var at = 0; at < template.Length; at++)
        {
            if (template[at] == '{' && at + 1 < template.Length && template[at + 1] == '{')
            {
                literal.Append('{');
                at++;
                continue;
            }

            if (template[at] == '}' && at + 1 < template.Length && template[at + 1] == '}')
            {
                literal.Append('}');
                at++;
                continue;
            }

            if (template[at] == '{')
            {
                var end = template.IndexOf('}', at + 1);

                if (end > at + 1 && byName.TryGetValue(template.Substring(at + 1, end - at - 1), out var parameter))
                {
                    FlushLiteral();
                    parts.Add(FormattedValueOf(accessorOf(parameter), parameter, invariant));
                    at = end;
                    continue;
                }
            }

            literal.Append(template[at]);
        }

        FlushLiteral();

        return parts.Count == 0 ? "\"" + SyncNaming.EscapeLiteral(template) + "\"" : string.Join(" + ", parts);
    }

    /// <summary>The message expression fragment one value contributes: a date formatted as <c>yyyy-MM-dd</c> with the invariant culture in both modes, every other non-text value formatted with the invariant culture in the detail mode and passed through in the constructor mode, and a nullable value reading as empty text when absent so string concatenation never leaks a raw placeholder.</summary>
    /// <param name="accessor">The value expression text, a constructor parameter name or a property name.</param>
    /// <param name="parameter">The declared parameter the value belongs to.</param>
    /// <param name="invariant">True for the client-safe detail mode; false for the constructor base mode.</param>
    /// <returns>The C# expression text for the value in a concatenation.</returns>
    private static string FormattedValueOf(string accessor, ExceptionParameter parameter, bool invariant)
    {
        var renderedType = EffectiveTypeOf(parameter);
        var baseType = BaseTypeOf(renderedType);
        var nullable = renderedType.EndsWith('?');

        if (baseType == "DateOnly")
        {
            return nullable
                ? $"({accessor}?.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture) ?? \"\")"
                : $"{accessor}.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture)";
        }

        if (!invariant || baseType is "string" or "byte[]")
        {
            return accessor;
        }

        if (baseType == "DateTimeOffset")
        {
            return nullable
                ? $"({accessor} is {{ }} value ? value.ToString(\"O\", CultureInfo.InvariantCulture) : \"\")"
                : $"{accessor}.ToString(\"O\", CultureInfo.InvariantCulture)";
        }

        return nullable
            ? $"({accessor} is {{ }} value ? Convert.ToString(value, CultureInfo.InvariantCulture) : \"\")"
            : $"Convert.ToString({accessor}, CultureInfo.InvariantCulture) ?? \"\"";
    }

    /// <summary>The parameterized constructor values of one refusal: each declared parameter with the C# type its declared contract type resolves to (the refusal field type when the parameter declares only the default text type and a field states one, string otherwise) and the nullable form when the parameter is optional. A refusal declaring no parameters resolves no values.</summary>
    /// <param name="entry">The declared refusal entry.</param>
    /// <returns>The resolved parameters in declaration order.</returns>
    private static List<ExceptionParameter> ResolveParameters(RefusalEntry entry)
    {
        if (entry.Parameters.Count == 0)
        {
            return [];
        }

        var fieldTypes = FieldTypesOf(entry, out var optionalNames);
        var parameters = new List<ExceptionParameter>();

        foreach (var parameter in entry.Parameters)
        {
            if (!IsIdentifier(parameter.Name))
            {
                continue;
            }

            var declaredType = ContractTypeOf(parameter.Type.Length > 0 ? parameter.Type : "text");
            var type = declaredType == "string" && fieldTypes.TryGetValue(parameter.Name, out var fieldType) ? fieldType : declaredType;
            var required = parameter.Required && !optionalNames.Contains(parameter.Name);

            if (!required && !type.EndsWith('?'))
            {
                type += "?";
            }

            parameters.Add(new ExceptionParameter(parameter.Name, type, parameter.Meaning, required));
        }

        return parameters;
    }

    /// <summary>Whether the name reads as a C# identifier: a letter or underscore opening letters, digits or underscores.</summary>
    /// <param name="name">The parameter name.</param>
    /// <returns>True when the name reads as an identifier; otherwise false.</returns>
    private static bool IsIdentifier(string name)
    {
        if (name.Length == 0 || (name[0] != '_' && !char.IsLetter(name[0])))
        {
            return false;
        }

        for (var index = 1; index < name.Length; index++)
        {
            if (name[index] != '_' && !char.IsLetterOrDigit(name[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The typed refusal fields of one refusal entry as C# types by field name, and the names it marks optional, read from its refusal set file when that file is on disk; empty when no file states them. A field or parameter is optional when it states <c>optional: true</c> or <c>required: false</c>, or when its field type ends with <c>?</c>.</summary>
    /// <param name="entry">The declared refusal entry.</param>
    /// <param name="optionalNames">The field and parameter names the refusal entry marks optional.</param>
    /// <returns>The field C# type by field name.</returns>
    private static Dictionary<string, string> FieldTypesOf(RefusalEntry entry, out HashSet<string> optionalNames)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);
        optionalNames = new HashSet<string>(StringComparer.Ordinal);

        if (entry.File is not { Length: > 0 } file || !File.Exists(file))
        {
            return types;
        }

        JsonText root;

        try
        {
            root = YamlText.Parse(File.ReadAllText(file));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
        {
            return types;
        }

        if (root.Kind != JsonKind.Object
            || !root.TryGetProperty(RecordFields.Refusals, out var list)
            || list.Kind != JsonKind.Array)
        {
            return types;
        }

        foreach (var item in list.Items)
        {
            var id = item.TryGetProperty(RecordFields.Id, out var idNode) ? idNode.GetString() ?? "" : "";

            if (!Identifiers.TrySplit(id, out _, out var home, out var refusalName)
                || home is not { Length: > 0 }
                || refusalName.Length == 0
                || !string.Equals(home + "." + refusalName, entry.Code, StringComparison.Ordinal))
            {
                continue;
            }

            if (item.TryGetProperty(RecordFields.Fields, out var fields) && fields.Kind == JsonKind.Array)
            {
                foreach (var field in fields.Items)
                {
                    var fieldName = field.TryGetProperty(RecordFields.Name, out var nameNode) ? nameNode.GetString() ?? "" : "";
                    var fieldType = field.TryGetProperty(RecordFields.Type, out var typeNode) ? typeNode.GetString() ?? "" : "";
                    var nullableType = fieldType.EndsWith('?');

                    if (fieldName.Length > 0)
                    {
                        types.TryAdd(fieldName, ContractTypeOf(nullableType ? fieldType[..^1] : fieldType));

                        if (nullableType || IsOptional(field))
                        {
                            optionalNames.Add(fieldName);
                        }
                    }
                }
            }

            if (item.TryGetProperty(RecordFields.Parameters, out var declared) && declared.Kind == JsonKind.Array)
            {
                foreach (var declaredParameter in declared.Items)
                {
                    var parameterName = declaredParameter.TryGetProperty(RecordFields.Name, out var nameNode) ? nameNode.GetString() ?? "" : "";

                    if (parameterName.Length > 0 && IsOptional(declaredParameter))
                    {
                        optionalNames.Add(parameterName);
                    }
                }
            }
        }

        return types;
    }

    /// <summary>Whether one refusal field or parameter node marks its value optional: it states <c>optional: true</c> or <c>required: false</c>.</summary>
    /// <param name="node">The field or parameter node as written.</param>
    /// <returns>True when the node marks its value optional; otherwise false.</returns>
    private static bool IsOptional(JsonText node) =>
        (node.TryGetProperty(RecordFields.Optional, out var optional) && optional.Kind == JsonKind.True)
        || (node.TryGetProperty(RecordFields.Required, out var required) && required.Kind == JsonKind.False);

    /// <summary>The C# type of one refusal field contract type: one fixed type per scalar type, string for every other shape.</summary>
    /// <param name="contractType">The contract type as the refusal field writes it.</param>
    /// <returns>The C# type text.</returns>
    private static string ContractTypeOf(string contractType) => contractType switch
    {
        "integer" => "int",
        "decimal" => "decimal",
        "boolean" => "bool",
        "date" => "DateOnly",
        "date-time" => "DateTimeOffset",
        "duration" => "TimeSpan",
        "file" => "byte[]",
        _ => "string",
    };

    /// <summary>
    ///     The exception class name of a refusal: the singular aggregate root and the refusal
    ///     name joined in PascalCase with overlapping seam words deduplicated, plus the
    ///     DomainException suffix, such as BankStatementAlreadyImportedDomainException for
    ///     bank-statement with statement-already-imported and
    ///     IcpDeclarationRecordedDomainException for icp-declaration with icp-recorded.
    ///     A plural aggregate folder name passed as the root, such as loans, reads in the
    ///     singular, so the class never opens with the folder name.
    /// </summary>
    /// <param name="root">The aggregate root name, in either number.</param>
    /// <param name="refusalName">The refusal name after its module home.</param>
    /// <returns>The class name.</returns>
    public static string NameOf(string root, string refusalName)
    {
        var refusal = SyncNaming.ConstName(refusalName);
        var prefix = SyncNaming.ConstName(SingularKebab(root));

        return SyncNaming.JoinPascalNames(prefix, refusal) + "DomainException";
    }

    /// <summary>The singular kebab-case form of an aggregate name in either number: loans reads loan, people reads person, policies reads policy, and charts-of-accounts reads chart-of-accounts.</summary>
    /// <param name="name">The aggregate name as written, such as the plural folder loans.</param>
    /// <returns>The singular aggregate name in kebab case, or an empty string when it names none.</returns>
    private static string SingularKebab(string name)
    {
        var words = Naming.Kebab(name).Split('-', StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
        {
            return string.Empty;
        }

        var of = Array.IndexOf(words, "of");
        var at = of > 0 ? of - 1 : words.Length - 1;
        words[at] = SingularWord(words[at]);

        return string.Join("-", words);
    }

    /// <summary>The singular of one lowercase word, by the rules the folder names follow.</summary>
    /// <param name="word">The lowercase word.</param>
    /// <returns>The singular word.</returns>
    private static string SingularWord(string word)
    {
        if (word == "people")
        {
            return "person";
        }

        // A word that keeps one form in both numbers, such as the settings of a loan desk, stays.
        if (word is "settings" or "series" or "news")
        {
            return word;
        }

        if (word.Length > 3 && word.EndsWith("ies", StringComparison.Ordinal))
        {
            return word[..^3] + "y";
        }

        if (word.Length > 4
            && (word.EndsWith("sses", StringComparison.Ordinal)
                || word.EndsWith("shes", StringComparison.Ordinal)
                || word.EndsWith("ches", StringComparison.Ordinal)
                || word.EndsWith("xes", StringComparison.Ordinal)
                || word.EndsWith("zes", StringComparison.Ordinal)))
        {
            return word[..^2];
        }

        if (word.Length > 1 && word.EndsWith('s') && !word.EndsWith("ss", StringComparison.Ordinal))
        {
            return word[..^1];
        }

        return word;
    }

    /// <summary>Resolves the singular aggregate root name in kebab-case from declared aggregate records or the aggregate folder name.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="aggregateFolder">The aggregate folder name from the refusal set.</param>
    /// <returns>The singular aggregate root name in kebab-case.</returns>
    private static string AggregateRootKebab(ProjectModel model, string module, string aggregateFolder)
    {
        var fallback = SingularKebab(aggregateFolder);

        foreach (var record in model.Records)
        {
            if (record.Type != RecordTypes.Aggregate || record.Derived)
            {
                continue;
            }

            if (record.Module is { Length: > 0 } recordModule
                && !string.Equals(Naming.Kebab(recordModule), Naming.Kebab(module), StringComparison.Ordinal))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var kebab = Naming.Kebab(name);

            if (string.Equals(kebab, fallback, StringComparison.Ordinal)
                || string.Equals(Naming.Plural(kebab), Naming.Kebab(aggregateFolder), StringComparison.Ordinal))
            {
                return kebab;
            }
        }

        return fallback;
    }

    /// <summary>
    ///     Collects one shell file for each rule that names a refusal its aggregate declares,
    ///     and one shell for every remaining refusal an aggregate set declares, whether or not
    ///     a rule cites it: one shell per refusal code, in the declaring aggregate's Exceptions
    ///     folder under the module folder the target resolves. Rules naming no refusal or a
    ///     refusal no set records, and module-level refusals with no aggregate folder, write no
    ///     shell. A refusal no rule cites carries its refusal identifier as its mark instead of
    ///     a rule identifier.
    /// </summary>
    /// <param name="model">The built project model holding the rule records and the refusal sets.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files)
    {
        if (!model.RefusalSets.Any(entry => SyncPlan.MatchesModuleFilter(entry.Module)))
        {
            return;
        }

        var refusals = new Dictionary<string, RefusalEntry>(StringComparer.Ordinal);

        foreach (var entry in model.RefusalSets)
        {
            refusals.TryAdd(entry.Code, entry);
        }

        var seenCodes = new HashSet<string>(StringComparer.Ordinal);
        var candidates = new List<(string Module, string Plural, string Singular, string RefusalName, DomainExceptionShell Shell)>();

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Rule && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var code = RefusalCode.Of(record);

            if (code is null
                || !seenCodes.Add(code)
                || !refusals.TryGetValue(code, out var entry)
                || !SyncPlan.MatchesModuleFilter(entry.Module)
                || entry.Aggregate is not { Length: > 0 } aggregate)
            {
                continue;
            }

            var singular = AggregateRootKebab(model, entry.Module, aggregate);
            var refusalName = code.Contains('.', StringComparison.Ordinal)
                ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : code;

            candidates.Add((entry.Module, Naming.PluralPascal(singular), singular, refusalName, new DomainExceptionShell(
                record.Id,
                code,
                entry.Meaning,
                NameOf(singular, refusalName),
                ResolveParameters(entry),
                entry.Message,
                entry.MessageWhenAbsent)));
        }

        foreach (var entry in model.RefusalSets
            .Where(candidate => candidate.Aggregate is { Length: > 0 } && SyncPlan.MatchesModuleFilter(candidate.Module))
            .OrderBy(candidate => candidate.Code, StringComparer.Ordinal))
        {
            if (!seenCodes.Add(entry.Code))
            {
                continue;
            }

            var singular = AggregateRootKebab(model, entry.Module, entry.Aggregate!);
            var refusalName = entry.Code.Contains('.', StringComparison.Ordinal)
                ? entry.Code[(entry.Code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : entry.Code;

            candidates.Add((entry.Module, Naming.PluralPascal(singular), singular, refusalName, new DomainExceptionShell(
                "refusal/" + entry.Code,
                entry.Code,
                entry.Meaning,
                NameOf(singular, refusalName),
                ResolveParameters(entry),
                entry.Message,
                entry.MessageWhenAbsent)));
        }

        var shells = DisambiguateClassNameCollisions(candidates);

        foreach (var (module, plural, shell) in shells
            .OrderBy(candidate => candidate.Module, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Plural, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Shell.ClassName, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Shell.Code, StringComparer.Ordinal))
        {
            if (!SyncPlan.MatchesModuleFilter(module) || !SyncPlan.MatchesRecordFilter(shell.RuleId))
            {
                continue;
            }

            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var folder = Path.Combine(
                moduleFolder,
                "Domain",
                plural,
                "Exceptions");
            var generatedPath = Path.Combine(folder, $"{shell.ClassName}.generated.cs");

            if (FindHandWrittenConflict(folder, shell) is { } conflictPath)
            {
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    "domain-exceptions",
                    module,
                    shell.RuleId,
                    Path.GetRelativePath(model.Config.Root, generatedPath).Replace('\\', '/'),
                    "suppressed",
                    Path.GetRelativePath(model.Config.Root, conflictPath).Replace('\\', '/'),
                    "handwritten-exception",
                    $"A hand-written exception file declares '{shell.ClassName}' in the generated-only Exceptions folder; the generated exception is still emitted and the hand-written file must be removed."));
            }

            var @namespace = SyncNaming.ResolveModule(target.Namespace, module)
                + ".Domain." + plural + ".Exceptions";

            files.Add(new SyncPlan.SyncedFile(
                generatedPath,
                RenderDotnet(shell, @namespace)));
        }
    }

    /// <summary>
    ///     The first hand-written file under the aggregate Exceptions folder, at any depth,
    ///     that declares the exception class one refusal shell would generate. The Exceptions
    ///     folder is flat and generated-only, so any such hand-written declaration conflicts
    ///     with the canonical generated file: generation still emits the generated file and
    ///     the caller records the conflict through the sync audit sink, so litespec check
    ///     reports the hand-written file loudly instead of a generated shell silently
    ///     disappearing beside it.
    /// </summary>
    /// <param name="exceptionsFolder">The aggregate Exceptions folder the generated exception file would land in.</param>
    /// <param name="shell">The exception shell a generated file would declare.</param>
    /// <returns>The full path of the conflicting hand-written file, or null when none declares the class.</returns>
    private static string? FindHandWrittenConflict(string exceptionsFolder, DomainExceptionShell shell)
    {
        if (!Directory.Exists(exceptionsFolder))
        {
            return null;
        }

        try
        {
            foreach (var file in Directory.GetFiles(exceptionsFolder, "*.cs", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (var declaration in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is not TypeDeclarationSyntax
                        && string.Equals(declaration.Identifier.ValueText, shell.ClassName, StringComparison.Ordinal))
                    {
                        return file;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    /// <summary>
    ///     Resolves class-name collisions within the same module and aggregate folder when two distinct
    ///     refusal codes fold onto one class name through seam or head-word deduplication. Each
    ///     non-colliding shell keeps its canonical name untouched; inside a colliding group, the
    ///     canonical aggregate-matching (and rule-backed) refusal keeps the short class name while each
    ///     colliding sibling takes its unstripped aggregate-plus-refusal name (or a <c>Refusal</c>
    ///     disambiguator when its unstripped form also collides), ensuring every refusal lands in its
    ///     own deterministic file and <c>sync --check</c> converges cleanly.
    /// </summary>
    /// <param name="candidates">The collected refusal exception candidates before emission.</param>
    /// <returns>The resolved exception shells with unique class names per module and aggregate folder.</returns>
    private static List<(string Module, string Plural, DomainExceptionShell Shell)> DisambiguateClassNameCollisions(
        List<(string Module, string Plural, string Singular, string RefusalName, DomainExceptionShell Shell)> candidates)
    {
        var result = new List<(string Module, string Plural, DomainExceptionShell Shell)>(candidates.Count);

        foreach (var folderGroup in candidates.GroupBy(candidate => (candidate.Module, candidate.Plural)))
        {
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var byClassName = folderGroup
                .GroupBy(candidate => candidate.Shell.ClassName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var group in byClassName.Where(group => group.Count() == 1))
            {
                var single = group.First();
                usedNames.Add(single.Shell.ClassName);
                result.Add((single.Module, single.Plural, single.Shell));
            }

            foreach (var group in byClassName.Where(group => group.Count() > 1))
            {
                var ordered = group
                    .OrderBy(candidate => UsesHeadWordOnlyStrip(candidate.Singular, candidate.RefusalName) ? 1 : 0)
                    .ThenBy(candidate => candidate.Shell.RuleId.StartsWith("refusal/", StringComparison.Ordinal) ? 1 : 0)
                    .ThenBy(candidate => candidate.Shell.Code, StringComparer.Ordinal)
                    .ToList();

                var winner = ordered[0];
                usedNames.Add(winner.Shell.ClassName);
                result.Add((winner.Module, winner.Plural, winner.Shell));

                for (var index = 1; index < ordered.Count; index++)
                {
                    var sibling = ordered[index];
                    var prefix = SyncNaming.ConstName(SingularKebab(sibling.Singular));
                    var refusal = SyncNaming.ConstName(sibling.RefusalName);
                    var resolved = NextDistinctExceptionName(prefix + refusal, usedNames);
                    usedNames.Add(resolved);
                    result.Add((sibling.Module, sibling.Plural, sibling.Shell with { ClassName = resolved }));
                }
            }
        }

        return result;
    }

    /// <summary>Whether joining the singular aggregate name and refusal name relied on head-word-only stripping rather than a direct suffix-to-prefix seam overlap or no overlap.</summary>
    /// <param name="singular">The singular aggregate root name in kebab-case.</param>
    /// <param name="refusalName">The refusal name after its module home.</param>
    /// <returns>True when <see cref="SyncNaming.JoinPascalNames" /> stripped a shared leading word without a seam overlap; otherwise false.</returns>
    private static bool UsesHeadWordOnlyStrip(string singular, string refusalName)
    {
        var leftWords = SyncNaming.SplitPascalWords(SyncNaming.ConstName(SingularKebab(singular)));
        var rightWords = SyncNaming.SplitPascalWords(SyncNaming.ConstName(refusalName));

        if (leftWords.Count < 2 || rightWords.Count < 2)
        {
            return false;
        }

        var maxOverlap = Math.Min(leftWords.Count, rightWords.Count);

        for (var overlap = maxOverlap; overlap >= 1; overlap--)
        {
            var matched = true;

            for (var index = 0; index < overlap; index++)
            {
                if (!string.Equals(
                    leftWords[leftWords.Count - overlap + index],
                    rightWords[index],
                    StringComparison.OrdinalIgnoreCase))
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                return false;
            }
        }

        return string.Equals(leftWords[0], rightWords[0], StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Chooses the first unused exception class name ending in <c>DomainException</c> for a colliding refusal sibling.</summary>
    /// <param name="stem">The unstripped aggregate-plus-refusal PascalCase stem.</param>
    /// <param name="usedNames">Class names already claimed in the same Exceptions folder.</param>
    /// <returns>An unused exception class name ending in <c>DomainException</c>.</returns>
    private static string NextDistinctExceptionName(string stem, HashSet<string> usedNames)
    {
        var unstripped = stem + "DomainException";

        if (!usedNames.Contains(unstripped))
        {
            return unstripped;
        }

        var refusalQualified = stem + "RefusalDomainException";

        if (!usedNames.Contains(refusalQualified))
        {
            return refusalQualified;
        }

        for (var suffix = 2; ; suffix++)
        {
            var candidate = $"{stem}{suffix}DomainException";

            if (!usedNames.Contains(candidate))
            {
                return candidate;
            }
        }
    }

}

// The renderer and the sync plan part it implements share one file, one per sync kind.
#pragma warning disable SA1402
/// <summary>The domain exception shells part of the sync plan: the files the domain-exceptions target renders.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated domain exception shell files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectDomainExceptions(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        DomainExceptionsRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
