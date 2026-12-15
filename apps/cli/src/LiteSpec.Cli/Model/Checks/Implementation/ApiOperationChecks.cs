using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>The API operation checks: every published operation has a unique operation id, names the use case it runs, matches the use case's declared HTTP contract, and every declared MCP tool is mounted.</summary>
/// <follows>litespec/core/backend-api#name-the-use-case-on-every-published-operation</follows>
internal static class ApiOperationChecks
{
    /// <summary>Runs the API operation checks.</summary>
    /// <param name="model">The loaded project model that holds every record and the scanned code.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        CheckOperationIdDuplicate(model, findings);
        CheckOperationUseCaseMismatch(model, findings);
        CheckOperationNamePascal(model, findings);
        CheckRouteDuplicate(model, findings);
        CheckMcpToolsMounted(model, findings);
        TransportContractChecks.Run(model, findings);
    }

    /// <summary>Reports a WithName literal that is not the PascalCase name of the use case its endpoint implements.</summary>
    /// <param name="model">The loaded project model that holds each scanned endpoint.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckOperationNamePascal(ProjectModel model, List<Finding> findings)
    {
        foreach (var endpoint in model.Code.Endpoints
            .Where(endpoint => endpoint.Operation.Length > 0 && endpoint.UseCaseId.Length > 0)
            .OrderBy(endpoint => endpoint.File, StringComparer.Ordinal)
            .ThenBy(endpoint => endpoint.Line))
        {
            var expected = Naming.Pascal(Naming.UseCaseStem(endpoint.UseCaseId));

            if (!string.Equals(endpoint.Operation, expected, StringComparison.Ordinal))
            {
                findings.Add(new Finding(
                    "operation-use-case-drift",
                    $"WithName '{endpoint.Operation}' on '{endpoint.File}' does not equal the PascalCase name '{expected}' of use case '{endpoint.UseCaseId}'.",
                    endpoint.File,
                    endpoint.Line,
                    endpoint.UseCaseId));
            }
        }
    }

    /// <summary>Reports endpoints that map the same HTTP method and normalized route template, across every module.</summary>
    /// <param name="model">The loaded project model that holds each scanned endpoint.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRouteDuplicate(ProjectModel model, List<Finding> findings)
    {
        var trees = new Dictionary<string, SyntaxTree?>(StringComparer.Ordinal);

        // The endpoint reader records only the MapGet or MapPost literal, so the full
        // route of an endpoint mapped on a MapGroup is its group prefix joined to
        // that literal. Two endpoints collide only when their full routes collide.
        string FullRouteOf(EndpointOperation endpoint)
        {
            if (!trees.TryGetValue(endpoint.File, out var tree))
            {
                try
                {
                    tree = CSharpSyntaxTree.ParseText(File.ReadAllText(endpoint.File), path: endpoint.File);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    tree = null;
                }

                trees.Add(endpoint.File, tree);
            }

            if (tree is null)
            {
                return endpoint.Route;
            }

            var wanted = "Map" + endpoint.Method;

            foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1 != endpoint.Line
                    || !string.Equals(CalledNameOf(invocation), wanted, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(FirstLiteralOf(invocation), endpoint.Route, StringComparison.Ordinal))
                {
                    continue;
                }

                return JoinRoute(PrefixOf(ReceiverOf(invocation), invocation, []), endpoint.Route);
            }

            return endpoint.Route;
        }

        var routed = model.Code.Endpoints
            .Where(endpoint => endpoint.Method.Length > 0 && endpoint.Route.Length > 0)
            .Select(endpoint => (Endpoint: endpoint, Full: FullRouteOf(endpoint)))
            .ToList();
        var groups = routed
            .GroupBy(
                pair => pair.Endpoint.Method.ToUpperInvariant() + " " + NormalizeRoute(pair.Full).ToLowerInvariant(),
                StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key, StringComparer.Ordinal);

        foreach (var group in groups)
        {
            var members = group
                .OrderBy(pair => pair.Endpoint.File, StringComparer.Ordinal)
                .ThenBy(pair => pair.Endpoint.Line)
                .ToList();
            var first = members[0].Endpoint;

            foreach (var pair in members.Skip(1))
            {
                var endpoint = pair.Endpoint;
                findings.Add(new Finding(
                    "route-duplicate",
                    $"Endpoint '{endpoint.Method.ToUpperInvariant()} {pair.Full}' on '{endpoint.File}' duplicates the route mapped by '{first.File}' for use case '{(first.UseCaseId.Length > 0 ? first.UseCaseId : "an unmarked endpoint")}'.",
                    endpoint.File,
                    endpoint.Line,
                    endpoint.UseCaseId.Length > 0 ? endpoint.UseCaseId : null));
            }
        }
    }

    /// <summary>Joins a MapGroup prefix and a mapped route literal into one route template.</summary>
    /// <param name="prefix">The group prefix, or empty when the endpoint maps on the app directly.</param>
    /// <param name="route">The route literal the endpoint maps.</param>
    /// <returns>The joined route template.</returns>
    private static string JoinRoute(string prefix, string route) =>
        prefix.Length == 0
            ? route
            : prefix.TrimEnd('/') + (route.StartsWith('/') ? route : "/" + route);

    /// <summary>The name an invocation calls, or null when it calls no name.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>The called name, or null.</returns>
    private static string? CalledNameOf(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            _ => null,
        };

    /// <summary>The first string literal argument of an invocation, or null when it carries none.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>The literal text, or null.</returns>
    private static string? FirstLiteralOf(InvocationExpressionSyntax invocation)
    {
        var first = invocation.ArgumentList.Arguments.FirstOrDefault();

        return first?.Expression is LiteralExpressionSyntax literal
            && literal.Token.Value is string text
                ? text
                : null;
    }

    /// <summary>The receiver expression an invocation is called on, or null for a bare call.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>The receiver expression, or null.</returns>
    private static ExpressionSyntax? ReceiverOf(InvocationExpressionSyntax invocation) =>
        (invocation.Expression as MemberAccessExpressionSyntax)?.Expression;

    /// <summary>The MapGroup prefix an expression carries: through chained calls such as WithTags, through nested MapGroup calls, and through the local that holds the group.</summary>
    /// <param name="expression">The receiver expression to read.</param>
    /// <param name="context">The endpoint mapping invocation, whose enclosing method holds the group local.</param>
    /// <param name="seen">The local names already followed, guarding a cyclic group local.</param>
    /// <returns>The joined group prefix, or empty when the expression carries none.</returns>
    private static string PrefixOf(ExpressionSyntax? expression, InvocationExpressionSyntax context, HashSet<string> seen)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        switch (current)
        {
            case InvocationExpressionSyntax invocation:
                var receiver = ReceiverOf(invocation);
                var prefix = PrefixOf(receiver, context, seen);

                return CalledNameOf(invocation) == "MapGroup" && FirstLiteralOf(invocation) is { } literal
                    ? JoinRoute(prefix, literal)
                    : prefix;
            case IdentifierNameSyntax plain:
                var name = plain.Identifier.ValueText;

                return seen.Add(name) && InitializerOf(context, name) is { } initializer
                    ? PrefixOf(initializer, context, seen)
                    : string.Empty;
            default:
                return string.Empty;
        }
    }

    /// <summary>The initializer a local of the enclosing method holds: its declaration initializer, else its last assignment before the context call.</summary>
    /// <param name="context">The endpoint mapping invocation.</param>
    /// <param name="name">The local name to resolve.</param>
    /// <returns>The initializer expression, or null when the method holds no such local.</returns>
    private static ExpressionSyntax? InitializerOf(InvocationExpressionSyntax context, string name)
    {
        var scope = context.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();

        if (scope is null)
        {
            return null;
        }

        foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (declarator.Identifier.ValueText == name && declarator.Initializer is not null)
            {
                return declarator.Initializer.Value;
            }
        }

        ExpressionSyntax? assigned = null;

        foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                && assignment.Left is IdentifierNameSyntax plain
                && plain.Identifier.ValueText == name
                && assignment.SpanStart < context.SpanStart)
            {
                assigned = assignment.Right;
            }
        }

        return assigned;
    }

    /// <summary>Reports two endpoints declaring one operation id; the host refuses to start with both.</summary>
    /// <param name="model">The loaded project model that holds each scanned endpoint.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckOperationIdDuplicate(ProjectModel model, List<Finding> findings)
    {
        var groups = model.Code.Endpoints
            .Where(endpoint => endpoint.Operation.Length > 0)
            .GroupBy(endpoint => endpoint.Operation, StringComparer.Ordinal)
            .Where(group => group.Count() > 1);

        foreach (var group in groups)
        {
            foreach (var endpoint in group.Skip(1))
            {
                findings.Add(new Finding(
                    "operation-id-duplicate",
                    $"Operation id '{group.Key}' on '{endpoint.Method} {endpoint.Route}' is declared by another endpoint too.",
                    endpoint.File,
                    endpoint.Line,
                    endpoint.UseCaseId));
            }
        }
    }

    /// <summary>The HTTP method keys a path item holds; other keys carry parameters, not operations.</summary>
    private static readonly HashSet<string> ContractMethods = new(StringComparer.Ordinal)
    {
        "get", "put", "post", "delete", "options", "head", "patch", "trace",
    };

    /// <summary>Reports a published operation whose use-case extension is missing or names another use case.</summary>
    /// <param name="model">The loaded project model that holds each endpoint and the contract path.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckOperationUseCaseMismatch(ProjectModel model, List<Finding> findings)
    {
        var contract = model.Config.ContractPath;

        if (string.IsNullOrEmpty(contract))
        {
            return;
        }

        var uses = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);

        foreach (var endpoint in model.Code.Endpoints)
        {
            if (endpoint.Operation.Length == 0 || endpoint.UseCaseId.Length == 0)
            {
                continue;
            }

            if (!uses.TryGetValue(endpoint.Operation, out var set))
            {
                set = new SortedSet<string>(StringComparer.Ordinal);
                uses[endpoint.Operation] = set;
            }

            set.Add(endpoint.UseCaseId);
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(File.ReadAllBytes(contract));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            var detail = exception.Message.Trim().TrimEnd('.');

            findings.Add(new Finding(
                "operation-use-case-drift",
                $"Contract '{PathText.Relative(model.Config.Root, contract)}' is unreadable: {(detail.Length > 0 ? detail : "an unknown error")}.",
                contract,
                1,
                null));
            return;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                findings.Add(new Finding(
                    "operation-use-case-drift",
                    $"Contract '{PathText.Relative(model.Config.Root, contract)}' is unreadable: the document is not an object.",
                    contract,
                    1,
                    null));
                return;
            }

            if (!document.RootElement.TryGetProperty(RecordFields.Paths, out var paths))
            {
                return;
            }

            if (paths.ValueKind != JsonValueKind.Object)
            {
                findings.Add(new Finding(
                    "operation-use-case-drift",
                    $"Contract '{PathText.Relative(model.Config.Root, contract)}' is unreadable: the 'paths' value is not an object.",
                    contract,
                    1,
                    null));
                return;
            }

            var contractOperations = new Dictionary<string, List<(string Method, string Path)>>(StringComparer.Ordinal);
            var published = new List<(string Method, string Path, string? OperationId, string? Extension)>();

            foreach (var pathItem in paths.EnumerateObject())
            {
                if (pathItem.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                foreach (var method in pathItem.Value.EnumerateObject())
                {
                    if (!ContractMethods.Contains(method.Name)
                        || method.Value.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var extension = method.Value.TryGetProperty("x-litespec-use-case", out var carried)
                        && carried.ValueKind == JsonValueKind.String
                            ? carried.GetString()
                            : null;

                    if (extension is { Length: > 0 })
                    {
                        if (!contractOperations.TryGetValue(extension, out var entries))
                        {
                            entries = [];
                            contractOperations[extension] = entries;
                        }

                        entries.Add((method.Name, pathItem.Name));
                    }

                    var declaredId = method.Value.TryGetProperty("operationId", out var named)
                        && named.ValueKind == JsonValueKind.String
                        && named.GetString() is { Length: > 0 } operationText
                            ? operationText
                            : null;
                    published.Add((method.Name, pathItem.Name, declaredId, extension is { Length: > 0 } ? extension : null));

                    if (declaredId is null || !uses.TryGetValue(declaredId, out var useCases))
                    {
                        continue;
                    }

                    var operationId = declaredId;

                    foreach (var useCase in useCases)
                    {
                        if (extension is null)
                        {
                            findings.Add(new Finding(
                                "operation-use-case-drift",
                                $"Operation '{operationId}' carries no x-litespec-use-case; its endpoint implements '{useCase}'.",
                                contract,
                                1,
                                useCase));
                        }
                        else if (!string.Equals(extension, useCase, StringComparison.Ordinal))
                        {
                            findings.Add(new Finding(
                                "operation-use-case-drift",
                                $"Operation '{operationId}' names '{extension}' in x-litespec-use-case, but its endpoint implements '{useCase}'.",
                                contract,
                                1,
                                useCase));
                        }
                    }
                }
            }

            CheckPublishedOperations(model, contract, published, uses, findings);
            CheckOpenApiUseCaseParity(model, contract, contractOperations, findings);
        }
    }

    /// <summary>Reports each published operation whose operationId matches no scanned WithName literal, or differs from the PascalCase name of the use case it names.</summary>
    /// <param name="model">The loaded project model that holds the project root.</param>
    /// <param name="contract">The absolute OpenAPI contract path.</param>
    /// <param name="published">Each published operation with its method, path, operationId and use-case extension.</param>
    /// <param name="uses">The use cases each scanned WithName literal implements, by operation id.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPublishedOperations(
        ProjectModel model,
        string contract,
        List<(string Method, string Path, string? OperationId, string? Extension)> published,
        Dictionary<string, SortedSet<string>> uses,
        List<Finding> findings)
    {
        foreach (var operation in published)
        {
            var shown = $"{operation.Method.ToUpperInvariant()} {operation.Path}";

            if (operation.OperationId is null)
            {
                findings.Add(new Finding(
                    "operation-use-case-drift",
                    $"Published operation '{shown}' carries no operationId, so no scanned endpoint WithName matches it.",
                    contract,
                    1,
                    operation.Extension));
                continue;
            }

            if (!uses.ContainsKey(operation.OperationId))
            {
                findings.Add(new Finding(
                    "operation-use-case-drift",
                    $"Published operation '{shown}' names operationId '{operation.OperationId}', which matches no scanned endpoint WithName.",
                    contract,
                    1,
                    operation.Extension));
                continue;
            }

            if (operation.Extension is { Length: > 0 })
            {
                var expected = Naming.Pascal(Naming.UseCaseStem(operation.Extension));

                if (!string.Equals(operation.OperationId, expected, StringComparison.Ordinal))
                {
                    findings.Add(new Finding(
                        "operation-use-case-drift",
                        $"Published operation '{shown}' names operationId '{operation.OperationId}', which does not equal the PascalCase name '{expected}' of use case '{operation.Extension}'.",
                        contract,
                        1,
                        operation.Extension));
                }
            }
        }
    }

    /// <summary>Reports each use case whose declared http method or route differs from its published OpenAPI operation.</summary>
    /// <param name="model">The loaded project model that holds every use case record.</param>
    /// <param name="contract">The absolute OpenAPI contract path.</param>
    /// <param name="contractOperations">The OpenAPI operations grouped by x-litespec-use-case.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckOpenApiUseCaseParity(
        ProjectModel model,
        string contract,
        Dictionary<string, List<(string Method, string Path)>> contractOperations,
        List<Finding> findings)
    {
        var candidates = model.RecordsOfType(RecordTypes.UseCase)
            .Where(record => record.Raw.ValueKind == JsonValueKind.Object
                && record.Raw.TryGetProperty(RecordFields.Http, out var http)
                && http.ValueKind == JsonValueKind.Object)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .ToList();
        var found = new Finding?[candidates.Count];

        if (candidates.Count > 64)
        {
            Parallel.For(
                0,
                candidates.Count,
                index => found[index] = ParityFinding(model, contract, contractOperations, candidates[index]));
        }
        else
        {
            for (var index = 0; index < candidates.Count; index++)
            {
                found[index] = ParityFinding(model, contract, contractOperations, candidates[index]);
            }
        }

        foreach (var finding in found)
        {
            if (finding is not null)
            {
                findings.Add(finding);
            }
        }
    }

    /// <summary>The drift finding one use case raises against the contract, or null when its declared HTTP operation matches.</summary>
    /// <param name="model">The loaded project model that holds the project root.</param>
    /// <param name="contract">The absolute OpenAPI contract path.</param>
    /// <param name="contractOperations">The OpenAPI operations grouped by x-litespec-use-case.</param>
    /// <param name="useCase">The use case record whose declared HTTP method and route are judged.</param>
    /// <returns>The drift finding, or null when the use case declares no HTTP operation or a matching one is published.</returns>
    private static Finding? ParityFinding(
        ProjectModel model,
        string contract,
        Dictionary<string, List<(string Method, string Path)>> contractOperations,
        Record useCase)
    {
        var http = useCase.Raw.GetProperty(RecordFields.Http);
        var declaredMethod = http.TryGetProperty(RecordFields.Method, out var methodNode) && methodNode.ValueKind == JsonValueKind.String
            ? methodNode.GetString()
            : null;
        var declaredRoute = http.TryGetProperty(RecordFields.Route, out var routeNode) && routeNode.ValueKind == JsonValueKind.String
            ? routeNode.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(declaredMethod) && string.IsNullOrWhiteSpace(declaredRoute))
        {
            return null;
        }

        if (!contractOperations.TryGetValue(useCase.Id, out var operations) || operations.Count == 0)
        {
            return new Finding(
                "openapi-contract-drift",
                $"Use case '{useCase.Id}' declares HTTP '{declaredMethod} {declaredRoute}', which is missing from '{PathText.Relative(model.Config.Root, contract)}'.",
                contract,
                1,
                useCase.Id);
        }

        var expectedRoute = NormalizeRoute(declaredRoute);

        var matched = operations.Any(op =>
            (string.IsNullOrWhiteSpace(declaredMethod) || string.Equals(op.Method, declaredMethod, StringComparison.OrdinalIgnoreCase))
            && (expectedRoute.Length == 0 || string.Equals(NormalizeRoute(op.Path), expectedRoute, StringComparison.OrdinalIgnoreCase)));

        if (matched)
        {
            return null;
        }

        var actual = string.Join(", ", operations.Select(op => $"{op.Method.ToUpperInvariant()} {op.Path}"));

        return new Finding(
            "openapi-contract-drift",
            $"Use case '{useCase.Id}' declares HTTP '{declaredMethod} {declaredRoute}', but '{PathText.Relative(model.Config.Root, contract)}' publishes {actual}.",
            contract,
            1,
            useCase.Id);
    }

    /// <summary>Normalizes a route template by stripping ASP.NET Core inline parameter constraints and trailing slashes.</summary>
    /// <param name="route">The route template.</param>
    /// <returns>The normalized route template.</returns>
    private static string NormalizeRoute(string? route)
    {
        if (string.IsNullOrWhiteSpace(route))
        {
            return "";
        }

        var stripped = RouteConstraintRegex.Replace(route.Trim(), "{$1}");
        return stripped.Length > 1 ? stripped.TrimEnd('/') : stripped;
    }

    /// <summary>Matches an inline route parameter constraint such as {id:guid}.</summary>
    private static readonly Regex RouteConstraintRegex =
        new(@"\{([A-Za-z0-9_]+):[^}]+\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Reports each use case declaring an MCP tool name when the ai-mcp extension is enabled and no backend code mounts that tool.</summary>
    /// <param name="model">The loaded project model that holds every record and backend root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMcpToolsMounted(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Extensions.Contains("ai-mcp", StringComparer.Ordinal))
        {
            return;
        }

        var declared = new List<(Record UseCase, string Tool)>();

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase)
            .Where(record => record.Raw.ValueKind == JsonValueKind.Object
                && record.Raw.TryGetProperty(RecordFields.Mcp, out var mcpNode)
                && mcpNode.ValueKind == JsonValueKind.Object)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var mcp = useCase.Raw.GetProperty(RecordFields.Mcp);

            if (mcp.TryGetProperty("tool", out var toolNode)
                && toolNode.ValueKind == JsonValueKind.String
                && toolNode.GetString() is { Length: > 0 } tool)
            {
                declared.Add((useCase, tool));
            }
        }

        if (declared.Count == 0)
        {
            return;
        }

        var backendRoots = model.Config.ModulesRoots
            .Concat(model.Config.WebApiRoots)
            .Concat(model.Config.WorkerRoots)
            .Append(model.Config.PlatformRoot)
            .Where(path => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (backendRoots.Count == 0)
        {
            return;
        }

        var files = backendRoots
            .SelectMany(root => FileWalk.Walk(root, file =>
                string.Equals(Path.GetExtension(file), ".cs", StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var read = new string?[files.Count];

        Parallel.For(
            0,
            files.Count,
            index =>
            {
                try
                {
                    var text = File.ReadAllText(files[index]);
                    if (text.Contains("mcp", StringComparison.OrdinalIgnoreCase))
                    {
                        read[index] = text;
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                }
            });

        var contents = new List<string>(files.Count);

        foreach (var text in read)
        {
            if (text is not null)
            {
                contents.Add(text);
            }
        }

        foreach (var (useCase, tool) in declared)
        {
            var quoted = $"\"{tool}\"";
            var mounted = contents.Any(text => text.Contains(quoted, StringComparison.Ordinal));

            if (!mounted)
            {
                findings.Add(new Finding(
                    "mcp-tool-unmounted",
                    $"Use case '{useCase.Id}' declares MCP tool '{tool}', which no backend MCP endpoint mounts.",
                    useCase.File,
                    useCase.Line,
                    useCase.Id));
            }
        }
    }
}
