using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Settings;

/// <summary>
///     Reads the options classes that bind keyed settings: every class carrying an
///     <c>implements</c> mark naming a <c>setting/</c> record, with its
///     <c>SectionName</c> constant value and its property names.
/// </summary>
/// <follows>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</follows>
static class OptionsClassReader
{
    /// <summary>Reads every marked options class under the .NET source roots.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>Every marked options class under the .NET source roots.</returns>
    public static IReadOnlyList<OptionsClass> Read(ConsumerConfig config)
    {
        var files = new List<string>();

        foreach (var root in SourceRoots.BackendRoots(config))
        {
            files.AddRange(SourceTree.Files(root, ".cs"));
        }

        var slots = new List<OptionsClass>[files.Count];

        Parallel.For(0, files.Count, index => slots[index] = ReadFile(config, files[index]));

        var found = new List<OptionsClass>();

        foreach (var slot in slots)
        {
            found.AddRange(slot);
        }

        SortFound(found);

        return found;
    }

    /// <summary>Reads every marked options class the model parsed, scanning its trees in parallel and skipping a tree whose text holds no setting mark spelling.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <returns>Every marked options class the parsed trees declare.</returns>
    public static IReadOnlyList<OptionsClass> Read(ProjectModel model)
    {
        if (model.SourceTrees.Count == 0)
        {
            return Read(model.Config);
        }

        var entries = new List<KeyValuePair<string, SyntaxTree>>(model.SourceTrees);
        var slots = new List<OptionsClass>[entries.Count];

        Parallel.For(
            0,
            entries.Count,
            index => slots[index] = ReadTreeOf(entries[index].Key, entries[index].Value));

        var found = new List<OptionsClass>();

        foreach (var slot in slots)
        {
            found.AddRange(slot);
        }

        SortFound(found);

        return found;
    }

    /// <summary>
    ///     Reads the marked options classes one source file declares. A mark names its setting in plain
    ///     text, so a file that holds no <c>setting</c> and no character escape that could spell it is
    ///     skipped without being parsed.
    /// </summary>
    /// <param name="config">The consumer configuration the parsed tree is shared with.</param>
    /// <param name="file">The source file path to read.</param>
    /// <returns>The marked options classes the file declares, or an empty list when it declares none.</returns>
    private static List<OptionsClass> ReadFile(ConsumerConfig config, string file)
    {
        var found = new List<OptionsClass>();

        if (SyntaxTreeCache.TryGetCached(config, file, out var cached) && cached is not null)
        {
            return ReadTreeOf(file, cached);
        }

        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return found;
        }

        if (!MayHoldSettingMark(text))
        {
            return found;
        }

        var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview), file);
        SyntaxTreeCache.Record(config, file, tree);
        ReadTree(file, tree, found);

        return found;
    }

    /// <summary>Reads the marked options classes one parsed tree declares into the found list.</summary>
    /// <param name="file">The source file path the tree was parsed from.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="found">The list that receives each marked options class.</param>
    private static void ReadTree(string file, SyntaxTree tree, List<OptionsClass> found)
    {
        var isModuleOptionsFile = file.Replace('\\', '/').Contains("/Options/", StringComparison.OrdinalIgnoreCase)
            && Path.GetFileName(file).EndsWith("Options.cs", StringComparison.Ordinal);

        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            if (node is not TypeDeclarationSyntax type)
            {
                continue;
            }

            var settings = MayCarrySettingMark(type)
                ? MarkReader.Read(type)
                    .Where(mark => mark.Verb == MarkVerb.Implements && mark.ProvesImplementation
                        && mark.RecordId.StartsWith("setting/", StringComparison.Ordinal)
                        && mark.RecordId.Length > "setting/".Length)
                    .Select(mark => mark.RecordId)
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .ToList()
                : [];

            var sectionName = SectionNameOf(type);
            if (settings.Count == 0 && !(isModuleOptionsFile && sectionName is { Length: > 0 }))
            {
                continue;
            }

            found.Add(new OptionsClass(
                type.Identifier.ValueText,
                file,
                tree.GetLineSpan(type.Identifier.Span).StartLinePosition.Line + 1,
                sectionName,
                PropertiesOf(type),
                settings));
        }
    }

    /// <summary>The <c>SectionName</c> constant value, or null when the class declares none.</summary>
    /// <param name="type">The options class declaration whose SectionName constant is read.</param>
    /// <returns>The constant value, or null when the class declares no SectionName constant.</returns>
    private static string? SectionNameOf(TypeDeclarationSyntax type)
    {
        foreach (var field in type.Members.OfType<FieldDeclarationSyntax>())
        {
            if (!field.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.ConstKeyword)))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                if (variable.Identifier.ValueText == "SectionName"
                    && variable.Initializer?.Value is LiteralExpressionSyntax literal
                    && literal.Token.Value is string value)
                {
                    return value;
                }
            }
        }

        return null;
    }

    /// <summary>The instance property names, in document order.</summary>
    /// <param name="type">The options class declaration whose properties are read.</param>
    /// <returns>The instance property names in document order.</returns>
    private static List<string> PropertiesOf(TypeDeclarationSyntax type) =>
        type.Members
            .OfType<PropertyDeclarationSyntax>()
            .Where(property => !property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
            .Select(property => property.Identifier.ValueText)
            .ToList();

    /// <summary>Reads the marked options classes one parsed tree declares, or none when its text holds no setting mark spelling.</summary>
    /// <param name="file">The source file path the tree was parsed from.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <returns>The marked options classes the tree declares, or an empty list when it declares none.</returns>
    private static List<OptionsClass> ReadTreeOf(string file, SyntaxTree tree)
    {
        var found = new List<OptionsClass>();

        if (MayHoldSettingMark(tree.GetText().ToString()))
        {
            ReadTree(file, tree, found);
        }

        return found;
    }

    /// <summary>Whether the text holds a setting mark spelling: the word <c>setting</c>, or a character escape that could spell it in a string literal.</summary>
    /// <param name="text">The file or tree text under test.</param>
    /// <returns>True when the text could hold a setting mark; otherwise false.</returns>
    private static bool MayHoldSettingMark(string text) =>
        text.Contains("setting", StringComparison.Ordinal)
        || text.Contains("SectionName", StringComparison.Ordinal)
        || text.Contains(@"\u", StringComparison.OrdinalIgnoreCase)
        || text.Contains(@"\x", StringComparison.Ordinal);

    /// <summary>Whether one type declaration could carry a setting mark: it lists an attribute, or its leading trivia spells a mark or an escape that decodes to one.</summary>
    /// <param name="type">The type declaration under test.</param>
    /// <returns>True when the declaration could carry a setting mark; otherwise false.</returns>
    private static bool MayCarrySettingMark(TypeDeclarationSyntax type)
    {
        if (type.AttributeLists.Count > 0)
        {
            return true;
        }

        foreach (var trivia in type.GetLeadingTrivia())
        {
            var text = trivia.ToString();

            if (text.Contains("setting", StringComparison.Ordinal)
                || text.Contains("implements", StringComparison.Ordinal)
                || text.Contains(@"\u", StringComparison.OrdinalIgnoreCase)
                || text.Contains(@"\x", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Orders the found options classes by file and line, as every read returns them.</summary>
    /// <param name="found">The found options classes to order in place.</param>
    private static void SortFound(List<OptionsClass> found) =>
        found.Sort((left, right) =>
        {
            var path = string.Compare(left.File, right.File, StringComparison.Ordinal);

            return path != 0 ? path : left.Line.CompareTo(right.Line);
        });
}
