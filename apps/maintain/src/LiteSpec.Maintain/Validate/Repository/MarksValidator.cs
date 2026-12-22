using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The self-mark check: every class with a method in a source project carries a
///     <c>follows</c> mark, and every <c>follows</c> and <c>proves</c> mark names a provision.
/// </summary>
/// <follows>litespec/core/maintaining#mark-the-tools-with-the-provisions-they-follow</follows>
internal sealed class MarksValidator
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="MarksValidator"/> class.
    /// </summary>
    /// <param name="context">The shared validation context.</param>
    public MarksValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>Checks the follows and proves marks of every .NET project under apps.</summary>
    /// <param name="provisionIds">The active provision identifiers.</param>
    internal void CheckMarks(HashSet<string> provisionIds)
    {

        var root = Context.Root;
        var add = Context.Add;
        var apps = Path.Combine(root, "apps");
        if (!Directory.Exists(apps))
        {
            return;
        }

        // One entry per .NET project: the folder holding its project file, and
        // whether it sits under a src/ or a tests/ folder.
        var projects = new List<(string Folder, bool Source)>();
        foreach (var area in Directory.GetDirectories(apps).OrderBy(name => name, StringComparer.Ordinal))
        {
            foreach (var (kind, source) in new[] { ("src", true), ("tests", false) })
            {
                var kindRoot = Path.Combine(area, kind);
                if (!Directory.Exists(kindRoot))
                {
                    continue;
                }

                foreach (var project in Directory.GetFiles(kindRoot, "*.csproj", SearchOption.AllDirectories).OrderBy(name => name, StringComparer.Ordinal))
                {
                    var relative = PathText.Relative(kindRoot, project);
                    if (relative.Split('/').Any(segment => segment is "bin" or "obj" or "Fixtures"))
                    {
                        continue;
                    }

                    projects.Add((Path.GetDirectoryName(project)!, source));
                }
            }
        }

        // A project folder nested inside another would scan its files twice, so
        // each file belongs to the first project that covers it and parses once,
        // whatever project that is.
        var scanned = new HashSet<string>(StringComparer.Ordinal);
        var owned = new List<string>();
        var ownedSource = new List<bool>();
        var projectFiles = new List<List<int>>();
        foreach (var (folder, source) in projects)
        {
            var files = new List<string>();
            CollectSources(folder, files);
            files.Sort(StringComparer.Ordinal);
            var mine = new List<int>();
            foreach (var file in files)
            {
                if (scanned.Add(file))
                {
                    mine.Add(owned.Count);
                    owned.Add(file);
                    ownedSource.Add(source);
                }
            }

            projectFiles.Add(mine);
        }


        // Every file parses in parallel and yields plain data: its top-level
        // classes and its follows and proves marks, in one walk of the tree. A
        // test project reports only unresolved marks, and a mark needs its verb
        // in the text, so a test file holding neither verb parses no tree at all.
        var results = new (List<(string Key, string Name, int Line, bool HasMethod, bool HasFollows, bool GeneratedAttribute)> Classes,
            List<Mark> Marks)[owned.Count];
        Parallel.ForEach(Enumerable.Range(0, owned.Count), index =>
        {
            var text = FileText.ReadText(owned[index]);
            if (!ownedSource[index]
                && text.IndexOf("follows", StringComparison.OrdinalIgnoreCase) < 0
                && text.IndexOf("proves", StringComparison.OrdinalIgnoreCase) < 0)
            {
                results[index] = ([], []);
                return;
            }

            var tree = CSharpSyntaxTree.ParseText(text);
            var classes = new List<(string Key, string Name, int Line, bool HasMethod, bool HasFollows, bool GeneratedAttribute)>();
            var marks = new List<Mark>();
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                IReadOnlyList<Mark>? nodeMarks = null;
                if (node is MemberDeclarationSyntax member && member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax or MethodDeclarationSyntax)
                {
                    nodeMarks = ReadMarks(member);
                    foreach (var mark in nodeMarks)
                    {
                        if (mark.Verb is MarkVerb.Follows or MarkVerb.Proves)
                        {
                            marks.Add(mark);
                        }
                    }
                }

                if (node is ClassDeclarationSyntax declaration && declaration.Parent is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax)
                {
                    classes.Add((
                        ClassKey(declaration),
                        declaration.Identifier.Text,
                        declaration.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
                        declaration.Members.OfType<MethodDeclarationSyntax>().Any(),
                        nodeMarks!.Any(mark => mark.Verb == MarkVerb.Follows),
                        GeneratedCode.HasGeneratedCodeAttribute(declaration)));
                }
            }

            results[index] = (classes, marks);
        });

        // Diagnostics report per project in file order, after every part of a
        // partial class has contributed its followed key.
        for (var project = 0; project < projects.Count; project++)
        {
            var source = projects[project].Source;
            var followed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var index in projectFiles[project])
            {
                foreach (var parsed in results[index].Classes)
                {
                    if (parsed.HasFollows)
                    {
                        followed.Add(parsed.Key);
                    }
                }
            }

            foreach (var index in projectFiles[project])
            {
                var file = owned[index];
                var relative = PathText.Relative(root, file);
                var generated = file.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
                    || file.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase);
                if (source && !generated)
                {
                    foreach (var parsed in results[index].Classes)
                    {
                        if (parsed.HasMethod && !followed.Contains(parsed.Key) && !parsed.GeneratedAttribute)
                        {
                            add(relative, parsed.Line, MaintainerDiagnostics.Codes.MarkMissing, $"class '{parsed.Name}' declares a method and carries no follows mark");
                        }
                    }
                }

                foreach (var mark in results[index].Marks)
                {
                    if (!provisionIds.Contains(mark.RecordId))
                    {
                        add(relative, mark.Line, MaintainerDiagnostics.Codes.MarkUnresolved, $"mark names '{mark.RecordId}', which is no provision in docs/reference/provisions.md");
                    }
                }
            }
        }
    }

    /// <summary>Collects the C# source files under a folder.</summary>
    /// <param name="folder">The folder to collect from.</param>
    /// <param name="files">The collected files.</param>
    private static void CollectSources(string folder, List<string> files)
    {
        foreach (var entry in Directory.GetFileSystemEntries(folder).OrderBy(name => name, StringComparer.Ordinal))
        {
            var name = Path.GetFileName(entry) ?? "";
            if (Directory.Exists(entry))
            {
                // Build output is never authored, and a Fixtures folder holds
                // consumer-shaped test data that can never carry a provision mark.
                if (name is "bin" or "obj" or "Fixtures")
                {
                    continue;
                }

                // Another checkout nested in this one (a worktree) is not this repository's code.
                if (Path.Exists(Path.Combine(entry, ".git")))
                {
                    continue;
                }

                CollectSources(entry, files);
            }
            else if (name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                files.Add(entry);
            }
        }
    }

    // Partial parts join by namespace plus class name across the project's files.
    /// <summary>Computes the namespace-qualified key of a class.</summary>
    /// <param name="node">The class declaration.</param>
    /// <returns>The class key.</returns>
    private static string ClassKey(ClassDeclarationSyntax node)
    {
        var namespaces = node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(current => current.Name.ToString());
        return string.Join(".", namespaces.Append(node.Identifier.Text));
    }

    // A member with no attribute list and no comment trivia carries no mark in
    // either style, so the full mark read, which builds its leading-trivia text
    // to scan it, runs only where a comment or an attribute could hold one.
    /// <summary>Reads the marks of one member, or none when nothing on it could carry one.</summary>
    /// <param name="member">The member to read.</param>
    /// <returns>The marks in source order.</returns>
    private static IReadOnlyList<Mark> ReadMarks(MemberDeclarationSyntax member)
    {
        if (member.AttributeLists.Count == 0
            && !member.GetLeadingTrivia().Any(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)))
        {
            return [];
        }

        return MarkReader.Read(member);
    }
}
