using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Style;

/// <summary>LS3010: a production type or folder outside the Kernel uses a banned vague name.</summary>
/// <follows>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProductionBannedNameAnalyzer : LayerAnalyzer
{
    /// <summary>The banned vague words a production name token may not equal.</summary>
    private static readonly string[] BannedWords =
    [
        "Helper", "Helpers", "Manager", "Util", "Utils", "Utility",
        "Common", "Shared", "Misc", "Coordinator", "Engine", "Facade", "Wrapper",
    ];

    /// <summary>Metadata names of the framework-mandated Factory contracts a production type may derive from or implement.</summary>
    private static readonly string[] FrameworkFactoryContracts =
    [
        "System.Text.Json.Serialization.JsonConverterFactory",
        "Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory`1",
        "Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory`1",
        "System.Net.Http.IHttpClientFactory",
        "Microsoft.Extensions.Logging.ILoggerFactory",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS3010);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>Registers the analysis actions for the production banned name analyzer rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one named type for a banned vague word in its name, folder, or namespace.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared || !IsCheckedType(type))
        {
            return;
        }

        if (HandWrittenLocationOf(type) is not (Location location, string file))
        {
            return;
        }

        if (IsKernel(scope.AssemblyName, file))
        {
            return;
        }

        var banned = BannedIn(type.Name, IsFrameworkFactoryContract(type))
            ?? BannedInFolders(file)
            ?? BannedInNamespace(type.ContainingNamespace);
        if (banned is not (string offender, string word))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS3010, location, offender, word));
    }

    /// <summary>Returns true when the type is a class, interface, or record; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the rule checks this type kind; otherwise false.</returns>
    private static bool IsCheckedType(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class
        || type.TypeKind == TypeKind.Interface
        || (type.TypeKind == TypeKind.Struct && type.IsRecord);

    /// <summary>Returns the first hand-written source location and file of the type, or null when every part is generated.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The location and its file path, or null when the type has no hand-written part.</returns>
    private static (Location Location, string File)? HandWrittenLocationOf(INamedTypeSymbol type)
    {
        foreach (var location in type.Locations)
        {
            if (!location.IsInSource)
            {
                continue;
            }

            var file = location.SourceTree?.FilePath ?? string.Empty;
            if (file.Contains(".generated.", StringComparison.Ordinal))
            {
                continue;
            }

            return (location, file);
        }

        return null;
    }

    /// <summary>Returns true when the assembly name or a directory segment names the Kernel; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name that names the module or modules project.</param>
    /// <param name="file">The declaring file path.</param>
    /// <returns>True when the compilation or folder is the declared Kernel; otherwise false.</returns>
    private static bool IsKernel(string assemblyName, string file)
    {
        foreach (var segment in assemblyName.Split('.'))
        {
            if (segment.Equals("Kernel", StringComparison.Ordinal))
            {
                return true;
            }
        }

        var segments = file.Split('/', '\\');
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            foreach (var part in segments[index].Split('.'))
            {
                if (part.Equals("Kernel", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the first folder segment with a banned word, or null when every folder segment is clean.</summary>
    /// <param name="file">The declaring file path.</param>
    /// <returns>The folder segment and banned word, or null when no folder segment is banned.</returns>
    private static (string Name, string Word)? BannedInFolders(string file)
    {
        var segments = file.Split('/', '\\');
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index].Length == 0)
            {
                continue;
            }

            if (BannedIn(segments[index]) is (string _, string word))
            {
                return (segments[index], word);
            }
        }

        return null;
    }

    /// <summary>Returns the first namespace segment with a banned word, or null when every segment is clean.</summary>
    /// <param name="space">The containing namespace of the type under inspection.</param>
    /// <returns>The namespace segment and banned word, or null when no segment is banned.</returns>
    private static (string Name, string Word)? BannedInNamespace(INamespaceSymbol space)
    {
        var segments = new List<string>();
        for (var current = space; current is not null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            segments.Add(current.Name);
        }

        for (var index = segments.Count - 1; index >= 0; index--)
        {
            if (BannedIn(segments[index]) is (string _, string word))
            {
                return (segments[index], word);
            }
        }

        return null;
    }

    /// <summary>Returns true when the type, a base type, or an implemented interface is a framework-mandated Factory contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type derives from or implements a listed framework Factory contract.</returns>
    private static bool IsFrameworkFactoryContract(INamedTypeSymbol type)
    {
        var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var pending = new Stack<INamedTypeSymbol>();
        pending.Push(type);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (!visited.Add(current.OriginalDefinition))
            {
                continue;
            }

            if (MatchesFrameworkFactoryContract(current.OriginalDefinition))
            {
                return true;
            }

            if (current.BaseType is not null)
            {
                pending.Push(current.BaseType);
            }

            foreach (var implemented in current.Interfaces)
            {
                pending.Push(implemented);
            }

            foreach (var implemented in current.AllInterfaces)
            {
                pending.Push(implemented);
            }
        }

        return false;
    }

    /// <summary>Returns true when a type definition carries a framework-mandated Factory contract metadata name; otherwise false.</summary>
    /// <param name="definition">The generic type definition under inspection.</param>
    /// <returns>True when the metadata name is one of the listed framework Factory contracts.</returns>
    private static bool MatchesFrameworkFactoryContract(INamedTypeSymbol definition)
    {
        var metadataName = MetadataNameOf(definition);
        foreach (var contract in FrameworkFactoryContracts)
        {
            if (contract.Equals(metadataName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the metadata name of a type definition: its namespace, containing types, name, and arity.</summary>
    /// <param name="definition">The generic type definition under inspection.</param>
    /// <returns>The metadata name, such as a namespace, a containing type, and a name with an arity suffix.</returns>
    private static string MetadataNameOf(INamedTypeSymbol definition)
    {
        var parts = new List<string>();
        for (var current = definition; current is not null; current = current.ContainingType)
        {
            parts.Add(current.Name + (current.Arity > 0 ? "`" + current.Arity : string.Empty));
        }

        parts.Reverse();
        var typeName = string.Join("+", parts);
        var space = definition.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return space.Length == 0 ? typeName : space + "." + typeName;
    }

    /// <summary>Returns the banned word a name carries, or null when the name is clean.</summary>
    /// <param name="value">The type name, folder segment, or namespace segment under inspection.</param>
    /// <param name="allowFactorySuffix">Whether a closing Factory token is allowed because the type derives from or implements a framework Factory contract.</param>
    /// <returns>The value and the banned word it carries, or null when clean.</returns>
    private static (string Name, string Word)? BannedIn(string value, bool allowFactorySuffix = false)
    {
        var tokens = TokensOf(value);
        if (tokens.Count == 0)
        {
            return null;
        }

        for (var index = 0; index + 1 < tokens.Count; index++)
        {
            if (IsToken(tokens[index], "Base") && IsToken(tokens[index + 1], "Service"))
            {
                return (value, "BaseService");
            }

            if (IsToken(tokens[index], "Data") && IsToken(tokens[index + 1], "Service"))
            {
                return (value, "DataService");
            }
        }

        foreach (var token in tokens)
        {
            foreach (var banned in BannedWords)
            {
                if (IsToken(token, banned))
                {
                    return (value, banned);
                }
            }
        }

        // Factory is banned only as the closing suffix of a type or folder name, unless a framework contract mandates it.
        if (!allowFactorySuffix && IsToken(tokens[tokens.Count - 1], "Factory"))
        {
            return (value, "Factory");
        }

        return null;
    }

    /// <summary>Returns true when the token equals the banned word, ignoring case; otherwise false.</summary>
    /// <param name="token">The name token under inspection.</param>
    /// <param name="word">The banned word to compare.</param>
    /// <returns>True when the token is the banned word; otherwise false.</returns>
    private static bool IsToken(string token, string word) =>
        token.Equals(word, StringComparison.OrdinalIgnoreCase);

    /// <summary>Splits a name into PascalCase word tokens across underscore, dash, and dot separators.</summary>
    /// <param name="value">The type name, folder segment, or namespace segment under inspection.</param>
    /// <returns>The word tokens the name holds, in order.</returns>
    private static List<string> TokensOf(string value)
    {
        var tokens = new List<string>();
        foreach (var part in value.Split('_', '-', '.'))
        {
            if (part.Length == 0)
            {
                continue;
            }

            var start = 0;
            for (var index = 1; index < part.Length; index++)
            {
                if (IsWordBoundary(part, index))
                {
                    tokens.Add(part.Substring(start, index - start));
                    start = index;
                }
            }

            tokens.Add(part.Substring(start));
        }

        return tokens;
    }

    /// <summary>Returns true when a word boundary sits before the character at the index; otherwise false.</summary>
    /// <param name="part">The separator-free name part under inspection.</param>
    /// <param name="index">The character index that may start a new word.</param>
    /// <returns>True when the character starts a new word; otherwise false.</returns>
    private static bool IsWordBoundary(string part, int index)
    {
        var current = part[index];
        var previous = part[index - 1];
        if (!char.IsUpper(current))
        {
            return false;
        }

        if (char.IsLower(previous) || char.IsDigit(previous))
        {
            return true;
        }

        // An acronym run ends before its last uppercase letter when a lowercase letter follows.
        return char.IsUpper(previous)
            && index + 1 < part.Length
            && char.IsLower(part[index + 1]);
    }
}
