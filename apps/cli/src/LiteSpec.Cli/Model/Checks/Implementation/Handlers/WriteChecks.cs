using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation.Handlers;

/// <summary>The write check: every repository a handler, reaction or job takes belongs to an aggregate its record declares it changes or reads, and every mutating repository call a handler makes belongs to an aggregate its use case declares in writes.</summary>
/// <follows>litespec/core/backend-application#write-only-aggregates-the-record-names</follows>
/// <follows>litespec/core/use-cases#name-every-aggregate-a-use-case-writes-or-reads</follows>
internal static class WriteChecks
{
    /// <summary>The repository method names that mutate stored state: a call under one of these names writes, whatever the repository type.</summary>
    private static readonly HashSet<string> MutatingMethods = new(StringComparer.Ordinal)
    {
        "Store", "StoreAll", "StageAsync", "StageManyAsync", "RecordFacts", "Remove", "Delete",
    };

    /// <summary>Reports each repository a handler or host takes whose aggregate its record leaves undeclared in changes and reads, and each mutating repository call a handler makes whose aggregate its use case leaves undeclared in writes.</summary>
    /// <param name="model">The loaded project model that holds every record and the scanned code.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        // Each repository interface's implementing classes are looked up once, however many holders take it.
        var marked = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var handler in model.Code.Handlers)
        {
            if (handler.UseCaseId.Length == 0
                || !model.ById.TryGetValue(handler.UseCaseId, out var useCase)
                || useCase.Type != RecordTypes.UseCase)
            {
                continue;
            }

            var writes = new HashSet<string>(useCase.Ids(RecordFields.Writes), StringComparer.Ordinal);
            var declared = new HashSet<string>(writes, StringComparer.Ordinal);
            declared.UnionWith(useCase.Ids(RecordFields.Reads));

            var taken = handler.Repositories;

            if (taken is { Count: > 0 })
            {
                foreach (var repository in taken)
                {
                    if (!RepositoryDeclared(model, repository.Interface, declared, marked))
                    {
                        findings.Add(new Finding(
                            "write-undeclared",
                            $"Use case '{handler.UseCaseId}' takes repository '{repository.Interface}', whose aggregate is outside its changes and reads.",
                            repository.File,
                            repository.Line,
                            handler.UseCaseId));
                    }
                }
            }

            CheckMutatingCalls(model, handler, useCase, writes, marked, findings);
        }

        foreach (var host in HostRow.All(model))
        {
            if (host.Repositories is not { Count: > 0 }
                || host.RecordId is null
                || !model.ById.TryGetValue(host.RecordId, out var record)
                || record.Type is not (RecordTypes.Reaction or RecordTypes.Job))
            {
                continue;
            }

            var kind = record.Type == RecordTypes.Job ? "Job" : "Reaction";
            var declared = new HashSet<string>(record.Ids(RecordFields.Reads), StringComparer.Ordinal);

            foreach (var repository in host.Repositories)
            {
                if (!RepositoryDeclared(model, repository.Interface, declared, marked))
                {
                    findings.Add(new Finding(
                        "write-undeclared",
                        $"{kind} '{record.Id}' takes repository '{repository.Interface}', whose aggregate is outside its reads.",
                        repository.File,
                        repository.Line,
                        record.Id));
                }
            }
        }
    }

    /// <summary>Reports each mutating repository call in one handler file whose aggregate the use case does not declare in writes, including calls in its private and internal helpers in the same file and calls reached through a bag property.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record and implementation.</param>
    /// <param name="handler">The handler whose file is read.</param>
    /// <param name="useCase">The use case record holding writes and reads.</param>
    /// <param name="writes">The aggregate identifiers the use case declares in writes.</param>
    /// <param name="marked">The aggregates each repository interface's implementing classes name, filled as interfaces are first seen.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMutatingCalls(ProjectModel model, CodeHandler handler, Record useCase, HashSet<string> writes, Dictionary<string, List<string>> marked, List<Finding> findings)
    {
        if (TryReadTree(model, handler.File) is not { } tree)
        {
            return;
        }

        var reads = new HashSet<string>(useCase.Ids(RecordFields.Reads), StringComparer.Ordinal);
        var root = tree.GetRoot();
        var repositoryTypes = RepositoryTypesOf(root);

        foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var (method, receiver) = CalledMember(invocation);

            if (method is null || receiver is null || !MutatingMethods.Contains(method))
            {
                continue;
            }

            var face = RepositoryInterfaceOf(receiver, repositoryTypes);

            if (face is null || AggregatesOf(model, face, marked) is not { } aggregates)
            {
                continue;
            }

            if (aggregates.Any(writes.Contains))
            {
                continue;
            }

            var position = aggregates.Any(reads.Contains) ? "in reads only" : "outside its writes";
            findings.Add(new Finding(
                "write-undeclared",
                $"Use case '{handler.UseCaseId}' calls mutating repository method '{method}' on '{face}', whose aggregate is {position}, not in its writes.",
                handler.File,
                LineOf(invocation),
                handler.UseCaseId));
        }
    }

    /// <summary>
    ///     Whether the repository interface serves an aggregate the declared ids hold. The
    ///     aggregate an implementing class names in its implements mark decides; the interface
    ///     name decides only where no implementation names one.
    /// </summary>
    /// <param name="model">The loaded project model that holds every aggregate record and implementation.</param>
    /// <param name="face">The repository interface name under test.</param>
    /// <param name="declared">The aggregate identifiers the record declares in changes and reads.</param>
    /// <param name="marked">The aggregates each repository interface's implementing classes name, filled as interfaces are first seen.</param>
    /// <returns>True when the interface serves a declared aggregate or names no aggregate; otherwise false.</returns>
    private static bool RepositoryDeclared(ProjectModel model, string face, HashSet<string> declared, Dictionary<string, List<string>> marked)
    {
        var aggregates = MarkedAggregates(model, face, marked);

        if (aggregates.Count > 0)
        {
            return aggregates.Any(declared.Contains);
        }

        if (RepositoryAggregate(face) is not { } stem)
        {
            return true;
        }

        return model.RecordsByName[stem].Any(record => record.Type == RecordTypes.Aggregate && declared.Contains(record.Id));
    }

    /// <summary>The aggregate identifiers one repository interface serves, or null when the interface names no aggregate record to judge by.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record and implementation.</param>
    /// <param name="face">The repository interface name under test.</param>
    /// <param name="marked">The aggregates each repository interface's implementing classes name, filled as interfaces are first seen.</param>
    /// <returns>The aggregate identifiers the interface serves, or null when it names none.</returns>
    private static List<string>? AggregatesOf(ProjectModel model, string face, Dictionary<string, List<string>> marked)
    {
        var aggregates = MarkedAggregates(model, face, marked);

        if (aggregates.Count > 0)
        {
            return aggregates;
        }

        if (RepositoryAggregate(face) is not { } stem)
        {
            return null;
        }

        var named = model.RecordsByName[stem]
            .Where(record => record.Type == RecordTypes.Aggregate)
            .Select(record => record.Id)
            .ToList();

        return named.Count > 0 ? named : null;
    }

    /// <summary>The aggregates the implementing classes of one repository interface name in their implements marks, read once per interface.</summary>
    /// <param name="model">The loaded project model that holds each implementation element and its marks.</param>
    /// <param name="face">The repository interface whose implementations are read.</param>
    /// <param name="marked">The aggregates each repository interface's implementing classes name, filled as interfaces are first seen.</param>
    /// <returns>The aggregate identifiers the implementing classes name.</returns>
    private static List<string> MarkedAggregates(ProjectModel model, string face, Dictionary<string, List<string>> marked)
    {
        if (!marked.TryGetValue(face, out var aggregates))
        {
            aggregates = MarkedRepositoryAggregates(model, face);
            marked[face] = aggregates;
        }

        return aggregates;
    }

    /// <summary>The aggregates the classes implementing the repository interface name in their implements marks.</summary>
    /// <param name="model">The loaded project model that holds each implementation element and its marks.</param>
    /// <param name="face">The repository interface whose implementations are read.</param>
    /// <returns>The aggregate identifiers the implementing classes name in their implements marks.</returns>
    private static List<string> MarkedRepositoryAggregates(ProjectModel model, string face)
    {
        var aggregates = new List<string>();

        foreach (var implementation in model.Code.RepositoryImplementations.Where(entry => entry.Interface == face))
        {
            foreach (var element in model.Code.Elements.Where(element =>
                         element.Class == implementation.Class && element.File == implementation.File))
            {
                aggregates.AddRange(element.Marks
                    .Where(mark => mark.Verb == MarkVerb.Implements
                        && model.ById.TryGetValue(mark.RecordId, out var record)
                        && record.Type == RecordTypes.Aggregate)
                    .Select(mark => mark.RecordId));
            }
        }

        return aggregates;
    }

    /// <summary>The aggregate name a repository interface serves, in kebab-case, or null when it names none.</summary>
    /// <param name="face">The repository interface name, generic or plain.</param>
    /// <returns>The aggregate name in kebab-case, or null when the interface names no aggregate.</returns>
    private static string? RepositoryAggregate(string face)
    {
        var type = face;
        var generic = type.IndexOf('<');

        // A generic repository serves its first type argument.
        if (generic >= 0)
        {
            var args = type[(generic + 1)..].TrimEnd('>');
            type = args.Split(',')[0].Trim();

            var dot = type.LastIndexOf('.');

            if (dot >= 0)
            {
                type = type[(dot + 1)..];
            }

            return type.Length > 0 ? Naming.Kebab(type) : null;
        }

        var segment = type.LastIndexOf('.');

        if (segment >= 0)
        {
            type = type[(segment + 1)..];
        }

        if (type.StartsWith('I') && type.Length > 1 && char.IsUpper(type[1]))
        {
            type = type[1..];
        }

        if (!type.EndsWith("Repository", StringComparison.Ordinal) || type.Length <= "Repository".Length)
        {
            return null;
        }

        return Naming.Kebab(type[..^"Repository".Length]);
    }

    /// <summary>The method name and receiver expression one invocation calls on, or nulls when the invocation names no member.</summary>
    /// <param name="invocation">The invocation syntax to read.</param>
    /// <returns>The invoked method name with its receiver, either of which may be null.</returns>
    private static (string? Method, ExpressionSyntax? Receiver) CalledMember(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => (member.Name.Identifier.ValueText, (ExpressionSyntax?)member.Expression),
            MemberBindingExpressionSyntax binding => (binding.Name.Identifier.ValueText, null),
            SimpleNameSyntax simple => (simple.Identifier.ValueText, null),
            _ => (null, null),
        };

    /// <summary>The repository interface a receiver expression names: the declared type of the field, property or parameter it reads, the member name itself when it ends in Repository, or null when neither decides.</summary>
    /// <param name="receiver">The receiver expression of the mutating call.</param>
    /// <param name="repositoryTypes">The declared type of each field, property and parameter name in the file.</param>
    /// <returns>The repository interface name, or null when the receiver names none.</returns>
    private static string? RepositoryInterfaceOf(ExpressionSyntax receiver, Dictionary<string, string> repositoryTypes)
    {
        var member = receiver switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            _ => null,
        };

        if (member is null)
        {
            return null;
        }

        if (RepositoryTypeNamed(repositoryTypes, member) is { } declared)
        {
            return declared;
        }

        // A bag property such as _entryPostingRepository.ChartOfAccountsRepository names
        // its repository by the accessed member itself.
        return IsRepositoryName(member) ? member : null;
    }

    /// <summary>The declared type one receiver name reads, under its written name, its name without leading underscores, or its name with one.</summary>
    /// <param name="repositoryTypes">The declared type of each field, property and parameter name in the file.</param>
    /// <param name="member">The receiver member name as written.</param>
    /// <returns>The declared type name, or null when the name declares none.</returns>
    private static string? RepositoryTypeNamed(Dictionary<string, string> repositoryTypes, string member)
    {
        if (repositoryTypes.TryGetValue(member, out var declared))
        {
            return declared;
        }

        var trimmed = member.TrimStart('_');

        if (trimmed.Length > 0 && repositoryTypes.TryGetValue(trimmed, out declared))
        {
            return declared;
        }

        return repositoryTypes.TryGetValue("_" + trimmed, out declared) ? declared : null;
    }

    /// <summary>Whether a member name reads as a repository name: it ends in Repository past the aggregate name.</summary>
    /// <param name="member">The member name as written.</param>
    /// <returns>True when the name ends in Repository past its aggregate name.</returns>
    private static bool IsRepositoryName(string member) =>
        member.EndsWith("Repository", StringComparison.Ordinal) && member.Length > "Repository".Length;

    /// <summary>The declared type of each field, property, event and parameter name in one syntax tree, by name.</summary>
    /// <param name="root">The syntax root to read.</param>
    /// <returns>The simple declared type name of each declared name.</returns>
    private static Dictionary<string, string> RepositoryTypesOf(SyntaxNode root)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        void Add(string name, TypeSyntax? type)
        {
            if (name.Length == 0 || type is null)
            {
                return;
            }

            var simple = SimpleTypeName(type);
            var trimmed = name.TrimStart('_');
            types.TryAdd(name, simple);

            if (trimmed.Length > 0)
            {
                types.TryAdd(trimmed, simple);
                types.TryAdd("_" + trimmed, simple);
            }
        }

        void AddParameters(ParameterListSyntax? parameters)
        {
            if (parameters is null)
            {
                return;
            }

            foreach (var parameter in parameters.Parameters)
            {
                Add(parameter.Identifier.ValueText, parameter.Type);
            }
        }

        foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            AddParameters(type.ParameterList);

            foreach (var member in type.Members)
            {
                switch (member)
                {
                    case FieldDeclarationSyntax field:
                        foreach (var variable in field.Declaration.Variables)
                        {
                            Add(variable.Identifier.ValueText, field.Declaration.Type);
                        }

                        break;
                    case EventFieldDeclarationSyntax fieldEvent:
                        foreach (var variable in fieldEvent.Declaration.Variables)
                        {
                            Add(variable.Identifier.ValueText, fieldEvent.Declaration.Type);
                        }

                        break;
                    case PropertyDeclarationSyntax property:
                        Add(property.Identifier.ValueText, property.Type);
                        break;
                    case ConstructorDeclarationSyntax constructor:
                        AddParameters(constructor.ParameterList);
                        break;
                    case MethodDeclarationSyntax method:
                        AddParameters(method.ParameterList);
                        break;
                }
            }
        }

        foreach (var local in root.DescendantNodes().OfType<LocalFunctionStatementSyntax>())
        {
            AddParameters(local.ParameterList);
        }

        return types;
    }

    /// <summary>The simple name of one declared type: its last namespace segment, keeping any type arguments.</summary>
    /// <param name="type">The declared type syntax.</param>
    /// <returns>The simple type name as written.</returns>
    private static string SimpleTypeName(TypeSyntax type)
    {
        var text = type.ToString().Trim();
        var generic = text.IndexOf('<');

        if (generic >= 0)
        {
            var head = text[..generic];
            var segment = head.LastIndexOf('.');

            return segment >= 0 ? head[(segment + 1)..] + text[generic..] : text;
        }

        var dot = text.LastIndexOf('.');

        return dot >= 0 ? text[(dot + 1)..] : text;
    }

    /// <summary>Reads one syntax tree from the model's parsed trees, or parses the file when the model holds none for it.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="file">The code file.</param>
    /// <returns>The syntax tree, or null when the file cannot be read.</returns>
    private static SyntaxTree? TryReadTree(ProjectModel model, string file)
    {
        if (file.Length == 0)
        {
            return null;
        }

        if (model.SourceTrees.TryGetValue(file, out var cached))
        {
            return cached;
        }

        try
        {
            return File.Exists(file) ? CSharpSyntaxTree.ParseText(File.ReadAllText(file)) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The 1-based line of one syntax node.</summary>
    /// <param name="node">The syntax node to locate.</param>
    /// <returns>The 1-based line number.</returns>
    private static int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
}
