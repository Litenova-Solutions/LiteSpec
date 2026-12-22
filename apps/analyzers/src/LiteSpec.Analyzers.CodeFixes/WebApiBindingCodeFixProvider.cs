using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Rename;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.CodeFixes;

/// <summary>
///     Fixes the WebApi binding reports: LS2057 binds the typed identifier a
///     raw Guid parameter stands for, LS2058 binds the verified value a
///     hand-read session or principal stands for, LS2059 returns the typed
///     result types the endpoint body already produces, and LS2060 declares
///     the query or route binding attribute a transport record omits, or
///     renames a Filter or Request query type to its QueryString name.
///     Fix All applies every reported binding fix in scope.
/// </summary>
/// <follows>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</follows>
/// <follows>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</follows>
/// <follows>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(WebApiBindingCodeFixProvider))]
[Shared]
public sealed class WebApiBindingCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS2057", "LS2058", "LS2059", "LS2060");

    /// <inheritdoc />
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        var title = await TitleAsync(context.Document, diagnostic, context.CancellationToken).ConfigureAwait(false);

        if (title is null)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                title,
                createChangedSolution: token => FixAsync(context.Document, diagnostic, token),
                equivalenceKey: "WebApiBinding"),
            diagnostic);
    }

    /// <summary>The title of the fix for one diagnostic, or null when no fix applies.</summary>
    /// <param name="document">The document holding the diagnostic.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>The action title, or null when the provider offers no fix.</returns>
    private static async Task<string?> TitleAsync(Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);

        if (root is null || model is null)
        {
            return null;
        }

        return diagnostic.Id switch
        {
            "LS2057" => GuidTitle(root, model, diagnostic),
            "LS2058" => SessionTitle(root, model, diagnostic),
            "LS2059" => ResultTitle(root, model, diagnostic),
            "LS2060" => BindingTitle(root, model, diagnostic),
            _ => null,
        };
    }

    /// <summary>Returns the solution with this diagnostic's binding fixed.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        return diagnostic.Id switch
        {
            "LS2057" => await FixGuidAsync(document, diagnostic, token).ConfigureAwait(false),
            "LS2058" => await FixSessionAsync(document, diagnostic, token).ConfigureAwait(false),
            "LS2059" => await FixResultAsync(document, diagnostic, token).ConfigureAwait(false),
            "LS2060" => await FixBindingAsync(document, diagnostic, token).ConfigureAwait(false),
            _ => document.Project.Solution,
        };
    }

    /// <summary>The LS2057 title: the typed identifier the parameter binds as, or null.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The title, or null when no typed identifier matches the parameter name.</returns>
    private static string? GuidTitle(SyntaxNode root, SemanticModel model, Diagnostic diagnostic)
    {
        var found = GuidTarget(root, model, diagnostic);
        return found is null ? null : "Bind typed identifier " + found.Value.Type.Name;
    }

    /// <summary>The LS2057 replacement: the parameter and the identifier type it binds as, or null.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The type syntax to replace and the typed identifier, or null.</returns>
    private static (TypeSyntax Snippet, INamedTypeSymbol Type)? GuidTarget(
        SyntaxNode root, SemanticModel model, Diagnostic diagnostic)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.FirstAncestorOrSelf<ParameterSyntax>() is not ParameterSyntax parameter
            || parameter.Type is null)
        {
            return null;
        }

        var snippet = parameter.Type is NullableTypeSyntax nullable
            ? nullable.ElementType
            : parameter.Type;
        var identifier = FindTypedIdentifier(model, parameter.Identifier.ValueText, ContainingNamespace(parameter));

        return identifier is null ? null : (snippet, identifier);
    }

    /// <summary>Returns the solution with the raw Guid parameter bound as its typed identifier.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixGuidAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);

        if (root is null || model is null || GuidTarget(root, model, diagnostic) is not { } target)
        {
            return document.Project.Solution;
        }

        var display = DisplayFor(target.Type, ContainingNamespace(target.Snippet));
        var replacement = SyntaxFactory.ParseTypeName(display)
            .WithLeadingTrivia(target.Snippet.GetLeadingTrivia())
            .WithTrailingTrivia(target.Snippet.GetTrailingTrivia());
        var changed = root.ReplaceNode(target.Snippet, replacement);

        return document.WithSyntaxRoot(changed).Project.Solution;
    }

    /// <summary>The typed identifier a parameter name stands for, or null when the compilation declares none.</summary>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="parameterName">The raw Guid parameter name under inspection.</param>
    /// <param name="contextNamespace">The namespace the parameter declares in, or null outside one.</param>
    /// <returns>The matching identifier type, preferring one in the parameter namespace.</returns>
    private static INamedTypeSymbol? FindTypedIdentifier(
        SemanticModel model, string parameterName, string? contextNamespace)
    {
        var pascal = Pascal(parameterName.TrimStart('_'));
        var candidates = new List<string> { pascal };
        if (!pascal.EndsWith("Id", StringComparison.Ordinal))
        {
            candidates.Add(pascal + "Id");
        }

        INamedTypeSymbol? fallback = null;
        foreach (var type in AllTypes(model.Compilation))
        {
            if (!candidates.Contains(type.Name, StringComparer.Ordinal))
            {
                continue;
            }

            if (contextNamespace is not null
                && string.Equals(type.ContainingNamespace?.ToDisplayString(), contextNamespace, StringComparison.Ordinal))
            {
                return type;
            }

            fallback ??= type;
        }

        return fallback;
    }

    /// <summary>The LS2058 title, or null when the read cannot bind as a parameter.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The title, or null when no fix applies.</returns>
    private static string? SessionTitle(SyntaxNode root, SemanticModel model, Diagnostic diagnostic) =>
        SessionPlan(root, model, diagnostic) is null ? null : "Bind as a parameter";

    /// <summary>Returns the solution with the hand-read value bound as a method parameter.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixSessionAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);

        if (root is null || model is null || text is null || SessionPlan(root, model, diagnostic) is not { } plan)
        {
            return document.Project.Solution;
        }

        var changes = new List<TextChange>
        {
            new TextChange(plan.ReadSpan, plan.Replacement),
            new TextChange(
                new TextSpan(plan.ParameterList.CloseParenToken.SpanStart, 0),
                plan.ParameterList.Parameters.Count == 0
                    ? plan.TypeDisplay + " " + plan.ParameterName
                    : ", " + plan.TypeDisplay + " " + plan.ParameterName),
        };

        return document.WithText(text.WithChanges(changes)).Project.Solution;
    }

    /// <summary>
    ///     The LS2058 plan: the read expression to replace, the text that replaces
    ///     it, and the parameter to add. Covers a TryGet invocation with an out
    ///     variable and a session or principal property read.
    /// </summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The plan, or null when the read shapes no parameter.</returns>
    private static SessionFix? SessionPlan(SyntaxNode root, SemanticModel model, Diagnostic diagnostic)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node.FirstAncestorOrSelf<InvocationExpressionSyntax>() is InvocationExpressionSyntax invocation)
        {
            return SessionPlanForInvocation(invocation, model);
        }

        if (node.FirstAncestorOrSelf<MemberAccessExpressionSyntax>() is MemberAccessExpressionSyntax access)
        {
            return SessionPlanForProperty(access, model);
        }

        return null;
    }

    /// <summary>The plan for a TryGet invocation: true answers the test, the out value becomes the parameter.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <returns>The plan, or null when the invocation declares no out variable.</returns>
    private static SessionFix? SessionPlanForInvocation(InvocationExpressionSyntax invocation, SemanticModel model)
    {
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is not DeclarationExpressionSyntax declaration
                || declaration.Designation is not SingleVariableDesignationSyntax designation)
            {
                continue;
            }

            var type = model.GetTypeInfo(declaration).Type;
            if (type is null || type.TypeKind == TypeKind.Error)
            {
                return null;
            }

            var method = MethodOf(invocation);
            var name = designation.Identifier.ValueText;
            if (method is null || HasParameter(method.Value.Parameters, name))
            {
                return null;
            }

            return new SessionFix(
                invocation.Span,
                "true",
                DisplayFor(type, ContainingNamespace(invocation)),
                name,
                method.Value.ParameterList);
        }

        return null;
    }

    /// <summary>The plan for a property read: the bound value stands in for the whole member access.</summary>
    /// <param name="access">The member access under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <returns>The plan, or null when the access resolves to no property.</returns>
    private static SessionFix? SessionPlanForProperty(MemberAccessExpressionSyntax access, SemanticModel model)
    {
        if (model.GetSymbolInfo(access).Symbol is not IPropertySymbol property)
        {
            return null;
        }

        var method = MethodOf(access);
        var name = Camel(property.Name);
        if (method is null || HasParameter(method.Value.Parameters, name))
        {
            return null;
        }

        return new SessionFix(
            access.Span,
            name,
            DisplayFor(property.Type, ContainingNamespace(access)),
            name,
            method.Value.ParameterList);
    }

    /// <summary>The LS2059 title, or null when the body yields no typed result.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The title, or null when no fix applies.</returns>
    private static string? ResultTitle(SyntaxNode root, SemanticModel model, Diagnostic diagnostic) =>
        ResultPlan(root, model, diagnostic) is null ? null : "Return typed results";

    /// <summary>Returns the solution with the endpoint returning its body result types.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixResultAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);

        if (root is null || model is null || text is null || ResultPlan(root, model, diagnostic) is not { } plan)
        {
            return document.Project.Solution;
        }

        return document.WithText(text.WithChanges(new TextChange(plan.Span, plan.Replacement))).Project.Solution;
    }

    /// <summary>The LS2059 plan: the untyped result span and the typed replacement text.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The plan, or null when a return yields no concrete type.</returns>
    private static ResultFix? ResultPlan(SyntaxNode root, SemanticModel model, Diagnostic diagnostic)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not MethodDeclarationSyntax method)
        {
            return null;
        }

        var inner = method.ReturnType;
        if (inner is GenericNameSyntax generic
            && generic.TypeArgumentList.Arguments.Count == 1
            && generic.Identifier.ValueText is "Task" or "ValueTask")
        {
            inner = generic.TypeArgumentList.Arguments[0];
        }

        var expressions = new List<ExpressionSyntax>();
        if (method.ExpressionBody is not null)
        {
            expressions.Add(method.ExpressionBody.Expression);
        }
        else
        {
            foreach (var statement in method.DescendantNodes().OfType<ReturnStatementSyntax>())
            {
                if (statement.Expression is not null)
                {
                    expressions.Add(statement.Expression);
                }
            }
        }

        if (expressions.Count == 0)
        {
            return null;
        }

        var displays = new List<string>();
        foreach (var expression in expressions)
        {
            var type = model.GetTypeInfo(expression).Type;
            if (type is null
                || type.TypeKind == TypeKind.Error
                || type.SpecialType == SpecialType.System_Void
                || type.Name.Equals("IResult", StringComparison.Ordinal))
            {
                return null;
            }

            var display = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (!displays.Contains(display, StringComparer.Ordinal))
            {
                displays.Add(display);
            }
        }

        var replacement = displays.Count == 1
            ? displays[0]
            : "global::Microsoft.AspNetCore.Http.Results<" + string.Join(", ", displays) + ">";
        return new ResultFix(inner.Span, replacement);
    }

    /// <summary>The LS2060 title, or null when the diagnostic shapes no binding fix.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The title, or null when no fix applies.</returns>
    private static string? BindingTitle(SyntaxNode root, SemanticModel model, Diagnostic diagnostic)
    {
        if (BindingPlanOf(root, model, diagnostic) is { } plan)
        {
            return plan.Title;
        }

        return RenamePlanOf(root, model, diagnostic) is { } rename
            ? "Rename to '" + rename.NewName + "'"
            : null;
    }

    /// <summary>Returns the solution with the binding attribute declared, set, or replaced.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixBindingAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);

        if (root is null || model is null || text is null)
        {
            return document.Project.Solution;
        }

        if (BindingPlanOf(root, model, diagnostic) is { } plan)
        {
            var changes = new List<TextChange>
            {
                new TextChange(plan.Span, plan.Replacement),
            };

            if (root is CompilationUnitSyntax unit && plan.UsingNamespace is { } usingNamespace && !HasUsing(unit, usingNamespace))
            {
                changes.Add(UsingChange(unit, text, usingNamespace));
            }

            return document.WithText(text.WithChanges(changes)).Project.Solution;
        }

        if (RenamePlanOf(root, model, diagnostic) is { } rename)
        {
            return await Renamer.RenameSymbolAsync(
                document.Project.Solution,
                rename.Symbol,
                new SymbolRenameOptions(),
                rename.NewName,
                token).ConfigureAwait(false);
        }

        return document.Project.Solution;
    }

    /// <summary>The attribute fix for one LS2060 property diagnostic, or null.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The plan, or null when the member sits in no QueryString or Route record.</returns>
    private static BindingFix? BindingPlanOf(SyntaxNode root, SemanticModel model, Diagnostic diagnostic)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        SyntaxNode? member = node.FirstAncestorOrSelf<PropertyDeclarationSyntax>()
            ?? (SyntaxNode?)node.FirstAncestorOrSelf<ParameterSyntax>();

        if (member is null || member.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not TypeDeclarationSyntax owner)
        {
            return null;
        }

        var ownerName = owner.Identifier.ValueText;
        var isQuery = ownerName.EndsWith("QueryString", StringComparison.Ordinal);
        var isRoute = ownerName.EndsWith("Route", StringComparison.Ordinal);
        if (!isQuery && !isRoute)
        {
            return null;
        }

        var camel = Camel(MemberName(member));
        string attribute;
        string title;
        if (isQuery)
        {
            attribute = "FromQuery(Name = \"" + camel + "\")";
            title = "Add [FromQuery(Name = \"" + camel + "\")]";
        }
        else
        {
            attribute = "FromRoute";
            title = "Add [FromRoute]";
        }

        var lists = member is PropertyDeclarationSyntax property
            ? property.AttributeLists
            : ((ParameterSyntax)member).AttributeLists;
        foreach (var existing in lists.SelectMany(list => list.Attributes))
        {
            var shortName = ShortAttributeName(existing);
            if (isQuery && shortName == "FromRoute")
            {
                return new BindingFix(
                    existing.Span, attribute,
                    "Replace [FromRoute] with [FromQuery(Name = \"" + camel + "\")]",
                    UsingNamespaceOf(model, "FromQueryAttribute"));
            }

            if (isRoute && shortName == "FromQuery")
            {
                return new BindingFix(
                    existing.Span, attribute,
                    "Replace [FromQuery] with [FromRoute]",
                    UsingNamespaceOf(model, "FromRouteAttribute"));
            }

            if (shortName == (isQuery ? "FromQuery" : "FromRoute"))
            {
                return new BindingFix(
                    existing.Span, attribute,
                    isQuery ? "Set [FromQuery(Name = \"" + camel + "\")]" : title,
                    UsingNamespaceOf(model, isQuery ? "FromQueryAttribute" : "FromRouteAttribute"));
            }
        }

        if (member is PropertyDeclarationSyntax)
        {
            var body = root.SyntaxTree.GetText().ToString();
            var lineStart = member.SpanStart;
            while (lineStart > 0 && body[lineStart - 1] != '\n')
            {
                lineStart--;
            }

            var indent = string.Empty;
            for (var position = lineStart; position < body.Length && (body[position] == ' ' || body[position] == '\t'); position++)
            {
                indent += body[position];
            }

            return new BindingFix(
                new TextSpan(member.SpanStart, 0),
                "[" + attribute + "]\n" + indent,
                title,
                UsingNamespaceOf(model, isQuery ? "FromQueryAttribute" : "FromRouteAttribute"));
        }

        return new BindingFix(
            new TextSpan(member.SpanStart, 0),
            "[" + attribute + "] ",
            title,
            isQuery ? UsingNamespaceOf(model, "FromQueryAttribute") : null);
    }

    /// <summary>The rename fix for a Filter or Request type reported as a query binding, or null.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The plan, or null when the diagnostic names no such type.</returns>
    private static RenameFix? RenamePlanOf(SyntaxNode root, SemanticModel model, Diagnostic diagnostic)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not TypeDeclarationSyntax declaration
            || model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol symbol)
        {
            return null;
        }

        string? newName = null;
        if (symbol.Name.EndsWith("Filter", StringComparison.Ordinal))
        {
            newName = symbol.Name.Substring(0, symbol.Name.Length - "Filter".Length) + "QueryString";
        }
        else if (symbol.Name.EndsWith("Request", StringComparison.Ordinal))
        {
            newName = symbol.Name.Substring(0, symbol.Name.Length - "Request".Length) + "QueryString";
        }

        return newName is null || newName == symbol.Name || newName == "QueryString"
            ? null
            : new RenameFix(symbol, newName);
    }

    /// <summary>Returns true when the method parameters already carry the name; otherwise false.</summary>
    /// <param name="parameters">The parameters under inspection.</param>
    /// <param name="name">The candidate parameter name.</param>
    /// <returns>True when a parameter carries the name; otherwise false.</returns>
    private static bool HasParameter(SeparatedSyntaxList<ParameterSyntax> parameters, string name)
    {
        foreach (var parameter in parameters)
        {
            if (parameter.Identifier.ValueText == name)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The method or local function holding a node, with its parameter list.</summary>
    /// <param name="node">The node under inspection.</param>
    /// <returns>The parameter list owner, or null outside a method.</returns>
    private static (SeparatedSyntaxList<ParameterSyntax> Parameters, ParameterListSyntax ParameterList)? MethodOf(SyntaxNode node)
    {
        if (node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is MethodDeclarationSyntax method)
        {
            return (method.ParameterList.Parameters, method.ParameterList);
        }

        if (node.FirstAncestorOrSelf<LocalFunctionStatementSyntax>() is LocalFunctionStatementSyntax local)
        {
            return (local.ParameterList.Parameters, local.ParameterList);
        }

        return null;
    }

    /// <summary>The short name of an attribute syntax, without qualification or the Attribute suffix.</summary>
    /// <param name="attribute">The attribute under inspection.</param>
    /// <returns>The short name, such as FromQuery.</returns>
    private static string ShortAttributeName(AttributeSyntax attribute)
    {
        var text = attribute.Name.ToString();
        var dot = text.LastIndexOf('.');
        if (dot >= 0)
        {
            text = text.Substring(dot + 1);
        }

        const string suffix = "Attribute";
        return text.EndsWith(suffix, StringComparison.Ordinal)
            ? text.Substring(0, text.Length - suffix.Length)
            : text;
    }

    /// <summary>The member name a binding attribute names: a property or parameter identifier.</summary>
    /// <param name="member">The property or parameter under inspection.</param>
    /// <returns>The member name.</returns>
    private static string MemberName(SyntaxNode member) =>
        member is PropertyDeclarationSyntax property
            ? property.Identifier.ValueText
            : ((ParameterSyntax)member).Identifier.ValueText;

    /// <summary>Returns true when the root already imports the namespace; otherwise false.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="namespaceName">The namespace display name under inspection.</param>
    /// <returns>True when a using directive imports it; otherwise false.</returns>
    private static bool HasUsing(CompilationUnitSyntax root, string namespaceName)
    {
        foreach (var usingDirective in root.Usings)
        {
            if (usingDirective.Name?.ToString() == namespaceName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The text change that imports a namespace after the last using, or at the file head.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="text">The document text under inspection.</param>
    /// <param name="namespaceName">The namespace to import.</param>
    /// <returns>The insert change.</returns>
    private static TextChange UsingChange(CompilationUnitSyntax root, SourceText text, string namespaceName)
    {
        if (root.Usings.Count > 0)
        {
            return new TextChange(
                new TextSpan(root.Usings[root.Usings.Count - 1].Span.End, 0),
                "\nusing " + namespaceName + ";");
        }

        return new TextChange(new TextSpan(0, 0), "using " + namespaceName + ";\n\n");
    }

    /// <summary>The namespace the compilation declares an attribute type in, or null.</summary>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="attributeTypeName">The attribute type name under inspection.</param>
    /// <returns>The namespace display name, or null when no such type exists.</returns>
    private static string? UsingNamespaceOf(SemanticModel model, string attributeTypeName)
    {
        foreach (var type in AllTypes(model.Compilation))
        {
            if (type.Name == attributeTypeName)
            {
                return type.ContainingNamespace?.ToDisplayString();
            }
        }

        return null;
    }

    /// <summary>Every named type in the compilation and its references, in namespace order.</summary>
    /// <param name="compilation">The compilation whose types the lookup reads.</param>
    /// <returns>The types.</returns>
    private static List<INamedTypeSymbol> AllTypes(Compilation compilation)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTypes(compilation.GlobalNamespace, types);
        return types;
    }

    /// <summary>Collects the types.</summary>
    /// <param name="space">The namespace that contains the types under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectTypes(INamespaceSymbol space, List<INamedTypeSymbol> types)
    {
        foreach (var member in space.GetTypeMembers())
        {
            CollectType(member, types);
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectTypes(child, types);
        }
    }

    /// <summary>Collects the type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectType(INamedTypeSymbol type, List<INamedTypeSymbol> types)
    {
        types.Add(type);
        foreach (var nested in type.GetTypeMembers())
        {
            CollectType(nested, types);
        }
    }

    /// <summary>The namespace display name a node declares in, or null at the global namespace.</summary>
    /// <param name="node">The node under inspection.</param>
    /// <returns>The namespace display name, or null.</returns>
    private static string? ContainingNamespace(SyntaxNode node) =>
        node.FirstAncestorOrSelf<BaseNamespaceDeclarationSyntax>()?.Name.ToString();

    /// <summary>A display name for a type: the plain name in its own namespace, otherwise fully qualified.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="contextNamespace">The namespace the new text declares in, or null.</param>
    /// <returns>The display name.</returns>
    private static string DisplayFor(ITypeSymbol type, string? contextNamespace)
    {
        type = type.WithNullableAnnotation(NullableAnnotation.None);

        if (type.SpecialType != SpecialType.None && type is INamedTypeSymbol)
        {
            return type.ToDisplayString();
        }

        if (type is INamedTypeSymbol named
            && contextNamespace is not null
            && string.Equals(named.ContainingNamespace?.ToDisplayString(), contextNamespace, StringComparison.Ordinal))
        {
            return named.TypeArguments.Length == 0
                ? named.Name
                : named.Name + "<" + string.Join(", ", named.TypeArguments.Select(argument => DisplayFor(argument, contextNamespace))) + ">";
        }

        return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    }

    /// <summary>PascalCase: the name with its first letter raised.</summary>
    /// <param name="name">The name under inspection.</param>
    /// <returns>The PascalCase name.</returns>
    private static string Pascal(string name) =>
        name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);

    /// <summary>camelCase: the name with its first letter lowered.</summary>
    /// <param name="name">The name under inspection.</param>
    /// <returns>The camelCase name.</returns>
    private static string Camel(string name) =>
        name.Length == 0 || name[0] < 'A' || name[0] > 'Z'
            ? name
            : (char)(name[0] + 32) + name.Substring(1);

    /// <summary>What binding a hand-read session value adds: the read span, its replacement, and the new parameter.</summary>
    private sealed class SessionFix
    {
        /// <summary>Initializes a new instance of the <see cref="SessionFix"/> class.</summary>
        /// <param name="readSpan">The span of the read expression.</param>
        /// <param name="replacement">The text that stands in for the read.</param>
        /// <param name="typeDisplay">The display name of the parameter type.</param>
        /// <param name="parameterName">The name of the new parameter.</param>
        /// <param name="parameterList">The parameter list the parameter joins.</param>
        public SessionFix(
            TextSpan readSpan, string replacement, string typeDisplay, string parameterName, ParameterListSyntax parameterList)
        {
            ReadSpan = readSpan;
            Replacement = replacement;
            TypeDisplay = typeDisplay;
            ParameterName = parameterName;
            ParameterList = parameterList;
        }

        /// <summary>Gets the span of the read expression.</summary>
        public TextSpan ReadSpan { get; }

        /// <summary>Gets the text that stands in for the read.</summary>
        public string Replacement { get; }

        /// <summary>Gets the display name of the parameter type.</summary>
        public string TypeDisplay { get; }

        /// <summary>Gets the name of the new parameter.</summary>
        public string ParameterName { get; }

        /// <summary>Gets the parameter list the parameter joins.</summary>
        public ParameterListSyntax ParameterList { get; }
    }

    /// <summary>What returning typed results replaces: the untyped span and its typed text.</summary>
    private sealed class ResultFix
    {
        /// <summary>Initializes a new instance of the <see cref="ResultFix"/> class.</summary>
        /// <param name="span">The span of the untyped result type.</param>
        /// <param name="replacement">The typed result type text.</param>
        public ResultFix(TextSpan span, string replacement)
        {
            Span = span;
            Replacement = replacement;
        }

        /// <summary>Gets the span of the untyped result type.</summary>
        public TextSpan Span { get; }

        /// <summary>Gets the typed result type text.</summary>
        public string Replacement { get; }
    }

    /// <summary>What one binding fix changes: the span, the new attribute text, the title, and the using it needs.</summary>
    private sealed class BindingFix
    {
        /// <summary>Initializes a new instance of the <see cref="BindingFix"/> class.</summary>
        /// <param name="span">The span the change replaces, or the insert point.</param>
        /// <param name="replacement">The attribute text.</param>
        /// <param name="title">The action title.</param>
        /// <param name="usingNamespace">The namespace to import, or null when none is needed.</param>
        public BindingFix(TextSpan span, string replacement, string title, string? usingNamespace)
        {
            Span = span;
            Replacement = replacement;
            Title = title;
            UsingNamespace = usingNamespace;
        }

        /// <summary>Gets the span the change replaces, or the insert point.</summary>
        public TextSpan Span { get; }

        /// <summary>Gets the attribute text.</summary>
        public string Replacement { get; }

        /// <summary>Gets the action title.</summary>
        public string Title { get; }

        /// <summary>Gets the namespace to import, or null when none is needed.</summary>
        public string? UsingNamespace { get; }
    }

    /// <summary>What renaming a query type changes: the symbol and its QueryString name.</summary>
    private sealed class RenameFix
    {
        /// <summary>Initializes a new instance of the <see cref="RenameFix"/> class.</summary>
        /// <param name="symbol">The type symbol to rename.</param>
        /// <param name="newName">The QueryString name.</param>
        public RenameFix(INamedTypeSymbol symbol, string newName)
        {
            Symbol = symbol;
            NewName = newName;
        }

        /// <summary>Gets the type symbol to rename.</summary>
        public INamedTypeSymbol Symbol { get; }

        /// <summary>Gets the QueryString name.</summary>
        public string NewName { get; }
    }

}
