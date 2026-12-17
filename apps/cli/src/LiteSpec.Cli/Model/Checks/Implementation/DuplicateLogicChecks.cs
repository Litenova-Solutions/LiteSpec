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

        var (bodies, helperBodies) = ReadBodies(model, helpers);
        var changed = ModelBuilder.ChangedFilesOf(model);

        if (duplicates)
        {
            foreach (var group in bodies.GroupBy(entry => entry.Hash, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                var places = group.OrderBy(entry => entry.File, StringComparer.Ordinal).ThenBy(entry => entry.Line).ToList();

                if (places.Select(entry => entry.Folder).Distinct(StringComparer.Ordinal).Count() < 2)
                {
                    continue;
                }

                if (changed is not null && !places.Any(entry => changed.Contains(entry.File)))
                {
                    continue;
                }

                var first = places[0];
                var listed = string.Join(", ", places.Select(entry => PlaceOf(model.Config.Root, entry)));

                var isInfrastructure = places.All(entry =>
                    entry.File.Replace('\\', '/').Contains("/Infrastructure/Persistence/", StringComparison.OrdinalIgnoreCase));

                var suggestion = isInfrastructure
                    ? "extract a shared helper in Platform/ and call it from each site."
                    : "move the logic to its one home (the aggregate, a domain service, or the rulebook model) and call it from each slice.";

                findings.Add(new Finding(
                    "logic-duplicate",
                    $"The same method body appears in {places.Count} folders ({listed}); {suggestion}",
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
        var changed = ModelBuilder.ChangedFilesOf(model);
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

            if (changed is not null && !places.Any(entry => changed.Contains(entry.File)))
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
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="needHelpers">Whether the private handler helpers are read beside the compared bodies.</param>
    /// <returns>Each compared body and each private handler helper, in file order.</returns>
    private static (List<ComparedBody> Bodies, List<HelperBody> Helpers) ReadBodies(ProjectModel model, bool needHelpers)
    {
        var sources = ReviewSources.Trees(model);

        // Each file reads on its own slot, so the files run in parallel into one slot each,
        // and the slots join in file order, which keeps the findings stable between runs.
        var bodies = new List<ComparedBody>[sources.Count];
        var helpers = new List<HelperBody>[sources.Count];

        Parallel.For(0, sources.Count, index =>
        {
            var read = BodiesAndHelpersOf(model.Config, sources[index], needHelpers);
            bodies[index] = read.Bodies;
            helpers[index] = read.Helpers;
        });

        return ([.. bodies.SelectMany(own => own)], [.. helpers.SelectMany(own => own)]);
    }

    /// <summary>Reads the compared method bodies and the private handler helpers of one backend file.</summary>
    /// <param name="config">The consumer configuration naming the module projects.</param>
    /// <param name="source">The backend file with its parsed tree.</param>
    /// <param name="needHelpers">Whether the private handler helpers are read beside the compared bodies.</param>
    /// <returns>The bodies long enough to compare with the private handler helpers among them, or none when the file is generated.</returns>
    private static (List<ComparedBody> Bodies, List<HelperBody> Helpers) BodiesAndHelpersOf(ConsumerConfig config, ReviewSources.ReviewSource source, bool needHelpers)
    {
        var bodies = new List<ComparedBody>();
        var helpers = new List<HelperBody>();
        var file = source.File;
        var tree = source.Tree;

        if (GeneratedCode.IsGeneratedFileName(file))
        {
            return (bodies, helpers);
        }

        var folder = Path.GetDirectoryName(file) ?? file;
        var module = needHelpers ? SourceRoots.ModuleProjectOf(config, file) : null;
        HashSet<(string Type, string Name)>? privates = module is null ? null : new HashSet<(string Type, string Name)>();

        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            if (node is ClassDeclarationSyntax handler)
            {
                if (privates is not null)
                {
                    CollectPrivateHandlerMethods(handler, privates);
                }
            }
            else if (node is MethodDeclarationSyntax method)
            {
                if (ReadQualifyingBody(tree, method, method.Identifier, method.ParameterList, BodyOf(method), file, folder) is { } body)
                {
                    bodies.Add(body);
                }
            }
            else if (node is LocalFunctionStatementSyntax local)
            {
                if (ReadQualifyingBody(tree, local, local.Identifier, local.ParameterList, BodyOf(local), file, folder) is { } body)
                {
                    bodies.Add(body);
                }
            }
        }

        if (module is not null && privates is not null)
        {
            foreach (var body in bodies)
            {
                if (privates.Contains((body.Type, body.Name)))
                {
                    helpers.Add(new HelperBody(body.Hash, body.Name, body.Type, file, module, body.Line));
                }
            }
        }

        return (bodies, helpers);
    }

    /// <summary>Collects the private methods of one handler class into the set, by holding type and name.</summary>
    /// <param name="type">The class declaration under test.</param>
    /// <param name="privates">The set that receives each private handler method as its holding type with its name.</param>
    private static void CollectPrivateHandlerMethods(ClassDeclarationSyntax type, HashSet<(string Type, string Name)> privates)
    {
        var holder = type.Identifier.ValueText;

        if (!holder.EndsWith("Handler", StringComparison.Ordinal))
        {
            return;
        }

        foreach (var member in type.Members)
        {
            if (member is MethodDeclarationSyntax method && IsPrivate(method))
            {
                var name = method.Identifier.ValueText;

                if (name.Length > 0)
                {
                    privates.Add((holder, name));
                }
            }
        }
    }

    /// <summary>The body a method declares: its block, or its expression when written with an arrow.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>The body node, or null when the method declares no body.</returns>
    private static SyntaxNode? BodyOf(MethodDeclarationSyntax method) =>
        (SyntaxNode?)method.Body ?? method.ExpressionBody?.Expression;

    /// <summary>The body a local function declares: its block, or its expression when written with an arrow.</summary>
    /// <param name="local">The local-function statement.</param>
    /// <returns>The body node, or null when the local function declares no body.</returns>
    private static SyntaxNode? BodyOf(LocalFunctionStatementSyntax local) =>
        (SyntaxNode?)local.Body ?? local.ExpressionBody?.Expression;

    /// <summary>Reads one body as a compared body when it meets the size thresholds and sits outside a generated type; only then is its text normalized.</summary>
    /// <param name="tree">The syntax tree holding the declaration.</param>
    /// <param name="declaration">The method or local-function declaration.</param>
    /// <param name="name">The declaration name token.</param>
    /// <param name="parameters">The declared parameters.</param>
    /// <param name="body">The body node, or null when the declaration declares none.</param>
    /// <param name="file">The file holding the body.</param>
    /// <param name="folder">The folder holding the file.</param>
    /// <returns>The compared body, or null when the declaration declares no qualifying body.</returns>
    private static ComparedBody? ReadQualifyingBody(
        SyntaxTree tree, SyntaxNode declaration, SyntaxToken name, ParameterListSyntax parameters, SyntaxNode? body, string file, string folder)
    {
        if (body is null || InGeneratedType(declaration) || !MeetsThreshold(body))
        {
            return null;
        }

        var containing = name.Parent is null
            ? ""
            : name.Parent.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault() is TypeDeclarationSyntax type
                ? type.Identifier.ValueText
                : "";

        return new ComparedBody(
            HashOf(Normalize(parameters, body)),
            name.ValueText,
            containing,
            file,
            folder,
            tree.GetLineSpan(name.Span).StartLinePosition.Line + 1);
    }

    /// <summary>Whether a body meets the size thresholds: at least the threshold statements, or at least the threshold tokens. Counting stops at each threshold.</summary>
    /// <param name="body">The body node.</param>
    /// <returns>True when the body is long enough to compare; otherwise false.</returns>
    private static bool MeetsThreshold(SyntaxNode body)
    {
        var statements = 0;

        foreach (var node in body.DescendantNodes())
        {
            if (node is StatementSyntax)
            {
                statements++;

                if (statements >= MinStatements)
                {
                    return true;
                }
            }
        }

        var tokens = 0;

        foreach (var token in body.DescendantTokens())
        {
            tokens++;

            if (tokens >= MinTokens)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the node sits in a generated or migrated type: a GeneratedCode attribute or a Migration or ModelSnapshot base on any enclosing type.</summary>
    /// <param name="node">The node whose enclosing types are tested.</param>
    /// <returns>True when an enclosing type is generated or migrated.</returns>
    private static bool InGeneratedType(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is TypeDeclarationSyntax type
                && (GeneratedCode.HasGeneratedCodeAttribute(type) || GeneratedCode.IsMigration(type)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Normalizes one body: its tokens joined with single spaces, with local variable
    ///     and parameter names replaced by positional placeholders. Member names, types and
    ///     literals stay as written.
    /// </summary>
    /// <param name="parameters">The declared parameters, replaced by position.</param>
    /// <param name="body">The body node.</param>
    /// <returns>The normalized body text.</returns>
    private static string Normalize(ParameterListSyntax parameters, SyntaxNode body)
    {
        var map = Placeholders(parameters, body);
        var builder = new StringBuilder();
        var first = true;

        foreach (var token in body.DescendantTokens())
        {
            if (!first)
            {
                builder.Append(' ');
            }

            first = false;
            builder.Append(TokenText(token, map));
        }

        return builder.ToString();
    }

    /// <summary>The normalized text of one body token: its placeholder when the token declares or uses a mapped local, its written text otherwise.</summary>
    /// <param name="token">The token to normalize.</param>
    /// <param name="map">The placeholder of each declared local name.</param>
    /// <returns>The token text as the normalized body reads it.</returns>
    private static string TokenText(SyntaxToken token, Dictionary<string, string> map)
    {
        if (!token.IsKind(SyntaxKind.IdentifierToken)
            || !map.TryGetValue(token.ValueText, out var placeholder))
        {
            return token.Text;
        }

        if (token.Parent is IdentifierNameSyntax name)
        {
            return IsMemberName(name) || IsTypeName(name) ? token.Text : placeholder;
        }

        return IsLocalDeclaration(token) ? placeholder : token.Text;
    }

    /// <summary>
    ///     Maps each local variable and parameter name of one body to its positional
    ///     placeholder: parameters read $p0, $p1 and so on in declared order, and locals
    ///     read $v0, $v1 and so on in first-appearance order. A name declared twice keeps
    ///     its first placeholder.
    /// </summary>
    /// <param name="parameters">The declared parameters.</param>
    /// <param name="body">The body node.</param>
    /// <returns>The placeholder of each declared name.</returns>
    private static Dictionary<string, string> Placeholders(ParameterListSyntax parameters, SyntaxNode body)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var taken = 0;

        foreach (var parameter in parameters.Parameters)
        {
            var name = parameter.Identifier.ValueText;

            if (name.Length > 0 && !map.ContainsKey(name))
            {
                map[name] = "$p" + taken;
                taken++;
            }
        }

        var locals = 0;

        foreach (var node in body.DescendantNodes())
        {
            var name = DeclaredName(node);

            if (name is not null && name.Length > 0 && !map.ContainsKey(name))
            {
                map[name] = "$v" + locals;
                locals++;
            }
        }

        return map;
    }

    /// <summary>The local name a node declares, or null when the node declares none.</summary>
    /// <param name="node">The node under test.</param>
    /// <returns>The declared name, or null.</returns>
    private static string? DeclaredName(SyntaxNode node)
    {
        switch (node)
        {
            case VariableDeclaratorSyntax declarator:
                return declarator.Identifier.ValueText;
            case SingleVariableDesignationSyntax designation:
                return designation.Identifier.ValueText;
            case ForEachStatementSyntax each:
                return each.Identifier.ValueText;
            case CatchDeclarationSyntax caught:
                return caught.Identifier.ValueText;
            case ParameterSyntax parameter:
                return parameter.Identifier.ValueText;
            case FromClauseSyntax from:
                return from.Identifier.ValueText;
            case LetClauseSyntax let:
                return let.Identifier.ValueText;
            case JoinClauseSyntax join:
                return join.Identifier.ValueText;
            default:
                return null;
        }
    }

    /// <summary>Whether the name use names a member: the name of a member access or member binding, which stays as written.</summary>
    /// <param name="node">The name use.</param>
    /// <returns>True when the name is a member name.</returns>
    private static bool IsMemberName(IdentifierNameSyntax node) =>
        (node.Parent is MemberAccessExpressionSyntax access && access.Name == node)
        || (node.Parent is MemberBindingExpressionSyntax binding && binding.Name == node);

    /// <summary>Whether the name use names a type: a declared, created, cast, tested or qualified type, which stays as written.</summary>
    /// <param name="node">The name use.</param>
    /// <returns>True when the name is a type name.</returns>
    private static bool IsTypeName(IdentifierNameSyntax node)
    {
        switch (node.Parent)
        {
            case VariableDeclarationSyntax declaration when declaration.Type == node:
            case ParameterSyntax parameter when parameter.Type == node:
            case MethodDeclarationSyntax method when method.ReturnType == node:
            case ObjectCreationExpressionSyntax created when created.Type == node:
            case CastExpressionSyntax cast when cast.Type == node:
            case TypeOfExpressionSyntax:
            case DefaultExpressionSyntax:
            case SizeOfExpressionSyntax:
            case TypeArgumentListSyntax:
            case NullableTypeSyntax:
            case ArrayTypeSyntax:
            case QualifiedNameSyntax:
            case AliasQualifiedNameSyntax:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Whether the token declares a local: a variable, parameter, loop, catch, designation or query name, which reads its placeholder.</summary>
    /// <param name="token">The token under test.</param>
    /// <returns>True when the token declares a local.</returns>
    private static bool IsLocalDeclaration(SyntaxToken token)
    {
        switch (token.Parent)
        {
            case VariableDeclaratorSyntax declarator when declarator.Identifier == token:
            case SingleVariableDesignationSyntax designation when designation.Identifier == token:
            case ForEachStatementSyntax each when each.Identifier == token:
            case CatchDeclarationSyntax caught when caught.Identifier == token:
            case ParameterSyntax parameter when parameter.Identifier == token:
            case FromClauseSyntax from when from.Identifier == token:
            case LetClauseSyntax let when let.Identifier == token:
            case JoinClauseSyntax join when join.Identifier == token:
                return true;
            default:
                return false;
        }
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
        Convert.ToHexString(Sha256.Hash(Encoding.UTF8.GetBytes(normalized)).AsSpan(0, 8)).ToLowerInvariant();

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
