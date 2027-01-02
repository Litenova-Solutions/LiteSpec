using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1009: Domain receives time, randomness and new identifiers as arguments and reads no clock.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NondeterministicReadAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1009);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the nondeterministic read analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var types = new WellKnownTypes(context.Compilation, scope);
        context.RegisterOperationAction(types.AnalyzeProperty, OperationKind.PropertyReference);
        context.RegisterOperationAction(types.AnalyzeInvocation, OperationKind.Invocation);
        context.RegisterOperationAction(types.AnalyzeCreation, OperationKind.ObjectCreation);
    }

    /// <summary>Holds the well known types data the nondeterministic read analyzer code works with.</summary>
    private sealed class WellKnownTypes
    {
        /// <summary>Holds the date time used by the well known types code.</summary>
        private readonly INamedTypeSymbol? _dateTime;
        /// <summary>Holds the date time offset used by the well known types code.</summary>
        private readonly INamedTypeSymbol? _dateTimeOffset;
        /// <summary>Holds the time provider used by the well known types code.</summary>
        private readonly INamedTypeSymbol? _timeProvider;
        /// <summary>Holds the guid used by the well known types code.</summary>
        private readonly INamedTypeSymbol? _guid;
        /// <summary>Holds the environment used by the well known types code.</summary>
        private readonly INamedTypeSymbol? _environment;
        /// <summary>Holds the stopwatch used by the well known types code.</summary>
        private readonly INamedTypeSymbol? _stopwatch;
        /// <summary>Holds the random used by the well known types code.</summary>
        private readonly INamedTypeSymbol? _random;
        /// <summary>Holds the random number generator used by the well known types code.</summary>
        private readonly INamedTypeSymbol? _randomNumberGenerator;
        /// <summary>Holds the scope used by the well known types code.</summary>
        private readonly FileScope _scope;

        /// <summary>Initializes a new instance of the <see cref="WellKnownTypes"/> class.</summary>
        /// <param name="compilation">The compilation whose types and references the check reads.</param>
        /// <param name="scope">Whether the rule applies to each file.</param>
        public WellKnownTypes(Compilation compilation, FileScope scope)
        {
            _scope = scope;
            _dateTime = compilation.GetTypeByMetadataName("System.DateTime");
            _dateTimeOffset = compilation.GetTypeByMetadataName("System.DateTimeOffset");
            _timeProvider = compilation.GetTypeByMetadataName("System.TimeProvider");
            _guid = compilation.GetTypeByMetadataName("System.Guid");
            _environment = compilation.GetTypeByMetadataName("System.Environment");
            _stopwatch = compilation.GetTypeByMetadataName("System.Diagnostics.Stopwatch");
            _random = compilation.GetTypeByMetadataName("System.Random");
            _randomNumberGenerator = compilation.GetTypeByMetadataName("System.Security.Cryptography.RandomNumberGenerator");
        }

        /// <summary>Analyzes the property.</summary>
        /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
        public void AnalyzeProperty(OperationAnalysisContext context)
        {
            if (!_scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
            {
                return;
            }

            var reference = (IPropertyReferenceOperation)context.Operation;
            if (!IsNondeterministicProperty(reference.Property))
            {
                return;
            }

            Report(context, reference, MemberLocation(reference.Syntax));
        }

        /// <summary>Analyzes the invocation.</summary>
        /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
        public void AnalyzeInvocation(OperationAnalysisContext context)
        {
            if (!_scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
            {
                return;
            }

            var invocation = (IInvocationOperation)context.Operation;
            var method = invocation.TargetMethod;
            var containing = method.ContainingType;
            var name = method.Name;
            var isGuidFactory = IsType(containing, _guid) && (name == "NewGuid" || name == "CreateVersion7");
            var nondeterministic =
                isGuidFactory
                || IsType(containing, _stopwatch) && (name == "GetTimestamp" || name == "StartNew")
                || IsType(containing, _randomNumberGenerator);
            if (!nondeterministic)
            {
                return;
            }

            if (isGuidFactory && IsInsideTypedIdNewFactory(context.ContainingSymbol))
            {
                return;
            }

            Report(context, invocation, InvocationLocation(invocation));
        }

        /// <summary>Returns true when the symbol is the static parameterless New() factory of a readonly record struct implementing ITypedId; otherwise false.</summary>
        /// <param name="containingSymbol">The member symbol containing the invocation.</param>
        /// <returns>True when the call sits inside a typed identifier New() factory; otherwise false.</returns>
        private static bool IsInsideTypedIdNewFactory(ISymbol containingSymbol)
        {
            if (containingSymbol is not IMethodSymbol
                {
                    IsStatic: true,
                    Name: "New",
                    Parameters.Length: 0,
                    ContainingType: { IsValueType: true, IsReadOnly: true, IsRecord: true } owner,
                })
            {
                return false;
            }

            foreach (var contract in owner.AllInterfaces)
            {
                if (contract.Name.Equals("ITypedId", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Analyzes the creation.</summary>
        /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
        public void AnalyzeCreation(OperationAnalysisContext context)
        {
            if (!_scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
            {
                return;
            }

            var creation = (IObjectCreationOperation)context.Operation;
            if (!IsType(creation.Type, _random))
            {
                return;
            }

            Report(context, creation, CreationLocation(creation));
        }

        /// <summary>Returns true when the property is nondeterministic property; otherwise false.</summary>
        /// <param name="property">The property declaration under inspection.</param>
        /// <returns>True when the property is nondeterministic property; otherwise false.</returns>
        private bool IsNondeterministicProperty(IPropertySymbol property)
        {
            var containing = property.ContainingType;
            var name = property.Name;
            if (IsType(containing, _dateTime))
            {
                return name == "Now" || name == "UtcNow" || name == "Today";
            }

            if (IsType(containing, _dateTimeOffset))
            {
                return name == "Now" || name == "UtcNow";
            }

            if (IsType(containing, _timeProvider))
            {
                return name == "System";
            }

            if (IsType(containing, _environment))
            {
                return name == "TickCount" || name == "TickCount64";
            }

            if (IsType(containing, _random))
            {
                return name == "Shared";
            }

            return false;
        }

        /// <summary>Returns true when the candidate is type; otherwise false.</summary>
        /// <param name="candidate">The candidate supplied for the check, or null when the compilation does not provide it.</param>
        /// <param name="known">The known supplied for the check, or null when the compilation does not provide it.</param>
        /// <returns>True when the candidate is type; otherwise false.</returns>
        private static bool IsType(ISymbol? candidate, INamedTypeSymbol? known) =>
            known is not null && SymbolEqualityComparer.Default.Equals(candidate, known);

        /// <summary>Reports the void.</summary>
        /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
        /// <param name="operation">The operation under inspection.</param>
        /// <param name="location">The source location the diagnostic reports at.</param>
        private static void Report(OperationAnalysisContext context, IOperation operation, Location location)
        {
            if (IsInsideNameof(operation.Syntax))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1009, location, operation.Syntax.ToString()));
        }

        /// <summary>Returns true when the syntax is inside nameof; otherwise false.</summary>
        /// <param name="syntax">The syntax node under inspection.</param>
        /// <returns>True when the syntax is inside nameof; otherwise false.</returns>
        private static bool IsInsideNameof(SyntaxNode syntax)
        {
            for (var node = syntax.Parent; node is not null; node = node.Parent)
            {
                if (node is InvocationExpressionSyntax invocation
                    && invocation.Expression is IdentifierNameSyntax name
                    && name.Identifier.ValueText == "nameof")
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Returns the location.</summary>
        /// <param name="syntax">The syntax node under inspection.</param>
        /// <returns>The location.</returns>
        private static Location MemberLocation(SyntaxNode syntax) =>
            syntax is MemberAccessExpressionSyntax access ? access.Name.GetLocation() : syntax.GetLocation();

        /// <summary>Returns the location.</summary>
        /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
        /// <returns>The location.</returns>
        private static Location InvocationLocation(IInvocationOperation invocation) =>
            invocation.Syntax is InvocationExpressionSyntax syntax && syntax.Expression is MemberAccessExpressionSyntax access
                ? access.Name.GetLocation()
                : invocation.Syntax.GetLocation();

        /// <summary>Returns the location.</summary>
        /// <param name="creation">The object creation operation under inspection.</param>
        /// <returns>The location.</returns>
        private static Location CreationLocation(IObjectCreationOperation creation) =>
            creation.Syntax is ObjectCreationExpressionSyntax syntax && !syntax.Type.IsMissing
                ? syntax.Type.GetLocation()
                : creation.Syntax.GetLocation();
    }
}
