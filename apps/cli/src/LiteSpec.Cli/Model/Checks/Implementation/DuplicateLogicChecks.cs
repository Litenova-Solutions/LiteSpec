using System.Text;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>The duplicate-logic check: one rule, calculation or projection keeps one home instead of living as a copy in two slices, and a private helper repeated across the handlers of one module keeps one home instead of living under each handler.</summary>
/// <follows>litespec/core/domain-model#keep-one-home-for-each-rule-calculation-and-projection</follows>
/// <follows>litespec/packs/dotnet/application#call-shared-logic-instead-of-copying-it</follows>
internal static class DuplicateLogicChecks
{
    /// <summary>
    ///     The smallest body the check compares, in statements: six statements is the smallest body
    ///     that carries a rule, calculation or projection worth its own home. Shorter bodies repeat by
    ///     design, a guard, a mapping, or one domain call, and comparing them would report every
    ///     handler shaped alike.
    /// </summary>
    internal const int MinStatements = 6;

    /// <summary>
    ///     The smallest body the check compares, in tokens: eighty tokens catches the same size
    ///     expressed as one long statement, such as a single projection or a long boolean test.
    ///     Below that, shared call shapes repeat by design.
    /// </summary>
    internal const int MinTokens = 80;

    /// <summary>
    ///     The fewest handlers sharing one private helper that still report: a helper repeated
    ///     across three handlers of one module has outgrown its handler and owes the module a
    ///     shared home.
    /// </summary>
    internal const int MinHandlers = 3;

    /// <summary>
    ///     Reports each method or local-function body of at least the threshold size whose normalized
    ///     text repeats in two or more different folders: the same logic lives in two slices, so one
    ///     rule keeps two homes. Same-file and same-folder repeats are not reported. Generated code
    ///     and test projects are left out. Also reports each private helper whose name and normalized
    ///     shape repeat across three or more handlers of one module.
    /// </summary>
    /// <param name="model">The loaded project model that holds the consumer configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var duplicates = model.Config.Layers.Covers("logic-duplicate", model.Config.Extensions);
        var helpers = model.Config.Layers.Covers("helper-duplicate", model.Config.Extensions);

        if (!duplicates && !helpers)
        {
            return;
        }

        var (bodies, helperBodies) = ReadBodies(model.Config);

        if (duplicates)
        {
            foreach (var group in bodies.GroupBy(entry => entry.Hash, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                var places = group.OrderBy(entry => entry.File, StringComparer.Ordinal).ThenBy(entry => entry.Line).ToList();

                if (places.Select(entry => entry.Folder).Distinct(StringComparer.Ordinal).Count() < 2)
                {
                    continue;
                }

                var first = places[0];
                var listed = string.Join(", ", places.Select(entry => PlaceOf(model.Config.Root, entry)));

                findings.Add(new Finding(
                    "logic-duplicate",
                    $"The same method body appears in {places.Count} folders ({listed}); move the logic to its one home (the aggregate, a domain service, or the rulebook model) and call it from each slice.",
                    first.File,
                    first.Line,
                    null));
            }
        }

        if (helpers)
        {
            ReportHelperDuplicates(model, helperBodies, findings);
        }
    }

    /// <summary>Reports each private helper whose name and normalized shape repeat across three or more handlers of one module, in module and name order.</summary>
    /// <param name="model">The loaded project model that holds the consumer root.</param>
    /// <param name="helperBodies">Each private handler helper of at least the threshold size.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void ReportHelperDuplicates(ProjectModel model, List<HelperBody> helperBodies, List<Finding> findings)
    {
        var groups = helperBodies
            .GroupBy(entry => (entry.Module, entry.Name, entry.Hash))
            .OrderBy(group => group.Key.Module, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Name, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Hash, StringComparer.Ordinal);

        foreach (var group in groups)
        {
            var places = group.OrderBy(entry => entry.File, StringComparer.Ordinal).ThenBy(entry => entry.Line).ToList();
            var handlers = places.Select(entry => (entry.File, entry.Type)).Distinct().Count();

            if (handlers < MinHandlers)
            {
                continue;
            }

            var first = places[0];
            var module = PathText.Relative(model.Config.Root, first.Module);
            var listed = string.Join(", ", places.Select(entry => "'" + entry.Type + "' at '" + PathText.Relative(model.Config.Root, entry.File) + ":" + entry.Line + "'"));

            findings.Add(new Finding(
                "helper-duplicate",
                $"Private helper '{first.Name}' repeats in {handlers} handlers of module '{module}' ({listed}); move it to its one home (the aggregate, a domain service, or the rulebook model) and call it from each handler.",
                first.File,
                first.Line,
                null));
        }
    }

    /// <summary>One compared body: its hash with the file, folder and line where it sits.</summary>
    /// <param name="Hash">The sixteen-hex-character hash of the normalized body text.</param>
    /// <param name="Name">The simple name of the method or local function.</param>
    /// <param name="Type">The simple name of the containing type, or empty when declared outside a type.</param>
    /// <param name="File">The file holding the body.</param>
    /// <param name="Folder">The folder holding the file.</param>
    /// <param name="Line">The 1-based line of the declaration name.</param>
    sealed record ComparedBody(string Hash, string Name, string Type, string File, string Folder, int Line);

    /// <summary>One private handler helper: its hash with the handler and module where it sits.</summary>
    /// <param name="Hash">The sixteen-hex-character hash of the normalized body text.</param>
    /// <param name="Name">The simple name of the helper method.</param>
    /// <param name="Type">The simple name of the handler type holding the helper.</param>
    /// <param name="File">The file holding the helper.</param>
    /// <param name="Module">The module project root holding the file.</param>
    /// <param name="Line">The 1-based line of the declaration name.</param>
    sealed record HelperBody(string Hash, string Name, string Type, string File, string Module, int Line);

    /// <summary>Every compared body and private handler helper of the backend: each method and local-function body of at least the threshold size that is not generated and sits outside the test projects.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>Each compared body and each private handler helper, in file order.</returns>
    private static (List<ComparedBody> Bodies, List<HelperBody> Helpers) ReadBodies(ConsumerConfig config)
    {
        var files = ReviewSources.BackendFiles(config);

        // Each file reads and parses on its own, so the files run in parallel into one slot each,
        // and the slots join in file order, which keeps the findings stable between runs.
        var bodies = new List<ComparedBody>[files.Count];
        var helpers = new List<HelperBody>[files.Count];

        Parallel.For(0, files.Count, index =>
        {
            var read = BodiesAndHelpersOf(config, files[index]);
            bodies[index] = read.Bodies;
            helpers[index] = read.Helpers;
        });

        return ([.. bodies.SelectMany(own => own)], [.. helpers.SelectMany(own => own)]);
    }

    /// <summary>Reads the compared method bodies and the private handler helpers of one backend file.</summary>
    /// <param name="config">The consumer configuration naming the module projects.</param>
    /// <param name="file">The absolute path of the file.</param>
    /// <returns>The bodies long enough to compare with the private handler helpers among them, or none when the file cannot be read or parsed or is generated.</returns>
    private static (List<ComparedBody> Bodies, List<HelperBody> Helpers) BodiesAndHelpersOf(ConsumerConfig config, string file)
    {
        var bodies = new List<ComparedBody>();
        var helpers = new List<HelperBody>();
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (bodies, helpers);
        }

        if (ReviewSources.HasAutoGeneratedMarker(text))
        {
            return (bodies, helpers);
        }

        var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview), file);

        if (tree.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
        {
            return (bodies, helpers);
        }

        var folder = Path.GetDirectoryName(file) ?? file;
        var module = SourceRoots.ModuleProjectOf(config, file);
        HashSet<(string Type, string Name)>? privates = null;

        if (module is not null)
        {
            privates = PrivateHandlerMethods(tree.GetRoot());
        }

        foreach (var body in MethodBodies.Read(tree))
        {
            if (body.Statements < MinStatements && body.Tokens < MinTokens)
            {
                continue;
            }

            var hash = HashOf(body.Normalized);
            bodies.Add(new ComparedBody(hash, body.Name, body.Type, file, folder, body.Line));

            if (module is not null && privates?.Contains((body.Type, body.Name)) == true)
            {
                helpers.Add(new HelperBody(hash, body.Name, body.Type, file, module, body.Line));
            }
        }

        return (bodies, helpers);
    }

    /// <summary>Every private method of the handler classes of one tree, by holding type and name.</summary>
    /// <param name="root">The tree root.</param>
    /// <returns>Each private handler method as its holding type with its name.</returns>
    private static HashSet<(string Type, string Name)> PrivateHandlerMethods(SyntaxNode root)
    {
        var found = new HashSet<(string Type, string Name)>();

        foreach (var type in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            var holder = type.Identifier.ValueText;

            if (!holder.EndsWith("Handler", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
            {
                if (!IsPrivate(method))
                {
                    continue;
                }

                var name = method.Identifier.ValueText;

                if (name.Length > 0)
                {
                    found.Add((holder, name));
                }
            }
        }

        return found;
    }

    /// <summary>Whether the method reads as private: it states no public, protected or internal access.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>True when the method is private, stated or by default.</returns>
    private static bool IsPrivate(MethodDeclarationSyntax method) =>
        method.Modifiers.All(modifier =>
            !modifier.IsKind(SyntaxKind.PublicKeyword)
            && !modifier.IsKind(SyntaxKind.ProtectedKeyword)
            && !modifier.IsKind(SyntaxKind.InternalKeyword));

    /// <summary>The hash of a normalized body: its sixteen-hex-character SHA-256, as the test-method hash reads.</summary>
    /// <param name="normalized">The normalized body text.</param>
    /// <returns>The sixteen-hex-character hash.</returns>
    private static string HashOf(string normalized) =>
        Convert.ToHexString(Sha256.Hash(Encoding.UTF8.GetBytes(normalized)))[..16].ToLowerInvariant();

    /// <summary>One place as the finding lists it: the method with its root-relative file and line.</summary>
    /// <param name="root">The consumer root the file is relative to.</param>
    /// <param name="body">The compared body.</param>
    /// <returns>The place text.</returns>
    private static string PlaceOf(string root, ComparedBody body)
    {
        var method = body.Type.Length > 0 ? body.Type + "." + body.Name : body.Name;

        return "'" + method + "' at '" + PathText.Relative(root, body.File) + ":" + body.Line + "'";
    }
}
