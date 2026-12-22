using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2074: a command or query handler stays thin inside its configured statement, complexity, line and private-helper budgets.</summary>
/// <follows>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThinHandlerBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>The default maximum statements HandleAsync may hold.</summary>
    private const int DefaultMaxStatements = 35;

    /// <summary>The default maximum executable lines a handler class may hold.</summary>
    private const int DefaultMaxClassLines = 100;

    /// <summary>The default maximum cyclomatic complexity HandleAsync may hold.</summary>
    private const int DefaultMaxComplexity = 10;

    /// <summary>The default maximum private helper methods a handler class may hold.</summary>
    private const int DefaultMaxPrivateHelpers = 1;

    /// <summary>The extra statements one extra write grants an atomic command handler.</summary>
    private const int AtomicStatementGrant = 10;

    /// <summary>The most extra statements an atomic command handler may gain.</summary>
    private const int AtomicStatementCap = 20;

    /// <summary>The options key carrying the configured statement budget.</summary>
    private const string StatementsKey = "litespec.LS2074.max_statements";

    /// <summary>The options key carrying the configured class line budget.</summary>
    private const string ClassLinesKey = "litespec.LS2074.max_class_lines";

    /// <summary>The options key carrying the configured complexity budget.</summary>
    private const string ComplexityKey = "litespec.LS2074.max_complexity";

    /// <summary>The options key carrying the configured private helper budget.</summary>
    private const string PrivateHelpersKey = "litespec.LS2074.max_private_helpers";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2074);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the thin handler budget analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var options = context.Options;
        var cancellationToken = context.CancellationToken;
        var records = new Lazy<CompilationRecords?>(() => CompilationRecords.Load(options, cancellationToken));
        context.RegisterSymbolAction(c => Analyze(c, scope, records), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one handler type against its budgets.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="records">The consumer's records, loaded once per compilation on the first handler past its statement budget.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, Lazy<CompilationRecords?> records)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (!IsHandler(type) || IsGenerated(type))
        {
            return;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not TypeDeclarationSyntax declaration)
            {
                continue;
            }

            var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(declaration.SyntaxTree);
            var maxStatements = Budget(options, StatementsKey, DefaultMaxStatements);
            var maxLines = Budget(options, ClassLinesKey, DefaultMaxClassLines);
            var maxComplexity = Budget(options, ComplexityKey, DefaultMaxComplexity);
            var maxHelpers = Budget(options, PrivateHelpersKey, DefaultMaxPrivateHelpers);

            foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
            {
                if (!method.Identifier.Text.Equals("HandleAsync", StringComparison.Ordinal))
                {
                    continue;
                }

                var statements = CountStatements(method);
                var effective = statements > maxStatements
                    ? maxStatements + AtomicAllowance(type, records.Value)
                    : maxStatements;
                if (statements > effective)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2074, method.Identifier.GetLocation(), type.Name,
                        "HandleAsync declares " + statements + " statements, exceeding the maximum of " + effective));
                }

                var complexity = CountComplexity(method);
                if (complexity > maxComplexity)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2074, method.Identifier.GetLocation(), type.Name,
                        "HandleAsync has cyclomatic complexity " + complexity + ", exceeding the maximum of " + maxComplexity));
                }
            }

            var lines = CountExecutableLines(declaration);
            if (lines > maxLines)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2074, declaration.Identifier.GetLocation(), type.Name,
                    "the class declares " + lines + " executable lines, exceeding the maximum of " + maxLines));
            }

            var helpers = declaration.Members.OfType<MethodDeclarationSyntax>().Count(IsPrivateHelper);
            if (helpers > maxHelpers)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2074, declaration.Identifier.GetLocation(), type.Name,
                    "the class declares " + helpers + " private helpers, exceeding the maximum of " + maxHelpers));
            }
        }
    }

    /// <summary>Returns the configured budget for one options key, or the default when no valid value is configured.</summary>
    /// <param name="options">The analyzer config options carrying the budgets.</param>
    /// <param name="key">The options key to read.</param>
    /// <param name="fallback">The budget to use when the key carries no positive value.</param>
    /// <returns>The configured budget, or the fallback.</returns>
    private static int Budget(AnalyzerConfigOptions options, string key, int fallback)
    {
        if (options.TryGetValue(key, out var value) && int.TryParse(value.Trim(), out var parsed) && parsed > 0)
        {
            return parsed;
        }

        return fallback;
    }

    /// <summary>Counts the statements of one method body.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The statement count, counting an expression body as one statement.</returns>
    private static int CountStatements(MethodDeclarationSyntax method)
    {
        var body = method.Body;
        if (body is not null)
        {
            return body.Statements.SelectMany(statement => statement.DescendantNodesAndSelf()).OfType<StatementSyntax>().Count();
        }

        return method.ExpressionBody is null ? 0 : 1;
    }

    /// <summary>Counts cyclomatic complexity as one plus the decision points of one method.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>One plus the count of branches, loops, catches, conditional expressions, case labels, and logical operators.</returns>
    private static int CountComplexity(MethodDeclarationSyntax method)
    {
        var complexity = 1;
        foreach (var node in method.DescendantNodes())
        {
            switch (node)
            {
                case IfStatementSyntax:
                case ForStatementSyntax:
                case ForEachStatementSyntax:
                case WhileStatementSyntax:
                case DoStatementSyntax:
                case CatchClauseSyntax:
                case ConditionalExpressionSyntax:
                case CaseSwitchLabelSyntax:
                case CasePatternSwitchLabelSyntax:
                    complexity++;
                    break;
                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression):
                    complexity++;
                    break;
            }
        }

        return complexity;
    }

    /// <summary>Counts the non-blank lines of one type declaration.</summary>
    /// <param name="declaration">The type declaration under inspection.</param>
    /// <returns>The count of lines between the first and last line of the declaration that hold text.</returns>
    private static int CountExecutableLines(TypeDeclarationSyntax declaration)
    {
        var span = declaration.GetLocation().SourceSpan;
        var text = declaration.SyntaxTree.GetText();
        var lines = text.Lines;
        var count = 0;
        var startLine = lines.GetLineFromPosition(span.Start).LineNumber;
        var endLine = lines.GetLineFromPosition(span.End).LineNumber;
        for (var index = startLine; index <= endLine && index < lines.Count; index++)
        {
            if (lines[index].ToString().Trim().Length > 0)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Returns true when the method is a private helper the budget counts; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method declares the private modifier and is no accessor.</returns>
    private static bool IsPrivateHelper(MethodDeclarationSyntax method) =>
        method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PrivateKeyword));

    /// <summary>Returns the extra statement budget an atomic command handler gains for the aggregates its use case writes beyond the first, capped at twenty.</summary>
    /// <param name="handler">The handler type whose marks name its use case.</param>
    /// <param name="records">The consumer's records, or null when no project file is in reach.</param>
    /// <returns>Ten per extra write up to twenty, or 0 when the use case is no atomic command or no records resolve.</returns>
    private static int AtomicAllowance(INamedTypeSymbol handler, CompilationRecords? records)
    {
        if (records is null || !IsCommandHandler(handler))
        {
            return 0;
        }

        foreach (var reference in handler.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not MemberDeclarationSyntax member)
            {
                continue;
            }

            foreach (var mark in MarkReader.Read(member))
            {
                if (mark.Verb != MarkVerb.Implements
                    || !mark.ProvesImplementation
                    || !mark.RecordId.StartsWith(RecordTypes.UseCase + "/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (records.Index.ById(mark.RecordId) is IndexRecord page
                    && page.Type == RecordTypes.UseCase
                    && page.Tree.TryGetProperty(RecordFields.Consistency, out var consistency)
                    && consistency.Kind == JsonKind.Object
                    && consistency.TryGetProperty(RecordFields.Mode, out var mode)
                    && mode.GetString() == "atomic")
                {
                    var extra = page.Ids(RecordFields.Writes).Count - 1;
                    return extra <= 0 ? 0 : Math.Min(AtomicStatementCap, extra * AtomicStatementGrant);
                }
            }
        }

        return 0;
    }

    /// <summary>Returns true when the type is a command or query handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the name ends in CommandHandler or QueryHandler, or the type implements a handler contract.</returns>
    private static bool IsHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("QueryHandler", StringComparison.Ordinal))
        {
            return true;
        }

        return IsCommandHandler(type) || ImplementsQueryHandler(type);
    }

    /// <summary>Returns true when the type is a command handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the name ends in CommandHandler or the type implements the command handler contract.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "ICommandHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements the query handler contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when one implemented contract is named IQueryHandler.</returns>
    private static bool ImplementsQueryHandler(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IQueryHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is generated: its file ends in .generated.cs or it carries a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when any declaring file is a generated file or any declaring syntax carries GeneratedCode.</returns>
    private static bool IsGenerated(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty;
            if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (reference.GetSyntax() is TypeDeclarationSyntax declaration
                && declaration.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => SimpleName(attribute.Name).Equals("GeneratedCode", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the last identifier of a written name.</summary>
    /// <param name="name">The written name under inspection.</param>
    /// <returns>The last identifier text.</returns>
    private static string SimpleName(NameSyntax name) => name switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.Text,
        SimpleNameSyntax simple => simple.Identifier.Text,
        _ => name.ToString(),
    };
}
