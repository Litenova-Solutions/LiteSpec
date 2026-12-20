using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4009: a test or support type breaks the closed naming conventions for its role.</summary>
/// <follows>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestNamingConventionAnalyzer : LayerAnalyzer
{
    /// <summary>The closed suffixes a test class name may end with.</summary>
    private static readonly string[] TestRoleSuffixes =
    [
        "DomainTests",
        "TransitionsTests",
        "CalculationExamplesTests",
        "RuleTests",
        "ScenarioTests",
        "PipelineTests",
        "ReactionTests",
        "JobTests",
        "ProcessTests",
        "SeamContractTests",
        "HttpTests",
        "AdapterTests",
        "PlumbingTests",
        "ParityTests",
        "ConcurrencyTests",
        "WithheldTests",
        "FlowFeatureTests",
    ];

    /// <summary>The closed suffixes a support type name may end with.</summary>
    private static readonly string[] SupportRoleSuffixes =
    [
        "AssemblyFixture",
        "Fixture",
        "TemplateDatabase",
        "WebAppFactory",
        "Collection",
        "OutboxTestHarness",
        "Scenario",
        "Extensions",
        "PortStub",
        "Faults",
        "WorldBuilder",
        "TestData",
        "HttpDriver",
        "Loader",
        "Spec",
        "Case",
        "FlowSteps",
        "Gate",
    ];

    /// <summary>The vague words a test or support name may not carry as a standalone PascalCase word.</summary>
    private static readonly HashSet<string> BannedWords = new(StringComparer.Ordinal)
    {
        "Helpers",
        "Helper",
        "Utils",
        "Utility",
        "Common",
        "Shared",
        "Misc",
        "Other",
        "General",
        "Manager",
        "Stuff",
    };

    /// <summary>The numbered part fragment a name may not carry.</summary>
    private static readonly Regex PartFragment = new(@"Part\d+", RegexOptions.Compiled);

    /// <summary>The numbered batch fragment a name may not carry.</summary>
    private static readonly Regex BatchFragment = new(@"Batch\d+", RegexOptions.Compiled);

    /// <summary>The numbered slice fragment a name may not carry.</summary>
    private static readonly Regex SliceFragment = new(@"Slice\d+", RegexOptions.Compiled);

    /// <summary>The numbered wave fragment a name may not carry.</summary>
    private static readonly Regex WaveFragment = new(@"Wave\d+", RegexOptions.Compiled);

    /// <summary>The lettered entries fragment a name may not carry.</summary>
    private static readonly Regex EntriesFragment = new(@"Entries[A-Z](?=[A-Z]|$)", RegexOptions.Compiled);

    /// <summary>The numbered batch and entries fragments a name may not carry, in report order.</summary>
    private static readonly Regex[] BannedFragments =
        [PartFragment, BatchFragment, SliceFragment, WaveFragment, EntriesFragment];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4009);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the test naming convention analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSemanticModelAction(semantic => Analyze(semantic, scope));
    }

    /// <summary>Analyzes one syntax tree for test and support naming violations.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SemanticModelAnalysisContext context, FileScope scope)
    {
        var tree = context.SemanticModel.SyntaxTree;
        if (!scope.AppliesTo(tree))
        {
            return;
        }

        var path = tree.FilePath;
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        var fileName = Path.GetFileName(path);
        if (IsSkippedFileName(fileName)
            || IsGeneratedFileName(fileName)
            || HasAutoGeneratedHeader(tree, context.CancellationToken))
        {
            return;
        }

        var root = tree.GetRoot(context.CancellationToken);
        var candidates = TopLevelTypes(root)
            .Where(type => !HasGeneratedCodeAttribute(type))
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        var inSupport = IsInSupportFolder(path);
        foreach (var type in candidates)
        {
            var name = type.Identifier.ValueText;
            if (name.Length == 0)
            {
                continue;
            }

            var banned = BannedFragment(name);
            if (banned is not null)
            {
                Report(context, type, name, $"name contains banned fragment '{banned}'");
                continue;
            }

            if (IsTestType(type, context.SemanticModel, context.CancellationToken))
            {
                if (!EndsWithAny(name, TestRoleSuffixes))
                {
                    Report(context, type, name, "test type must end with a closed test role suffix");
                }

                continue;
            }

            if (name.EndsWith("FlowSteps", StringComparison.Ordinal))
            {
                // A FlowSteps type carries a support suffix in its Flows home, as
                // TestPlacementChecks reads it; outside that home it carries no
                // closed test suffix.
                var supportHome = inSupport || IsInFlowsHome(path);
                if (supportHome && !EndsWithAny(name, SupportRoleSuffixes))
                {
                    Report(context, type, name, "support type must end with a closed support suffix");
                }
                else if (!supportHome && !EndsWithAny(name, TestRoleSuffixes))
                {
                    Report(context, type, name, "test type must end with a closed test role suffix");
                }

                continue;
            }

            var isExemptInterface = type is InterfaceDeclarationSyntax && IsInterfaceStyleName(name);
            if (inSupport
                && IsSupportChecked(type)
                && !isExemptInterface
                && !EndsWithAny(name, SupportRoleSuffixes))
            {
                Report(context, type, name, "support type must end with a closed support suffix");
            }
        }

        var primaryCandidates = candidates.Where(type => !IsFileScoped(type)).ToList();
        ReportFileNameMismatch(context, fileName, primaryCandidates);
    }

    /// <summary>Reports the LS4009 diagnostic on the type name.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type declaration under inspection.</param>
    /// <param name="name">The declared type name under inspection.</param>
    /// <param name="reason">The convention the name breaks, stated for the diagnostic message.</param>
    private static void Report(SemanticModelAnalysisContext context, TypeDeclarationSyntax type, string name, string reason) =>
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS4009, type.Identifier.GetLocation(), name, reason));

    /// <summary>Reports a file whose name matches none of its top-level types, on the first top-level type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="fileName">The file name of the tree under inspection.</param>
    /// <param name="candidates">The top-level types the file holds.</param>
    private static void ReportFileNameMismatch(SemanticModelAnalysisContext context, string fileName, List<TypeDeclarationSyntax> candidates)
    {
        if (candidates.Count == 0)
        {
            return;
        }

        var stem = FileStem(fileName);
        if (stem is null)
        {
            return;
        }

        foreach (var type in candidates)
        {
            if (type.Identifier.ValueText.Equals(stem, StringComparison.Ordinal))
            {
                return;
            }
        }

        var first = candidates[0];
        Report(context, first, first.Identifier.ValueText, $"file name '{fileName}' does not match the primary type name");
    }

    /// <summary>Returns true when the file name holds no renamed type to check; otherwise false.</summary>
    /// <param name="fileName">The file name of the tree under inspection.</param>
    /// <returns>True when the file is a global usings, assembly info, module initializer, or program file; otherwise false.</returns>
    private static bool IsSkippedFileName(string fileName) =>
        fileName.Equals("GlobalUsings.cs", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("ModuleInitializer.cs", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("Program.cs", StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns true when the file name marks generated code; otherwise false.</summary>
    /// <param name="fileName">The file name of the tree under inspection.</param>
    /// <returns>True when the file name ends in a generated ending; otherwise false.</returns>
    private static bool IsGeneratedFileName(string fileName) =>
        fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
        || fileName.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
        || fileName.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase)
        || fileName.EndsWith(".designer.cs", StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns true when an auto-generated marker opens the file; otherwise false.</summary>
    /// <param name="tree">The syntax tree under inspection.</param>
    /// <param name="cancellationToken">The cancellation token the analysis host supplies.</param>
    /// <returns>True when one of the first two lines carries the marker; otherwise false.</returns>
    private static bool HasAutoGeneratedHeader(SyntaxTree tree, CancellationToken cancellationToken)
    {
        var text = tree.GetText(cancellationToken);
        for (var i = 0; i < text.Lines.Count && i < 2; i++)
        {
            if (text.Lines[i].ToString().Contains("<auto-generated", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns the file stem of a C# file name, or null when the name holds no C# file stem.
    ///     The stem ends at the first dot, as LS3003 reads it, so a dotted file such as
    ///     <c>OrderTests.Support.cs</c> takes the primary type <c>OrderTests</c>.
    /// </summary>
    /// <param name="fileName">The file name of the tree under inspection.</param>
    /// <returns>The stem before the first dot and without the .cs ending, or null when the file name is no C# file name.</returns>
    private static string? FileStem(string fileName)
    {
        if (!fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var dot = stem.IndexOf('.');
        if (dot >= 0)
        {
            stem = stem.Substring(0, dot);
        }

        return stem.Length == 0 ? null : stem;
    }

    /// <summary>Returns true when a path segment names the Support folder; otherwise false.</summary>
    /// <param name="path">The file path supplied for the check.</param>
    /// <returns>True when one folder segment is Support; otherwise false.</returns>
    private static bool IsInSupportFolder(string path)
    {
        foreach (var segment in path.Split('/', '\\'))
        {
            if (segment.Equals("Support", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a Flows folder segment holds the file; otherwise false.</summary>
    /// <param name="path">The file path supplied for the check.</param>
    /// <returns>True when a folder segment is Flows; otherwise false.</returns>
    private static bool IsInFlowsHome(string path)
    {
        var segments = path.Split('/', '\\');
        for (var index = 0; index < segments.Length - 1; index++)
        {
            if (segments[index].Equals("Flows", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Collects the top-level types of a syntax tree, file-scoped types included.</summary>
    /// <param name="root">The root node of the tree under inspection.</param>
    /// <returns>The top-level type declarations in source order.</returns>
    private static List<TypeDeclarationSyntax> TopLevelTypes(SyntaxNode root)
    {
        var types = new List<TypeDeclarationSyntax>();
        foreach (var node in root.DescendantNodes())
        {
            if (node is TypeDeclarationSyntax type && IsTopLevel(type))
            {
                types.Add(type);
            }
        }

        return types;
    }

    /// <summary>Returns true when the node is top level; otherwise false.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <returns>True when no type declaration holds the node; otherwise false.</returns>
    private static bool IsTopLevel(SyntaxNode node) =>
        node.Parent is CompilationUnitSyntax || node.Parent is BaseNamespaceDeclarationSyntax;

    /// <summary>Returns true when the declaration is file-scoped and stays with its owner; otherwise false.</summary>
    /// <param name="type">The type declaration under inspection.</param>
    /// <returns>True when the declaration carries the file modifier; otherwise false.</returns>
    private static bool IsFileScoped(TypeDeclarationSyntax type)
    {
        foreach (var modifier in type.Modifiers)
        {
            if (modifier.IsKind(SyntaxKind.FileKeyword))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the declaration carries a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="type">The type declaration under inspection.</param>
    /// <returns>True when an attribute list names GeneratedCode; otherwise false.</returns>
    private static bool HasGeneratedCodeAttribute(TypeDeclarationSyntax type)
    {
        foreach (var list in type.AttributeLists)
        {
            foreach (var attribute in list.Attributes)
            {
                if (StripAttributeSuffix(SimpleName(attribute.Name)).Equals("GeneratedCode", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declares at least one test method; otherwise false.</summary>
    /// <param name="type">The type declaration under inspection.</param>
    /// <param name="semanticModel">The semantic model of the type tree.</param>
    /// <param name="cancellationToken">The cancellation token the analysis host supplies.</param>
    /// <returns>True when a direct method carries a Fact, Theory, or Scenario attribute; otherwise false.</returns>
    private static bool IsTestType(TypeDeclarationSyntax type, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
        {
            if (IsTestMethod(method, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the method is a test method; otherwise false.</summary>
    /// <param name="method">The method declaration under inspection.</param>
    /// <param name="semanticModel">The semantic model of the method tree.</param>
    /// <param name="cancellationToken">The cancellation token the analysis host supplies.</param>
    /// <returns>True when the method carries a Fact, Theory, or Scenario attribute; otherwise false.</returns>
    private static bool IsTestMethod(MethodDeclarationSyntax method, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (semanticModel.GetDeclaredSymbol(method, cancellationToken) is IMethodSymbol symbol)
        {
            foreach (var attribute in symbol.GetAttributes())
            {
                if (attribute.AttributeClass is not null && IsTestAttributeName(attribute.AttributeClass.Name))
                {
                    return true;
                }
            }
        }

        foreach (var list in method.AttributeLists)
        {
            foreach (var attribute in list.Attributes)
            {
                if (IsTestAttributeName(SimpleName(attribute.Name)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the attribute name is a test attribute name; otherwise false.</summary>
    /// <param name="name">The attribute name under inspection.</param>
    /// <returns>True when the name, without its Attribute suffix, is Fact, Theory, or Scenario; otherwise false.</returns>
    private static bool IsTestAttributeName(string name) =>
        StripAttributeSuffix(name) is "Fact" or "Theory" or "Scenario";

    /// <summary>Returns the banned fragment the name carries, or null when it carries none.</summary>
    /// <param name="name">The declared type name under inspection.</param>
    /// <returns>The banned fragment text, or null when the name carries no banned fragment.</returns>
    private static string? BannedFragment(string name)
    {
        foreach (var fragment in BannedFragments)
        {
            var match = fragment.Match(name);
            if (match.Success)
            {
                return match.Value;
            }
        }

        if (name.Contains("CoreScenario", StringComparison.Ordinal))
        {
            return "CoreScenario";
        }

        if (name.Contains("TestBase", StringComparison.Ordinal))
        {
            return "TestBase";
        }

        var words = SplitWords(name);
        foreach (var word in words)
        {
            if (BannedWords.Contains(word))
            {
                return word;
            }
        }

        if (words.Count > 0)
        {
            var last = words[words.Count - 1];
            if (last is "Base" or "Temp" or "V2" or "Old")
            {
                return last;
            }
        }

        return null;
    }

    /// <summary>Splits an identifier into its PascalCase words.</summary>
    /// <param name="name">The declared type name under inspection.</param>
    /// <returns>The PascalCase words of the name, in source order.</returns>
    private static List<string> SplitWords(string name)
    {
        var words = new List<string>();
        var start = 0;
        for (var i = 1; i < name.Length; i++)
        {
            if (!char.IsUpper(name[i]))
            {
                continue;
            }

            var previous = name[i - 1];
            var boundary = char.IsLower(previous)
                || char.IsDigit(previous)
                || (char.IsUpper(previous) && i + 1 < name.Length && char.IsLower(name[i + 1]));
            if (boundary)
            {
                words.Add(name.Substring(start, i - start));
                start = i;
            }
        }

        if (name.Length > start)
        {
            words.Add(name.Substring(start));
        }

        return words;
    }

    /// <summary>Returns true when the name ends with one of the suffixes; otherwise false.</summary>
    /// <param name="name">The declared type name under inspection.</param>
    /// <param name="suffixes">The closed suffix set for the role.</param>
    /// <returns>True when the name ends with a suffix from the set; otherwise false.</returns>
    private static bool EndsWithAny(string name, string[] suffixes)
    {
        foreach (var suffix in suffixes)
        {
            if (name.EndsWith(suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the declaration kind takes a support role suffix; otherwise false.</summary>
    /// <param name="type">The type declaration under inspection.</param>
    /// <returns>True for a class, record, struct, or interface declaration; otherwise false.</returns>
    private static bool IsSupportChecked(TypeDeclarationSyntax type) =>
        type is ClassDeclarationSyntax or RecordDeclarationSyntax or StructDeclarationSyntax or InterfaceDeclarationSyntax;

    /// <summary>Returns true when the name opens with I and an uppercase letter; otherwise false.</summary>
    /// <param name="name">The declared type name under inspection.</param>
    /// <returns>True when the name carries the interface prefix shape; otherwise false.</returns>
    private static bool IsInterfaceStyleName(string name) =>
        name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]);

    /// <summary>Returns the rightmost identifier of a written name.</summary>
    /// <param name="name">The name syntax under inspection.</param>
    /// <returns>The rightmost identifier text, or an empty string when the name writes none.</returns>
    private static string SimpleName(NameSyntax name) => name switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleName(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleName(alias.Name),
        _ => string.Empty,
    };

    /// <summary>Returns the name without a trailing Attribute suffix.</summary>
    /// <param name="name">The attribute name under inspection.</param>
    /// <returns>The name with the Attribute suffix removed when it carries one; otherwise the name.</returns>
    private static string StripAttributeSuffix(string name) =>
        name.EndsWith("Attribute", StringComparison.Ordinal)
            ? name.Substring(0, name.Length - "Attribute".Length)
            : name;
}
