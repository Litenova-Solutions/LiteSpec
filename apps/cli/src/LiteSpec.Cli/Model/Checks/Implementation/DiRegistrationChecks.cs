using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Model.Readers.Settings;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>The dependency injection checks: every repository implementation, adapter, read-model reader, domain service and marked options class is registered in its module or Platform composition, and every marked options registration validates on start.</summary>
/// <follows>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</follows>
/// <follows>litespec/packs/dotnet/architecture#keep-composition-in-hosts</follows>
internal static class DiRegistrationChecks
{
    /// <summary>Reports di-registration-missing and options-validation-missing.</summary>
    /// <param name="model">The loaded project model that holds every record, the scanned code and the parsed backend trees.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: false))
        {
            return;
        }

        var trees = TreesOf(model);
        var registrations = new RegistrationScan();

        foreach (var (_, tree) in trees)
        {
            ScanTree(tree, registrations);
        }

        var candidates = CandidatesOf(model, trees);
        var options = OptionsClassReader.Read(model);

        foreach (var bound in options)
        {
            AddCandidate(candidates, new Candidate(
                bound.Class,
                bound.File,
                bound.Line,
                "a marked options class",
                [bound.Class],
                bound.Class,
                ModuleTokenOf(bound.File, null)));
        }

        foreach (var candidate in candidates.Values.OrderBy(entry => entry.File, StringComparer.Ordinal).ThenBy(entry => entry.Line).ThenBy(entry => entry.Class, StringComparer.Ordinal))
        {
            var registered = IsRegistered(candidate, registrations);

            if (!registered)
            {
                findings.Add(new Finding(
                    "di-registration-missing",
                    $"Class '{candidate.Class}' is {candidate.Phrase} with no dependency injection registration in its module or Platform composition.",
                    candidate.File,
                    candidate.Line,
                    null));
            }
            else if (candidate.Options is { } optionsClass
                && !registrations.Validated.Contains(optionsClass)
                && !IsGeneratedServicesCovered(candidate, registrations))
            {
                findings.Add(new Finding(
                    "options-validation-missing",
                    $"Marked options class '{candidate.Class}' is registered without a ValidateOnStart() call.",
                    candidate.File,
                    candidate.Line,
                    null));
            }
        }
    }

    /// <summary>One class that composition must register: its name, where it is declared, the phrase its finding uses, the names a registration may spell, and its marked options class name when it is one.</summary>
    private sealed record Candidate(string Class, string File, int Line, string Phrase, IReadOnlyList<string> Names, string? Options, string? Module);

    /// <summary>What one scan of the backend trees found: the type names registration calls spell, the options names a registration validates, and the module tokens generated-services calls name.</summary>
    private sealed class RegistrationScan
    {
        /// <summary>Gets the simple type names a registration call mentions.</summary>
        public HashSet<string> Registered { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the options class names a registration validates on start.</summary>
        public HashSet<string> Validated { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the normalized module tokens named by generated-services registration calls.</summary>
        public List<string> GeneratedModules { get; } = [];
    }

    /// <summary>Reports whether a registration call names the candidate or names called generated services for its module.</summary>
    /// <param name="candidate">The class whose registration is tested.</param>
    /// <param name="registrations">What the scan of the backend trees found.</param>
    /// <returns>True when a registration call spells the candidate or its face, or calls generated services for its module; otherwise false.</returns>
    private static bool IsRegistered(Candidate candidate, RegistrationScan registrations)
    {
        if (candidate.Names.Any(name => registrations.Registered.Contains(name)))
        {
            return true;
        }

        return IsGeneratedServicesCovered(candidate, registrations);
    }

    /// <summary>Reports whether a generated-services call covers the candidate module, or no module can be named for either side.</summary>
    /// <param name="candidate">The class whose module is tested.</param>
    /// <param name="registrations">What the scan of the backend trees found.</param>
    /// <returns>True when a generated-services call names the candidate module, names no module, or the candidate module cannot be named; otherwise false.</returns>
    private static bool IsGeneratedServicesCovered(Candidate candidate, RegistrationScan registrations)
    {
        if (registrations.GeneratedModules.Count == 0)
        {
            return false;
        }

        var token = candidate.Module;

        return token is null || registrations.GeneratedModules.Any(module => module.Length == 0 || module == token);
    }

    /// <summary>The normalized module token a file path and namespace name: the folder after a Modules folder, else a namespace segment.</summary>
    /// <param name="file">The file path.</param>
    /// <param name="space">The namespace declared in the file, or null.</param>
    /// <returns>The normalized token, or null when neither names a module.</returns>
    private static string? ModuleTokenOf(string file, string? space)
    {
        var parts = file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        for (var index = 0; index + 1 < parts.Length; index++)
        {
            if (parts[index].Equals("Modules", StringComparison.OrdinalIgnoreCase))
            {
                return NormalizeToken(parts[index + 1]);
            }
        }

        return space is { Length: > 0 } ? NamespaceTokenOf(space) : null;
    }

    /// <summary>The normalized module token a namespace names: its first segment that is neither the product segment nor a layer folder.</summary>
    /// <param name="space">The namespace the candidate is declared in.</param>
    /// <returns>The normalized token, or null when the namespace names no module segment.</returns>
    private static string? NamespaceTokenOf(string space)
    {
        var layers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Domain", "Application", "Ports", "ReadModels", "Infrastructure", "WebApi", "Platform", "Contracts", "Mcp",
        };

        foreach (var segment in space.Split('.').Skip(1))
        {
            if (!layers.Contains(segment))
            {
                return NormalizeToken(segment);
            }
        }

        return null;
    }

    /// <summary>A token reduced to its letters and digits, lower-case.</summary>
    /// <param name="value">The token to normalize.</param>
    /// <returns>The normalized token.</returns>
    private static string NormalizeToken(string value) =>
        new string([.. value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    /// <summary>Every candidate class the model facts and the trees name, keyed by class and file.</summary>
    /// <param name="model">The loaded project model that holds the scanned code facts.</param>
    /// <param name="trees">The backend trees the candidates are also read from.</param>
    /// <returns>The candidates by class and file.</returns>
    private static Dictionary<string, Candidate> CandidatesOf(ProjectModel model, IReadOnlyList<(string File, SyntaxTree Tree)> trees)
    {
        var candidates = new Dictionary<string, Candidate>(StringComparer.Ordinal);

        foreach (var implementation in model.Code.RepositoryImplementations)
        {
            AddCandidate(candidates, new Candidate(
                implementation.Class,
                implementation.File,
                implementation.Line,
                "a repository implementation",
                [implementation.Class, implementation.Interface],
                null,
                ModuleTokenOf(implementation.File, null)));
        }

        foreach (var element in model.Code.Elements.Where(entry => !entry.InTests))
        {
            var phrase = PhraseOf(element);

            if (phrase is not null)
            {
                AddCandidate(candidates, new Candidate(element.Class, element.File, element.Line, phrase, [element.Class], null, ModuleTokenOf(element.File, null)));
            }
        }

        foreach (var (file, tree) in trees)
        {
            foreach (var declared in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (CandidateOf(file, tree, declared) is { } candidate)
                {
                    AddCandidate(candidates, candidate);
                }
            }
        }

        return candidates;
    }

    /// <summary>The phrase a marked element finding uses, or null when the element needs no registration.</summary>
    /// <param name="element">The marked code element under test.</param>
    /// <returns>The phrase for an adapter, a read-model reader or a domain service; otherwise null.</returns>
    private static string? PhraseOf(MarkedElement element)
    {
        if (element.Class.EndsWith("ReadModelReader", StringComparison.Ordinal) && element.Class.Length > "ReadModelReader".Length)
        {
            return "a read-model reader";
        }

        if (element.Class.EndsWith("Adapter", StringComparison.Ordinal) && element.Class.Length > "Adapter".Length
            || element.Kind == CodeKind.Adapter)
        {
            return "an adapter";
        }

        if (element.Class.EndsWith("DomainService", StringComparison.Ordinal) && element.Class.Length > "DomainService".Length
            || element.Kind == CodeKind.DomainService)
        {
            return "a domain service";
        }

        return null;
    }

    /// <summary>Adds one candidate unless its class and file already hold one.</summary>
    /// <param name="candidates">The candidates by class and file.</param>
    /// <param name="candidate">The candidate to add.</param>
    private static void AddCandidate(Dictionary<string, Candidate> candidates, Candidate candidate) =>
        candidates.TryAdd(candidate.Class + "\n" + candidate.File, candidate);

    /// <summary>The candidate a class declaration declares, or null when the class needs no registration.</summary>
    /// <param name="file">The file the class is declared in.</param>
    /// <param name="tree">The parsed tree the class is declared in.</param>
    /// <param name="declared">The class declaration under test.</param>
    /// <returns>The candidate, or null when the declaration is abstract, static, or names no registrable kind.</returns>
    private static Candidate? CandidateOf(string file, SyntaxTree tree, ClassDeclarationSyntax declared)
    {
        if (declared.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword) || modifier.IsKind(SyntaxKind.AbstractKeyword)))
        {
            return null;
        }

        var name = declared.Identifier.ValueText;
        var bases = declared.BaseList?.Types.Select(baseType => SimpleTypeName(baseType.Type)).ToList() ?? [];
        string? phrase = null;

        if (bases.Any(RepositoryImplementationReader.IsRepositoryInterface))
        {
            phrase = "a repository implementation";
        }
        else if (name.EndsWith("ReadModelReader", StringComparison.Ordinal) && name.Length > "ReadModelReader".Length)
        {
            phrase = "a read-model reader";
        }
        else if (name.EndsWith("Adapter", StringComparison.Ordinal) && name.Length > "Adapter".Length)
        {
            phrase = "an adapter";
        }
        else if (name.EndsWith("DomainService", StringComparison.Ordinal) && name.Length > "DomainService".Length)
        {
            phrase = "a domain service";
        }

        if (phrase is null)
        {
            return null;
        }

        var names = new List<string> { name };
        names.AddRange(bases.Where(baseName => baseName.Length > 0 && baseName != name).Distinct(StringComparer.Ordinal));

        return new Candidate(
            name,
            file,
            tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1,
            phrase,
            names,
            null,
            ModuleTokenOf(file, NamespaceOf(declared)));
    }

    /// <summary>The namespace a class declaration sits in, or null when it sits in none.</summary>
    /// <param name="declared">The class declaration whose namespace is read.</param>
    /// <returns>The namespace name, or null.</returns>
    private static string? NamespaceOf(ClassDeclarationSyntax declared)
    {
        foreach (var ancestor in declared.Ancestors())
        {
            if (ancestor is NamespaceDeclarationSyntax block)
            {
                return block.Name.ToString();
            }

            if (ancestor is FileScopedNamespaceDeclarationSyntax scoped)
            {
                return scoped.Name.ToString();
            }
        }

        return null;
    }

    /// <summary>Scans one tree for registration calls and fills the scan.</summary>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="registrations">What the scan finds so far.</param>
    private static void ScanTree(SyntaxTree tree, RegistrationScan registrations)
    {

        foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var method = MethodNameOf(invocation);

            if (method is null)
            {
                continue;
            }

            if (method.StartsWith("Add", StringComparison.Ordinal)
                && method.EndsWith("GeneratedServices", StringComparison.Ordinal)
                && method.Length > "AddGeneratedServices".Length)
            {
                registrations.GeneratedModules.Add(NormalizeToken(method[3..^"GeneratedServices".Length]));
                continue;
            }

            if (method is not ("AddScoped" or "AddSingleton" or "AddTransient" or "AddOptions" or "Configure"))
            {
                continue;
            }

            var mentioned = MentionedNames(invocation);

            foreach (var name in mentioned)
            {
                registrations.Registered.Add(name);
            }

            if (ChainValidates(invocation))
            {
                foreach (var name in mentioned)
                {
                    registrations.Validated.Add(name);
                }
            }
        }
    }

    /// <summary>Whether the invocation chain or its enclosing statement calls ValidateOnStart.</summary>
    /// <param name="invocation">The registration invocation under test.</param>
    /// <returns>True when the fluent chain or the enclosing statement validates on start; otherwise false.</returns>
    private static bool ChainValidates(InvocationExpressionSyntax invocation)
    {
        for (SyntaxNode? node = invocation.Parent; node is MemberAccessExpressionSyntax or InvocationExpressionSyntax; node = node.Parent)
        {
            if (node is InvocationExpressionSyntax outer && MethodNameOf(outer) == "ValidateOnStart")
            {
                return true;
            }
        }

        var statement = invocation.Ancestors().OfType<StatementSyntax>().FirstOrDefault();

        return statement is not null
            && statement.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(entry => MethodNameOf(entry) == "ValidateOnStart");
    }

    /// <summary>The simple type names a registration invocation mentions: its generic type arguments and its typeof arguments.</summary>
    /// <param name="invocation">The registration invocation whose type names are read.</param>
    /// <returns>The mentioned simple type names, without duplicates.</returns>
    private static List<string> MentionedNames(InvocationExpressionSyntax invocation)
    {
        var names = new List<string>();

        GenericNameSyntax? generic = invocation.Expression switch
        {
            MemberAccessExpressionSyntax { Name: GenericNameSyntax memberGeneric } => memberGeneric,
            GenericNameSyntax plainGeneric => plainGeneric,
            _ => null,
        };

        if (generic is not null)
        {
            foreach (var argument in generic.TypeArgumentList.Arguments)
            {
                AddName(names, SimpleTypeName(argument));
            }
        }

        foreach (var typeOf in invocation.ArgumentList.DescendantNodes().OfType<TypeOfExpressionSyntax>())
        {
            AddName(names, SimpleTypeName(typeOf.Type));
        }

        return names;
    }

    /// <summary>Adds one name unless it is empty or already present.</summary>
    /// <param name="names">The names collected so far.</param>
    /// <param name="name">The name to add.</param>
    private static void AddName(List<string> names, string name)
    {
        if (name.Length > 0 && !names.Contains(name, StringComparer.Ordinal))
        {
            names.Add(name);
        }
    }

    /// <summary>The method name an invocation calls, or null when the invocation calls no named method.</summary>
    /// <param name="invocation">The invocation whose method name is read.</param>
    /// <returns>The simple method name, or null.</returns>
    private static string? MethodNameOf(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            _ => null,
        };

    /// <summary>The simple name of a type as written: the last segment of a qualified name, without its type arguments.</summary>
    /// <param name="type">The type syntax whose simple name is read.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleTypeName(TypeSyntax type) =>
        type switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            QualifiedNameSyntax qualified => SimpleTypeName(qualified.Right),
            AliasQualifiedNameSyntax alias => SimpleTypeName(alias.Name),
            _ => type.ToString().Split('<', '.').LastOrDefault(segment => segment.Length > 0) ?? string.Empty,
        };

    /// <summary>The backend trees to scan: the model trees when the builder parsed them, else the backend root files.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees and the configuration.</param>
    /// <returns>The trees by file, in file order.</returns>
    private static IReadOnlyList<(string File, SyntaxTree Tree)> TreesOf(ProjectModel model)
    {
        if (model.SourceTrees.Count > 0)
        {
            return model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .Select(entry => (entry.Key, entry.Value))
                .ToList();
        }

        var files = new List<string>();

        foreach (var root in SourceRoots.BackendRoots(model.Config))
        {
            files.AddRange(SourceTree.Files(root, ".cs"));
        }

        var trees = new List<(string File, SyntaxTree Tree)>();

        foreach (var file in files.OrderBy(entry => entry, StringComparer.Ordinal))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (!MayHoldRegistration(text))
            {
                continue;
            }

            trees.Add((file, CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview), file)));
        }

        return trees;
    }

    /// <summary>Whether a file text may hold a registration call or a registrable class.</summary>
    /// <param name="text">The file text under test.</param>
    /// <returns>True when the text holds a registration or candidate spelling; otherwise false.</returns>
    private static bool MayHoldRegistration(string text) =>
        text.Contains("AddScoped", StringComparison.Ordinal)
        || text.Contains("AddSingleton", StringComparison.Ordinal)
        || text.Contains("AddTransient", StringComparison.Ordinal)
        || text.Contains("AddOptions", StringComparison.Ordinal)
        || text.Contains("GeneratedServices", StringComparison.Ordinal)
        || text.Contains("Adapter", StringComparison.Ordinal)
        || text.Contains("ReadModelReader", StringComparison.Ordinal)
        || text.Contains("DomainService", StringComparison.Ordinal)
        || text.Contains("Repository", StringComparison.Ordinal);
}
