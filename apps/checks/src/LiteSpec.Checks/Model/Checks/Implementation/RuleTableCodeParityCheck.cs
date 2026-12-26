using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The rule table code parity check: the rows a variant set builds in code match
///     the rows its rule-table record declares for that variant, in keys, roles,
///     effective dates and decimal values. A rule table whose rows name no variant
///     varies by nothing and holds no variant-set code to compare.
/// </summary>
/// <follows>litespec/core/rulebooks#keep-variant-sets-free-of-logic</follows>
internal static class RuleTableCodeParityCheck
{
    /// <summary>An ISO calendar date as text.</summary>
    private static readonly Regex IsoDate = new("^[0-9]{4}-[0-9]{2}-[0-9]{2}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Reports rule-table-code-drift.</summary>
    /// <param name="model">The loaded project model that holds every rule-table record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var tables = model.Records
            .Where(record => record.Type == RecordTypes.RuleTable && !record.Derived)
            .ToList();

        if (tables.Count == 0)
        {
            return;
        }

        var variantFiles = VariantFilesOf(model);

        if (variantFiles.Count == 0)
        {
            return;
        }

        foreach (var table in tables)
        {
            var rows = table.Objects(RecordFields.Rows)
                .Where(row => Str(row, RecordFields.Variant) is { Length: > 0 })
                .ToList();

            if (rows.Count == 0
                || !Identifiers.TrySplit(table.Id, out _, out var home, out _)
                || home is not { Length: > 0 })
            {
                continue;
            }

            var area = Naming.Pascal(home);
            var parts = new List<string>();
            var index = 0;

            foreach (var row in table.Objects(RecordFields.Rows))
            {
                var variant = Str(row, RecordFields.Variant);

                if (variant is { Length: > 0 }
                    && variantFiles.TryGetValue((area, Naming.Pascal(variant)), out var files)
                    && HasTypeDeclaration(files))
                {
                    CheckRow(row, index, variant, files, parts);
                }

                index++;
            }

            if (parts.Count == 0)
            {
                continue;
            }

            findings.Add(new Finding(
                "rule-table-code-drift",
                $"Rule table '{table.Id}' {string.Join("; ", parts)}.",
                table.File, table.Line, SubjectOf(table)));
        }
    }

    /// <summary>Returns true when one variant's files declare a type at all; otherwise false.</summary>
    /// <param name="files">The variant-set files of one variant, each with its parsed tree.</param>
    /// <returns>True when a file of the variant declares a type, so its rows have code to judge; otherwise false.</returns>
    private static bool HasTypeDeclaration(List<ReviewSources.ReviewSource> files) =>
        files.Any(source => source.Tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>().Any());

    /// <summary>Reports every declared value of one row that its variant-set code does not carry.</summary>
    /// <param name="row">The rule-table row under test.</param>
    /// <param name="index">The row index in its table.</param>
    /// <param name="variant">The variant the row writes.</param>
    /// <param name="files">The variant-set files of the variant, each with its parsed tree.</param>
    /// <param name="parts">The divergence fragments collected so far.</param>
    private static void CheckRow(
        JsonElement row,
        int index,
        string variant,
        List<ReviewSources.ReviewSource> files,
        List<string> parts)
    {
        var code = CodeValuesOf(files);
        var subject = Str(row, RecordFields.Key) is { Length: > 0 } key
            ? $"variant '{variant}' row '{key}'"
            : $"variant '{variant}' row {index}";

        if (Str(row, RecordFields.Key) is { Length: > 0 } rowKey && !code.Strings.Contains(rowKey))
        {
            parts.Add($"{subject} key '{rowKey}' has no matching code");
        }

        if (Str(row, RecordFields.Role) is { Length: > 0 } role && !code.Strings.Contains(role))
        {
            parts.Add($"{subject} role '{role}' has no matching code");
        }

        if (Str(row, RecordFields.EffectiveFrom) is { Length: > 0 } from
            && !code.Dates.Contains(from) && !code.Strings.Contains(from))
        {
            parts.Add($"{subject} effectiveFrom '{from}' has no matching code");
        }

        if (Str(row, RecordFields.EffectiveTo) is { Length: > 0 } to
            && !code.Dates.Contains(to) && !code.Strings.Contains(to))
        {
            parts.Add($"{subject} effectiveTo '{to}' has no matching code");
        }

        if (row.ValueKind == JsonValueKind.Object
            && row.TryGetProperty(RecordFields.Value, out var value))
        {
            if (value.ValueKind == JsonValueKind.Number
                && decimal.TryParse(value.GetRawText(), NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
                && !code.Decimals.Contains(number))
            {
                parts.Add($"{subject} value '{value.GetRawText()}' has no matching code");
            }
            else if (value.ValueKind == JsonValueKind.String
                && value.GetString() is { Length: > 0 } text
                && !code.Strings.Contains(text)
                && !(decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedText)
                    && code.Decimals.Contains(parsedText)))
            {
                parts.Add($"{subject} value '{text}' has no matching code");
            }
        }
    }

    /// <summary>Every variant-set file, by area and variant: the backend trees that sit in a variant set, with the files under the rulebooks root read and parsed directly.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees and the project configuration.</param>
    /// <returns>The variant-set files keyed by their area and variant names in PascalCase.</returns>
    private static Dictionary<(string Area, string Variant), List<ReviewSources.ReviewSource>> VariantFilesOf(ProjectModel model)
    {
        var files = new Dictionary<(string Area, string Variant), List<ReviewSources.ReviewSource>>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(ReviewSources.ReviewSource source)
        {
            if (VariantOf(source.File) is not { } key || !seen.Add(source.File))
            {
                return;
            }

            if (!files.TryGetValue(key, out var group))
            {
                group = [];
                files.Add(key, group);
            }

            group.Add(source);
        }

        foreach (var source in ReviewSources.Trees(model))
        {
            Add(source);
        }

        var rulebooks = SourceRoots.RulebookRoot(model.Config);

        if (rulebooks.Length > 0)
        {
            foreach (var file in Directory.EnumerateFiles(rulebooks, "*.cs", SearchOption.AllDirectories).OrderBy(file => file, StringComparer.Ordinal))
            {
                try
                {
                    var tree = CSharpSyntaxTree.ParseText(
                        SourceText.From(File.ReadAllText(file), Encoding.UTF8),
                        path: file);
                    Add(new ReviewSources.ReviewSource(file, tree));
                }
                catch (IOException)
                {
                    // A file removed while the check reads its root carries no rows to compare.
                }
            }
        }

        return files;
    }

    /// <summary>The area and variant a variant-set file belongs to, from its project folder under Rulebooks.</summary>
    /// <param name="file">The absolute file path under inspection.</param>
    /// <returns>The area and variant names in PascalCase, or null when the file sits in no variant-set project.</returns>
    private static (string Area, string Variant)? VariantOf(string file)
    {
        var segments = file.Replace('\\', '/').Split('/');

        for (var at = 0; at + 1 < segments.Length - 1; at++)
        {
            if (!segments[at].Equals("Rulebooks", StringComparison.Ordinal))
            {
                continue;
            }

            var project = segments[at + 1].Split('.');

            if (project.Length < 3)
            {
                return null;
            }

            return (Naming.Pascal(project[1]), Naming.Pascal(project[^1]));
        }

        return null;
    }

    /// <summary>The literal values the variant-set files carry: their strings, their dates and their decimals.</summary>
    /// <param name="files">The variant-set files of one variant.</param>
    /// <returns>The string literals, the ISO dates and the decimal values found in the files.</returns>
    private static CodeValues CodeValuesOf(List<ReviewSources.ReviewSource> files)
    {
        var values = new CodeValues();

        foreach (var source in files)
        {
            foreach (var node in source.Tree.GetRoot().DescendantNodes())
            {
                switch (node)
                {
                    case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression):
                        values.Strings.Add(literal.Token.ValueText);

                        if (IsoDate.IsMatch(literal.Token.ValueText))
                        {
                            values.Dates.Add(literal.Token.ValueText);
                        }

                        if (decimal.TryParse(literal.Token.ValueText, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
                        {
                            values.Decimals.Add(parsed);
                        }

                        break;
                    case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NumericLiteralExpression):
                        AddDecimalLiteral(literal, values);
                        break;
                    case ObjectCreationExpressionSyntax creation when creation.ArgumentList is not null:
                        AddConstructedDate(creation.Type, creation.ArgumentList.Arguments, values);
                        break;
                    case InvocationExpressionSyntax invocation:
                        AddConstructedDate(
                            invocation.Expression,
                            invocation.ArgumentList.Arguments,
                            values);
                        break;
                }
            }
        }

        return values;
    }

    /// <summary>Adds one numeric literal as a decimal value when it carries a decimal suffix.</summary>
    /// <param name="literal">The numeric literal under test.</param>
    /// <param name="values">The code values collected so far.</param>
    private static void AddDecimalLiteral(LiteralExpressionSyntax literal, CodeValues values)
    {
        if (literal.Token.Value is decimal number)
        {
            values.Decimals.Add(number);
            return;
        }

        var text = literal.Token.Text.Replace("_", string.Empty, StringComparison.Ordinal);

        if (text.EndsWith("m", StringComparison.OrdinalIgnoreCase)
            && decimal.TryParse(text[..^1], NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            values.Decimals.Add(parsed);
        }
    }

    /// <summary>Adds the date a DateOnly or DateTime construction with integer literals states.</summary>
    /// <param name="type">The constructed type syntax, or the invoked expression.</param>
    /// <param name="arguments">The construction arguments.</param>
    /// <param name="values">The code values collected so far.</param>
    private static void AddConstructedDate(
        ExpressionSyntax type,
        SeparatedSyntaxList<ArgumentSyntax> arguments,
        CodeValues values)
    {
        var name = type switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            _ => string.Empty,
        };

        if (name is not ("DateOnly" or "DateTime" or "DateTimeOffset") || arguments.Count < 3)
        {
            return;
        }

        var parts = new int[3];

        for (var at = 0; at < 3; at++)
        {
            if (arguments[at].Expression is not LiteralExpressionSyntax literal
                || !literal.IsKind(SyntaxKind.NumericLiteralExpression)
                || !int.TryParse(literal.Token.ValueText.Replace("_", string.Empty, StringComparison.Ordinal), NumberStyles.Integer, CultureInfo.InvariantCulture, out parts[at]))
            {
                return;
            }
        }

        values.Dates.Add(FormattableString.Invariant($"{parts[0]:D4}-{parts[1]:D2}-{parts[2]:D2}"));
    }

    /// <summary>The literal values one variant's files carry.</summary>
    private sealed class CodeValues
    {
        /// <summary>Gets the string literals the files carry.</summary>
        public HashSet<string> Strings { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the ISO dates the files carry, as text or as constructed dates.</summary>
        public HashSet<string> Dates { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the decimal values the files carry.</summary>
        public HashSet<decimal> Decimals { get; } = new();
    }
}
