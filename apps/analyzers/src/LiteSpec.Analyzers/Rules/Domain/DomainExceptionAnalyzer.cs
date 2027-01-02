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

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1005 and LS1006: Domain rejects business violations with sealed top-level non-partial DomainException subclasses carrying a Code property in a flat Domain/{AggregateOrConcept}/Exceptions/ folder (or Kernel/Domain/Exceptions/ for kernel projects), without HTTP transport status properties on DomainException bases or subclasses. LS1005 does not apply inside a rulebook model, and LS1024 owns the DomainException suffix.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainExceptionAnalyzer : LayerAnalyzer
{
    /// <summary>Transport status property names banned on DomainException bases and subclasses.</summary>
    private static readonly HashSet<string> BannedHttpProperties = new(StringComparer.Ordinal)
    {
        "IsNotFound",
        "IsUnprocessable",
        "StatusCode",
        "HttpStatusCode",
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1005, Descriptors.LS1006);

    /// <summary>Folder names that never name an aggregate.</summary>
    private static readonly HashSet<string> NotAggregateFolders = new(StringComparer.Ordinal)
    {
        "Domain",
        "Application",
        "Infrastructure",
        "WebApi",
        "Contracts",
        "Composition",
        "Notifications",
        "ExternalSystems",
        "ReadModels",
        "Events",
        "Exceptions",
        "Persistence",
        "Modules",
        "Rulebooks",
        "Services",
        "Entities",
        "Values",
    };

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the domain exception analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var compilation = context.Compilation;
        var exceptionType = compilation.GetTypeByMetadataName("System.Exception");
        var argumentExceptionType = compilation.GetTypeByMetadataName("System.ArgumentException");
        var unreachableExceptionType = compilation.GetTypeByMetadataName("System.Diagnostics.UnreachableException");
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);

        context.RegisterSymbolAction(
            symbolContext => AnalyzeType(symbolContext, scope, exceptionType),
            SymbolKind.NamedType);
        context.RegisterOperationAction(
            operationContext => AnalyzeThrow(operationContext, scope, exceptionType, argumentExceptionType, unreachableExceptionType),
            OperationKind.Throw);
    }

    /// <summary>Analyzes the type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="exceptionType">The exception type supplied for the check, or null when the compilation does not provide it.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope, INamedTypeSymbol? exceptionType)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || exceptionType is null)
        {
            return;
        }

        var isKernel = IsKernelAssembly(scope.AssemblyName) || IsDeclaredInKernel(type);
        if (!scope.AppliesTo(context.Symbol) && !isKernel)
        {
            return;
        }

        if (!HasDomainExceptionAncestor(type, exceptionType))
        {
            return;
        }

        // Report HTTP transport status properties on both abstract DomainException bases and concrete subclasses.
        foreach (var member in type.GetMembers())
        {
            if (member is IPropertySymbol property
                && !property.IsStatic
                && BannedHttpProperties.Contains(property.Name))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1006,
                    property.Locations.Length > 0 ? property.Locations[0] : type.Locations[0],
                    $"{type.Name}.{property.Name}"));
            }
        }

        if (type.IsAbstract)
        {
            return;
        }

        if (isKernel)
        {
            return;
        }

        if (!type.IsSealed || IsPartialDeclaration(type) || !HasCodeProperty(type) || !IsDeclaredInFlatExceptionsFolder(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1006, type.Locations[0], type.Name));
        }
    }

    /// <summary>Returns true when the assembly is a Kernel project; otherwise false.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>True for a Kernel assembly.</returns>
    private static bool IsKernelAssembly(string? assemblyName) =>
        !string.IsNullOrEmpty(assemblyName)
        && (assemblyName!.Equals("Kernel", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal));

    /// <summary>Returns true when any source declaration of the type sits inside a Kernel project folder; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when declared inside a Kernel folder.</returns>
    private static bool IsDeclaredInKernel(INamedTypeSymbol type)
    {
        foreach (var location in type.Locations)
        {
            if (!location.IsInSource || location.SourceTree is null)
            {
                continue;
            }

            if (HasKernelSegment(location.SourceTree.FilePath))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the path contains a Kernel or *.Kernel segment; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when a segment equals Kernel or ends with .Kernel.</returns>
    private static bool HasKernelSegment(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        foreach (var segment in filePath!.Replace('\\', '/').Split('/'))
        {
            if (segment.Equals("Kernel", StringComparison.Ordinal)
                || segment.EndsWith(".Kernel", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when any declaration of the type carries the partial modifier; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a declaring syntax carries the partial keyword.</returns>
    private static bool IsPartialDeclaration(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is TypeDeclarationSyntax declaration)
            {
                foreach (var modifier in declaration.Modifiers)
                {
                    if (modifier.IsKind(SyntaxKind.PartialKeyword))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is top-level and every source part sits directly in a flat Domain/{AggregateOrConcept}/Exceptions/ folder (or Kernel/Domain/Exceptions/, or Rulebooks); otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when no part is nested or outside an allowed flat Exceptions folder.</returns>
    private static bool IsDeclaredInFlatExceptionsFolder(INamedTypeSymbol type)
    {
        if (type.ContainingType is not null)
        {
            return false;
        }

        var sawSourceFile = false;
        foreach (var location in type.Locations)
        {
            if (!location.IsInSource || location.SourceTree is null)
            {
                continue;
            }

            sawSourceFile = true;
            if (!IsFlatExceptionsFile(location.SourceTree.FilePath))
            {
                return false;
            }
        }

        return sawSourceFile;
    }

    /// <summary>Returns true when the path is a Rulebooks file, Kernel/Domain/Exceptions/{File}.cs, or Domain/{AggregateOrConcept}/Exceptions/{File}.cs with no subfolder under Exceptions; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it, or null when the document has none.</param>
    /// <returns>True for a file directly in an allowed flat Exceptions folder.</returns>
    private static bool IsFlatExceptionsFile(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        var segments = new List<string>();
        foreach (var segment in filePath!.Replace('\\', '/').Split('/'))
        {
            if (segment.Length > 0)
            {
                segments.Add(segment);
            }
        }

        if (!segments[segments.Count - 1].EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (segments.Contains("Rulebooks"))
        {
            return true;
        }

        // Kernel projects may declare exceptions in Kernel/Domain/Exceptions/{File}.cs or *.Kernel/Domain/Exceptions/{File}.cs.
        if (segments.Count >= 4
            && segments[segments.Count - 2].Equals("Exceptions", StringComparison.Ordinal)
            && segments[segments.Count - 3].Equals("Domain", StringComparison.Ordinal)
            && (segments[segments.Count - 4].Equals("Kernel", StringComparison.Ordinal)
                || segments[segments.Count - 4].EndsWith(".Kernel", StringComparison.Ordinal)))
        {
            return true;
        }

        // Module Domain exceptions must sit directly in Domain/{AggregateOrConcept}/Exceptions/{File}.cs.
        // Module-root Domain/Exceptions/{File}.cs is banned.
        if (segments.Count < 4
            || !segments[segments.Count - 2].Equals("Exceptions", StringComparison.Ordinal))
        {
            return false;
        }

        var domainIndex = -1;
        for (var i = segments.Count - 4; i >= 0; i--)
        {
            if (segments[i].Equals("Domain", StringComparison.Ordinal))
            {
                domainIndex = i;
                break;
            }
        }

        if (domainIndex < 0)
        {
            return false;
        }

        var aggregate = segments[domainIndex + 1];
        return aggregate.Length > 0 && !NotAggregateFolders.Contains(aggregate);
    }

    /// <summary>Analyzes the throw.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="exceptionType">The exception type supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="argumentExceptionType">The argument exception type supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="unreachableExceptionType">The unreachable exception type supplied for the check, or null when the compilation does not provide it.</param>
    private static void AnalyzeThrow(
        OperationAnalysisContext context,
        FileScope scope,
        INamedTypeSymbol? exceptionType,
        INamedTypeSymbol? argumentExceptionType,
        INamedTypeSymbol? unreachableExceptionType)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        // A set that fails validation is a startup configuration failure, not a business
        // violation, so LS1005 does not apply inside a rulebook model.
        if (Rulebooks.IsModelFile(context.Operation.Syntax?.SyntaxTree.FilePath))
        {
            return;
        }

        var thrown = ((IThrowOperation)context.Operation).Exception;
        if (thrown is null)
        {
            return;
        }

        CheckThrown(thrown, context, exceptionType, argumentExceptionType, unreachableExceptionType);
    }

    /// <summary>Checks the thrown.</summary>
    /// <param name="thrown">The thrown exception type under inspection.</param>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="exceptionType">The exception type supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="argumentExceptionType">The argument exception type supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="unreachableExceptionType">The unreachable exception type supplied for the check, or null when the compilation does not provide it.</param>
    private static void CheckThrown(
        IOperation thrown,
        OperationAnalysisContext context,
        INamedTypeSymbol? exceptionType,
        INamedTypeSymbol? argumentExceptionType,
        INamedTypeSymbol? unreachableExceptionType)
    {
        while (thrown is IConversionOperation conversion)
        {
            thrown = conversion.Operand;
        }

        if (thrown is IConditionalOperation conditional)
        {
            CheckThrown(conditional.WhenTrue, context, exceptionType, argumentExceptionType, unreachableExceptionType);

            if (conditional.WhenFalse is { } whenFalse)
            {
                CheckThrown(whenFalse, context, exceptionType, argumentExceptionType, unreachableExceptionType);
            }

            return;
        }

        if (thrown is ICoalesceOperation coalesce)
        {
            CheckThrown(coalesce.Value, context, exceptionType, argumentExceptionType, unreachableExceptionType);
            CheckThrown(coalesce.WhenNull, context, exceptionType, argumentExceptionType, unreachableExceptionType);
            return;
        }

        if (thrown is ISwitchExpressionOperation switchExpression)
        {
            foreach (var arm in switchExpression.Arms)
            {
                CheckThrown(arm.Value, context, exceptionType, argumentExceptionType, unreachableExceptionType);
            }

            return;
        }

        if (thrown is ILocalReferenceOperation || thrown is IParameterReferenceOperation)
        {
            return;
        }

        var thrownType = thrown.Type as INamedTypeSymbol;
        if (thrownType is null)
        {
            return;
        }

        if (exceptionType is not null && HasDomainExceptionAncestor(thrownType, exceptionType))
        {
            return;
        }

        if (DerivesFromOrEquals(thrownType, argumentExceptionType)
            || DerivesFromOrEquals(thrownType, unreachableExceptionType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1005, thrown.Syntax.GetLocation(), thrownType.Name));
    }

    /// <summary>Returns true when the type declares a string Code property below its DomainException base; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a Code property sits on the type or an intermediate base below DomainException.</returns>
    private static bool HasCodeProperty(INamedTypeSymbol type)
    {
        INamedTypeSymbol? domainExceptionBase = null;
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name == "DomainException")
            {
                domainExceptionBase = current;
                break;
            }
        }

        // A compilation whose DomainException base declares no Code, or declares a concrete
        // non-virtual Code initialized through the base constructor, needs no subclass redeclaration.
        if (domainExceptionBase is null || !DeclaresOverridableCode(domainExceptionBase))
        {
            return true;
        }

        for (var current = type; current is not null && !SymbolEqualityComparer.Default.Equals(current, domainExceptionBase); current = current.BaseType)
        {
            if (DeclaresCode(current))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the base type declares an abstract or virtual string Code property that subclasses must override; otherwise false.</summary>
    /// <param name="type">The DomainException base type under inspection.</param>
    /// <returns>True when Code is abstract or virtual; otherwise false.</returns>
    private static bool DeclaresOverridableCode(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers("Code"))
        {
            if (member is IPropertySymbol property
                && property.Type.SpecialType == SpecialType.System_String
                && (property.IsAbstract || property.IsVirtual))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type itself declares a string Code property; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type declares Code; otherwise false.</returns>
    private static bool DeclaresCode(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers("Code"))
        {
            if (member is IPropertySymbol property && property.Type.SpecialType == SpecialType.System_String)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the start has domain exception ancestor; otherwise false.</summary>
    /// <param name="start">The start supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="exceptionType">The exception type this operation works with.</param>
    /// <returns>True when the start has domain exception ancestor; otherwise false.</returns>
    private static bool HasDomainExceptionAncestor(INamedTypeSymbol? start, INamedTypeSymbol exceptionType)
    {
        for (var current = start; current is not null; current = current.BaseType)
        {
            if (current.Name == "DomainException" && DerivesFromOrEquals(current, exceptionType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the derives-from-or-equals condition holds; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="baseType">The base type supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the derives-from-or-equals condition holds; otherwise false.</returns>
    private static bool DerivesFromOrEquals(ITypeSymbol? type, INamedTypeSymbol? baseType)
    {
        if (type is null || baseType is null)
        {
            return false;
        }

        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
            {
                return true;
            }
        }

        return false;
    }
}
