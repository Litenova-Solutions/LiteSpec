using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The aggregate transition parity check: every transition an aggregate record
///     declares is implemented by a method of its root that assigns <c>State</c> to the
///     target state record and raises the transition's declared domain event, taken
///     from its <c>event</c> when stated and otherwise from the <c>raises</c> of the use
///     case that moves the aggregate.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</follows>
internal static class AggregateTransitionParityCheck
{
    /// <summary>Reports aggregate-transition-drift.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record, each aggregate root element and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var aggregates = model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived)
            .ToList();

        if (aggregates.Count == 0)
        {
            return;
        }

        var roots = RootsOf(model);
        var declarationsByName = DeclarationsOf(model);
        var typeNames = TypeNamesOf(model);

        foreach (var aggregate in aggregates)
        {
            var transitions = aggregate.Objects(RecordFields.Transitions);

            if (transitions.Count == 0 || !roots.TryGetValue(aggregate.Id, out var root))
            {
                continue;
            }

            var owner = RootDeclarationOf(declarationsByName, root);

            if (owner is null)
            {
                continue;
            }

            // Parity is judged only once the aggregate has state code at all: a
            // {Root}State base or one of its state records, or a State member on the
            // root. An aggregate whose root exists but whose lifecycle is not written
            // with state records yet is left to aggregate-unimplemented and the state
            // parity check, not reported as transition drift here.
            if (!HasStateCode(typeNames, owner, root.Class))
            {
                continue;
            }

            var parts = new List<string>();
            var raisedByMethod = new Dictionary<MethodDeclarationSyntax, IReadOnlyList<string>>();
            var constructorAssignsByTarget = new Dictionary<string, bool>(StringComparer.Ordinal);

            foreach (var transition in transitions)
            {
                var from = Str(transition, RecordFields.From) ?? string.Empty;
                var to = Str(transition, RecordFields.To) ?? string.Empty;

                if (to.Length == 0)
                {
                    continue;
                }

                var expectedEvents = ExpectedEventsOf(model, transition);

                if (!ImplementsTransition(owner, root.Class, to, expectedEvents, raisedByMethod, constructorAssignsByTarget))
                {
                    var target = root.Class + Naming.Pascal(to) + "State";
                    var raised = expectedEvents.Count == 0
                        ? string.Empty
                        : $" and raises '{string.Join("', '", expectedEvents)}'";
                    parts.Add($"declares transition from '{from}' to '{to}' but no root method assigns State to '{target}'{raised}");
                }

            }

            if (parts.Count == 0)
            {
                continue;
            }

            findings.Add(new Finding(
                "aggregate-transition-drift",
                $"Aggregate '{aggregate.Id}' {string.Join("; ", parts)}.",
                aggregate.File, aggregate.Line, SubjectOf(aggregate)));
        }
    }

    /// <summary>The aggregate root each aggregate record carries in code: its class and file, by aggregate identifier.</summary>
    /// <param name="model">The loaded project model that holds each aggregate root element and its marks.</param>
    /// <returns>The first root element per aggregate identifier, in element order.</returns>
    private static Dictionary<string, RootFact> RootsOf(ProjectModel model)
    {
        var roots = new Dictionary<string, RootFact>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements.Where(element => element.Kind == CodeKind.AggregateRoot))
        {
            string? found = null;

            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Follows
                    || !mark.RecordId.StartsWith("aggregate/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (found is not null)
                {
                    found = null;
                    break;
                }

                found = mark.RecordId;
            }

            if (found is not null)
            {
                roots.TryAdd(found, new RootFact(element.Class, element.File));
            }
        }

        return roots;
    }

    /// <summary>Every top-level type declaration the backend trees hold, by type name, in tree order.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <returns>Each type name mapped to its declarations with the file declaring each, in tree order.</returns>
    private static Dictionary<string, List<(string File, TypeDeclarationSyntax Declaration)>> DeclarationsOf(ProjectModel model)
    {
        var byName = new Dictionary<string, List<(string File, TypeDeclarationSyntax Declaration)>>(StringComparer.Ordinal);

        foreach (var source in ReviewSources.Trees(model))
        {
            if (source.Tree.GetRoot() is CompilationUnitSyntax root)
            {
                CollectDeclarations(root.Members, source.File, byName);
            }
        }

        return byName;
    }

    /// <summary>Adds the top-level type declarations among one member list, descending through namespaces.</summary>
    /// <param name="members">The members to read.</param>
    /// <param name="file">The file the members sit in.</param>
    /// <param name="byName">The declarations collected so far, by type name.</param>
    private static void CollectDeclarations(
        SyntaxList<MemberDeclarationSyntax> members,
        string file,
        Dictionary<string, List<(string File, TypeDeclarationSyntax Declaration)>> byName)
    {
        foreach (var member in members)
        {
            switch (member)
            {
                case BaseNamespaceDeclarationSyntax space:
                    CollectDeclarations(space.Members, file, byName);
                    break;
                case TypeDeclarationSyntax declared:
                    if (!byName.TryGetValue(declared.Identifier.ValueText, out var declarations))
                    {
                        declarations = [];
                        byName[declared.Identifier.ValueText] = declarations;
                    }

                    declarations.Add((file, declared));
                    break;
            }
        }
    }

    /// <summary>The root type declaration of one aggregate, in its marked file when one tree holds it.</summary>
    /// <param name="declarationsByName">Every top-level type declaration the backend trees hold, by type name.</param>
    /// <param name="root">The aggregate root under test.</param>
    /// <returns>The root declaration in its marked file when one exists, otherwise the first declaration in tree order, or null when none exists.</returns>
    private static TypeDeclarationSyntax? RootDeclarationOf(
        Dictionary<string, List<(string File, TypeDeclarationSyntax Declaration)>> declarationsByName, RootFact root)
    {
        if (!declarationsByName.TryGetValue(root.Class, out var declarations))
        {
            return null;
        }

        foreach (var (file, declaration) in declarations)
        {
            if (file.Equals(root.File, StringComparison.Ordinal))
            {
                return declaration;
            }
        }

        return declarations[0].Declaration;
    }

    /// <summary>Every type name the backend trees declare, top-level or nested.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <returns>The declared type names, in tree order.</returns>
    private static HashSet<string> TypeNamesOf(ProjectModel model)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var source in ReviewSources.Trees(model))
        {
            if (source.Tree.GetRoot() is CompilationUnitSyntax root)
            {
                CollectTypeNames(root.Members, names);
            }
        }

        return names;
    }

    /// <summary>Adds the type names among one member list, descending through namespaces and nested types.</summary>
    /// <param name="members">The members to read.</param>
    /// <param name="names">The type names collected so far.</param>
    private static void CollectTypeNames(SyntaxList<MemberDeclarationSyntax> members, HashSet<string> names)
    {
        foreach (var member in members)
        {
            switch (member)
            {
                case BaseNamespaceDeclarationSyntax space:
                    CollectTypeNames(space.Members, names);
                    break;
                case TypeDeclarationSyntax declared:
                    names.Add(declared.Identifier.ValueText);
                    CollectTypeNames(declared.Members, names);
                    break;
            }
        }
    }

    /// <summary>Returns true when an aggregate carries any state code: its {Root}State base, a {Root}{State}State record, or a State or _state member on the root; otherwise false.</summary>
    /// <param name="typeNames">Every type name the backend trees declare.</param>
    /// <param name="owner">The root type declaration whose members are read.</param>
    /// <param name="rootName">The root type name, such as Loan.</param>
    /// <returns>True when state code exists for the aggregate; otherwise false.</returns>
    private static bool HasStateCode(HashSet<string> typeNames, TypeDeclarationSyntax owner, string rootName)
    {
        var baseName = rootName + "State";

        if (typeNames.Contains(baseName)
            || typeNames.Any(name => name.StartsWith(rootName, StringComparison.Ordinal)
                && name.EndsWith("State", StringComparison.Ordinal)
                && name.Length > baseName.Length))
        {
            return true;
        }

        return owner.Members.Any(member => member switch
        {
            PropertyDeclarationSyntax property => property.Identifier.ValueText is "State" or "_state",
            FieldDeclarationSyntax field => field.Declaration.Variables
                .Any(variable => variable.Identifier.ValueText is "State" or "_state"),
            _ => false,
        });
    }

    /// <summary>The event type names one root method raises, read once per method.</summary>
    /// <param name="method">The root method under test.</param>
    /// <param name="owner">The root type declaration declaring the method and its helpers.</param>
    /// <param name="raisedByMethod">The raised event type names already read, by method.</param>
    /// <returns>The raised event type names of the method, in source order, without duplicates.</returns>
    private static IReadOnlyList<string> RaisedEventsOf(
        MethodDeclarationSyntax method,
        TypeDeclarationSyntax owner,
        Dictionary<MethodDeclarationSyntax, IReadOnlyList<string>> raisedByMethod)
    {
        if (!raisedByMethod.TryGetValue(method, out var raised))
        {
            raised = RaisedEvents.Of(method, owner);
            raisedByMethod[method] = raised;
        }

        return raised;
    }

    /// <summary>Returns true when a root method assigns State to the target state and raises every expected event kind.</summary>
    /// <param name="owner">The root type declaration whose methods are read.</param>
    /// <param name="rootName">The root type name, such as Loan.</param>
    /// <param name="to">The target state name as the transition writes it.</param>
    /// <param name="expectedEvents">The domain event type names the method must raise, empty when none is declared.</param>
    /// <param name="raisedByMethod">The raised event type names already read, by method.</param>
    /// <param name="constructorAssignsByTarget">Whether a constructor assigns each target state already tested, by target name.</param>
    /// <returns>True when one method assigns the target state and raises at least one expected event, or any expected event when none is declared.</returns>
    private static bool ImplementsTransition(
        TypeDeclarationSyntax owner,
        string rootName,
        string to,
        List<string> expectedEvents,
        Dictionary<MethodDeclarationSyntax, IReadOnlyList<string>> raisedByMethod,
        Dictionary<string, bool> constructorAssignsByTarget)
    {
        // A factory-created aggregate assigns its initial state in its constructor and
        // raises the opening event where it builds the instance, so a constructor
        // assignment pairs with a raising method that creates the root.
        if (!constructorAssignsByTarget.TryGetValue(to, out var constructorAssigns))
        {
            constructorAssigns = owner.Members.OfType<ConstructorDeclarationSyntax>()
                .Any(constructor => AssignsTargetStateFrom(constructor, owner, rootName, to));
            constructorAssignsByTarget[to] = constructorAssigns;
        }

        if (constructorAssigns && expectedEvents.Count == 0)
        {
            return true;
        }

        foreach (var method in owner.Members.OfType<MethodDeclarationSyntax>())
        {
            if (!IsActMethod(method))
            {
                continue;
            }

            var assigns = AssignsTargetState(method, owner, rootName, to);
            var raises = expectedEvents.Count == 0
                || RaisedEventsOf(method, owner, raisedByMethod).Any(name => expectedEvents.Contains(name, StringComparer.Ordinal));

            if (raises && assigns)
            {
                return true;
            }

            if (constructorAssigns && raises && CreatesRootInstance(method, rootName))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a method is an act of the root: public, or marked, and never private; otherwise false.</summary>
    /// <param name="method">The root method under test.</param>
    /// <returns>True when the method is public or carries an implements or proves mark, and is not private; otherwise false.</returns>
    private static bool IsActMethod(MethodDeclarationSyntax method)
    {
        if (method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PrivateKeyword)))
        {
            return false;
        }

        if (method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword)))
        {
            return true;
        }

        var trivia = method.GetLeadingTrivia().ToString();

        return trivia.Contains("<implements>", StringComparison.Ordinal)
            || trivia.Contains("<proves>", StringComparison.Ordinal);
    }

    /// <summary>Returns true when a method builds an instance of the root type; otherwise false.</summary>
    /// <param name="method">The method under test.</param>
    /// <param name="rootName">The root type name, such as Loan.</param>
    /// <returns>True when the method constructs the root type, explicitly or target-typed; otherwise false.</returns>
    private static bool CreatesRootInstance(MethodDeclarationSyntax method, string rootName)
    {
        foreach (var creation in method.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
        {
            if (creation.Type is IdentifierNameSyntax plain
                && plain.Identifier.ValueText == rootName)
            {
                return true;
            }
        }

        return method.DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>().Any()
            && method.ReturnType is IdentifierNameSyntax returned
            && returned.Identifier.ValueText == rootName;
    }

    /// <summary>Returns true when a constructor or method body assigns State to the target itself or through a private helper it calls; otherwise false.</summary>
    /// <param name="scope">The constructor or method under test.</param>
    /// <param name="owner">The root type declaring the scope and its helpers.</param>
    /// <param name="rootName">The root type name, such as Loan.</param>
    /// <param name="to">The target state name as the transition writes it.</param>
    /// <returns>True when an assignment to State constructs the target state record; otherwise false.</returns>
    private static bool AssignsTargetStateFrom(
        SyntaxNode scope, TypeDeclarationSyntax owner, string rootName, string to)
    {
        if (AssignsTargetStateIn(scope, rootName, to))
        {
            return true;
        }

        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (InvocationName(invocation) is { } name)
            {
                foreach (var helper in owner.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (helper.Identifier.ValueText == name
                        && !helper.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                        && AssignsTargetStateIn(helper, rootName, to))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the method, or a private helper it calls, assigns State to the target state record; otherwise false.</summary>
    /// <param name="method">The root method under test.</param>
    /// <param name="owner">The root type declaring the method and its helpers.</param>
    /// <param name="rootName">The root type name, such as Loan.</param>
    /// <param name="to">The target state name as the transition writes it.</param>
    /// <returns>True when an assignment to State constructs the target state record; otherwise false.</returns>
    private static bool AssignsTargetState(
        MethodDeclarationSyntax method, TypeDeclarationSyntax owner, string rootName, string to)
    {
        if (AssignsTargetStateIn(method, rootName, to))
        {
            return true;
        }

        foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (InvocationName(invocation) is { } name)
            {
                foreach (var helper in owner.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (helper.Identifier.ValueText == name
                        && !helper.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                        && AssignsTargetStateIn(helper, rootName, to))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when one method or constructor body assigns State to the target state record; otherwise false.</summary>
    /// <param name="scope">The method or constructor under test.</param>
    /// <param name="rootName">The root type name, such as Loan.</param>
    /// <param name="to">The target state name as the transition writes it.</param>
    /// <returns>True when an assignment to State constructs the target state record; otherwise false.</returns>
    private static bool AssignsTargetStateIn(SyntaxNode scope, string rootName, string to)
    {
        var pascalTo = Naming.Pascal(to);

        foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (!IsStateTarget(assignment.Left))
            {
                continue;
            }

            if (assignment.Right is ObjectCreationExpressionSyntax creation
                && IsTargetStateType(creation.Type, rootName, pascalTo))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when an assignment target writes the State property or its backing field; otherwise false.</summary>
    /// <param name="target">The assignment target under test.</param>
    /// <returns>True when the target is State or _state, plain or through this; otherwise false.</returns>
    private static bool IsStateTarget(ExpressionSyntax target) => target switch
    {
        IdentifierNameSyntax plain => plain.Identifier.ValueText is "State" or "_state",
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText is "State" or "_state",
        _ => false,
    };

    /// <summary>Returns true when a constructed type names the target state record; otherwise false.</summary>
    /// <param name="type">The object creation type under test.</param>
    /// <param name="rootName">The root type name, such as Loan.</param>
    /// <param name="pascalTo">The target state name in PascalCase.</param>
    /// <returns>True when the type is the root-prefixed state record or the nested case of the state base; otherwise false.</returns>
    private static bool IsTargetStateType(TypeSyntax type, string rootName, string pascalTo)
    {
        return type switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText == rootName + pascalTo + "State",
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText == pascalTo
                && qualified.Left.ToString().EndsWith(rootName + "State", StringComparison.Ordinal),
            _ => false,
        };
    }

    /// <summary>Reads the simple name an invocation calls.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>The called name, or null when the invocation calls no simple name.</returns>
    private static string? InvocationName(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            _ => null,
        };
    }

    /// <summary>The domain event type names a transition declares, in declaration order.</summary>
    /// <param name="model">The loaded project model that holds the record the transition names.</param>
    /// <param name="transition">The transition entry under test.</param>
    /// <returns>The event type names from its event field when stated, otherwise from the raises of its movedBy record; otherwise an empty list.</returns>
    private static List<string> ExpectedEventsOf(ProjectModel model, System.Text.Json.JsonElement transition)
    {
        var names = new List<string>();

        if (Str(transition, RecordFields.Event) is { Length: > 0 } stated)
        {
            AddEventTypeName(stated, names);
            return names;
        }

        if (Str(transition, RecordFields.MovedBy) is { Length: > 0 } movedBy
            && model.ById.TryGetValue(movedBy, out var mover))
        {
            foreach (var raised in mover.Strings(RecordFields.Raises))
            {
                AddEventTypeName(raised, names);
            }
        }

        return names;
    }

    /// <summary>Adds the domain event type name of one declared event, as an identifier or a type name.</summary>
    /// <param name="declared">The declared event identifier or type name.</param>
    /// <param name="names">The event type names collected so far.</param>
    private static void AddEventTypeName(string declared, List<string> names)
    {
        string? typeName = null;

        if (declared.Contains('/', StringComparison.Ordinal))
        {
            if (Identifiers.TrySplit(declared, out _, out var home, out var name)
                && home is { Length: > 0 } && name.Length > 0)
            {
                typeName = SyncConventions.DomainEventTypeNameOf(home, name);
            }
        }
        else
        {
            typeName = declared;
        }

        if (typeName is { Length: > 0 } && !names.Contains(typeName, StringComparer.Ordinal))
        {
            names.Add(typeName);
        }
    }

    /// <summary>One aggregate root element: its class and the file that declares it.</summary>
    /// <param name="Class">The root type name, such as Loan.</param>
    /// <param name="File">The absolute file path of the root declaration.</param>
    private sealed record RootFact(string Class, string File);
}
