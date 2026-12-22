using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves pipeline definitions preserve the explicit policy primitives the records state: recent sign-in and system-or authorization, audit reason and target fidelity, tenantless tenancy, create-conflict idempotency, and positive hold patience.</summary>
public sealed class PipelineDefinitionsFidelityTests
{
    /// <summary>A stated recent sign-in window binds the recent sign-in form of a signed-in, permission, and self grant alike.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecentSignInWindowRendersRecentSignInForEveryGrantForm()
    {
        using var temp = TestCli.Temp("sync");

        var signedInDuration = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "signed-in-duration.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "signed-in", "tenant": "own", "recentSignInWindow": "PT15M"}}""");
        var signedInSetting = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "signed-in-setting.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "signed-in", "tenant": "own", "recentSignInWindow": "setting/authentication.recent-sign-in"}}""");
        var permission = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "permission.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own", "recentSignInWindow": "PT15M"}}""");
        var self = UseCase(
            "use-case/lending.read-loan",
            Path.Combine(temp.Path, "self.yaml"),
            """{"title": "Read Loan", "kind": "query", "access": {"grant": "self(permission/read-loans)", "tenant": "own", "recentSignInWindow": "PT15M"}}""");

        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.RecentSignIn(TimeSpan.FromMinutes(15)))",
            Render(signedInDuration, "BorrowCopyCommand"));
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.RecentSignIn(\"setting/authentication.recent-sign-in\"))",
            Render(signedInSetting, "BorrowCopyCommand"));
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.RecentSignIn(\"borrow-copy\"))",
            Render(permission, "BorrowCopyCommand"));
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.RecentSignInSelf(\"read-loans\"))",
            Render(self, "ReadLoanQuery"));
    }

    /// <summary>A stated recentSignIn member preserves the recent sign-in form: a true member beside a signed-in grant binds the starter window, beside a permission grant binds the permission recent sign-in form, and a stated window text binds as a window.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecentSignInMemberRendersRecentSignInWithoutWindow()
    {
        using var temp = TestCli.Temp("sync");

        var signedIn = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "signed-in.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "signed-in", "tenant": "own", "recentSignIn": true}}""");
        var permission = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "permission.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own", "recentSignIn": true}}""");
        var windowText = UseCase(
            "use-case/lending.read-loan",
            Path.Combine(temp.Path, "window-text.yaml"),
            """{"title": "Read Loan", "kind": "query", "access": {"grant": "self(permission/read-loans)", "tenant": "own", "recentSignIn": "PT10M"}}""");
        var absent = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "absent.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own"}}""");

        var signedInText = Render(signedIn, "BorrowCopyCommand");
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.RecentSignIn(TimeSpan.FromMinutes(15)))",
            signedInText);
        Assert.Contains("using System;", signedInText);
        Assert.DoesNotContain("using System.Collections.Generic;", signedInText);

        var permissionText = Render(permission, "BorrowCopyCommand");
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.RecentSignIn(\"borrow-copy\"))",
            permissionText);
        Assert.DoesNotContain("using System;", permissionText);
        Assert.DoesNotContain("using System.Collections.Generic;", permissionText);
        Assert.DoesNotContain("AccessPolicies.Permission(\"borrow-copy\")", permissionText);

        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.RecentSignInSelf(\"read-loans\"))",
            Render(windowText, "ReadLoanQuery"));

        var absentText = Render(absent, "BorrowCopyCommand");
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"borrow-copy\"))",
            absentText);
        Assert.DoesNotContain("RecentSignIn", absentText);
    }

    /// <summary>An orSystem true member wraps the grant policy in SystemOr beside a permission and a signed-in grant, a false member leaves the plain policy, and a system grant already naming the system policy is never double-wrapped.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OrSystemTrueRendersSystemOrAroundTheGrant()
    {
        using var temp = TestCli.Temp("sync");

        var permission = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "permission.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own", "orSystem": true}}""");
        var signedIn = UseCase(
            "use-case/lending.list-loans",
            Path.Combine(temp.Path, "signed-in.yaml"),
            """{"title": "List Loans", "kind": "query", "access": {"grant": "signed-in", "tenant": "own", "orSystem": true}}""");
        var refused = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "refused.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own", "orSystem": false}}""");
        var system = UseCase(
            "use-case/lending.expire-loans",
            Path.Combine(temp.Path, "system.yaml"),
            """{"title": "Expire Loans", "kind": "command", "access": {"grant": "system", "tenant": "none", "orSystem": true}}""");
        var runsAs = UseCase(
            "use-case/lending.borrow-copy",
            Path.Combine(temp.Path, "runs-as.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own", "runsAs": "system"}}""");

        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.SystemOr(AccessPolicies.Permission(\"borrow-copy\")))",
            Render(permission, "BorrowCopyCommand"));
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.SystemOr(AccessPolicies.InTenant(AccessPolicies.SignedIn)))",
            Render(signedIn, "ListLoansQuery"));

        var refusedText = Render(refused, "BorrowCopyCommand");
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"borrow-copy\"))",
            refusedText);
        Assert.DoesNotContain("SystemOr", refusedText);

        var systemText = Render(system, "ExpireLoansCommand");
        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.System)",
            systemText);
        Assert.DoesNotContain("SystemOr(AccessPolicies.System)", systemText);

        Assert.Contains(
            "AuthorizationDeclaration.Authorized(AccessPolicies.SystemOr(AccessPolicies.Permission(\"borrow-copy\")))",
            Render(runsAs, "BorrowCopyCommand"));
    }

    /// <summary>Audit reasonSource naming a message property renders WithReasonFrom on that property: a string reason reads plainly, a strongly-typed identifier reason reads its Value, and an undeclared property renders no reason selector.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditReasonSourceMessageRendersWithReasonFrom()
    {
        using var temp = TestCli.Temp("sync");
        var inputs = """[{"name": "todoListId", "meaning": "The todo list.", "type": "TodoListId"}, {"name": "reason", "meaning": "The reason.", "type": "string"}]""";

        var fromReason = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "from-reason.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"targetProperty\": \"todoListId\", \"reasonSource\": \"message.reason\"}}");
        var fromId = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "from-id.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"targetProperty\": \"todoListId\", \"reasonSource\": \"message.todoListId\"}}");
        var undeclared = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "undeclared.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"targetProperty\": \"todoListId\", \"reasonSource\": \"message.missing\"}}");

        var fromReasonText = Render(fromReason, "RenameTodoListCommand");
        Assert.Contains(
            ".WithReasonFrom<RenameTodoListCommand>(static command => command.Reason.ToString())",
            fromReasonText);

        var fromIdText = Render(fromId, "RenameTodoListCommand");
        Assert.Contains(
            ".WithReasonFrom<RenameTodoListCommand>(static command => command.TodoListId.Value.ToString())",
            fromIdText);
        Assert.DoesNotContain("command.TodoListId.ToString()", fromIdText);

        Assert.DoesNotContain("WithReasonFrom", Render(undeclared, "RenameTodoListCommand"));
    }

    /// <summary>Audit reasonSource runtime omits WithReasonFrom from the static definition even beside a reason template, while a template without a reasonSource keeps its WithReasonFrom projector.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditReasonSourceRuntimeOmitsWithReasonFrom()
    {
        using var temp = TestCli.Temp("sync");
        var inputs = """[{"name": "reason", "meaning": "The reason.", "type": "string"}]""";

        var runtime = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "runtime.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"reasonSource\": \"runtime\", \"reasonTemplate\": \"{reason}\"}}");
        var templated = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "templated.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"reasonTemplate\": \"Renamed: {reason}\"}}");

        Assert.DoesNotContain("WithReasonFrom", Render(runtime, "RenameTodoListCommand"));
        Assert.Contains(
            ".WithReasonFrom<RenameTodoListCommand>(static command => $\"Renamed: {command.Reason}\")",
            Render(templated, "RenameTodoListCommand"));
    }

    /// <summary>Audit targetProperty naming a strongly-typed identifier input renders WithTargetFrom reading its Value, an untyped id input reads plainly, and an undeclared targetProperty renders no target projector.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditTargetPropertyReadsTypedIdentifierValue()
    {
        using var temp = TestCli.Temp("sync");

        var typed = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "typed.yaml"),
            """{"title": "Rename Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "inputs": [{"name": "todoListId", "meaning": "The todo list.", "type": "TodoListId"}], "audit": {"level": "required", "category": "tenant-configuration", "targetKind": "todo-list", "targetProperty": "todoListId"}}""");
        var untyped = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "untyped.yaml"),
            """{"title": "Rename Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "inputs": [{"name": "todoListId", "meaning": "The todo list.", "type": "id"}], "audit": {"level": "required", "category": "tenant-configuration", "targetKind": "todo-list", "targetProperty": "todoListId"}}""");
        var undeclared = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "undeclared.yaml"),
            """{"title": "Rename Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "inputs": [{"name": "reason", "meaning": "The reason.", "type": "string"}], "audit": {"level": "required", "category": "tenant-configuration", "targetKind": "todo-list", "targetProperty": "todoListId"}}""");

        var typedText = Render(typed, "RenameTodoListCommand");
        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => command.TodoListId.Value.ToString())",
            typedText);
        Assert.DoesNotContain("command.TodoListId.ToString()", typedText);

        var untypedText = Render(untyped, "RenameTodoListCommand");
        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => command.TodoListId.ToString())",
            untypedText);
        Assert.DoesNotContain(".Value.ToString()", untypedText);

        Assert.DoesNotContain("WithTargetFrom", Render(undeclared, "RenameTodoListCommand"));
    }

    /// <summary>Audit targets naming strongly-typed identifier inputs read their Value in a single target, an interpolated single-placeholder target, and both branches of a conditional target, while an untyped id target keeps the plain read.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditTargetsReadTypedIdentifierValues()
    {
        using var temp = TestCli.Temp("sync");
        var inputs = """[{"name": "todoListId", "meaning": "The todo list.", "type": "TodoListId"}, {"name": "reminderId", "meaning": "The reminder.", "type": "ReminderId"}, {"name": "rush", "meaning": "A rush entry.", "type": "boolean"}]""";

        var single = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "single.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"target\": \"todoListId\"}}");
        var interpolated = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "interpolated.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"target\": \"{todoListId}\"}}");
        var conditional = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "conditional.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"target\": {\"kind\": \"conditional\", \"when\": \"rush\", \"then\": \"reminderId\", \"else\": \"todoListId\"}}}");

        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => command.TodoListId.Value.ToString())",
            Render(single, "RenameTodoListCommand"));
        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => command.TodoListId.Value.ToString())",
            Render(interpolated, "RenameTodoListCommand"));
        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => command.Rush ? command.ReminderId.Value.ToString() : command.TodoListId.Value.ToString())",
            Render(conditional, "RenameTodoListCommand"));
    }

    /// <summary>A composite array audit target and an interpolated audit target with literal text or several placeholders read each strongly-typed identifier member through its Value, while a string member in the same template reads plainly and an untyped id member keeps the plain read.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditCompositeAndTemplatedTargetsReadTypedIdentifierValues()
    {
        using var temp = TestCli.Temp("sync");
        var inputs = """[{"name": "todoListId", "meaning": "The todo list.", "type": "TodoListId"}, {"name": "reminderId", "meaning": "The reminder.", "type": "ReminderId"}, {"name": "title", "meaning": "The title.", "type": "string"}]""";
        var untypedInputs = """[{"name": "todoListId", "meaning": "The todo list.", "type": "id"}, {"name": "title", "meaning": "The title.", "type": "string"}]""";

        var composite = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "composite.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"target\": [\"todoListId\", \"reminderId\"]}}");
        var literalTemplate = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "literal-template.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"target\": \"list:{todoListId}\"}}");
        var severalPlaceholders = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "several-placeholders.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"target\": \"{todoListId}:{reminderId}:{title}\"}}");
        var reasonTemplate = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "reason-template.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"reasonTemplate\": \"list:{todoListId}:{title}\"}}");
        var untypedLiteral = UseCase(
            "use-case/tasks.rename-todo-list",
            Path.Combine(temp.Path, "untyped-literal.yaml"),
            "{\"title\": \"Rename Todo List\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + untypedInputs + ", \"audit\": {\"level\": \"required\", \"category\": \"tenant-configuration\", \"targetKind\": \"todo-list\", \"target\": \"list:{todoListId}\"}}");

        var compositeText = Render(composite, "RenameTodoListCommand");
        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => $\"{command.TodoListId.Value.ToString()}:{command.ReminderId.Value.ToString()}\")",
            compositeText);
        Assert.DoesNotContain("{command.TodoListId}", compositeText);
        Assert.DoesNotContain("{command.ReminderId}", compositeText);
        Assert.DoesNotContain("command.TodoListId.ToString()", compositeText);

        var literalText = Render(literalTemplate, "RenameTodoListCommand");
        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => $\"list:{command.TodoListId.Value.ToString()}\")",
            literalText);
        Assert.DoesNotContain("{command.TodoListId}", literalText);

        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => $\"{command.TodoListId.Value.ToString()}:{command.ReminderId.Value.ToString()}:{command.Title}\")",
            Render(severalPlaceholders, "RenameTodoListCommand"));

        Assert.Contains(
            ".WithReasonFrom<RenameTodoListCommand>(static command => $\"list:{command.TodoListId.Value.ToString()}:{command.Title}\")",
            Render(reasonTemplate, "RenameTodoListCommand"));

        var untypedText = Render(untypedLiteral, "RenameTodoListCommand");
        Assert.Contains(
            ".WithTargetFrom<RenameTodoListCommand>(static command => $\"list:{command.TodoListId}\")",
            untypedText);
        Assert.DoesNotContain(".Value.ToString()", untypedText);
    }

    /// <summary>A tenant none declaration renders TenancyDeclaration.None with its stated reason or the default reason and never Required, while a cross-tenant declaration renders CrossTenant.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TenantNoneRendersTenancyNoneNeverRequired()
    {
        using var temp = TestCli.Temp("sync");

        var noneWithReason = UseCase(
            "use-case/tasks.read-public-todo-summary",
            Path.Combine(temp.Path, "none-reason.yaml"),
            """{"title": "Read Public Todo Summary", "kind": "query", "access": {"grant": "anonymous", "tenant": "none", "tenantReason": "Public summary endpoint has no tenant boundary."}}""");
        var noneDefault = UseCase(
            "use-case/tasks.read-public-todo-summary",
            Path.Combine(temp.Path, "none-default.yaml"),
            """{"title": "Read Public Todo Summary", "kind": "query", "access": {"grant": "anonymous", "tenant": "none"}}""");
        var crossTenant = UseCase(
            "use-case/tasks.read-public-todo-summary",
            Path.Combine(temp.Path, "cross.yaml"),
            """{"title": "Read Public Todo Summary", "kind": "query", "access": {"grant": "permission/manage-tasks", "tenant": "cross-tenant", "tenantReason": "Reads every tenant summary."}}""");

        var withReasonText = Render(noneWithReason, "ReadPublicTodoSummaryQuery");
        Assert.Contains(
            "public TenancyDeclaration Tenancy => TenancyDeclaration.None(\"Public summary endpoint has no tenant boundary.\");",
            withReasonText);
        Assert.DoesNotContain("TenancyDeclaration.Required()", withReasonText);

        var defaultText = Render(noneDefault, "ReadPublicTodoSummaryQuery");
        Assert.Contains(
            "public TenancyDeclaration Tenancy => TenancyDeclaration.None(\"The record declares no tenant.\");",
            defaultText);
        Assert.DoesNotContain("TenancyDeclaration.Required()", defaultText);

        Assert.Contains(
            "public TenancyDeclaration Tenancy => TenancyDeclaration.CrossTenant(\"Reads every tenant summary.\");",
            Render(crossTenant, "ReadPublicTodoSummaryQuery"));
    }

    /// <summary>Create-conflict and state-exempt idempotency modes render the exempt declaration with the stated reason or the mode itself, never a keyed declaration.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CreateConflictAndStateExemptRenderExemptIdempotency()
    {
        using var temp = TestCli.Temp("sync");

        var createConflict = UseCase(
            "use-case/tasks.create-todo-list",
            Path.Combine(temp.Path, "create-conflict.yaml"),
            """{"title": "Create Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "inputs": [{"name": "title", "meaning": "The title.", "type": "string"}], "idempotency": {"mode": "create-conflict", "reason": "A duplicate title refuses with a conflict."}}""");
        var createConflictBare = UseCase(
            "use-case/tasks.create-todo-list",
            Path.Combine(temp.Path, "create-conflict-bare.yaml"),
            """{"title": "Create Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "idempotency": {"mode": "create-conflict"}}""");
        var stateExempt = UseCase(
            "use-case/tasks.create-todo-list",
            Path.Combine(temp.Path, "state-exempt.yaml"),
            """{"title": "Create Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "idempotency": {"mode": "state-exempt", "reason": "The list state already holds the outcome."}}""");

        var conflictText = Render(createConflict, "CreateTodoListCommand");
        Assert.Contains(
            "public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.Exempt(\"A duplicate title refuses with a conflict.\");",
            conflictText);
        Assert.DoesNotContain("KeyedBy", conflictText);

        Assert.Contains(
            "public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.Exempt(\"create-conflict\");",
            Render(createConflictBare, "CreateTodoListCommand"));

        var exemptText = Render(stateExempt, "CreateTodoListCommand");
        Assert.Contains(
            "public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.Exempt(\"The list state already holds the outcome.\");",
            exemptText);
        Assert.DoesNotContain("KeyedBy", exemptText);
    }

    /// <summary>A keyed mode alias renders the keyed declaration, a boolean false replay renders ReplayResult false, a boolean true replay renders ReplayResult true, and a boolean false replay on a result-producing command fails the sync.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void KeyedModeAndBooleanReplayRenderKeyedDeclaration()
    {
        using var temp = TestCli.Temp("sync");

        var keyedRefuses = UseCase(
            "use-case/tasks.create-todo-list",
            Path.Combine(temp.Path, "keyed-refuses.yaml"),
            """{"title": "Create Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "inputs": [{"name": "title", "meaning": "The title.", "type": "string"}], "idempotency": {"mode": "keyed", "key": "{title}", "scope": "global", "replay": false}}""");
        var keyReplays = UseCase(
            "use-case/tasks.create-todo-list",
            Path.Combine(temp.Path, "key-replays.yaml"),
            """{"title": "Create Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "inputs": [{"name": "title", "meaning": "The title.", "type": "string"}], "idempotency": {"mode": "key", "key": "{title}", "scope": "global", "replay": true}}""");
        var refusesWithOutputs = UseCase(
            "use-case/tasks.create-todo-list",
            Path.Combine(temp.Path, "refuses-outputs.yaml"),
            """{"title": "Create Todo List", "kind": "command", "access": {"grant": "permission/manage-tasks", "tenant": "own"}, "inputs": [{"name": "title", "meaning": "The title.", "type": "string"}], "outputs": [{"name": "todoListId", "meaning": "The todo list.", "type": "TodoListId"}], "idempotency": {"mode": "key", "key": "{title}", "scope": "global", "replay": false}}""");

        Assert.Contains(
            "IdempotencyDeclaration.KeyedBy<CreateTodoListCommand>(static command => command.Title.ToString()) with { ReplayResult = false };",
            Render(keyedRefuses, "CreateTodoListCommand"));
        Assert.Contains(
            "IdempotencyDeclaration.KeyedBy<CreateTodoListCommand>(static command => command.Title.ToString()) with { ReplayResult = true };",
            Render(keyReplays, "CreateTodoListCommand"));

        var error = Assert.Throws<InvalidOperationException>(() => Render(refusesWithOutputs, "CreateTodoListCommand"));
        Assert.Contains("on a result-producing command cannot be declared", error.Message);
    }

    /// <summary>A keyed idempotency whose key names a derived input the command does not carry renders the context-keyed declaration and never reads the missing property, a mixed key over carried and derived inputs renders the context-keyed declaration, and a key over supplied inputs beside a derived input keeps its selector.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void KeyedIdempotencyWithDerivedInputRendersContextKey()
    {
        using var temp = TestCli.Temp("sync");
        var inputs = """[{"name": "todoListId", "meaning": "The todo list.", "type": "TodoListId", "origin": "caller"}, {"name": "todoItemId", "meaning": "The todo item.", "type": "TodoItemId", "origin": "derived"}, {"name": "title", "meaning": "The title.", "type": "string", "origin": "caller"}]""";
        var derivedOnlyInputs = """[{"name": "todoItemId", "meaning": "The todo item.", "type": "TodoItemId", "origin": "derived"}]""";

        var derivedKey = UseCase(
            "use-case/tasks.add-todo-item",
            Path.Combine(temp.Path, "derived-key.yaml"),
            "{\"title\": \"Add Todo Item\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"idempotency\": {\"mode\": \"key\", \"key\": \"{todoItemId}\", \"replay\": true}}");
        var mixedKey = UseCase(
            "use-case/tasks.add-todo-item",
            Path.Combine(temp.Path, "mixed-key.yaml"),
            "{\"title\": \"Add Todo Item\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"idempotency\": {\"mode\": \"key\", \"key\": \"{todoListId}:{todoItemId}\", \"replay\": true}}");
        var derivedOnlyKey = UseCase(
            "use-case/tasks.add-todo-item",
            Path.Combine(temp.Path, "derived-only-key.yaml"),
            "{\"title\": \"Add Todo Item\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + derivedOnlyInputs + ", \"idempotency\": {\"mode\": \"key\", \"key\": \"{todoItemId}\", \"replay\": true}}");
        var callerKey = UseCase(
            "use-case/tasks.add-todo-item",
            Path.Combine(temp.Path, "caller-key.yaml"),
            "{\"title\": \"Add Todo Item\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/manage-tasks\", \"tenant\": \"own\"}, \"inputs\": " + inputs + ", \"idempotency\": {\"mode\": \"key\", \"key\": \"{title}\", \"replay\": true}}");

        var derivedText = Render(derivedKey, "AddTodoItemCommand");
        Assert.Contains(
            "IdempotencyDeclaration.KeyedByContext() with { ReplayResult = true }",
            derivedText);
        Assert.DoesNotContain("command.TodoItemId", derivedText);
        Assert.DoesNotContain("IdempotencyDeclaration.KeyedBy<AddTodoItemCommand>", derivedText);

        var mixedText = Render(mixedKey, "AddTodoItemCommand");
        Assert.Contains(
            "IdempotencyDeclaration.KeyedByContext() with { ReplayResult = true }",
            mixedText);
        Assert.DoesNotContain("command.TodoItemId", mixedText);
        Assert.DoesNotContain("command.TodoListId", mixedText);

        var derivedOnlyText = Render(derivedOnlyKey, "AddTodoItemCommand");
        Assert.Contains(
            "IdempotencyDeclaration.KeyedByContext() with { ReplayResult = true }",
            derivedOnlyText);
        Assert.DoesNotContain("command.TodoItemId", derivedOnlyText);

        Assert.Contains(
            "IdempotencyDeclaration.KeyedBy<AddTodoItemCommand>(static command => command.Title.ToString()) with { ReplayResult = true }",
            Render(callerKey, "AddTodoItemCommand"));

        var handWrittenText = PipelineDefinitionsRenderer.RenderConcernDotnet(
            mixedKey,
            "AddTodoItemCommand",
            "Idempotency",
            "Sample.Tasks.Application.UseCases.TodoLists.AddTodoItem.Definitions",
            "Sample.Tasks.Application.UseCases.TodoLists.AddTodoItem.Inputs",
            handWrittenMessageMembers: new HashSet<string>(StringComparer.Ordinal) { "TodoListId", "TodoItemId", "Title" });
        Assert.NotNull(handWrittenText);
        Assert.Contains(
            "IdempotencyDeclaration.KeyedBy<AddTodoItemCommand>(static command => $\"{command.TodoListId}:{command.TodoItemId}\") with { ReplayResult = true }",
            handWrittenText);
        Assert.DoesNotContain("KeyedByContext", handWrittenText);
    }

    /// <summary>A zero or negative stated hold patience never renders: each zero form falls through to the thirty-second default, and no rendered hold names a zero duration.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HoldPatienceNeverRendersZero()
    {
        using var temp = TestCli.Temp("sync");

        string[] patiences =
        [
            "\"PT0S\"",
            "0",
            "\"0\"",
            "-5",
            "\"TimeSpan.Zero\"",
            "\"TimeSpan.FromSeconds(0)\"",
            "\"TimeSpan.FromSeconds(-1)\"",
            "\"System.TimeSpan.Zero\"",
            "\"TimeSpan.FromSeconds((0))\"",
            "\"(TimeSpan.Zero)\"",
            "\"((TimeSpan.Zero))\"",
            "\"System.TimeSpan.FromSeconds(0)\"",
            "\"System.TimeSpan.FromSeconds((0))\"",
            "\"(System.TimeSpan.FromSeconds((0)))\"",
            "\"TimeSpan.FromSeconds(((0.0)))\"",
            "\"global::System.TimeSpan.Zero\"",
        ];

        for (var index = 0; index < patiences.Length; index++)
        {
            var record = UseCase(
                "use-case/lending.close-period",
                Path.Combine(temp.Path, $"zero-{index}.yaml"),
                "{\"title\": \"Close Period\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/close-period\", \"tenant\": \"own\"}, \"inputs\": [{\"name\": \"periodCode\", \"meaning\": \"The period code.\", \"type\": \"string\"}], \"consistency\": {\"mode\": \"atomic\", \"holdMode\": \"exclusive\", \"holdKey\": \"{periodCode}\", \"patience\": " + patiences[index] + "}}");

            var text = Render(record, "ClosePeriodCommand");
            Assert.Contains(
                "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), TimeSpan.FromSeconds(30))",
                text);
            Assert.DoesNotContain("TimeSpan.Zero", text);
            Assert.DoesNotContain("FromSeconds(0)", text);
            Assert.DoesNotContain("FromSeconds(-", text);
        }
    }

    /// <summary>A stated holdDuration supplies the hold patience when patience states none or a zero duration, a stated positive patience keeps precedence over holdDuration, and a positive stated TimeSpan expression renders as written.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HoldDurationSuppliesPositivePatience()
    {
        using var temp = TestCli.Temp("sync");

        var durationOnly = HoldRecord(temp, "duration-only.yaml", ", \"holdDuration\": \"PT45S\"");
        var zeroPatience = HoldRecord(temp, "zero-patience.yaml", ", \"patience\": \"PT0S\", \"holdDuration\": \"PT45S\"");
        var bothPositive = HoldRecord(temp, "both-positive.yaml", ", \"patience\": \"PT10S\", \"holdDuration\": \"PT45S\"");
        var expression = HoldRecord(temp, "expression.yaml", ", \"patience\": \"TimeSpan.FromSeconds(2)\"");
        var qualifiedExpression = HoldRecord(temp, "qualified-expression.yaml", ", \"patience\": \"System.TimeSpan.FromSeconds(2)\"");
        var parenthesisedArgument = HoldRecord(temp, "parenthesised-argument.yaml", ", \"patience\": \"TimeSpan.FromSeconds((2))\"");
        var parenthesisedExpression = HoldRecord(temp, "parenthesised-expression.yaml", ", \"patience\": \"(TimeSpan.FromSeconds(3))\"");
        var seconds = HoldRecord(temp, "seconds.yaml", ", \"patience\": 7");

        Assert.Contains(
            "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), TimeSpan.FromSeconds(45))",
            Render(durationOnly, "ClosePeriodCommand"));
        Assert.Contains(
            "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), TimeSpan.FromSeconds(45))",
            Render(zeroPatience, "ClosePeriodCommand"));
        Assert.Contains(
            "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), TimeSpan.FromSeconds(10))",
            Render(bothPositive, "ClosePeriodCommand"));
        Assert.Contains(
            "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), TimeSpan.FromSeconds(2))",
            Render(expression, "ClosePeriodCommand"));
        Assert.Contains(
            "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), System.TimeSpan.FromSeconds(2))",
            Render(qualifiedExpression, "ClosePeriodCommand"));
        Assert.Contains(
            "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), TimeSpan.FromSeconds((2)))",
            Render(parenthesisedArgument, "ClosePeriodCommand"));
        Assert.Contains(
            "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), (TimeSpan.FromSeconds(3)))",
            Render(parenthesisedExpression, "ClosePeriodCommand"));
        Assert.Contains(
            "HoldDeclaration.Exclusive<ClosePeriodCommand>(static command => HoldKeyOf(command), TimeSpan.FromSeconds(7))",
            Render(seconds, "ClosePeriodCommand"));
    }

    /// <summary>One record stating every policy primitive renders every definition with its fidelity: system-or recent sign-in authorization, audit target and reason from typed and string properties, tenantless tenancy, create-conflict exemption, and a positive hold.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CombinedPolicyPrimitivesRenderTogether()
    {
        using var temp = TestCli.Temp("sync");
        var record = UseCase(
            "use-case/tasks.create-todo-list",
            Path.Combine(temp.Path, "combined.yaml"),
            """
            {"title": "Create Todo List", "kind": "command",
             "access": {"grant": "permission/manage-tasks", "tenant": "none", "tenantReason": "Public signup has no tenant.", "recentSignInWindow": "PT15M", "orSystem": true},
             "inputs": [{"name": "todoListId", "meaning": "The todo list.", "type": "TodoListId"}, {"name": "reason", "meaning": "The reason.", "type": "string"}, {"name": "title", "meaning": "The title.", "type": "string"}],
             "audit": {"level": "required", "category": "tenant-configuration", "targetKind": "todo-list", "targetProperty": "todoListId", "reasonSource": "message.reason"},
             "idempotency": {"mode": "create-conflict", "reason": "A duplicate title refuses with a conflict."},
             "consistency": {"mode": "atomic", "holdMode": "exclusive", "holdKey": "{todoListId}", "holdDuration": "PT20S"}}
            """);

        var text = Render(record, "CreateTodoListCommand");

        Assert.Contains(
            "public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.SystemOr(AccessPolicies.RecentSignIn(\"manage-tasks\")));",
            text);
        Assert.Contains(
            "AuditDeclaration.Audited(\"use-case/tasks.create-todo-list\", \"tenant-configuration\", \"todo-list\").WithTargetFrom<CreateTodoListCommand>(static command => command.TodoListId.Value.ToString()).WithReasonFrom<CreateTodoListCommand>(static command => command.Reason.ToString())",
            text);
        Assert.Contains(
            "public TenancyDeclaration Tenancy => TenancyDeclaration.None(\"Public signup has no tenant.\");",
            text);
        Assert.Contains(
            "public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.Exempt(\"A duplicate title refuses with a conflict.\");",
            text);
        Assert.Contains(
            "HoldDeclaration.Exclusive<CreateTodoListCommand>(static command => HoldKeyOf(command), TimeSpan.FromSeconds(20))",
            text);
        Assert.DoesNotContain("TenancyDeclaration.Required()", text);
        Assert.DoesNotContain("TimeSpan.Zero", text);
        Assert.Contains("/// <remarks>Discovered by the host LiteBus assembly scanner, which wires every Definition type in the host assembly at startup.</remarks>", text);
        Assert.Contains("// <auto-generated/>", text);
        Assert.DoesNotContain("// <auto-generated />", text);
    }

    /// <summary>One use case record of the type, at the file, with the JSON fields.</summary>
    /// <param name="id">The use case identifier.</param>
    /// <param name="file">The file the record sits in.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The record the file reader yields.</returns>
    private static Record UseCase(string id, string file, string json) =>
        TestModel.Record("use-case", id, file, json);

    /// <summary>Renders one record's definitions under the lending namespaces.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The file text.</returns>
    private static string Render(Record record, string message)
    {
        var stem = message.EndsWith("Command", StringComparison.Ordinal) ? message[..^"Command".Length] : message[..^"Query".Length];

        var definitionsNamespace = $"Library.Lending.Application.UseCases.Loans.{stem}.Definitions";
        var inputsNamespace = $"Library.Lending.Application.UseCases.Loans.{stem}.Inputs";
        var parts = new List<string>();

        foreach (var concern in new[] { "Authorization", "Audit", "Tenancy", "Idempotency", "Hold" })
        {
            if (PipelineDefinitionsRenderer.RenderConcernDotnet(record, message, concern, definitionsNamespace, inputsNamespace) is { } text)
            {
                parts.Add(text);
            }
        }

        return string.Concat(parts);
    }

    /// <summary>One close-period command record holding an exclusive hold keyed by its period code, with the stated consistency tail appended.</summary>
    /// <param name="temp">The temp folder the record file path sits in.</param>
    /// <param name="file">The record file name.</param>
    /// <param name="consistencyTail">The extra consistency members as written, with a leading comma, or empty.</param>
    /// <returns>The record the file reader yields.</returns>
    private static Record HoldRecord(TempFolder temp, string file, string consistencyTail) => UseCase(
        "use-case/lending.close-period",
        Path.Combine(temp.Path, file),
        "{\"title\": \"Close Period\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/close-period\", \"tenant\": \"own\"}, \"inputs\": [{\"name\": \"periodCode\", \"meaning\": \"The period code.\", \"type\": \"string\"}], \"consistency\": {\"mode\": \"atomic\", \"holdMode\": \"exclusive\", \"holdKey\": \"{periodCode}\"" + consistencyTail + "}}");
}
