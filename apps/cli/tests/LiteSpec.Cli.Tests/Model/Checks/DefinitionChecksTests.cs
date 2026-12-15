using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the definition check reads syntax: only a typed definition class and its actual declaration invocations satisfy a pipeline position, and each argument matches the use case record exactly.</summary>
public sealed class DefinitionChecksTests
{
    /// <summary>An authorization declaration named only in a comment reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void CommentOnlyAuthorizationReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        File.WriteAllText(
            Path.Combine(folder, "BorrowCopyCommandAuthorizationDefinition.cs"),
            "internal sealed class BorrowCopyCommandAuthorizationDefinition : IAuthorizationDefinition<BorrowCopyCommand>\n{\n    // AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))\n    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized();\n}\n");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Authorization definition 'BorrowCopyCommandAuthorizationDefinition' declares no permission 'approve-expense' for 'use-case/lending.borrow-copy'.", finding.Message);
    }

    /// <summary>An authorization permission held only in a dead string reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void DeadStringAuthorizationReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        File.WriteAllText(
            Path.Combine(folder, "BorrowCopyCommandAuthorizationDefinition.cs"),
            "internal sealed class BorrowCopyCommandAuthorizationDefinition : IAuthorizationDefinition<BorrowCopyCommand>\n{\n    private const string Note = \"AccessPolicies.Permission(\\\"approve-expense\\\")\";\n    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized();\n}\n");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Authorization definition 'BorrowCopyCommandAuthorizationDefinition' declares no permission 'approve-expense' for 'use-case/lending.borrow-copy'.", finding.Message);
    }

    /// <summary>A raw untyped message definition reports definition-drift even when its declaration matches the record.</summary>
    /// <proves>litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message</proves>
    [Fact]
    public void RawMessageDefinitionReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IMessageDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Authorization definition 'BorrowCopyCommandAuthorizationDefinition' implements raw IMessageDefinition<BorrowCopyCommand> for 'use-case/lending.borrow-copy'; implement IAuthorizationDefinition<BorrowCopyCommand> instead.", finding.Message);
    }

    /// <summary>A two-argument message definition naming the message and its declaration reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message</proves>
    [Fact]
    public void TwoArgumentMessageDefinitionReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IMessageDefinition<BorrowCopyCommand, AuthorizationDeclaration>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");

        Assert.Empty(Run(model));
    }

    /// <summary>A definition class with no typed base interface reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message</proves>
    [Fact]
    public void MissingTypedBaseReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        File.WriteAllText(
            Path.Combine(folder, "BorrowCopyCommandAuthorizationDefinition.cs"),
            "internal sealed class BorrowCopyCommandAuthorizationDefinition\n{\n    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"));\n}\n");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Authorization definition 'BorrowCopyCommandAuthorizationDefinition' implements no IAuthorizationDefinition<BorrowCopyCommand> for 'use-case/lending.borrow-copy'.", finding.Message);
    }

    /// <summary>A RecentSignIn invocation naming the record's exact window setting reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void RecentSignInExactWindowReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "signed-in", "tenant": "own", "recentSignInWindow": "setting/security.recent-sign-in-window"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.SignedIn, AccessPolicies.RecentSignIn(\"setting/security.recent-sign-in-window\"))");

        Assert.Empty(Run(model));
    }

    /// <summary>A RecentSignIn invocation naming another window setting than the record's reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void RecentSignInWrongWindowReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "signed-in", "tenant": "own", "recentSignInWindow": "setting/security.recent-sign-in-window"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.SignedIn, AccessPolicies.RecentSignIn(\"setting/security.other-window\"))");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Authorization definition 'BorrowCopyCommandAuthorizationDefinition' declares RecentSignIn 'setting/security.other-window', but 'use-case/lending.borrow-copy' requires recent sign-in window 'setting/security.recent-sign-in-window'.", finding.Message);
    }

    /// <summary>An audit declaration naming a batch target kind for a record with a single target input reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void AuditTargetKindDriftReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}, "audit": {"level": "required", "category": "monetary-action", "targetKind": "expense", "target": "copyId"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");
        WriteDefinition(folder, "BorrowCopyCommandAuditDefinition.cs", "IAuditDefinition<BorrowCopyCommand>", "AuditDeclaration.Audited(\"use-case/lending.borrow-copy\", \"lending\", \"batch\").WithTargetFrom<BorrowCopyCommand>(command => command.CopyId.ToString())");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Audit definition 'BorrowCopyCommandAuditDefinition' declares a batch audit target, but 'use-case/lending.borrow-copy' requires a single audit target.", finding.Message);
    }

    /// <summary>An audit declaration naming the record's single target kind and target input reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void AuditTargetKindMatchReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}, "audit": {"level": "required", "category": "monetary-action", "targetKind": "expense", "target": "copyId"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");
        WriteDefinition(folder, "BorrowCopyCommandAuditDefinition.cs", "IAuditDefinition<BorrowCopyCommand>", "AuditDeclaration.Audited(\"use-case/lending.borrow-copy\", \"lending\", \"single\").WithTargetFrom<BorrowCopyCommand>(command => command.CopyId.ToString())");

        Assert.Empty(Run(model));
    }

    /// <summary>An audit target selector reading another input than the record's target reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void AuditTargetSelectorWrongMemberReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}, "audit": {"level": "required", "category": "monetary-action", "targetKind": "expense", "target": "copyId"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");
        WriteDefinition(folder, "BorrowCopyCommandAuditDefinition.cs", "IAuditDefinition<BorrowCopyCommand>", "AuditDeclaration.Audited(\"use-case/lending.borrow-copy\").WithTargetFrom<BorrowCopyCommand>(command => command.ReaderId.ToString())");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Audit definition 'BorrowCopyCommandAuditDefinition' declares no target 'copyId' for 'use-case/lending.borrow-copy'.", finding.Message);
    }

    /// <summary>An idempotency definition keying another key than the record's key reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void IdempotencyWrongKeyReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}, "idempotency": {"mode": "key", "key": "copy-id", "scope": "tenant"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");
        WriteDefinition(folder, "BorrowCopyCommandIdempotencyDefinition.cs", "IIdempotencyDefinition<BorrowCopyCommand>", "IdempotencyDeclaration.Idempotent(Key.From(\"other-id\"))");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Idempotency definition 'BorrowCopyCommandIdempotencyDefinition' declares key 'other-id', but 'use-case/lending.borrow-copy' requires key 'copy-id'.", finding.Message);
    }

    /// <summary>An idempotency declaration keying the record's key template over its members reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void IdempotencyKeyTemplateReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}, "idempotency": {"mode": "key", "key": "tenant/{tenantId}", "scope": "tenant"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.Required()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");
        WriteDefinition(folder, "BorrowCopyCommandIdempotencyDefinition.cs", "IIdempotencyDefinition<BorrowCopyCommand>", "IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static command => $\"tenant/{command.TenantId}\")");

        Assert.Empty(Run(model));
    }

    /// <summary>A tenancy declaration named only in a comment reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void CommentOnlyTenancyReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}}""");
        File.WriteAllText(
            Path.Combine(folder, "BorrowCopyCommandTenancyDefinition.cs"),
            "internal sealed class BorrowCopyCommandTenancyDefinition : ITenancyDefinition<BorrowCopyCommand>\n{\n    // TenancyDeclaration.Required()\n    public TenancyDeclaration Tenancy => TenancyDeclaration.None(\"no tenant\");\n}\n");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Tenancy definition 'BorrowCopyCommandTenancyDefinition' declares no own tenancy for 'use-case/lending.borrow-copy'.", finding.Message);
    }

    /// <summary>A cross-tenant declaration stating another reason than the record's tenant reason reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void CrossTenantReasonMismatchReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "cross", "tenantReason": "branch managers only"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.CrossTenant(\"head office only\")");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");

        var finding = Assert.Single(Run(model));

        Assert.Equal("definition-drift", finding.Code);
        Assert.Equal("Tenancy definition 'BorrowCopyCommandTenancyDefinition' states no reason 'branch managers only' for the cross tenant of 'use-case/lending.borrow-copy'.", finding.Message);
    }

    /// <summary>A TenantScoped declaration for an own tenant reach reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact]
    public void TenantScopedOwnReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = DefinitionModel(temp.Path, folder, """{"access": {"grant": "permission/approve-expense", "tenant": "own"}}""");
        WriteDefinition(folder, "BorrowCopyCommandTenancyDefinition.cs", "ITenancyDefinition<BorrowCopyCommand>", "TenancyDeclaration.TenantScoped()");
        WriteDefinition(folder, "BorrowCopyCommandAuthorizationDefinition.cs", "IAuthorizationDefinition<BorrowCopyCommand>", "AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"approve-expense\"))");

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the definition check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The definition findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        DefinitionChecks.Run(model, findings);

        return findings.Where(finding => finding.Code is "definition-drift" or "definition-missing").ToList();
    }

    /// <summary>A model with the use case record and its handler in the Application folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="folder">The Application folder holding the handler.</param>
    /// <param name="json">The use case record fields as a JSON object.</param>
    /// <returns>The project model holding the record and its handler.</returns>
    static ProjectModel DefinitionModel(string root, string folder, string json)
    {
        var model = TestModel.Model(
            TestModel.Config(root),
            TestModel.Record(RecordTypes.UseCase, "use-case/lending.borrow-copy", Path.Combine(root, ".litespec", "borrow-copy.yaml"), json));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command",
            Path.Combine(folder, "BorrowCopyCommandHandler.cs"),
            "BorrowCopyCommandHandler",
            MessageType: "BorrowCopyCommand"));

        return model;
    }

    /// <summary>The use case Application folder holding the handler and its definitions.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The Application folder.</returns>
    static string ApplicationFolder(string root)
    {
        var folder = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "BorrowCopy");
        Directory.CreateDirectory(folder);

        return folder;
    }

    /// <summary>Writes one definition file: a class under the given base type whose declaration property returns the declaration expression.</summary>
    /// <param name="folder">The Application folder holding the definition.</param>
    /// <param name="file">The definition file name.</param>
    /// <param name="baseType">The base type text the class implements.</param>
    /// <param name="declaration">The declaration expression the property returns.</param>
    static void WriteDefinition(string folder, string file, string baseType, string declaration)
    {
        var className = Path.GetFileNameWithoutExtension(file);
        string property;
        string declarationType;

        if (className.EndsWith("AuthorizationDefinition", StringComparison.Ordinal))
        {
            property = "Authorization";
            declarationType = "AuthorizationDeclaration";
        }
        else if (className.EndsWith("AuditDefinition", StringComparison.Ordinal))
        {
            property = "Audit";
            declarationType = "AuditDeclaration";
        }
        else if (className.EndsWith("TenancyDefinition", StringComparison.Ordinal))
        {
            property = "Tenancy";
            declarationType = "TenancyDeclaration";
        }
        else
        {
            property = "Idempotency";
            declarationType = "IdempotencyDeclaration";
        }

        File.WriteAllText(
            Path.Combine(folder, file),
            $"internal sealed class {className} : {baseType}\n{{\n    public {declarationType} {property} => ({declaration});\n}}\n");
    }
}

