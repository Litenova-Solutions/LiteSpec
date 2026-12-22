using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>Reads every Infrastructure class implementing a domain repository interface.</summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
static class RepositoryImplementationReader
{
    /// <summary>
    ///     Reads every Infrastructure class implementing a domain repository
    ///     interface into the model, through its declared base list: the class
    ///     name, the repository interface it names, and its location. Only files
    ///     of the Infrastructure layer are read, and nested types are left out.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="file">The file.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="summary">The summary of the parsed file.</param>
    /// <param name="model">The code model a repository implementation adds to.</param>
    public static void ReadRepositoryImplementations(ConsumerConfig config, string file, SyntaxTree tree, SyntaxTreeCache.FileSummary summary, CodeFacts model)
    {
        if (SourceRoots.LayerOf(config, file) != "Infrastructure")
        {
            return;
        }

        foreach (var declared in summary.TypeDeclarations)
        {
            if (declared.Parent is TypeDeclarationSyntax || declared is InterfaceDeclarationSyntax || declared.BaseList is null)
            {
                continue;
            }

            foreach (var baseType in declared.BaseList.Types)
            {
                var face = DotnetNames.SimpleName(DotnetNames.KindOf(DotnetNames.BaseName(baseType.Type)));

                if (IsRepositoryInterface(face))
                {
                    model.RepositoryImplementations.Add(new CodeRepositoryImplementation(
                        face,
                        declared.Identifier.ValueText,
                        file,
                        tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1));
                }
            }
        }
    }

    /// <summary>Whether the name is a domain repository interface: an <c>I</c>-prefixed name ending in <c>Repository</c>.</summary>
    /// <param name="face">The interface name.</param>
    /// <returns>True when the name is a domain repository interface.</returns>
    public static bool IsRepositoryInterface(string face) =>
        face.Length > "IRepository".Length
        && face.StartsWith('I')
        && char.IsUpper(face[1])
        && face.EndsWith("Repository", StringComparison.Ordinal);

    /// <summary>
    ///     The simple names of the classes whose own constructor takes a repository: a
    ///     parameter whose kind starts with <c>I</c> and ends with <c>Repository</c>.
    /// </summary>
    /// <param name="summaries">The parsed file summaries by file path.</param>
    /// <param name="files">The files of the read, in the order the read enumerated its roots.</param>
    /// <returns>The simple names of the classes whose own constructor takes a repository.</returns>
    public static HashSet<string> RepositoryHoldersOf(
        IReadOnlyDictionary<string, SyntaxTreeCache.FileSummary> summaries, IReadOnlyList<string> files)
    {
        // Each entry reads its summary in parallel into its own slot; the union
        // below applies the slots in entry order.
        var collected = new HashSet<string>[files.Count];

        System.Threading.Tasks.Parallel.For(
            0,
            files.Count,
            index =>
            {
                var found = new HashSet<string>(StringComparer.Ordinal);

                if (summaries.TryGetValue(files[index], out var summary) && summary.HasRepository)
                {
                    foreach (var declared in summary.TypeDeclarations)
                    {
                        if (TakesRepository(declared))
                        {
                            found.Add(declared.Identifier.ValueText);
                        }
                    }
                }

                collected[index] = found;
            });

        var holders = new HashSet<string>(StringComparer.Ordinal);

        foreach (var found in collected)
        {
            holders.UnionWith(found);
        }

        return holders;
    }

    /// <summary>
    ///     Whether the type's primary or explicit constructors take a repository:
    ///     a parameter whose kind starts with <c>I</c> and ends with
    ///     <c>Repository</c>, read from the parameter types alone.
    /// </summary>
    /// <param name="declared">The type declaration.</param>
    /// <returns>True when a constructor parameter names a repository.</returns>
    static bool TakesRepository(TypeDeclarationSyntax declared)
    {
        if (declared.ParameterList is { } primary
            && primary.Parameters.Any(parameter => IsRepositoryParameter(parameter)))
        {
            return true;
        }

        return declared.Members.OfType<ConstructorDeclarationSyntax>()
            .Any(constructor => constructor.ParameterList.Parameters.Any(parameter => IsRepositoryParameter(parameter)));
    }

    /// <summary>Whether the parameter type names a repository interface.</summary>
    /// <param name="parameter">The constructor parameter.</param>
    /// <returns>True when the parameter names a repository.</returns>
    static bool IsRepositoryParameter(ParameterSyntax parameter)
    {
        if (parameter.Type is null)
        {
            return false;
        }

        var kind = DotnetNames.KindOf(DotnetNames.SimpleTypeName(parameter.Type));

        return kind.StartsWith('I') && kind.EndsWith("Repository", StringComparison.Ordinal);
    }
}
