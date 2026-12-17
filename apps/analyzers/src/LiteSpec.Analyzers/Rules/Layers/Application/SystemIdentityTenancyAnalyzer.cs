using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2071: a mediator dispatch under the tenantless system identity names a tenant for a message whose tenancy requires one.</summary>
/// <follows>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SystemIdentityTenancyAnalyzer : LayerAnalyzer
{
    /// <summary>How an identity or settings expression classifies.</summary>
    private enum IdentityKind
    {
        /// <summary>The expression resolves to no readable identity.</summary>
        Unknown,

        /// <summary>The expression is the tenantless system identity.</summary>
        TenantlessSystem,

        /// <summary>The expression carries a tenant.</summary>
        TenantAware,
    }

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2071);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the system identity tenancy analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var compilation = context.Compilation;
        var cancellationToken = compilation.GetTypeByMetadataName("System.Threading.CancellationToken");
        var scope = FileScope.For(compilation, context.Options, AppliesTo);
        var reach = TenancyReach.For(compilation, context.Options, context.CancellationToken);
        context.RegisterOperationAction(c => Analyze(c, scope, reach, compilation, cancellationToken), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="reach">The tenancy reach the message tenancy definitions and records declare.</param>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="cancellationToken">The cancellation token type, or null when the compilation provides none.</param>
    private static void Analyze(
        OperationAnalysisContext context,
        FileScope scope,
        TenancyReach reach,
        Compilation compilation,
        INamedTypeSymbol? cancellationToken)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        var filePath = context.Operation.Syntax.SyntaxTree.FilePath ?? string.Empty;
        if (CodeMap.IsPlatformFile(filePath, scope.AssemblyName))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!IsMediatorCall(method))
        {
            return;
        }

        var enclosing = InnermostType(context.ContainingSymbol);
        if (enclosing is null || ImplementsIdentityProvider(enclosing))
        {
            return;
        }

        var message = MessageTypeOf(invocation);
        if (message is null || reach.Resolve(message, enclosing) != TenancyReach.Requirement.Required)
        {
            return;
        }

        if (!PassesTenantlessSystem(invocation, compilation, cancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2071, MemberLocation(invocation), method.Name, message.Name));
    }
    /// <summary>Returns true when the call dispatches through a command or query mediator; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>True for SendAsync, TrySendAsync, or EvaluateAsync on ICommandMediator, and QueryAsync, TryQueryAsync, or StreamAsync on IQueryMediator; otherwise false.</returns>
    private static bool IsMediatorCall(IMethodSymbol method)
    {
        var containing = method.ContainingType;
        if (containing is null)
        {
            return false;
        }

        return (containing.Name.Equals("ICommandMediator", StringComparison.Ordinal)
                && (method.Name.Equals("SendAsync", StringComparison.Ordinal)
                    || method.Name.Equals("TrySendAsync", StringComparison.Ordinal)
                    || method.Name.Equals("EvaluateAsync", StringComparison.Ordinal)))
            || (containing.Name.Equals("IQueryMediator", StringComparison.Ordinal)
                && (method.Name.Equals("QueryAsync", StringComparison.Ordinal)
                    || method.Name.Equals("TryQueryAsync", StringComparison.Ordinal)
                    || method.Name.Equals("StreamAsync", StringComparison.Ordinal)));
    }

    /// <summary>Returns true when the type implements the execution identity provider contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type or a base type implements IExecutionIdentityProvider.</returns>
    private static bool ImplementsIdentityProvider(INamedTypeSymbol type)
    {
        if (type.Name.Equals("IExecutionIdentityProvider", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IExecutionIdentityProvider", StringComparison.Ordinal))
            {
                return true;
            }
        }

        for (INamedTypeSymbol? current = type.BaseType; current is not null; current = current.BaseType)
        {
            foreach (var contract in current.AllInterfaces)
            {
                if (contract.Name.Equals("IExecutionIdentityProvider", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the dispatched message type, or null when the invocation carries none readable.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The message type from the first type argument or the first argument value.</returns>
    private static INamedTypeSymbol? MessageTypeOf(IInvocationOperation invocation)
    {
        if (invocation.TargetMethod.TypeArguments.Length > 0
            && invocation.TargetMethod.TypeArguments[0] is INamedTypeSymbol fromType)
        {
            return fromType;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (!argument.IsImplicit && argument.Value.Type is INamedTypeSymbol fromArgument)
            {
                return fromArgument;
            }
        }

        return invocation.Arguments.Length > 0 && invocation.Arguments[0].Value.Type is INamedTypeSymbol first
            ? first
            : null;
    }

    /// <summary>Returns true when a settings argument passes the tenantless system identity and no settings argument carries a tenant; otherwise false.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="cancellationToken">The cancellation token type, or null when the compilation provides none.</param>
    /// <returns>True when every readable settings classification is the tenantless system identity.</returns>
    private static bool PassesTenantlessSystem(IInvocationOperation invocation, Compilation compilation, INamedTypeSymbol? cancellationToken)
    {
        var foundTenantless = false;
        var root = EnclosingMemberOf(invocation.Syntax);
        var model = ModelOf(compilation, invocation.Syntax.SyntaxTree);
        for (var index = 1; index < invocation.Arguments.Length; index++)
        {
            var argument = invocation.Arguments[index];
            if (IsCancellationToken(argument.Value.Type, cancellationToken) || IsMissingSettingsValue(argument.Value))
            {
                continue;
            }

            if (argument.Value.Syntax is not ExpressionSyntax expression)
            {
                continue;
            }

            var kind = Classify(expression, model, tree => ModelOf(compilation, tree), root, new HashSet<string>(StringComparer.Ordinal), 0);
            if (kind == IdentityKind.TenantAware)
            {
                return false;
            }

            if (kind == IdentityKind.TenantlessSystem)
            {
                foundTenantless = true;
            }
        }

        return foundTenantless;
    }

    /// <summary>Classifies an identity or mediation settings expression.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <param name="model">The semantic model for the expression tree, or null when it cannot resolve symbols.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null.</param>
    /// <param name="root">The enclosing member declaration whose locals the trace reads.</param>
    /// <param name="visited">The locals and helpers already traced on this path.</param>
    /// <param name="depth">How many helper hops the trace has taken.</param>
    /// <returns>The classification of the expression.</returns>
    private static IdentityKind Classify(
        ExpressionSyntax expression,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        SyntaxNode root,
        HashSet<string> visited,
        int depth)
    {
        var current = Unwrap(expression);
        switch (current)
        {
            case WithExpressionSyntax withExpression:
                if (HasTenantAssignment(withExpression.Initializer))
                {
                    return IdentityKind.TenantAware;
                }

                return Classify(withExpression.Expression, model, modelFor, root, visited, depth);
            case ConditionalExpressionSyntax conditional:
                return Combine(
                    Classify(conditional.WhenTrue, model, modelFor, root, visited, depth),
                    Classify(conditional.WhenFalse, model, modelFor, root, visited, depth));
            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.CoalesceExpression):
                return Combine(
                    Classify(binary.Left, model, modelFor, root, visited, depth),
                    Classify(binary.Right, model, modelFor, root, visited, depth));
            case InvocationExpressionSyntax invocation:
                return ClassifyInvocation(invocation, model, modelFor, root, visited, depth);
            case MemberAccessExpressionSyntax access:
                return ClassifyAccess(access, model, modelFor, root, visited, depth);
            case ObjectCreationExpressionSyntax creation:
                return ClassifyCreation(creation.Type, creation.ArgumentList?.Arguments, creation.Initializer, model, modelFor, root, visited, depth);
            case ImplicitObjectCreationExpressionSyntax implicitCreation:
                return ClassifyCreation(null, implicitCreation.ArgumentList?.Arguments, implicitCreation.Initializer, model, modelFor, root, visited, depth);
            case IdentifierNameSyntax identifier:
                return ClassifyIdentifier(identifier, model, modelFor, root, visited, depth);
            default:
                return IdentityKind.Unknown;
        }
    }

    /// <summary>Classifies a mediation call or identity factory invocation.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="model">The semantic model for the tree, or null when it cannot resolve symbols.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null.</param>
    /// <param name="root">The enclosing member declaration whose locals the trace reads.</param>
    /// <param name="visited">The locals and helpers already traced on this path.</param>
    /// <param name="depth">How many helper hops the trace has taken.</param>
    /// <returns>The classification of the invocation result.</returns>
    private static IdentityKind ClassifyInvocation(
        InvocationExpressionSyntax invocation,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        SyntaxNode root,
        HashSet<string> visited,
        int depth)
    {
        var name = InvocationName(invocation) ?? string.Empty;
        if (name.Equals("ForTenant", StringComparison.Ordinal)
            || name.EndsWith("InTenant", StringComparison.Ordinal))
        {
            return FirstArgumentIsNull(invocation) ? IdentityKind.TenantlessSystem : IdentityKind.TenantAware;
        }

        if (name.Equals("AsSystem", StringComparison.Ordinal))
        {
            return IdentityKind.TenantlessSystem;
        }

        var combined = IdentityKind.Unknown;
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            combined = Combine(combined, Classify(argument.Expression, model, modelFor, root, visited, depth));
        }

        if (depth < 3 && model?.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
            && IsIdentityOrSettingsType(method.ReturnType)
            && method.DeclaringSyntaxReferences.Length > 0)
        {
            var key = "helper:" + method.ToDisplayString() + "@" + method.Locations[0].SourceSpan.Start;
            if (visited.Add(key))
            {
                var helper = method.DeclaringSyntaxReferences[0].GetSyntax();
                var helperKind = ClassifyReturns(helper, modelFor(helper.SyntaxTree), modelFor, visited, depth + 1);
                combined = Combine(combined, helperKind);
            }
        }

        return combined;
    }

    /// <summary>Classifies the values a helper method or property returns.</summary>
    /// <param name="declaration">The helper declaration under inspection.</param>
    /// <param name="model">The semantic model for the declaration tree, or null.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null.</param>
    /// <param name="visited">The locals and helpers already traced on this path.</param>
    /// <param name="depth">How many helper hops the trace has taken.</param>
    /// <returns>The combined classification of every returned value.</returns>
    private static IdentityKind ClassifyReturns(
        SyntaxNode declaration,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        HashSet<string> visited,
        int depth)
    {
        var combined = IdentityKind.Unknown;
        if (declaration is MethodDeclarationSyntax method && method.ExpressionBody is not null)
        {
            return Classify(method.ExpressionBody.Expression, model, modelFor, declaration, visited, depth);
        }

        if (declaration is PropertyDeclarationSyntax property && property.ExpressionBody is not null)
        {
            return Classify(property.ExpressionBody.Expression, model, modelFor, declaration, visited, depth);
        }

        foreach (var node in declaration.DescendantNodes())
        {
            if (node is ReturnStatementSyntax { Expression: ExpressionSyntax returned })
            {
                combined = Combine(combined, Classify(returned, model, modelFor, declaration, visited, depth));
                if (combined == IdentityKind.TenantAware)
                {
                    return combined;
                }
            }
        }

        return combined;
    }

    /// <summary>Classifies a member access expression.</summary>
    /// <param name="access">The member access under inspection.</param>
    /// <param name="model">The semantic model for the tree, or null when it cannot resolve symbols.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null.</param>
    /// <param name="root">The enclosing member declaration whose locals the trace reads.</param>
    /// <param name="visited">The locals and helpers already traced on this path.</param>
    /// <param name="depth">How many helper hops the trace has taken.</param>
    /// <returns>The classification of the accessed member.</returns>
    private static IdentityKind ClassifyAccess(
        MemberAccessExpressionSyntax access,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        SyntaxNode root,
        HashSet<string> visited,
        int depth)
    {
        var name = access.Name.Identifier.ValueText;
        var symbol = model?.GetSymbolInfo(access).Symbol;
        if (symbol is IPropertySymbol property)
        {
            if (property.Name.Equals("System", StringComparison.Ordinal)
                && property.IsStatic
                && IsIdentityOrSettingsType(property.ContainingType))
            {
                return IdentityKind.TenantlessSystem;
            }

            if (property.Name.Equals("Identity", StringComparison.Ordinal) && !property.IsStatic)
            {
                return ClassifyReceiver(access.Expression, model, modelFor, root, visited, depth);
            }

            if (depth < 3
                && IsIdentityOrSettingsType(property.Type)
                && property.DeclaringSyntaxReferences.Length > 0)
            {
                var key = "helper:" + property.ToDisplayString() + "@" + property.Locations[0].SourceSpan.Start;
                if (visited.Add(key))
                {
                    var helper = property.DeclaringSyntaxReferences[0].GetSyntax();
                    return ClassifyReturns(helper, modelFor(helper.SyntaxTree), modelFor, visited, depth + 1);
                }
            }

            return IdentityKind.Unknown;
        }

        if (name.Equals("System", StringComparison.Ordinal) && ReceiverNamesIdentityOrSettings(access.Expression))
        {
            return IdentityKind.TenantlessSystem;
        }

        if (name.Equals("Identity", StringComparison.Ordinal))
        {
            return ClassifyReceiver(access.Expression, model, modelFor, root, visited, depth);
        }

        return IdentityKind.Unknown;
    }

    /// <summary>Classifies the identity a settings receiver carries by tracing what the receiver is assigned.</summary>
    /// <param name="receiver">The receiver expression under inspection.</param>
    /// <param name="model">The semantic model for the tree, or null when it cannot resolve symbols.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null.</param>
    /// <param name="root">The enclosing member declaration whose locals the trace reads.</param>
    /// <param name="visited">The locals and helpers already traced on this path.</param>
    /// <param name="depth">How many helper hops the trace has taken.</param>
    /// <returns>The classification of the receiver value.</returns>
    private static IdentityKind ClassifyReceiver(
        ExpressionSyntax receiver,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        SyntaxNode root,
        HashSet<string> visited,
        int depth) =>
        Classify(receiver, model, modelFor, root, visited, depth);

    /// <summary>Classifies an object creation from its constructor arguments and initializer assignments.</summary>
    /// <param name="createdType">The created type syntax, or null for an implicit creation.</param>
    /// <param name="arguments">The constructor arguments, or null.</param>
    /// <param name="initializer">The object initializer, or null.</param>
    /// <param name="model">The semantic model for the tree, or null when it cannot resolve symbols.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null.</param>
    /// <param name="root">The enclosing member declaration whose locals the trace reads.</param>
    /// <param name="visited">The locals and helpers already traced on this path.</param>
    /// <param name="depth">How many helper hops the trace has taken.</param>
    /// <returns>The classification of the created value.</returns>
    private static IdentityKind ClassifyCreation(
        TypeSyntax? createdType,
        SeparatedSyntaxList<ArgumentSyntax>? arguments,
        InitializerExpressionSyntax? initializer,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        SyntaxNode root,
        HashSet<string> visited,
        int depth)
    {
        _ = createdType;
        var combined = IdentityKind.Unknown;
        if (arguments is not null)
        {
            foreach (var argument in arguments.Value)
            {
                combined = Combine(combined, Classify(argument.Expression, model, modelFor, root, visited, depth));
            }
        }

        if (initializer is not null && HasTenantAssignment(initializer))
        {
            return IdentityKind.TenantAware;
        }

        if (initializer is not null)
        {
            foreach (var part in initializer.Expressions)
            {
                if (part is AssignmentExpressionSyntax assignment)
                {
                    combined = Combine(combined, Classify(assignment.Right, model, modelFor, root, visited, depth));
                }
            }
        }

        return combined;
    }

    /// <summary>Classifies an identifier by tracing the values assigned to the local, field, or property it names.</summary>
    /// <param name="identifier">The identifier under inspection.</param>
    /// <param name="model">The semantic model for the tree, or null when it cannot resolve symbols.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null.</param>
    /// <param name="root">The enclosing member declaration whose locals the trace reads.</param>
    /// <param name="visited">The locals and helpers already traced on this path.</param>
    /// <param name="depth">How many helper hops the trace has taken.</param>
    /// <returns>The classification of the traced values.</returns>
    private static IdentityKind ClassifyIdentifier(
        IdentifierNameSyntax identifier,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        SyntaxNode root,
        HashSet<string> visited,
        int depth)
    {
        var name = identifier.Identifier.ValueText;
        var combined = IdentityKind.Unknown;
        foreach (var assigned in AssignedExpressions(name, root))
        {
            var key = "local:" + name + "@" + assigned.Span.Start;
            if (!visited.Add(key))
            {
                continue;
            }

            combined = Combine(combined, Classify(assigned, model, modelFor, root, visited, depth));
            if (combined == IdentityKind.TenantAware)
            {
                return combined;
            }
        }

        if (combined != IdentityKind.Unknown)
        {
            return combined;
        }

        var symbol = model?.GetSymbolInfo(identifier).Symbol;
        if (symbol is IParameterSymbol)
        {
            return IdentityKind.Unknown;
        }

        if (symbol is not null && depth < 3)
        {
            foreach (var reference in symbol.DeclaringSyntaxReferences)
            {
                var declaration = reference.GetSyntax();
                var declarationModel = modelFor(declaration.SyntaxTree);
                combined = Combine(combined, ClassifyDeclaredValue(symbol, declaration, declarationModel, modelFor, visited, depth + 1));
                if (combined == IdentityKind.TenantAware)
                {
                    return combined;
                }
            }
        }

        return combined;
    }

    /// <summary>Classifies the value a field or property declaration states for its symbol.</summary>
    /// <param name="symbol">The traced symbol.</param>
    /// <param name="declaration">The declaring syntax under inspection.</param>
    /// <param name="model">The semantic model for the declaration tree, or null.</param>
    /// <param name="modelFor">Returns the semantic model for a syntax tree, or null.</param>
    /// <param name="visited">The locals and helpers already traced on this path.</param>
    /// <param name="depth">How many helper hops the trace has taken.</param>
    /// <returns>The classification of the declared value.</returns>
    private static IdentityKind ClassifyDeclaredValue(
        ISymbol symbol,
        SyntaxNode declaration,
        SemanticModel? model,
        Func<SyntaxTree, SemanticModel?> modelFor,
        HashSet<string> visited,
        int depth)
    {
        var combined = IdentityKind.Unknown;
        switch (declaration)
        {
            case VariableDeclaratorSyntax declarator when declarator.Initializer is not null:
                return Classify(declarator.Initializer.Value, model, modelFor, declaration, visited, depth);
            case FieldDeclarationSyntax field:
                foreach (var variable in field.Declaration.Variables)
                {
                    if (variable.Identifier.ValueText.Equals(symbol.Name, StringComparison.Ordinal)
                        && variable.Initializer is not null)
                    {
                        combined = Combine(combined, Classify(variable.Initializer.Value, model, modelFor, declaration, visited, depth));
                    }
                }

                return combined;
            case PropertyDeclarationSyntax:
                return ClassifyReturns(declaration, model, modelFor, visited, depth);
            default:
                return IdentityKind.Unknown;
        }
    }

    /// <summary>Combines two classifications, preferring a tenant-aware result over a tenantless one.</summary>
    /// <param name="first">The first classification.</param>
    /// <param name="second">The second classification.</param>
    /// <returns>The combined classification.</returns>
    private static IdentityKind Combine(IdentityKind first, IdentityKind second)
    {
        if (first == IdentityKind.TenantAware || second == IdentityKind.TenantAware)
        {
            return IdentityKind.TenantAware;
        }

        if (first == IdentityKind.TenantlessSystem || second == IdentityKind.TenantlessSystem)
        {
            return IdentityKind.TenantlessSystem;
        }

        return IdentityKind.Unknown;
    }

    /// <summary>Returns the expression inside parentheses and nullable-suppression wrappers.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The unwrapped expression.</returns>
    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            if (current is ParenthesizedExpressionSyntax parenthesized)
            {
                current = parenthesized.Expression;
                continue;
            }

            if (current is PostfixUnaryExpressionSyntax suppress && suppress.IsKind(SyntaxKind.SuppressNullableWarningExpression))
            {
                current = suppress.Operand;
                continue;
            }

            return current;
        }
    }

    /// <summary>Returns true when an initializer assigns a non-null tenant value; otherwise false.</summary>
    /// <param name="initializer">The initializer under inspection, or null.</param>
    /// <returns>True when a TenantId assignment carries a value that is no null or default literal.</returns>
    private static bool HasTenantAssignment(InitializerExpressionSyntax? initializer)
    {
        if (initializer is null)
        {
            return false;
        }

        foreach (var part in initializer.Expressions)
        {
            if (part is AssignmentExpressionSyntax assignment
                && assignment.Left is IdentifierNameSyntax { Identifier.ValueText: "TenantId" }
                && !IsNullOrDefaultLiteral(assignment.Right))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the first invocation argument is a null or default literal; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the first argument names no tenant value.</returns>
    private static bool FirstArgumentIsNull(InvocationExpressionSyntax invocation)
    {
        if (invocation.ArgumentList.Arguments.Count == 0)
        {
            return true;
        }

        return IsNullOrDefaultLiteral(invocation.ArgumentList.Arguments[0].Expression);
    }

    /// <summary>Returns true when the expression is a null or default literal; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True for a null or default literal behind wrappers.</returns>
    private static bool IsNullOrDefaultLiteral(ExpressionSyntax expression)
    {
        var current = Unwrap(expression);
        return current switch
        {
            LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.NullLiteralExpression)
                || literal.IsKind(SyntaxKind.DefaultLiteralExpression),
            DefaultExpressionSyntax => true,
            _ => false,
        };
    }

    /// <summary>Returns the invoked method name a syntax expression carries, or null when it carries none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The method name.</returns>
    private static string? InvocationName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Returns true when a type is the execution identity or a mediation settings type; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for ExecutionIdentity and any type whose name carries MediationSettings.</returns>
    private static bool IsIdentityOrSettingsType(ITypeSymbol? type) =>
        type is not null
        && (type.Name.Equals("ExecutionIdentity", StringComparison.Ordinal)
            || type.Name.IndexOf("MediationSettings", StringComparison.Ordinal) >= 0);

    /// <summary>Returns true when a receiver expression names the execution identity or a mediation settings type; otherwise false.</summary>
    /// <param name="receiver">The receiver expression under inspection.</param>
    /// <returns>True when the receiver text ends in ExecutionIdentity or a MediationSettings name.</returns>
    private static bool ReceiverNamesIdentityOrSettings(ExpressionSyntax receiver)
    {
        var text = Unwrap(receiver).ToString();
        var lastDot = text.LastIndexOf('.');
        var tail = lastDot >= 0 ? text.Substring(lastDot + 1) : text;
        return tail.Equals("ExecutionIdentity", StringComparison.Ordinal)
            || tail.IndexOf("MediationSettings", StringComparison.Ordinal) >= 0;
    }

    /// <summary>Returns every expression assigned to the named local inside a member declaration.</summary>
    /// <param name="name">The local name under inspection.</param>
    /// <param name="root">The enclosing member declaration.</param>
    /// <returns>The assigned value expressions, in syntax order.</returns>
    private static List<ExpressionSyntax> AssignedExpressions(string name, SyntaxNode root)
    {
        var assigned = new List<ExpressionSyntax>();
        foreach (var node in root.DescendantNodesAndSelf())
        {
            if (node is VariableDeclaratorSyntax declarator
                && declarator.Identifier.ValueText.Equals(name, StringComparison.Ordinal)
                && declarator.Initializer is not null)
            {
                assigned.Add(declarator.Initializer.Value);
            }
            else if (node is AssignmentExpressionSyntax assignment
                && assignment.Left is IdentifierNameSyntax { Identifier.ValueText: var left } && left == name)
            {
                assigned.Add(assignment.Right);
            }
        }

        return assigned;
    }

    /// <summary>Returns the member declaration enclosing a syntax node, or the node itself.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <returns>The enclosing member declaration.</returns>
    private static SyntaxNode EnclosingMemberOf(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is MemberDeclarationSyntax member)
            {
                return member;
            }
        }

        return node;
    }

    /// <summary>Returns the semantic model for a syntax tree in the compilation, or null when it holds none.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="tree">The syntax tree under inspection.</param>
    /// <returns>The semantic model.</returns>
    private static SemanticModel? ModelOf(Compilation compilation, SyntaxTree tree)
    {
        foreach (var candidate in compilation.SyntaxTrees)
        {
            if (ReferenceEquals(candidate, tree))
            {
#pragma warning disable RS1030 // The declaration tree belongs to this compilation.
                return compilation.GetSemanticModel(tree);
#pragma warning restore RS1030
            }
        }

        return null;
    }

    /// <summary>Returns true when the type is the cancellation token; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="cancellationToken">The cancellation token type, or null when the compilation provides none.</param>
    /// <returns>True when the type is the cancellation token.</returns>
    private static bool IsCancellationToken(ITypeSymbol? type, INamedTypeSymbol? cancellationToken)
    {
        if (type is null)
        {
            return false;
        }

        if (cancellationToken is not null)
        {
            return SymbolEqualityComparer.Default.Equals(type, cancellationToken);
        }

        return type.Name.Equals("CancellationToken", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the argument value is a constant null or default, which names no settings; otherwise false.</summary>
    /// <param name="value">The argument value operation under inspection.</param>
    /// <returns>True for a null or default literal behind any conversion; otherwise false.</returns>
    private static bool IsMissingSettingsValue(IOperation value)
    {
        var current = value;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        if (current is ILiteralOperation literal
            && literal.ConstantValue is { HasValue: true, Value: null })
        {
            return true;
        }

        return value.Syntax is ExpressionSyntax expression && IsNullOrDefaultLiteral(expression);
    }

    /// <summary>Returns the named type enclosing the symbol, or null when there is none.</summary>
    /// <param name="symbol">The symbol under inspection.</param>
    /// <returns>The enclosing named type, or null.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol? symbol)
    {
        for (ISymbol? current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the location.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The location.</returns>
    private static Location MemberLocation(IInvocationOperation invocation)
    {
        if (invocation.Syntax is InvocationExpressionSyntax syntax)
        {
            if (syntax.Expression is MemberAccessExpressionSyntax access)
            {
                return access.Name is GenericNameSyntax generic
                    ? generic.Identifier.GetLocation()
                    : access.Name.GetLocation();
            }

            if (syntax.Expression is MemberBindingExpressionSyntax binding)
            {
                return binding.Name.GetLocation();
            }

            return syntax.Expression.GetLocation();
        }

        return invocation.Syntax.GetLocation();
    }
}

