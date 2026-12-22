using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the pipeline definitions renderer generates target authorization definitions only when the Platform declares the authorization types.</summary>
public sealed class RequiredAuthorizationDefinitionTests
{
    /// <summary>Without Platform RequiredAuthorization and AuthorizationSubject types, no required authorization definition renders and the declared definitions still render.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SkipsWhenPlatformDeclaresNoRequiredAuthorizationTypes()
    {
        using var temp = ModelFixture.Prepare("small");

        var plan = Build(temp.Path, ExtendLoanRecord(temp.Path));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommandAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommandTenancyDefinition.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>With Platform RequiredAuthorization and AuthorizationSubject types, the target authorization definition renders for the loan-identifying input.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratesRequiredAuthorizationDefinitionWhenPlatformDeclaresTypes()
    {
        using var temp = ModelFixture.Prepare("small");
        WritePlatformAuthorizationTypes(temp.Path, includeScopeCheck: false);

        var plan = Build(temp.Path, ExtendLoanRecord(temp.Path));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(
            plan.Files,
            candidate => candidate.AbsolutePath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.EndsWith(
            Path.Combine("Library.Lending", "Application", "UseCases", "Loans", "ExtendLoan", "Definitions", "ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs"),
            generated.AbsolutePath);
        Assert.Contains("internal sealed class ExtendLoanCommandRequiredAuthorizationDefinition : IMessageDefinition<ExtendLoanCommand, RequiredAuthorization>", generated.Content);
        Assert.Contains("public RequiredAuthorization Value => new() { Subject = AuthorizationSubject.TargetRecord<global::Library.Lending.Domain.Loans.Loan, ExtendLoanCommand>(message => message.LoanId.Value) };", generated.Content);
        Assert.Contains("<implements>use-case/lending.extend-loan#authorization</implements>", generated.Content);
        Assert.Contains("<follows>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</follows>", generated.Content);
        Assert.Contains("[GeneratedCode(\"LiteSpec.Cli\", \"7.0.0\")]", generated.Content);
        Assert.Contains("using Library.Platform.Authorization;", generated.Content);
        Assert.Contains("using Library.Lending.Domain.Loans;", generated.Content);
        Assert.DoesNotContain("AlsoInScope", generated.Content);
    }

    /// <summary>A hand-written required authorization definition suppresses generation with a suppressed audit entry, while suppression bypass renders the generated definition.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenRequiredAuthorizationDefinitionSuppressesAndBypasses()
    {
        using var temp = ModelFixture.Prepare("small");
        WritePlatformAuthorizationTypes(temp.Path, includeScopeCheck: false);
        var definitions = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "ExtendLoan", "Definitions");
        Directory.CreateDirectory(definitions);
        File.WriteAllText(
            Path.Combine(definitions, "ExtendLoanCommandRequiredAuthorizationDefinition.cs"),
            "namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Definitions;\n\ninternal sealed class ExtendLoanCommandRequiredAuthorizationDefinition : IMessageDefinition<ExtendLoanCommand, RequiredAuthorization>\n{\n    public RequiredAuthorization Value => new() { Subject = AuthorizationSubject.TargetRecord<Loan, ExtendLoanCommand>(message => message.LoanId.Value) };\n}\n");
        var audit = new List<SyncPlan.SyncAuditEntry>();

        var suppressed = Build(
            temp.Path,
            ExtendLoanRecord(temp.Path),
            new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions", AuditSink: audit));

        Assert.Empty(suppressed.Errors);
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "use-case/lending.extend-loan"
            && entry.TargetPath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));

        var bypassed = Build(
            temp.Path,
            ExtendLoanRecord(temp.Path),
            new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions", BypassSuppression: true));

        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A secondary aggregate input renders a same-organizer scope check only when its type resolves; an unresolved secondary renders none.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SecondaryScopeCheckRendersOnlyWhenItsTypeResolves()
    {
        using var temp = ModelFixture.Prepare("small");
        WritePlatformAuthorizationTypes(temp.Path, includeScopeCheck: true);

        var resolved = Build(temp.Path, ExtendLoanRecord(temp.Path, "copyId", "aggregate/lending.copy"));

        Assert.Empty(resolved.Errors);
        var resolvedFile = Assert.Single(
            resolved.Files,
            candidate => candidate.AbsolutePath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains("AlsoInScope = [ScopeCheck.SameOrganizerAs<global::Library.Lending.Domain.Copies.Copy, ExtendLoanCommand>(message => message.CopyId.Value)]", resolvedFile.Content);
        Assert.Contains("using Library.Lending.Domain.Copies;", resolvedFile.Content);

        var unresolved = Build(temp.Path, ExtendLoanRecord(temp.Path, "mysteryId", "aggregate/lending.mystery"));

        Assert.Empty(unresolved.Errors);
        var unresolvedFile = Assert.Single(
            unresolved.Files,
            candidate => candidate.AbsolutePath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain("AlsoInScope", unresolvedFile.Content);
    }

    /// <summary>An input marked required: false is treated as optional and excluded from target and secondary authorization selectors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredFalseInputIsTreatedAsOptional()
    {
        using var temp = ModelFixture.Prepare("small");
        WritePlatformAuthorizationTypes(temp.Path, includeScopeCheck: true);
        var optionalPrimary = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """{"title": "Extend Loan", "kind": "command", "access": {"grant": "permission/extend-loan", "tenant": "own"}, "inputs": [{"name": "loanId", "meaning": "Optional loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": false}]}""");

        var plan = Build(temp.Path, optionalPrimary);

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(
            plan.Files,
            candidate => candidate.AbsolutePath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>When Platform declares RequiredSelf and a self-granted use case carries both a claim acting account and a distinct caller target account, RequiredSelfDefinition renders and RequiredAuthorizationDefinition does not.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratesRequiredSelfDefinitionWhenTargetAccountDiffersFromClaimAccount()
    {
        using var temp = ModelFixture.Prepare("small");
        WritePlatformAuthorizationTypes(temp.Path, includeScopeCheck: false);
        File.WriteAllText(
            Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Authorization", "RequiredSelf.cs"),
            "namespace Library.Platform.Authorization;\n\npublic sealed class RequiredSelf;\n");
        var selfCommand = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """{"title": "Extend Loan", "kind": "command", "access": {"grant": "self(permission/manage-own)", "tenant": "none"}, "inputs": [{"name": "accountId", "meaning": "Target account.", "type": "id", "origin": "caller", "identifies": "aggregate/lending.loan"}, {"name": "actingAccountId", "meaning": "Acting account.", "type": "id", "origin": "claim", "identifies": "aggregate/lending.loan"}]}""");

        var plan = Build(temp.Path, selfCommand);

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommandRequiredAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        var selfFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommandRequiredSelfDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class ExtendLoanCommandRequiredSelfDefinition : IMessageDefinition<ExtendLoanCommand, RequiredSelf>", selfFile.Content);
        Assert.Contains("public RequiredSelf Value => RequiredSelf.Of<ExtendLoanCommand>(message => message.AccountId.Value);", selfFile.Content);
    }

    /// <summary>Builds the pipeline-definitions plan of the loan aggregate and one use case record.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="options">The sync build options, or null for the pipeline-definitions filter.</param>
    /// <returns>The sync plan.</returns>
    private static SyncPlan.Plan Build(string root, Record record, SyncPlan.SyncBuildOptions? options = null) =>
        SyncPlan.Build(
            TestModel.Model(TestModel.Config(root), LoanAggregateRecord(root), record),
            options ?? new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions"));

    /// <summary>Writes the Platform authorization types the renderer detects, in the Library.Platform Authorization folder.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="includeScopeCheck">Whether to also write the ScopeCheck type.</param>
    private static void WritePlatformAuthorizationTypes(string root, bool includeScopeCheck)
    {
        var folder = Path.Combine(root, "apps", "api", "src", "Library.Platform", "Authorization");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "RequiredAuthorization.cs"),
            "namespace Library.Platform.Authorization;\n\npublic sealed class RequiredAuthorization;\n");
        File.WriteAllText(
            Path.Combine(folder, "AuthorizationSubject.cs"),
            "namespace Library.Platform.Authorization;\n\npublic static class AuthorizationSubject;\n");

        if (includeScopeCheck)
        {
            File.WriteAllText(
                Path.Combine(folder, "ScopeCheck.cs"),
                "namespace Library.Platform.Authorization;\n\npublic static class ScopeCheck;\n");
        }
    }

    /// <summary>The loans aggregate record of the model, at its fixture file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan"}""");

    /// <summary>The extend-loan command record under the loans aggregate, identifying a loan and optionally one secondary aggregate.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="secondaryName">The secondary input name, or null for none.</param>
    /// <param name="secondaryIdentifies">The secondary identifies target, or null for none.</param>
    /// <returns>The use case record.</returns>
    private static Record ExtendLoanRecord(string root, string? secondaryName = null, string? secondaryIdentifies = null)
    {
        var inputs = "[{\"name\": \"loanId\", \"meaning\": \"The loan to extend.\", \"type\": \"id\", \"identifies\": \"aggregate/lending.loan\"}";

        if (secondaryName is not null)
        {
            inputs += ", {\"name\": \"" + secondaryName + "\", \"meaning\": \"The other record.\", \"type\": \"id\", \"identifies\": \"" + secondaryIdentifies + "\"}";
        }

        inputs += "]";
        var json = "{\"title\": \"Extend Loan\", \"kind\": \"command\", \"access\": {\"grant\": \"permission/extend-loan\", \"tenant\": \"own\"}, \"inputs\": " + inputs + "}";

        return TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            json);
    }
}
