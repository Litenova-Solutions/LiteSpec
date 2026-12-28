using System.Runtime.CompilerServices;
using System.Text.Json;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>The definition check: every message declares its pipeline positions beside the message, and each declaration matches its use case record.</summary>
internal static class DefinitionChecks
{
    /// <summary>The field name holding the batch selector input in a batch audit target object.</summary>
    private const string TargetByField = "by";

    /// <summary>The one-hop static helper index each model resolves, built once per model from its parsed source trees.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, Dictionary<string, List<HelperFact>>> HelperFactsByModel = new();

    /// <summary>The backend C# files indexed once per model by simple file name so on-demand helper lookups avoid repeated full-tree scans.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, Dictionary<string, List<string>>> BackendSourceFilesByModel = new();

    /// <summary>
    ///     Reports every message without its definitions, every definition that disagrees with its use case
    ///     record: the authorization policy against access.grant, the audit declaration against audit, the
    ///     tenancy declaration against access.tenant, and the idempotency declaration against idempotency,
    ///     and every hand-enforced authorization or tenancy policy no record declares. Definitions carry no
    ///     mark; each use case's definitions are found from the message type its handler handles, in the
    ///     handler's own Application folder. A use case without a handler keeps no definition rule, and a
    ///     query keeps only authorization and tenancy. Each definition file is read as a syntax tree: only
    ///     the definition class's typed base interface and its actual declaration invocations count, so a
    ///     comment or a dead string never satisfies a position, and a raw untyped message definition is
    ///     rejected beside its typed sugar interface.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and each handler with its message type.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var handler in model.Code.Handlers)
        {
            if (handler.UseCaseId.Length == 0 || handler.MessageType.Length == 0)
            {
                continue;
            }

            if (!model.ById.TryGetValue(handler.UseCaseId, out var record)
                || record.Type != RecordTypes.UseCase
                || record.Derived)
            {
                continue;
            }

            var folder = Path.GetDirectoryName(handler.File);

            if (folder is null)
            {
                continue;
            }

            CheckAuthorization(model, handler, record, folder, findings);
            CheckAudit(model, handler, record, folder, findings);
            CheckTenancy(model, handler, record, folder, findings);
            CheckIdempotency(model, handler, record, folder, findings);
        }

        CheckHoldKeys(model, findings);
        CheckDuplicateDefinitions(model, findings);
        CheckHandPolicies(model, findings);
    }

    /// <summary>Reports each hand-written non-partial hold definition whose key template differs from its use case record's consistency.holdKey.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckHoldKeys(ProjectModel model, List<Finding> findings)
    {
        foreach (var handler in model.Code.Handlers)
        {
            if (handler.UseCaseId.Length == 0 || handler.MessageType.Length == 0)
            {
                continue;
            }

            if (!model.ById.TryGetValue(handler.UseCaseId, out var record)
                || record.Type != RecordTypes.UseCase
                || record.Derived
                || HoldKeyOf(record) is not { Length: > 0 } expectedTemplate)
            {
                continue;
            }

            var folder = Path.GetDirectoryName(handler.File);

            if (folder is null)
            {
                continue;
            }

            var definition = handler.MessageType + "HoldDefinition";
            string? file = null;

            foreach (var candidate in new[]
            {
                Path.Combine(folder, "Definitions", definition + ".cs"),
                Path.Combine(folder, definition + ".cs"),
            })
            {
                if (File.Exists(candidate))
                {
                    file = candidate;
                    break;
                }
            }

            if (file is null
                || ParseDefinition(model, file, definition) is not { Declaration: { } declaration }
                || declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
            {
                continue;
            }

            var candidates = HoldTemplatesOf(declaration);

            if (candidates.Count == 0)
            {
                continue;
            }

            var expected = EncodeKeyTemplate(SegmentsFromTemplateText(expectedTemplate));

            if (candidates.Any(candidate => candidate.Normalized == expected))
            {
                continue;
            }

            var first = candidates[0];
            findings.Add(new Finding(
                "hold-key-drift",
                $"Hold definition '{definition}' declares hold key '{first.Display}', but '{record.Id}' requires hold key '{expectedTemplate}'.",
                file,
                LineOf(first.Node),
                record.Id));
        }
    }

    /// <summary>The consistency.holdKey template the use case record states, or null when it states none.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The hold key template string, or null.</returns>
    private static string? HoldKeyOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Consistency, out var consistency)
            || consistency.ValueKind != JsonValueKind.Object
            || !consistency.TryGetProperty(RecordFields.HoldKey, out var holdKey)
            || holdKey.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return holdKey.GetString();
    }

    /// <summary>Reports each non-partial file in a Definitions folder whose generated sibling of the same stem is still present.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDuplicateDefinitions(ProjectModel model, List<Finding> findings)
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var handler in model.Code.Handlers)
        {
            if (Path.GetDirectoryName(handler.File) is { } folder)
            {
                folders.Add(folder);
            }
        }

        foreach (var folder in folders.OrderBy(path => path, StringComparer.Ordinal))
        {
            var definitions = Path.Combine(folder, "Definitions");

            if (!Directory.Exists(definitions))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(definitions, "*.cs").OrderBy(path => path, StringComparer.Ordinal))
            {
                if (file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var stem = Path.GetFileName(file)[..^".cs".Length];
                var generated = Path.Combine(definitions, stem + ".generated.cs");

                if (!File.Exists(generated) || IsPartialDefinition(model, file, stem))
                {
                    continue;
                }

                findings.Add(new Finding(
                    "definition-drift",
                    $"Definitions file '{PathText.Relative(model.Config.Root, file)}' is a non-partial duplicate of generated file '{PathText.Relative(model.Config.Root, generated)}'; keep one Definitions file per definition.",
                    file,
                    1,
                    null));
            }
        }
    }

    /// <summary>The key templates the hold selector methods of one hold definition declare, each normalized for comparison with its display text and node.</summary>
    /// <param name="declaration">The hold definition class declaration.</param>
    /// <returns>The declared key templates in declaration order.</returns>
    private static List<(string Normalized, string Display, SyntaxNode Node)> HoldTemplatesOf(ClassDeclarationSyntax declaration)
    {
        var templates = new List<(string Normalized, string Display, SyntaxNode Node)>();

        foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
        {
            if (method.Identifier.ValueText is not ("HoldKeyOf" or "HoldKeysOf"))
            {
                continue;
            }

            templates.AddRange(TemplatesOfMethod(method));
        }

        return templates;
    }

    /// <summary>The key templates one hold selector method declares from its returned expression, or from each created key entry of a multiple selector.</summary>
    /// <param name="method">The hold selector method declaration.</param>
    /// <returns>The declared key templates of the method.</returns>
    private static List<(string Normalized, string Display, SyntaxNode Node)> TemplatesOfMethod(MethodDeclarationSyntax method)
    {
        var templates = new List<(string Normalized, string Display, SyntaxNode Node)>();
        var locals = new Dictionary<string, List<KeySegment>>(StringComparer.Ordinal);
        var parameters = new HashSet<string>(
            method.ParameterList.Parameters.Select(parameter => parameter.Identifier.ValueText),
            StringComparer.Ordinal);
        ExpressionSyntax? returned = method.ExpressionBody?.Expression;

        if (method.Body is { } block)
        {
            foreach (var statement in block.Statements)
            {
                switch (statement)
                {
                    case LocalDeclarationStatementSyntax local:
                        foreach (var variable in local.Declaration.Variables)
                        {
                            if (variable.Initializer is { } initializer
                                && SegmentsOfExpression(initializer.Value, locals, parameters) is { } declared)
                            {
                                locals[variable.Identifier.ValueText] = declared;
                            }
                        }

                        break;
                    case ExpressionStatementSyntax expression
                        when expression.Expression is AssignmentExpressionSyntax assignment
                        && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                        && assignment.Left is IdentifierNameSyntax target:
                        if (SegmentsOfExpression(assignment.Right, locals, parameters) is { } assigned)
                        {
                            locals[target.Identifier.ValueText] = assigned;
                        }

                        break;
                    case ReturnStatementSyntax { Expression: { } value }:
                        if (SegmentsOfExpression(value, locals, parameters) is { } segments)
                        {
                            templates.Add((EncodeKeyTemplate(segments), DisplayOf(segments), value));
                            return templates;
                        }

                        returned ??= value;
                        break;
                }
            }
        }

        if (returned is not null && SegmentsOfExpression(returned, locals, parameters) is { } found)
        {
            templates.Add((EncodeKeyTemplate(found), DisplayOf(found), returned));
            return templates;
        }

        if (method.Identifier.ValueText == "HoldKeysOf")
        {
            foreach (var creation in method.DescendantNodes().Where(node =>
                node is ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax))
            {
                ExpressionSyntax? firstArgument = creation switch
                {
                    ObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: > 0 } created
                        => created.ArgumentList.Arguments[0].Expression,
                    ImplicitObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: > 0 } implicitCreated
                        => implicitCreated.ArgumentList.Arguments[0].Expression,
                    _ => null,
                };

                if (firstArgument is not null
                    && SegmentsOfExpression(firstArgument, locals, parameters) is { } entry)
                {
                    templates.Add((EncodeKeyTemplate(entry), DisplayOf(entry), creation));
                }
            }
        }

        return templates;
    }

    /// <summary>The key template segments one expression reads as: literal text and placeholders from a literal, an interpolated string, a member read, a text conversion of a member read, a concatenation, or a local holding one of those.</summary>
    /// <param name="expression">The expression to read.</param>
    /// <param name="locals">The segments each earlier local holds.</param>
    /// <param name="parameters">The selector parameter names, which read as no segment.</param>
    /// <returns>The template segments, or null when the expression reads as no key template.</returns>
    private static List<KeySegment>? SegmentsOfExpression(ExpressionSyntax expression, Dictionary<string, List<KeySegment>> locals, HashSet<string> parameters)
    {
        switch (expression)
        {
            case LiteralExpressionSyntax literal
                when literal.IsKind(SyntaxKind.StringLiteralExpression) && literal.Token.Value is string text:
                return SegmentsFromTemplateText(text);
            case InterpolatedStringExpressionSyntax interpolated:
            {
                var segments = new List<KeySegment>();

                foreach (var content in interpolated.Contents)
                {
                    switch (content)
                    {
                        case InterpolatedStringTextSyntax textPart:
                            if (textPart.TextToken.ValueText.Length > 0)
                            {
                                segments.Add(new KeySegment(false, textPart.TextToken.ValueText));
                            }

                            break;
                        case InterpolationSyntax hole:
                            if (SegmentsOfExpression(hole.Expression, locals, parameters) is not { } inner)
                            {
                                return null;
                            }

                            segments.AddRange(inner);
                            break;
                        default:
                            return null;
                    }
                }

                return segments;
            }

            case MemberAccessExpressionSyntax member:
                return [new KeySegment(true, NormalizePlaceholder(member.Name.Identifier.ValueText))];
            case MemberBindingExpressionSyntax binding:
                return [new KeySegment(true, NormalizePlaceholder(binding.Name.Identifier.ValueText))];
            case IdentifierNameSyntax identifier:
                if (locals.TryGetValue(identifier.Identifier.ValueText, out var held))
                {
                    return new List<KeySegment>(held);
                }

                return parameters.Contains(identifier.Identifier.ValueText)
                    ? null
                    : [new KeySegment(true, NormalizePlaceholder(identifier.Identifier.ValueText))];
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToString" } target }:
                return SegmentsOfExpression(target.Expression, locals, parameters);
            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression):
                if (SegmentsOfExpression(binary.Left, locals, parameters) is not { } left
                    || SegmentsOfExpression(binary.Right, locals, parameters) is not { } right)
                {
                    return null;
                }

                left.AddRange(right);
                return left;
            case ParenthesizedExpressionSyntax parenthesized:
                return SegmentsOfExpression(parenthesized.Expression, locals, parameters);
            default:
                return null;
        }
    }

    /// <summary>The key template segments one template text holds: its literal runs and its placeholders, each placeholder normalized to its input member name.</summary>
    /// <param name="template">The template text as written.</param>
    /// <returns>The template segments in order.</returns>
    private static List<KeySegment> SegmentsFromTemplateText(string template)
    {
        var segments = new List<KeySegment>();
        var index = 0;

        while (index < template.Length)
        {
            var open = template.IndexOf('{', index);

            if (open < 0)
            {
                if (template[index..].Length > 0)
                {
                    segments.Add(new KeySegment(false, template[index..]));
                }

                break;
            }

            var close = template.IndexOf('}', open + 1);

            if (close < 0)
            {
                segments.Add(new KeySegment(false, template[index..]));
                break;
            }

            if (open > index)
            {
                segments.Add(new KeySegment(false, template[index..open]));
            }

            segments.Add(new KeySegment(true, NormalizePlaceholder(template[(open + 1)..close])));
            index = close + 1;
        }

        return segments;
    }

    /// <summary>One template placeholder as its input member name: the last dotted segment in Pascal spelling, so a bare name and a command member read name the same input.</summary>
    /// <param name="placeholder">The placeholder name as written.</param>
    /// <returns>The normalized placeholder member name.</returns>
    private static string NormalizePlaceholder(string placeholder)
    {
        var trimmed = placeholder.Trim();
        var dot = trimmed.LastIndexOf('.');
        var name = dot >= 0 ? trimmed[(dot + 1)..] : trimmed;
        var format = name.IndexOf(':');

        return Naming.Pascal(format >= 0 ? name[..format] : name);
    }

    /// <summary>One key template as its comparison text: each segment encoded so literals and placeholders compare in order.</summary>
    /// <param name="segments">The template segments.</param>
    /// <returns>The encoded template text.</returns>
    private static string EncodeKeyTemplate(List<KeySegment> segments) =>
        string.Join("\u001f", segments.Select(segment => segment.IsPlaceholder ? "P:" + segment.Text : "L:" + segment.Text));

    /// <summary>One key template as its display text: literal runs as written and each placeholder in braces.</summary>
    /// <param name="segments">The template segments.</param>
    /// <returns>The display template text.</returns>
    private static string DisplayOf(List<KeySegment> segments) =>
        string.Concat(segments.Select(segment => segment.IsPlaceholder ? "{" + segment.Text + "}" : segment.Text));

    /// <summary>Whether one Definitions file declares its stem type as partial, so it stands beside its generated sibling as a companion.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="file">The Definitions file to read.</param>
    /// <param name="stem">The file stem without its .cs suffix.</param>
    /// <returns>True when the file declares a partial top-level type of the stem name.</returns>
    private static bool IsPartialDefinition(ProjectModel model, string file, string stem)
    {
        if (!TryReadTree(model, file, out var tree) || tree is null)
        {
            return false;
        }

        return tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Any(declaration => declaration.Parent is not TypeDeclarationSyntax
                && declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && string.Equals(declaration.Identifier.ValueText, stem, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Reports the missing authorization definition, and the authorization policy that misses the record's grant.</summary>
    /// <param name="model">The loaded project model that holds the permission records and the parsed syntax trees.</param>
    /// <param name="handler">The handler whose message names the definition.</param>
    /// <param name="record">The use case record holding access.grant.</param>
    /// <param name="folder">The Application folder holding the handler and its definitions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAuthorization(ProjectModel model, CodeHandler handler, Record record, string folder, List<Finding> findings)
    {
        var message = handler.MessageType;
        var definition = message + "AuthorizationDefinition";
        var file = DefinitionFiles.Locate(folder, definition);

        if (!File.Exists(file))
        {
            if (model.Code.Endpoints.Any(endpoint => string.Equals(endpoint.UseCaseId, record.Id, StringComparison.Ordinal)))
            {
                return;
            }

            findings.Add(new Finding(
                "definition-missing",
                $"Message '{message}' has no Authorization definition for '{record.Id}'.",
                handler.File,
                1,
                record.Id));
            return;
        }

        if (ParseDefinition(model, file, definition) is not { } parsed
            || !CheckBases(parsed, "Authorization", "IAuthorizationDefinition", "AuthorizationDeclaration", message, definition, record, file, findings))
        {
            return;
        }

        if (GrantOf(record) is not { } grant)
        {
            return;
        }

        var authorized = FirstInvocation(parsed, "Authorized");
        var authorizedArguments = authorized is null ? [] : ArgumentsOf(authorized);

        if (grant == "anonymous")
        {
            // An anonymous grant is a grant like any other: the definition either exempts
            // the message or authorizes the anonymous policy, as it authorizes the system
            // policy for a system grant.
            var authorizesAnonymous = authorized is not null
                && authorizedArguments.Any(argument => NamesOf(argument).Contains("Anonymous")
                    || StringsOf(argument).Contains("anonymous"));

            if (!DeclaresExemption(model, parsed, "AuthorizationDeclaration") && !authorizesAnonymous)
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Authorization definition '{definition}' declares no exemption for the anonymous grant of '{record.Id}'.",
                    file,
                    1,
                    record.Id));
            }

            return;
        }

        if (grant == "system")
        {
            if (authorized is null
                || !authorizedArguments.Any(argument => IsSystemPolicy(argument)))
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Authorization definition '{definition}' declares no System policy for '{record.Id}'.",
                    file,
                    1,
                    record.Id));
            }

            return;
        }

        if (grant == "signed-in")
        {
            if (DeclaresExemption(model, parsed, "AuthorizationDeclaration"))
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Authorization definition '{definition}' declares an exemption, but '{record.Id}' grants signed-in.",
                    file,
                    1,
                    record.Id));
            }
            else if (authorized is null)
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Authorization definition '{definition}' declares no authorization for the signed-in grant of '{record.Id}'.",
                    file,
                    1,
                    record.Id));
            }
        }
        else if (grant.StartsWith("self(permission/", StringComparison.Ordinal) && grant.EndsWith(')'))
        {
            var permission = grant["self(permission/".Length..^1];

            if (authorized is null
                || !authorizedArguments.Any(argument => IsSelfPolicy(argument))
                || !authorizedArguments.Any(argument => ReferencesPermission(argument, permission)))
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Authorization definition '{definition}' declares no Self policy for '{grant}' of '{record.Id}'.",
                    file,
                    1,
                    record.Id));
            }
        }
        else if (grant.StartsWith("permission/", StringComparison.Ordinal))
        {
            var permission = grant["permission/".Length..];

            // A definition may name the permission through its constant, such as BooksPermissions.PostEntry
            // for permission/post-entry, rather than writing the literal.
            if (authorized is null
                || !authorizedArguments.Any(argument => ReferencesPermission(argument, permission)))
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Authorization definition '{definition}' declares no permission '{permission}' for '{record.Id}'.",
                    file,
                    1,
                    record.Id));
            }
        }

        if (RecentSignInOf(record) is { } window
            && !DeclaresRecentSignIn(parsed, authorizedArguments, window, out var declaredWindow))
        {
            findings.Add(new Finding(
                "definition-drift",
                declaredWindow.Length == 0
                    ? $"Authorization definition '{definition}' declares no RecentSignIn policy for '{record.Id}'."
                    : $"Authorization definition '{definition}' declares RecentSignIn '{declaredWindow}', but '{record.Id}' requires recent sign-in window '{window}'.",
                file,
                1,
                record.Id));
        }
    }

    /// <summary>Reports the missing audit definition, and the audit declaration that misses the record's audit position.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="handler">The handler whose message names the definition.</param>
    /// <param name="record">The use case record holding audit.</param>
    /// <param name="folder">The Application folder holding the handler and its definitions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAudit(ProjectModel model, CodeHandler handler, Record record, string folder, List<Finding> findings)
    {
        if (!record.Has(RecordFields.Audit))
        {
            return;
        }

        var message = handler.MessageType;
        var definition = message + "AuditDefinition";
        var file = DefinitionFiles.Locate(folder, definition);

        if (!File.Exists(file))
        {
            if (AuditExemptOf(record))
            {
                return;
            }

            findings.Add(new Finding(
                "definition-missing",
                $"Message '{message}' has no Audit definition for '{record.Id}'.",
                handler.File,
                1,
                record.Id));
            return;
        }

        if (ParseDefinition(model, file, definition) is not { } parsed
            || !CheckBases(parsed, "Audit", "IAuditDefinition", "AuditDeclaration", message, definition, record, file, findings))
        {
            return;
        }

        var exempt = DeclaresExemption(model, parsed, "AuditDeclaration")
            || FirstEffectiveInvocation(model, parsed, "NotAudited") is not null;

        if (AuditExemptOf(record))
        {
            if (!exempt)
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Audit definition '{definition}' declares no audit exemption for '{record.Id}'.",
                    file,
                    1,
                    record.Id));
            }

            return;
        }

        if (exempt)
        {
            // A preparatory command of a use case may exempt itself with a reason naming
            // the use case, when a sibling definition audits that use case's action.
            if (!CoveredBySiblingAudit(model, folder, file, parsed, record))
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Audit definition '{definition}' declares an audit exemption, but '{record.Id}' requires audit.",
                    file,
                    1,
                    record.Id));
            }

            return;
        }

        var audited = FirstEffectiveInvocation(model, parsed, "Audited");

        if (audited is null)
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Audit definition '{definition}' declares no audit for '{record.Id}'.",
                file,
                1,
                record.Id));
            return;
        }

        // The handler adds the target it learns while running through the audit
        // scope, so a definition without a target extraction reads beside it.
        var withTarget = FirstEffectiveInvocation(model, parsed, "WithTargetFrom", "WithTargetFromResult");
        var withTargets = FirstEffectiveInvocation(model, parsed, "WithTargetsFrom");

        // A helper that wraps the audited declaration carries its target selector inside the
        // helper, so the call site states no selector of its own to judge.
        var selectorViaHelper = (withTarget is not null && InvocationName(withTarget) is not ("WithTargetFrom" or "WithTargetFromResult"))
            || (withTargets is not null && InvocationName(withTargets) != "WithTargetsFrom");

        var isQuery = string.Equals(handler.Kind, "query", StringComparison.Ordinal)
            || string.Equals(record.Field(RecordFields.Kind), "query", StringComparison.Ordinal);
        var requiresTarget = (!isQuery || AuditHasDeclaredTarget(record))
            && !string.Equals(AuditTargetKindOf(record), "per-record", StringComparison.Ordinal);

        if (requiresTarget && withTarget is null && withTargets is null && !HandlerAddsTarget(model, handler))
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Audit definition '{definition}' declares no target for '{record.Id}'.",
                file,
                1,
                record.Id));
            return;
        }

        if (!ArgumentsOf(audited).Any(argument => StringsOf(argument).Contains(record.Id)))
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Audit definition '{definition}' declares no action '{record.Id}'.",
                file,
                1,
                record.Id));
            return;
        }

        var selector = withTarget ?? withTargets;

        if (!selectorViaHelper
            && selector is not null
            && AuditTargetMembersOf(record) is { } targetMembers
            && !targetMembers.All(member => ArgumentsOf(selector).Any(argument => NamesOf(argument).Contains(member))))
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Audit definition '{definition}' declares no target '{AuditTargetTextOf(record)}' for '{record.Id}'.",
                file,
                1,
                record.Id));
            return;
        }

        // The Audited targetKind literal names the audited entity kind, such as
        // "product", unless it spells a structural shape. A plural target selector
        // beside a single-target record drifts; a shape literal is judged against
        // the record target shape, and any other literal against the record's own
        // entity targetKind.
        if (!selectorViaHelper
            && AuditTargetKindOf(record) == "single"
            && withTarget is null
            && withTargets is not null)
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Audit definition '{definition}' declares targets from multiple records, but '{record.Id}' requires a single audit target.",
                file,
                1,
                record.Id));
            return;
        }

        if (DeclaredAuditKind(parsed, audited) is { } declaredKind)
        {
            if (declaredKind is "single" or "batch" or "per-record")
            {
                if (AuditTargetKindOf(record) is { } expectedShape
                    && !string.Equals(declaredKind, expectedShape, StringComparison.Ordinal))
                {
                    findings.Add(new Finding(
                        "definition-drift",
                        $"Audit definition '{definition}' declares a {declaredKind} audit target, but '{record.Id}' requires a {expectedShape} audit target.",
                        file,
                        1,
                        record.Id));
                }
            }
            else if (AuditEntityKindOf(record) is { } expectedKind
                && !string.Equals(declaredKind, expectedKind, StringComparison.Ordinal))
            {
                findings.Add(new Finding(
                    "definition-drift",
                    $"Audit definition '{definition}' declares target kind '{declaredKind}', but '{record.Id}' requires target kind '{expectedKind}'.",
                    file,
                    1,
                    record.Id));
            }
        }
    }

    /// <summary>
    ///     Whether a reasoned exemption stands beside a sibling definition that audits the same use case:
    ///     the exemption names the use case it prepares, and another audit definition in the folder audits that action.
    /// </summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="folder">The Application folder holding the definitions.</param>
    /// <param name="file">The exempting definition file, skipped among the siblings.</param>
    /// <param name="parsed">The exempting definition syntax.</param>
    /// <param name="record">The use case record holding the audited action.</param>
    /// <returns>True when a sibling audits the named action; otherwise false.</returns>
    private static bool CoveredBySiblingAudit(ProjectModel model, string folder, string file, DefinitionSyntax parsed, Record record)
    {
        var namesUseCase = parsed.Invocations
            .Where(invocation => InvocationName(invocation) == "Exempt"
                || HelperFactsOf(model, invocation).Any(fact => fact.InnerName == "Exempt"))
            .Any(invocation => ArgumentsOf(invocation)
                .Any(argument => StringsOf(argument).Any(value => value.Contains(record.Id, StringComparison.Ordinal))));

        if (!namesUseCase)
        {
            return false;
        }

        string[] siblings;

        try
        {
            siblings = DefinitionFiles.List(folder, "*AuditDefinition.cs");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        foreach (var sibling in siblings)
        {
            if (string.Equals(sibling, file, StringComparison.Ordinal))
            {
                continue;
            }

            var siblingName = Path.GetFileNameWithoutExtension(sibling);

            if (siblingName.EndsWith(".generated", StringComparison.Ordinal))
            {
                siblingName = siblingName[..^".generated".Length];
            }

            if (ParseDefinition(model, sibling, siblingName) is not { } siblingParsed)
            {
                continue;
            }

            if (FirstEffectiveInvocation(model, siblingParsed, "Audited") is { } audited
                && ArgumentsOf(audited).Any(argument => StringsOf(argument).Contains(record.Id)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The audit target kind the use case record states through its target shape: a named input or a composite list is a single target, a batch object is a batch target, and a per-record object is a per-record target.</summary>
    /// <param name="record">The use case record holding audit.</param>
    /// <returns>The expected audit target kind, or null when the record states none that names a kind.</returns>
    private static string? AuditTargetKindOf(Record record)
    {
        if (!TryAuditObjectOf(record, out var audit)
            || !audit.TryGetProperty(RecordFields.Target, out var target))
        {
            return null;
        }

        return target.ValueKind switch
        {
            JsonValueKind.String or JsonValueKind.Array => "single",
            JsonValueKind.Object when target.TryGetProperty(RecordFields.Kind, out var kind)
                && kind.ValueKind == JsonValueKind.String
                && kind.GetString() is { } stated => stated,
            _ => null,
        };
    }

    /// <summary>The audited entity kind the use case record states in audit.targetKind, normalized to its name segment: an aggregate identifier names its entity by the segment after its module, a bare kind names itself.</summary>
    /// <param name="record">The use case record holding audit.</param>
    /// <returns>The entity kind, such as product or health-check, or null when the record states none.</returns>
    private static string? AuditEntityKindOf(Record record)
    {
        if (!TryAuditObjectOf(record, out var audit)
            || !audit.TryGetProperty(RecordFields.TargetKind, out var kind)
            || kind.ValueKind != JsonValueKind.String
            || kind.GetString() is not { Length: > 0 } stated)
        {
            return null;
        }

        var slash = stated.LastIndexOf('/');
        var tail = slash >= 0 ? stated[(slash + 1)..] : stated;
        var dot = tail.LastIndexOf('.');

        return dot >= 0 ? tail[(dot + 1)..] : tail;
    }

    /// <summary>The message member names the audit target selector must read: the Pascal spelling of each named target input, or of the batch boundary input.</summary>
    /// <param name="record">The use case record holding audit.</param>
    /// <returns>The expected selector member names, or null when the target names no message member.</returns>
    private static List<string>? AuditTargetMembersOf(Record record)
    {
        if (!TryAuditObjectOf(record, out var audit)
            || !audit.TryGetProperty(RecordFields.Target, out var target))
        {
            return null;
        }

        return target.ValueKind switch
        {
            JsonValueKind.String when target.GetString() is { Length: > 0 } single => [Naming.Pascal(single)],
            JsonValueKind.Array => target.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 })
                .Select(entry => Naming.Pascal(entry.GetString()!))
                .ToList(),
            JsonValueKind.Object when target.TryGetProperty("from", out var from)
                && from.ValueKind == JsonValueKind.String
                && from.GetString() == "outputs"
                && target.TryGetProperty("field", out var field)
                && field.ValueKind == JsonValueKind.String
                && field.GetString() is { Length: > 0 } outputField => [Naming.Pascal(outputField)],
            JsonValueKind.Object when target.TryGetProperty(RecordFields.Kind, out var kind)
                && kind.ValueKind == JsonValueKind.String
                && kind.GetString() == "batch"
                && target.TryGetProperty(TargetByField, out var by)
                && by.ValueKind == JsonValueKind.String
                && by.GetString() is { Length: > 0 } boundary => [Naming.Pascal(boundary)],
            _ => null,
        };
    }

    /// <summary>The audit target the record states as text: its named input, its named inputs, or its batch boundary input.</summary>
    /// <param name="record">The use case record holding audit.</param>
    /// <returns>The stated audit target text, or an empty string when it states none.</returns>
    private static string AuditTargetTextOf(Record record)
    {
        if (!TryAuditObjectOf(record, out var audit)
            || !audit.TryGetProperty(RecordFields.Target, out var target))
        {
            return string.Empty;
        }

        return target.ValueKind switch
        {
            JsonValueKind.String => target.GetString() ?? string.Empty,
            JsonValueKind.Array => string.Join(", ", target.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString() ?? string.Empty)),
            JsonValueKind.Object when target.TryGetProperty("from", out var from)
                && from.ValueKind == JsonValueKind.String
                && from.GetString() == "outputs"
                && target.TryGetProperty("field", out var field)
                && field.ValueKind == JsonValueKind.String => field.GetString() ?? string.Empty,
            JsonValueKind.Object when target.TryGetProperty(TargetByField, out var by)
                && by.ValueKind == JsonValueKind.String => by.GetString() ?? string.Empty,
            _ => string.Empty,
        };
    }

    /// <summary>Whether the use case record states a non-null audit target in its audit block.</summary>
    /// <param name="record">The use case record holding audit.</param>
    /// <returns>True when the record states an audit target; otherwise false.</returns>
    private static bool AuditHasDeclaredTarget(Record record) =>
        TryAuditObjectOf(record, out var audit)
        && audit.TryGetProperty(RecordFields.Target, out var target)
        && target.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);

    /// <summary>The audit object the use case record states, or false when it states none.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="audit">The audit object, or an undefined element when the record states none.</param>
    /// <returns>True when the record states an audit object; otherwise false.</returns>
    private static bool TryAuditObjectOf(Record record, out JsonElement audit)
    {
        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Audit, out var stated)
            && stated.ValueKind == JsonValueKind.Object)
        {
            audit = stated;
            return true;
        }

        audit = default;
        return false;
    }

    /// <summary>The audited entity kind the definition declares literally: the Audited targetKind argument or the with-expression TargetKind assignment, when either names a kind. The literal names the entity, never the single, batch or per-record shape.</summary>
    /// <param name="parsed">The audit definition syntax.</param>
    /// <param name="audited">The Audited invocation of the definition.</param>
    /// <returns>The declared audit target kind literal, or null when the definition declares none.</returns>
    private static string? DeclaredAuditKind(DefinitionSyntax parsed, InvocationExpressionSyntax audited)
    {
        var positional = 0;

        foreach (var argument in audited.ArgumentList.Arguments)
        {
            if (argument.NameColon is not null)
            {
                if (argument.NameColon.Name.Identifier.ValueText == "targetKind"
                    && StringsOf(argument.Expression).FirstOrDefault() is { } named)
                {
                    return named;
                }

                continue;
            }

            if (positional == 2 && StringsOf(argument.Expression).FirstOrDefault() is { } third)
            {
                return third;
            }

            positional++;
        }

        if (parsed.Declaration is not null)
        {
            foreach (var assignment in parsed.Declaration.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                if (assignment.Left is IdentifierNameSyntax left
                    && left.Identifier.ValueText == "TargetKind"
                    && StringsOf(assignment.Right).FirstOrDefault() is { } assigned)
                {
                    return assigned;
                }
            }
        }

        return null;
    }

    /// <summary>Reports the missing tenancy definition, and the tenancy declaration that misses the record's tenant reach or reason.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="handler">The handler whose message names the definition.</param>
    /// <param name="record">The use case record holding access.tenant.</param>
    /// <param name="folder">The Application folder holding the handler and its definitions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTenancy(ProjectModel model, CodeHandler handler, Record record, string folder, List<Finding> findings)
    {
        if (TenantOf(record) is not { } tenant)
        {
            return;
        }

        var message = handler.MessageType;
        var definition = message + "TenancyDefinition";
        var file = DefinitionFiles.Locate(folder, definition);

        if (!File.Exists(file))
        {
            if (string.Equals(tenant, "none", StringComparison.Ordinal))
            {
                return;
            }

            findings.Add(new Finding(
                "definition-missing",
                $"Message '{message}' has no Tenancy definition for '{record.Id}'.",
                handler.File,
                1,
                record.Id));
            return;
        }

        if (ParseDefinition(model, file, definition) is not { } parsed
            || !CheckBases(parsed, "Tenancy", "ITenancyDefinition", "TenancyDeclaration", message, definition, record, file, findings))
        {
            return;
        }

        if (TenantInvocationsOf(tenant) is not { } expected
            || FirstInvocation(parsed, expected) is not { } declaration)
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Tenancy definition '{definition}' declares no {tenant} tenancy for '{record.Id}'.",
                file,
                1,
                record.Id));
            return;
        }

        if (TenantReasonOf(record) is { } reason
            && !ArgumentsOf(declaration).Any(argument => StringsOf(argument).Contains(reason)))
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Tenancy definition '{definition}' states no reason '{reason}' for the {tenant} tenant of '{record.Id}'.",
                file,
                1,
                record.Id));
        }
    }

    /// <summary>The tenant reach the use case record states in access.tenant, or null when it states none.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The tenant reach string, or null.</returns>
    private static string? TenantOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Access, out var access)
            || access.ValueKind != JsonValueKind.Object
            || !access.TryGetProperty(RecordFields.Tenant, out var tenant)
            || tenant.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return tenant.GetString();
    }

    /// <summary>The tenant reason the use case record states in access.tenantReason, or null when it states none.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The tenant reason string, or null.</returns>
    private static string? TenantReasonOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Access, out var access)
            || access.ValueKind != JsonValueKind.Object
            || !access.TryGetProperty(RecordFields.TenantReason, out var reason)
            || reason.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return reason.GetString();
    }

    /// <summary>The declaration invocation names that satisfy one tenant reach, or null for an unknown reach.</summary>
    /// <param name="tenant">The tenant reach the use case record states.</param>
    /// <returns>The invocation names of the tenancy declaration, or null.</returns>
    private static string[]? TenantInvocationsOf(string tenant) => tenant switch
    {
        "own" => ["Required", "TenantScoped"],
        "cross" => ["CrossTenant"],
        "none" or "public" => ["None"],
        _ => null,
    };

    /// <summary>Reports every authorization policy and tenancy attribute the endpoint and handler code enforces by hand that no record declares.</summary>
    /// <param name="model">The loaded project model that holds every permission record, use case grant, endpoint and handler.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckHandPolicies(ProjectModel model, List<Finding> findings)
    {
        var declared = DeclaredPolicies(model);

        var files = model.Code.Endpoints.Select(endpoint => endpoint.File)
            .Concat(model.Code.Handlers.Select(handler => handler.File))
            .Where(file => file.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(file => file, StringComparer.Ordinal)
            .ToList();

        foreach (var file in files)
        {
            if (!TryReadTree(model, file, out var tree) || tree is null)
            {
                continue;
            }

            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is AttributeSyntax attribute)
                {
                    CheckHandAttribute(model, file, attribute, declared, findings);
                }
                else if (node is InvocationExpressionSyntax invocation
                    && InvocationName(invocation) == "RequireAuthorization")
                {
                    CheckHandPolicy(model, file, invocation, FirstStringOf(ArgumentsOf(invocation)), declared, findings);
                }
            }
        }
    }

    /// <summary>Reports a hand-enforced tenancy or authorization attribute that no record declares.</summary>
    /// <param name="model">The loaded project model that supplies the consumer root for relative paths.</param>
    /// <param name="file">The code file holding the attribute.</param>
    /// <param name="attribute">The attribute syntax to judge.</param>
    /// <param name="declared">The policy names the records declare.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckHandAttribute(ProjectModel model, string file, AttributeSyntax attribute, HashSet<string> declared, List<Finding> findings)
    {
        var name = AttributeNameOf(attribute);

        if (name.StartsWith("TenantRequired", StringComparison.Ordinal)
            || name.StartsWith("CrossTenant", StringComparison.Ordinal))
        {
            findings.Add(new Finding(
                "policy-undeclared",
                $"Code enforces tenancy by hand in '{PathText.Relative(model.Config.Root, file)}', which no record declares. Declare the tenant reach on the use case record and write its Tenancy definition.",
                file,
                LineOf(attribute),
                null));
            return;
        }

        if (name != "Authorize")
        {
            return;
        }

        string? policy = null;

        if (attribute.ArgumentList is not null)
        {
            foreach (var argument in attribute.ArgumentList.Arguments)
            {
                if (argument.NameColon is not null
                    && argument.NameColon.Name.Identifier.ValueText == "Policy")
                {
                    policy = FirstStringOf([argument.Expression]);
                    break;
                }

                policy ??= FirstStringOf([argument.Expression]);
            }
        }

        CheckHandPolicy(model, file, attribute, policy, declared, findings);
    }

    /// <summary>Reports a hand-enforced authorization policy one code node names that no record declares.</summary>
    /// <param name="model">The loaded project model that supplies the consumer root for relative paths.</param>
    /// <param name="file">The code file holding the node.</param>
    /// <param name="node">The attribute or invocation syntax to judge.</param>
    /// <param name="policy">The enforced policy name, or null when the node names none.</param>
    /// <param name="declared">The policy names the records declare.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckHandPolicy(ProjectModel model, string file, SyntaxNode node, string? policy, HashSet<string> declared, List<Finding> findings)
    {
        if (policy is null || declared.Contains(policy))
        {
            return;
        }

        findings.Add(new Finding(
            "policy-undeclared",
            $"Code enforces authorization policy '{policy}' in '{PathText.Relative(model.Config.Root, file)}', which no record declares. Declare the policy on a use case grant or a permission record, or stop enforcing it.",
            file,
            LineOf(node),
            null));
    }

    /// <summary>The simple name of one attribute, without its Attribute suffix.</summary>
    /// <param name="attribute">The attribute syntax to name.</param>
    /// <returns>The attribute name as written, less any Attribute suffix.</returns>
    private static string AttributeNameOf(AttributeSyntax attribute)
    {
        var name = attribute.Name switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => string.Empty,
        };

        const string suffix = "Attribute";

        return name.EndsWith(suffix, StringComparison.Ordinal) && name.Length > suffix.Length
            ? name[..^suffix.Length]
            : name;
    }

    /// <summary>Every policy name the records declare: each permission and each use case grant, with the Pascal spelling of each kebab-case name.</summary>
    /// <param name="model">The loaded project model that holds every permission record and use case record.</param>
    /// <returns>The declared policy names.</returns>
    private static HashSet<string> DeclaredPolicies(ProjectModel model)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record.Type == RecordTypes.PermissionSet
                && record.Raw.ValueKind == JsonValueKind.Object
                && record.Raw.TryGetProperty(RecordFields.Permissions, out var permissions)
                && permissions.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in permissions.EnumerateArray())
                {
                    if (RecordEntries.Str(entry, RecordFields.Id) is { Length: > 0 } id
                        && Identifiers.TrySplit(id, out var prefix, out _, out var name)
                        && prefix == "permission"
                        && name.Length > 0)
                    {
                        declared.Add(id);
                        declared.Add(id["permission/".Length..]);
                        declared.Add(name);
                        declared.Add(Naming.Pascal(name));
                    }
                }
            }

            if (record is { Type: RecordTypes.UseCase, Derived: false })
            {
                foreach (var policy in GrantPolicies(record))
                {
                    declared.Add(policy);
                }
            }
        }

        return declared;
    }

    /// <summary>The policy names one use case record declares through its access grant.</summary>
    /// <param name="record">The use case record whose grant is read.</param>
    /// <returns>The declared policy names.</returns>
    private static IEnumerable<string> GrantPolicies(Record record)
    {
        if (GrantOf(record) is not { } grant)
        {
            yield break;
        }

        if (grant.StartsWith("permission/", StringComparison.Ordinal))
        {
            var permission = grant["permission/".Length..];

            yield return grant;
            yield return permission;
            yield return Naming.Pascal(permission);

            if (Identifiers.TrySplit(grant, out _, out _, out var name) && name.Length > 0)
            {
                yield return name;
                yield return Naming.Pascal(name);
            }
        }
        else if (grant.StartsWith("self(permission/", StringComparison.Ordinal) && grant.EndsWith(')'))
        {
            var permission = grant["self(permission/".Length..^1];
            var fullId = "permission/" + permission;

            yield return "Self";
            yield return fullId;
            yield return permission;
            yield return Naming.Pascal(permission);

            if (Identifiers.TrySplit(fullId, out _, out _, out var name) && name.Length > 0)
            {
                yield return name;
                yield return Naming.Pascal(name);
            }
        }
        else if (grant == "anonymous")
        {
            yield return "Anonymous";
        }
        else if (grant == "system")
        {
            yield return "System";
        }

        if (RecentSignInOf(record) is not null)
        {
            yield return "RecentSignIn";
        }
    }

    /// <summary>Reports the missing idempotency definition, and the idempotency declaration that misses the record's mode.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="handler">The handler whose message names the definition.</param>
    /// <param name="record">The use case record holding idempotency.</param>
    /// <param name="folder">The Application folder holding the handler and its definitions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckIdempotency(ProjectModel model, CodeHandler handler, Record record, string folder, List<Finding> findings)
    {
        if (!record.Has(RecordFields.Idempotency))
        {
            return;
        }

        var message = handler.MessageType;
        var definition = message + "IdempotencyDefinition";
        var file = DefinitionFiles.Locate(folder, definition);

        if (!File.Exists(file))
        {
            if (string.Equals(IdempotencyModeOf(record), "none", StringComparison.Ordinal))
            {
                return;
            }

            findings.Add(new Finding(
                "definition-missing",
                $"Message '{message}' has no Idempotency definition for '{record.Id}'.",
                handler.File,
                1,
                record.Id));
            return;
        }

        if (ParseDefinition(model, file, definition) is not { } parsed
            || !CheckBases(parsed, "Idempotency", "IIdempotencyDefinition", "IdempotencyDeclaration", message, definition, record, file, findings))
        {
            return;
        }

        if (IdempotencyModeOf(record) is not { } mode)
        {
            return;
        }

        var exempt = DeclaresExemption(model, parsed, "IdempotencyDeclaration");

        // Mode state recognizes a repeat by the aggregate's state, so the pipeline keys nothing: a stored key would
        // outlive the state it mirrors and replay a stale result after an undo, such as a grant, a revoke and a grant again.
        if (mode is "none" or "state")
        {
            if (!exempt)
            {
                findings.Add(new Finding(
                    "definition-drift",
                    mode == "none"
                        ? $"Idempotency definition '{definition}' declares no idempotency exemption for '{record.Id}'."
                        : $"Idempotency definition '{definition}' declares no idempotency exemption for '{record.Id}', which recognizes a repeat by state; a pipeline key would outlive that state.",
                    file,
                    1,
                    record.Id));
            }

            return;
        }

        if (exempt || FirstInvocation(parsed, "NotIdempotent") is not null)
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Idempotency definition '{definition}' declares an idempotency exemption, but '{record.Id}' requires idempotency.",
                file,
                1,
                record.Id));
            return;
        }

        var keyed = KeyedDeclarationsOf(parsed);

        if (keyed.Count == 0)
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Idempotency definition '{definition}' declares no idempotency for '{record.Id}'.",
                file,
                1,
                record.Id));
            return;
        }

        if (IdempotencyKeyOf(record) is { } key
            && !keyed.Any(node => DeclaresKey(node, key))
            && !(KeyReferencesMissingInputOf(record, key) && keyed.Any(IsKeyedByContext)))
        {
            findings.Add(new Finding(
                "definition-drift",
                $"Idempotency definition '{definition}' declares key '{DeclaredKeyOf(keyed)}', but '{record.Id}' requires key '{key}'.",
                file,
                1,
                record.Id));
        }
    }

    /// <summary>The syntax nodes that declare a keyed idempotency: an Idempotent, KeyedBy, or KeyedByContext invocation, an IdempotencyDeclaration.KeyedBy or KeyedByContext invocation, or an IdempotencyDeclaration or KeyedIdempotencyDeclaration creation.</summary>
    /// <param name="parsed">The idempotency definition syntax.</param>
    /// <returns>The keyed declaration nodes.</returns>
    private static List<SyntaxNode> KeyedDeclarationsOf(DefinitionSyntax parsed)
    {
        var keyed = new List<SyntaxNode>();

        foreach (var invocation in parsed.Invocations)
        {
            if (InvocationName(invocation) is "Idempotent" or "KeyedBy" or "KeyedByContext")
            {
                keyed.Add(invocation);
            }
        }

        foreach (var creation in parsed.Creations)
        {
            if (TypeNameOf(creation.Type) is "IdempotencyDeclaration" or "KeyedIdempotencyDeclaration")
            {
                keyed.Add(creation);
            }
        }

        return keyed;
    }

    /// <summary>Whether one keyed declaration node states the record's key: as its literal, as its interpolated template over the key's members, as the Pascal spelling of a single-segment key, or as the selector over a placeholder-only key's members.</summary>
    /// <param name="node">The keyed declaration syntax node.</param>
    /// <param name="key">The key the record states.</param>
    /// <returns>True when the node states the key; otherwise false.</returns>
    private static bool DeclaresKey(SyntaxNode node, string key)
    {
        if (StringsOf(node).Contains(key))
        {
            return true;
        }

        foreach (var interpolated in node.DescendantNodesAndSelf().OfType<InterpolatedStringExpressionSyntax>())
        {
            var literalText = string.Concat(interpolated.Contents
                .OfType<InterpolatedStringTextSyntax>()
                .Select(part => part.TextToken.ValueText));
            var placeholders = interpolated.Contents
                .OfType<InterpolationSyntax>()
                .SelectMany(interpolation => NamesOf(interpolation.Expression))
                .ToList();
            var expectedLiteral = RemovePlaceholders(key);
            var expectedMembers = PlaceholderNamesOf(key);

            if (string.Equals(literalText, expectedLiteral, StringComparison.Ordinal)
                && expectedMembers.All(placeholders.Contains))
            {
                return true;
            }
        }

        if (key.IndexOfAny(['/','{']) < 0 && NamesOf(node).Contains(Naming.Pascal(key)))
        {
            return true;
        }

        // A placeholder-only key such as {checkInId} is declared by the selector that
        // reads each placeholder member, as KeyedBy(command => command.CheckInId...).
        var placeholderMembers = PlaceholderNamesOf(key);
        var literal = RemovePlaceholders(key).Replace("/", string.Empty, StringComparison.Ordinal);

        return placeholderMembers.Count > 0
            && literal.Length == 0
            && placeholderMembers.All(member => NamesOf(node).Contains(member));
    }

    /// <summary>The key template with each placeholder removed, leaving its literal text.</summary>
    /// <param name="key">The key the record states.</param>
    /// <returns>The literal text of the key template.</returns>
    private static string RemovePlaceholders(string key)
    {
        var builder = new System.Text.StringBuilder();
        var index = 0;

        while (index < key.Length)
        {
            var open = key.IndexOf('{', index);

            if (open < 0)
            {
                builder.Append(key[index..]);
                break;
            }

            var close = key.IndexOf('}', open + 1);

            if (close < 0)
            {
                builder.Append(key[index..]);
                break;
            }

            builder.Append(key[index..open]);
            index = close + 1;
        }

        return builder.ToString();
    }

    /// <summary>The Pascal spelling of each placeholder of one key template.</summary>
    /// <param name="key">The key the record states.</param>
    /// <returns>The placeholder member names.</returns>
    private static List<string> PlaceholderNamesOf(string key)
    {
        var names = new List<string>();
        var index = 0;

        while (index < key.Length)
        {
            var open = key.IndexOf('{', index);

            if (open < 0)
            {
                break;
            }

            var close = key.IndexOf('}', open + 1);

            if (close < 0)
            {
                break;
            }

            names.Add(Naming.Pascal(key[(open + 1)..close]));
            index = close + 1;
        }

        return names;
    }

    /// <summary>The first key text the keyed declarations state, for the drift message: a string literal, else a member name, else empty.</summary>
    /// <param name="keyed">The keyed declaration nodes.</param>
    /// <returns>The declared key text, or an empty string.</returns>
    private static string DeclaredKeyOf(List<SyntaxNode> keyed)
    {
        foreach (var node in keyed)
        {
            if (StringsOf(node).FirstOrDefault() is { } literal)
            {
                return literal;
            }
        }

        foreach (var node in keyed)
        {
            if (NamesOf(node).FirstOrDefault() is { } member)
            {
                return member;
            }
        }

        return string.Empty;
    }

    /// <summary>Whether one keyed declaration node is a KeyedByContext invocation, which keys by the caller-supplied context instead of a selector over the message.</summary>
    /// <param name="node">The keyed declaration syntax node.</param>
    /// <returns>True when the node invokes KeyedByContext; otherwise false.</returns>
    private static bool IsKeyedByContext(SyntaxNode node) =>
        node is InvocationExpressionSyntax invocation && InvocationName(invocation) == "KeyedByContext";

    /// <summary>Whether the record's idempotency key names an input the message does not carry, such as a derived server-only input, so the declaration keys by context: the record declares inputs to check against, and a placeholder root names no carried top-level non-derived input. Mirrors the pipeline definitions renderer's missing-input condition over its message input names.</summary>
    /// <param name="record">The use case record holding inputs and idempotency.</param>
    /// <param name="key">The key template the record states.</param>
    /// <returns>True when a placeholder root names no carried input; otherwise false.</returns>
    private static bool KeyReferencesMissingInputOf(Record record, string key)
    {
        if (key.Length == 0 || DeclaredInputNamesOf(record).Count == 0)
        {
            return false;
        }

        var messageInputs = MessageInputNamesOf(record);

        foreach (var placeholder in RawPlaceholderNamesOf(key))
        {
            if (!messageInputs.Contains(Naming.Pascal(placeholder.Split('.')[0])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The input member names the record declares, in PascalCase.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The declared input member names.</returns>
    private static HashSet<string> DeclaredInputNamesOf(Record record)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in record.Objects(RecordFields.Inputs))
        {
            if (InputNameOf(entry) is { Length: > 0 } name)
            {
                names.Add(Naming.Pascal(name));
            }
        }

        return names;
    }

    /// <summary>The input member names the message record carries, in PascalCase: every top-level declared input except a derived server-only input.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The input member names on the message record.</returns>
    private static HashSet<string> MessageInputNamesOf(Record record)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in record.Objects(RecordFields.Inputs))
        {
            if (InputNameOf(entry) is { } name
                && IsTopLevelFieldName(name)
                && !string.Equals(InputOriginOf(entry), "derived", StringComparison.Ordinal))
            {
                names.Add(Naming.Pascal(name));
            }
        }

        return names;
    }

    /// <summary>The name one input entry states, or null when it states none as a string.</summary>
    /// <param name="entry">The input entry.</param>
    /// <returns>The input name as written, or null.</returns>
    private static string? InputNameOf(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(RecordFields.Name, out var name)
        && name.ValueKind == JsonValueKind.String
            ? name.GetString()
            : null;

    /// <summary>The origin one input entry states, or null when it states none as a string.</summary>
    /// <param name="entry">The input entry.</param>
    /// <returns>The origin as written, or null.</returns>
    private static string? InputOriginOf(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(RecordFields.Origin, out var origin)
        && origin.ValueKind == JsonValueKind.String
            ? origin.GetString()
            : null;

    /// <summary>Whether one input name is a top-level property name rather than a flattened child-field entry containing bracket or dot notation.</summary>
    /// <param name="name">The input name as written.</param>
    /// <returns>True when the name is non-empty and names no bracket or dot notation path.</returns>
    private static bool IsTopLevelFieldName(string name) =>
        name.Length > 0
        && !name.Contains('[', StringComparison.Ordinal)
        && !name.Contains(']', StringComparison.Ordinal)
        && !name.Contains('.', StringComparison.Ordinal);

    /// <summary>The raw placeholder names of one key template, in order, as written inside the braces.</summary>
    /// <param name="key">The key template the record states.</param>
    /// <returns>The placeholder names as written.</returns>
    private static List<string> RawPlaceholderNamesOf(string key)
    {
        var names = new List<string>();
        var index = 0;

        while (index < key.Length)
        {
            var open = key.IndexOf('{', index);

            if (open < 0)
            {
                break;
            }

            var close = key.IndexOf('}', open + 1);

            if (close < 0)
            {
                break;
            }

            names.Add(key[(open + 1)..close]);
            index = close + 1;
        }

        return names;
    }

    /// <summary>Whether the handler adds the audit target it learns while running through the audit scope.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="handler">The handler whose file is read.</param>
    /// <returns>True when the handler file calls WithTarget; otherwise false.</returns>
    private static bool HandlerAddsTarget(ProjectModel model, CodeHandler handler)
    {
        if (!TryReadTree(model, handler.File, out var tree) || tree is null)
        {
            return false;
        }

        return tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Any(invocation => InvocationName(invocation) == "WithTarget");
    }

    /// <summary>Reports a raw untyped message definition or a missing typed definition interface on one definition class.</summary>
    /// <param name="parsed">The definition syntax.</param>
    /// <param name="concern">The pipeline concern the definition declares, such as Audit.</param>
    /// <param name="interfaceName">The typed sugar interface of the concern, such as IAuditDefinition.</param>
    /// <param name="declarationName">The declaration type of the concern, such as AuditDeclaration.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="definition">The definition type name.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="file">The definition file.</param>
    /// <param name="findings">The list that receives the finding this check raises.</param>
    /// <returns>True when the class carries the typed contract; otherwise false.</returns>
    private static bool CheckBases(DefinitionSyntax parsed, string concern, string interfaceName, string declarationName, string message, string definition, Record record, string file, List<Finding> findings)
    {
        var bases = parsed.Declaration is null ? [] : BasesOf(parsed.Declaration);

        if (bases.Any(baseFact => baseFact.Name == "IMessageDefinition" && baseFact.Arguments.Count == 1))
        {
            findings.Add(new Finding(
                "definition-drift",
                $"{concern} definition '{definition}' implements raw IMessageDefinition<{message}> for '{record.Id}'; implement {interfaceName}<{message}> instead.",
                file,
                1,
                record.Id));
            return false;
        }

        var typed = bases.Any(baseFact =>
            (baseFact.Name == interfaceName && baseFact.Arguments.Count == 1 && baseFact.Arguments[0] == message)
            || (baseFact.Name == "IMessageDefinition" && baseFact.Arguments.Count == 2
                && baseFact.Arguments[0] == message && baseFact.Arguments[1] == declarationName));

        if (!typed)
        {
            findings.Add(new Finding(
                "definition-drift",
                concern == "Tenancy"
                    ? $"Tenancy definition '{definition}' implements no ITenancyDefinition for '{record.Id}'."
                    : $"{concern} definition '{definition}' implements no {interfaceName}<{message}> for '{record.Id}'.",
                file,
                1,
                record.Id));
            return false;
        }

        return true;
    }

    /// <summary>Parses one definition file and collects its class, invocations, and object creations, or null when the file cannot be read.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="file">The definition file.</param>
    /// <param name="definition">The definition type name to find.</param>
    /// <returns>The definition syntax, with no class when the file declares none under that name, or null when unreadable.</returns>
    private static DefinitionSyntax? ParseDefinition(ProjectModel model, string file, string definition)
    {
        if (!TryReadTree(model, file, out var tree) || tree is null)
        {
            return null;
        }

        var declaration = tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
            .FirstOrDefault(candidate => candidate.Identifier.ValueText == definition);

        if (declaration is null)
        {
            return new DefinitionSyntax(null, [], []);
        }

        return new DefinitionSyntax(
            declaration,
            declaration.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().ToList(),
            declaration.DescendantNodesAndSelf().OfType<ObjectCreationExpressionSyntax>().ToList());
    }

    /// <summary>Reads one syntax tree from the model's parsed trees, or parses the file when the model holds none for it.</summary>
    /// <param name="model">The loaded project model that holds the parsed syntax trees.</param>
    /// <param name="file">The code file.</param>
    /// <param name="tree">The syntax tree, or null when the file cannot be read.</param>
    /// <returns>True when a tree was read; otherwise false.</returns>
    private static bool TryReadTree(ProjectModel model, string file, out SyntaxTree? tree)
    {
        if (model.SourceTrees.TryGetValue(file, out var cached))
        {
            tree = cached;
            return true;
        }

        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            tree = null;
            return false;
        }

        tree = CSharpSyntaxTree.ParseText(text);
        return true;
    }

    /// <summary>The base types of one class as simple names with their type arguments.</summary>
    /// <param name="declaration">The class declaration to read.</param>
    /// <returns>The base facts of the class.</returns>
    private static List<BaseFact> BasesOf(ClassDeclarationSyntax declaration)
    {
        var bases = new List<BaseFact>();

        if (declaration.BaseList is not null)
        {
            foreach (var baseType in declaration.BaseList.Types)
            {
                bases.Add(BaseOf(baseType.Type));
            }
        }

        return bases;
    }

    /// <summary>One base type as its simple name and type argument names.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <returns>The base fact.</returns>
    private static BaseFact BaseOf(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => new BaseFact(
            generic.Identifier.ValueText,
            generic.TypeArgumentList.Arguments.Select(TypeNameOf).ToList()),
        QualifiedNameSyntax qualified => BaseOf(qualified.Right),
        AliasQualifiedNameSyntax alias => BaseOf(alias.Name),
        IdentifierNameSyntax identifier => new BaseFact(identifier.Identifier.ValueText, []),
        _ => new BaseFact(string.Empty, []),
    };

    /// <summary>The simple name of one type syntax: its last segment as written.</summary>
    /// <param name="type">The type syntax to name.</param>
    /// <returns>The simple type name.</returns>
    private static string TypeNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        _ => type.ToString(),
    };

    /// <summary>The method name one invocation calls, as written.</summary>
    /// <param name="invocation">The invocation syntax to name.</param>
    /// <returns>The invoked method name, or an empty string when the invocation names none.</returns>
    private static string InvocationName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };

    /// <summary>The type argument names of one invocation name, such as the declaration of a generic Exempt call.</summary>
    /// <param name="invocation">The invocation syntax to read.</param>
    /// <returns>The type argument simple names, or an empty list.</returns>
    private static List<string> InvocationTypeArguments(InvocationExpressionSyntax invocation)
    {
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name,
            MemberBindingExpressionSyntax binding => binding.Name,
            SimpleNameSyntax simple => simple,
            _ => null,
        };

        return name is GenericNameSyntax generic
            ? generic.TypeArgumentList.Arguments.Select(TypeNameOf).ToList()
            : [];
    }

    /// <summary>The receiver root name one invocation is called on, such as the declaration type of a static Exempt call.</summary>
    /// <param name="invocation">The invocation syntax to read.</param>
    /// <returns>The leftmost receiver name, or an empty string for a bare call.</returns>
    private static string ReceiverRootName(InvocationExpressionSyntax invocation)
    {
        ExpressionSyntax? receiver = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Expression,
            _ => null,
        };

        while (receiver is MemberAccessExpressionSyntax member)
        {
            receiver = member.Expression;
        }

        return receiver is IdentifierNameSyntax identifier ? identifier.Identifier.ValueText : string.Empty;
    }

    /// <summary>The argument expressions of one invocation.</summary>
    /// <param name="invocation">The invocation syntax to read.</param>
    /// <returns>The argument expressions in order.</returns>
    private static List<ExpressionSyntax> ArgumentsOf(InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments.Select(argument => argument.Expression).ToList();

    /// <summary>The first invocation of one of the given names in a definition, or null when it calls none.</summary>
    /// <param name="parsed">The definition syntax.</param>
    /// <param name="names">The method names to find.</param>
    /// <returns>The first matching invocation, or null.</returns>
    private static InvocationExpressionSyntax? FirstInvocation(DefinitionSyntax parsed, params string[] names) =>
        parsed.Invocations.FirstOrDefault(invocation => names.Contains(InvocationName(invocation)));

    /// <summary>The string literal values one syntax node holds, in document order.</summary>
    /// <param name="node">The syntax node to read.</param>
    /// <returns>The string literal values.</returns>
    private static List<string> StringsOf(SyntaxNode node)
    {
        var values = new List<string>();

        foreach (var literal in node.DescendantNodesAndSelf().OfType<LiteralExpressionSyntax>())
        {
            if (literal.IsKind(SyntaxKind.StringLiteralExpression) && literal.Token.Value is string value)
            {
                values.Add(value);
            }
        }

        return values;
    }

    /// <summary>The first string literal value among the given expressions, or null when none holds one.</summary>
    /// <param name="expressions">The expressions to read.</param>
    /// <returns>The first string literal value, or null.</returns>
    private static string? FirstStringOf(IEnumerable<ExpressionSyntax> expressions) =>
        expressions.SelectMany(expression => StringsOf(expression)).FirstOrDefault();

    /// <summary>The member and identifier names one syntax node holds: member access names and standalone identifiers.</summary>
    /// <param name="node">The syntax node to read.</param>
    /// <returns>The names as written.</returns>
    private static HashSet<string> NamesOf(SyntaxNode node)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var member in node.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            names.Add(member.Name.Identifier.ValueText);
        }

        foreach (var identifier in node.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (identifier.Parent is not MemberAccessExpressionSyntax)
            {
                names.Add(identifier.Identifier.ValueText);
            }
        }

        return names;
    }

    /// <summary>Whether one syntax node references one permission: by its literal name or by the Pascal spelling of that name, as a constant carries it, including a name built by constant string concatenation or interpolation.</summary>
    /// <param name="node">The syntax node to read.</param>
    /// <param name="permission">The permission name the record grants.</param>
    /// <returns>True when the node references the permission; otherwise false.</returns>
    private static bool ReferencesPermission(SyntaxNode node, string permission) =>
        StringsOf(node).Contains(permission)
        || NamesOf(node).Contains(Naming.Pascal(permission))
        || CombinedStringsOf(node).Contains(permission, StringComparison.Ordinal);

    /// <summary>The constant string text one syntax node holds: its string literals and interpolated text joined in document order, so a concatenated or interpolated prefix and name read as the value they build.</summary>
    /// <param name="node">The syntax node to read.</param>
    /// <returns>The joined constant string text.</returns>
    private static string CombinedStringsOf(SyntaxNode node)
    {
        var builder = new System.Text.StringBuilder();

        foreach (var part in node.DescendantNodesAndSelf())
        {
            switch (part)
            {
                case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression)
                    && literal.Token.Value is string value:
                    builder.Append(value);
                    break;
                case InterpolatedStringTextSyntax text:
                    builder.Append(text.TextToken.ValueText);
                    break;
            }
        }

        return builder.ToString();
    }

    /// <summary>Whether one syntax node names the system policy: a System or SystemOr member, or the System literal, on any receiver such as AccessPolicies.System, AccessPolicies.SystemOr or MessagePolicy.System. The literal policy key <c>"system"</c> the literal renderer emits matches case-insensitively, beside the <c>System.</c> and <c>System/</c> prefixes.</summary>
    /// <param name="node">The syntax node to read.</param>
    /// <returns>True when the node names the system policy; otherwise false.</returns>
    private static bool IsSystemPolicy(SyntaxNode node) =>
        NamesOf(node).Any(name => name is "System" or "SystemOr" || name.StartsWith("SystemOr", StringComparison.Ordinal))
        || StringsOf(node).Any(value => value is "System" || string.Equals(value, "system", StringComparison.OrdinalIgnoreCase) || value.StartsWith("System.", StringComparison.Ordinal) || value.StartsWith("System/", StringComparison.Ordinal));

    /// <summary>Whether one syntax node names the self policy: a Self member or self prefix constant, or constant string text beginning with the self prefix, as a SelfPrefix concatenation or a self: literal builds it.</summary>
    /// <param name="node">The syntax node to read.</param>
    /// <returns>True when the node names the self policy; otherwise false.</returns>
    private static bool IsSelfPolicy(SyntaxNode node) =>
        NamesOf(node).Any(name => name == "Self"
            || name.StartsWith("Self", StringComparison.Ordinal)
            || name.EndsWith("Self", StringComparison.Ordinal))
        || CombinedStringsOf(node).StartsWith("self", StringComparison.OrdinalIgnoreCase)
        || StringsOf(node).Any(value => value.StartsWith("self:", StringComparison.OrdinalIgnoreCase) || value.StartsWith("self/", StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a definition declares the exemption of one declaration type: an Exempt invocation on that declaration or over that declaration, an Exempt creation over it, or a bare Exempt call.</summary>
    /// <param name="parsed">The definition syntax.</param>
    /// <param name="declarationName">The declaration type the exemption exempts, such as IdempotencyDeclaration.</param>
    /// <returns>True when the definition exempts the declaration; otherwise false.</returns>
    private static bool DeclaresExemption(DefinitionSyntax parsed, string declarationName)
    {
        foreach (var invocation in parsed.Invocations)
        {
            if (InvocationName(invocation) != "Exempt")
            {
                continue;
            }

            var typeArguments = InvocationTypeArguments(invocation);
            var receiver = ReceiverRootName(invocation);

            if (typeArguments.Contains(declarationName)
                || string.Equals(receiver, declarationName, StringComparison.Ordinal)
                || (typeArguments.Count == 0 && receiver.Length == 0))
            {
                return true;
            }
        }

        foreach (var creation in parsed.Creations)
        {
            if (TypeNameOf(creation.Type) == "Exempt"
                && creation.Type is GenericNameSyntax generic
                && generic.TypeArgumentList.Arguments.Select(TypeNameOf).Contains(declarationName))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a definition declares the exemption of one declaration type, directly or through a one-hop static helper that returns that declaration's exemption, such as a platform audit helper.</summary>
    /// <param name="model">The loaded project model that holds the parsed source trees the helper is read from.</param>
    /// <param name="parsed">The definition syntax.</param>
    /// <param name="declarationName">The declaration type the exemption exempts, such as AuditDeclaration.</param>
    /// <returns>True when the definition exempts the declaration; otherwise false.</returns>
    private static bool DeclaresExemption(ProjectModel model, DefinitionSyntax parsed, string declarationName)
    {
        if (DeclaresExemption(parsed, declarationName))
        {
            return true;
        }

        foreach (var invocation in parsed.Invocations)
        {
            foreach (var fact in HelperFactsOf(model, invocation))
            {
                if (fact.CreationType == "Exempt" && fact.TypeArguments.Contains(declarationName))
                {
                    return true;
                }

                if (fact.CreationType is null
                    && fact.InnerName == "Exempt"
                    && (fact.Receiver == declarationName
                        || fact.TypeArguments.Contains(declarationName)
                        || (fact.Receiver.Length == 0 && fact.TypeArguments.Count == 0)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The first invocation of one of the given names in a definition, counting a one-hop static helper call whose method returns that named declaration, or null when it calls none.</summary>
    /// <param name="model">The loaded project model that holds the parsed source trees the helper is read from.</param>
    /// <param name="parsed">The definition syntax.</param>
    /// <param name="names">The method names to find.</param>
    /// <returns>The first matching invocation, or null.</returns>
    private static InvocationExpressionSyntax? FirstEffectiveInvocation(ProjectModel model, DefinitionSyntax parsed, params string[] names)
    {
        if (FirstInvocation(parsed, names) is { } direct)
        {
            return direct;
        }

        foreach (var invocation in parsed.Invocations)
        {
            if (HelperFactsOf(model, invocation).Any(fact => fact.CreationType is null && names.Contains(fact.InnerName)))
            {
                return invocation;
            }
        }

        return null;
    }

    /// <summary>The declaration facts the one-hop static helper an invocation calls returns, or an empty list when the invocation calls no such helper.</summary>
    /// <param name="model">The loaded project model that holds the parsed source trees and backend roots the helper is read from.</param>
    /// <param name="invocation">The invocation to resolve.</param>
    /// <returns>The declaration facts of the helper method, or an empty list.</returns>
    private static List<HelperFact> HelperFactsOf(ProjectModel model, InvocationExpressionSyntax invocation)
    {
        var receiver = ReceiverRootName(invocation);

        if (receiver.Length == 0)
        {
            return [];
        }

        var key = receiver + "." + InvocationName(invocation);
        var index = HelperIndexOf(model);

        if (index.TryGetValue(key, out var facts) && facts.Count > 0)
        {
            return facts;
        }

        return BuildHelperFactsOnDemand(model, invocation.SyntaxTree.FilePath, receiver, InvocationName(invocation), index);
    }

    /// <summary>The one-hop static helper index of a model, built once from its parsed source trees.</summary>
    /// <param name="model">The loaded project model that holds the parsed source trees.</param>
    /// <returns>The helper facts by declaring type and method name.</returns>
    private static Dictionary<string, List<HelperFact>> HelperIndexOf(ProjectModel model) =>
        HelperFactsByModel.GetValue(model, static candidate => BuildHelperIndex(candidate));

    /// <summary>Reads the declaration facts of one static helper method from every parsed source tree.</summary>
    /// <param name="model">The loaded project model that holds the parsed source trees.</param>
    /// <returns>The helper facts by declaring type and method name.</returns>
    private static Dictionary<string, List<HelperFact>> BuildHelperIndex(ProjectModel model)
    {
        var index = new Dictionary<string, List<HelperFact>>(StringComparer.Ordinal);

        foreach (var tree in model.SourceTrees.Values)
        {
            CollectHelperFacts(tree.GetRoot(), index, typeName: null, methodName: null);
        }

        return index;
    }

    /// <summary>The backend C# files of a model keyed by simple file name, built once per model while skipping build outputs.</summary>
    /// <param name="model">The loaded project model that names the backend roots.</param>
    /// <returns>The matching backend file paths grouped by simple file name.</returns>
    private static Dictionary<string, List<string>> BackendSourceFilesOf(ProjectModel model) =>
        BackendSourceFilesByModel.GetValue(model, static candidate => BuildBackendSourceFileIndex(candidate));

    /// <summary>Walks every configured backend root once and indexes all C# files by simple file name, skipping bin, obj, .git, and node_modules directories.</summary>
    /// <param name="model">The loaded project model that names the backend roots.</param>
    /// <returns>The indexed backend C# paths keyed by simple file name.</returns>
    private static Dictionary<string, List<string>> BuildBackendSourceFileIndex(ProjectModel model)
    {
        var filesByName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in SourceRoots.BackendRoots(model.Config))
        {
            if (root.Length == 0 || !Directory.Exists(root))
            {
                continue;
            }

            Stack<string> pending = new();
            pending.Push(root);

            while (pending.Count > 0)
            {
                var current = pending.Pop();

                try
                {
                    foreach (var file in Directory.EnumerateFiles(current, "*.cs", SearchOption.TopDirectoryOnly))
                    {
                        var fileName = Path.GetFileName(file);

                        if (!filesByName.TryGetValue(fileName, out var list))
                        {
                            list = [];
                            filesByName[fileName] = list;
                        }

                        list.Add(file);
                    }

                    foreach (var child in Directory.EnumerateDirectories(current))
                    {
                        var folderName = Path.GetFileName(child);

                        if (folderName.Equals("bin", StringComparison.OrdinalIgnoreCase)
                            || folderName.Equals("obj", StringComparison.OrdinalIgnoreCase)
                            || folderName.Equals(".git", StringComparison.OrdinalIgnoreCase)
                            || folderName.Equals("node_modules", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        pending.Push(child);
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // An unreadable folder contributes no helper files; the remaining folders still index cleanly.
                }
            }
        }

        return filesByName;
    }

    /// <summary>Reads one static helper method's declaration facts from the backend roots when the parsed trees hold none, caching the answer including a miss.</summary>
    /// <param name="model">The loaded project model that names the backend roots.</param>
    /// <param name="hintFile">The definition file the invocation sits in, searched first.</param>
    /// <param name="receiver">The simple name of the helper type the invocation is called on.</param>
    /// <param name="methodName">The helper method name the invocation calls.</param>
    /// <param name="index">The helper index the resolved facts are cached in.</param>
    /// <returns>The declaration facts of the helper method, or an empty list.</returns>
    private static List<HelperFact> BuildHelperFactsOnDemand(
        ProjectModel model, string hintFile, string receiver, string methodName, Dictionary<string, List<HelperFact>> index)
    {
        var key = receiver + "." + methodName;
        List<string> candidates = [];

        if (!string.IsNullOrEmpty(hintFile) && Path.GetDirectoryName(hintFile) is { } hintFolder)
        {
            var beside = Path.Combine(hintFolder, receiver + ".cs");

            if (File.Exists(beside))
            {
                candidates.Add(beside);
            }
        }

        if (BackendSourceFilesOf(model).TryGetValue(receiver + ".cs", out var indexed))
        {
            candidates.AddRange(indexed);
        }

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string text;

            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            CollectHelperFacts(CSharpSyntaxTree.ParseText(text).GetRoot(), index, receiver, methodName);

            if (index.TryGetValue(key, out var found) && found.Count > 0)
            {
                return found;
            }
        }

        index.TryAdd(key, []);
        return [];
    }

    /// <summary>Collects the declaration facts of the static helper methods in one syntax tree into the index, optionally for one type and method only.</summary>
    /// <param name="root">The syntax root to read, or a root parsed on demand from one file.</param>
    /// <param name="index">The helper index collected so far, added to in place.</param>
    /// <param name="typeName">The simple helper type name to collect, or null for every type.</param>
    /// <param name="methodName">The helper method name to collect, or null for every method of the type.</param>
    private static void CollectHelperFacts(SyntaxNode root, Dictionary<string, List<HelperFact>> index, string? typeName, string? methodName)
    {
        foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (typeName is not null && type.Identifier.ValueText != typeName)
            {
                continue;
            }

            foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
            {
                if (methodName is not null && method.Identifier.ValueText != methodName)
                {
                    continue;
                }

                var isStatic = method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword));
                var returnsDeclaration = TypeNameOf(method.ReturnType).EndsWith("Declaration", StringComparison.Ordinal);

                if (!isStatic && !returnsDeclaration)
                {
                    continue;
                }

                var facts = new List<HelperFact>();

                foreach (var inner in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    var innerName = InvocationName(inner);
                    var innerReceiver = ReceiverRootName(inner);
                    var innerArguments = InvocationTypeArguments(inner);

                    if (IsDeclarationFact(innerName, innerReceiver, innerArguments))
                    {
                        facts.Add(new HelperFact(innerName, innerReceiver, innerArguments, null));
                    }
                }

                foreach (var creation in method.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
                {
                    var creationType = TypeNameOf(creation.Type);
                    var creationArguments = creation.Type is GenericNameSyntax generic
                        ? generic.TypeArgumentList.Arguments.Select(TypeNameOf).ToList()
                        : new List<string>();

                    if (creationType == "Exempt" || creationType.EndsWith("Declaration", StringComparison.Ordinal))
                    {
                        facts.Add(new HelperFact(string.Empty, string.Empty, creationArguments, creationType));
                    }
                }

                if (facts.Count == 0)
                {
                    continue;
                }

                var key = type.Identifier.ValueText + "." + method.Identifier.ValueText;

                if (!index.TryGetValue(key, out var held))
                {
                    held = [];
                    index[key] = held;
                }

                held.AddRange(facts);
            }
        }
    }

    /// <summary>Whether one inner invocation reads as a pipeline declaration: a headed declaration method, a call on a declaration type, or a call over a declaration type.</summary>
    /// <param name="innerName">The inner method name.</param>
    /// <param name="innerReceiver">The receiver root name the inner call is made on.</param>
    /// <param name="innerArguments">The type argument names of the inner call.</param>
    /// <returns>True when the inner call reads as a declaration; otherwise false.</returns>
    private static bool IsDeclarationFact(string innerName, string innerReceiver, List<string> innerArguments) =>
        innerName is "Exempt" or "Audited" or "NotAudited" or "WithTargetFrom" or "WithTargetsFrom"
            or "Authorized" or "NotIdempotent" or "Idempotent" or "KeyedBy" or "KeyedByContext"
        || innerReceiver.EndsWith("Declaration", StringComparison.Ordinal)
        || innerArguments.Any(argument => argument.EndsWith("Declaration", StringComparison.Ordinal));

    /// <summary>Whether a definition declares RecentSignIn for the record's exact window setting: a RecentSignIn invocation naming the full setting identifier or its Pascal constant, the window constant among the Authorized arguments, or a literal policy key starting with <c>recent-sign-in</c> among the Authorized arguments, as the literal renderer emits.</summary>
    /// <param name="parsed">The authorization definition syntax.</param>
    /// <param name="authorizedArguments">The Authorized invocation arguments, or an empty list.</param>
    /// <param name="window">The recent sign-in window setting the record states.</param>
    /// <param name="declared">The window text the definition declares, or an empty string when it declares none.</param>
    /// <returns>True when the definition declares RecentSignIn for the exact window; otherwise false.</returns>
    private static bool DeclaresRecentSignIn(DefinitionSyntax parsed, List<ExpressionSyntax> authorizedArguments, string window, out string declared)
    {
        declared = string.Empty;
        var segment = window[(window.LastIndexOf('/') + 1)..];
        var windowName = Naming.Pascal(segment);

        foreach (var invocation in parsed.Invocations.Where(candidate =>
            InvocationName(candidate) is "RecentSignIn" or "RecentSignInSelf"))
        {
            var arguments = ArgumentsOf(invocation);
            var literals = arguments.SelectMany(argument => StringsOf(argument)).ToList();
            var literal = literals
                .FirstOrDefault(value => string.Equals(value, window, StringComparison.Ordinal));

            if (literal is not null)
            {
                declared = literal;
                return true;
            }

            if (arguments.Any(argument => NamesOf(argument).Contains(windowName)))
            {
                declared = windowName;
                return true;
            }

            // A platform helper like AccessPolicies.RecentSignIn("close-year") or RecentSignInSelf("...")
            // binds the permission to the platform's recent-sign-in policy; accept non-setting literals
            // while still rejecting any mismatched "setting/..." identifier.
            if (literals.Count > 0
                && !literals.Any(value => value.StartsWith("setting/", StringComparison.Ordinal)))
            {
                declared = literals[0];
                return true;
            }

            if (declared.Length == 0)
            {
                declared = literals.FirstOrDefault()
                    ?? arguments.SelectMany(argument => NamesOf(argument)).FirstOrDefault()
                    ?? string.Empty;
            }
        }

        if (declared.Length == 0
            && windowName.StartsWith("RecentSignIn", StringComparison.Ordinal)
            && authorizedArguments.Any(argument => NamesOf(argument).Contains(windowName)))
        {
            declared = windowName;
            return true;
        }

        // The literal renderer writes the recent sign-in policy as one quoted key among the
        // Authorized arguments, such as "recent-sign-in(permission/...)" or
        // "recent-sign-in(signed-in)", with no RecentSignIn invocation to read.
        if (declared.Length == 0
            && authorizedArguments.SelectMany(argument => StringsOf(argument))
                .FirstOrDefault(value => value.StartsWith("recent-sign-in", StringComparison.OrdinalIgnoreCase)) is { } literalKey)
        {
            declared = literalKey;
            return true;
        }

        return false;
    }

    /// <summary>The 1-based line of one syntax node.</summary>
    /// <param name="node">The syntax node to locate.</param>
    /// <returns>The 1-based line number.</returns>
    private static int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

    /// <summary>The grant the use case record states in access.grant, or the system identity when it states access.runsAs system with no grant, or null when it states neither.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The grant string, or null.</returns>
    private static string? GrantOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Access, out var access)
            || access.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (access.TryGetProperty(RecordFields.Grant, out var grant)
            && grant.ValueKind == JsonValueKind.String)
        {
            return grant.GetString();
        }

        return RunsAsSystem(record) ? "system" : null;
    }

    /// <summary>Whether the use case record states access.runsAs system beside its person grant.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when access.runsAs is system; otherwise false.</returns>
    private static bool RunsAsSystem(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Access, out var access)
        && access.ValueKind == JsonValueKind.Object
        && access.TryGetProperty("runsAs", out var runsAs)
        && runsAs.ValueKind == JsonValueKind.String
        && runsAs.GetString() == "system";

    /// <summary>The recent sign-in window the use case record states, or null when it states none.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The setting id, or null.</returns>
    private static string? RecentSignInOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Access, out var access)
            || access.ValueKind != JsonValueKind.Object
            || !access.TryGetProperty(RecordFields.RecentSignInWindow, out var window)
            || window.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return window.GetString();
    }

    /// <summary>Whether the use case record exempts audit: an exemptBecause, or level none.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when the record exempts audit.</returns>
    private static bool AuditExemptOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Audit, out var audit)
            || audit.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (audit.TryGetProperty(RecordFields.ExemptBecause, out _))
        {
            return true;
        }

        return audit.TryGetProperty(RecordFields.Level, out var level)
            && level.ValueKind == JsonValueKind.String
            && level.GetString() == "none";
    }

    /// <summary>The idempotency mode the use case record states, or null when it states none.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The mode string, or null.</returns>
    private static string? IdempotencyModeOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
            || idempotency.ValueKind != JsonValueKind.Object
            || !idempotency.TryGetProperty(RecordFields.Mode, out var mode)
            || mode.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return mode.GetString();
    }

    /// <summary>The idempotency key the use case record states, or null when it states none.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The key string, or null.</returns>
    private static string? IdempotencyKeyOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
            || idempotency.ValueKind != JsonValueKind.Object
            || !idempotency.TryGetProperty(RecordFields.Key, out var key)
            || key.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return key.GetString();
    }

    /// <summary>One segment of a hold key template: a literal run as written, or a placeholder by its normalized input member name.</summary>
    /// <param name="IsPlaceholder">Whether the segment is a placeholder.</param>
    /// <param name="Text">The literal text, or the normalized placeholder member name.</param>
    private sealed record KeySegment(bool IsPlaceholder, string Text);

    /// <summary>One parsed definition class: its declaration and the invocations and object creations it holds.</summary>
    /// <param name="Declaration">The definition class declaration, or null when the file declares none under the definition name.</param>
    /// <param name="Invocations">The invocations inside the class, in document order.</param>
    /// <param name="Creations">The object creations inside the class, in document order.</param>
    private sealed record DefinitionSyntax(
        ClassDeclarationSyntax? Declaration,
        List<InvocationExpressionSyntax> Invocations,
        List<ObjectCreationExpressionSyntax> Creations);

    /// <summary>One base type of a definition class: its simple name and its type argument names.</summary>
    /// <param name="Name">The simple base type name, such as IAuditDefinition.</param>
    /// <param name="Arguments">The simple type argument names, in order.</param>
    private sealed record BaseFact(string Name, List<string> Arguments);

    /// <summary>One declaration fact inside a static helper method: the inner declaration call it returns, or the declaration creation it returns.</summary>
    /// <param name="InnerName">The inner invocation name, such as Exempt or Audited; empty for a creation.</param>
    /// <param name="Receiver">The receiver root name of the inner call, such as AuditDeclaration; empty for a bare call or a creation.</param>
    /// <param name="TypeArguments">The type argument names of the inner call or creation.</param>
    /// <param name="CreationType">The simple creation type name when the fact is a creation; otherwise null.</param>
    private sealed record HelperFact(string InnerName, string Receiver, List<string> TypeArguments, string? CreationType);
}
