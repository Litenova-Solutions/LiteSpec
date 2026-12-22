using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the sync file checks judge companion contents inside the sanctioned partial hook slots and find audit candidates from convention-derived folders when no sync target is declared.</summary>
public sealed class SyncFileChecksHardeningTests
{
    /// <summary>A partial validator companion declaring <c>ValidateAsync</c> beside its generated validator reports generated-partial-unauthorized at blocking level S instead of standing in the cross-field validation slot.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ValidatorCompanionDeclaringValidateAsyncReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendValidatorTargets(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(model);
        var generatedValidator = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("partial void ValidateCrossFieldRules(", generatedValidator.Content);

        var validatorDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "BorrowCopy");
        File.WriteAllText(
            Path.Combine(validatorDir, "BorrowCopyCommandValidator.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;

            internal sealed partial class BorrowCopyCommandValidator
            {
                public Task<object> ValidateAsync(object message, CancellationToken cancellationToken = default) =>
                    Task.FromResult(new object());
            }
            """);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("BorrowCopyCommandValidator.cs", StringComparison.Ordinal)
                && candidate.Message.Contains("BorrowCopyCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
    }

    /// <summary>A partial validator companion implementing only <c>ValidateCrossFieldRules</c> and a private helper beside its generated validator reports no sync-suppressed or unauthorized finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SanctionedValidatorCompanionWithPrivateHelperReportsNoFinding()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendValidatorTargets(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var validatorDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "BorrowCopy");
        File.WriteAllText(
            Path.Combine(validatorDir, "BorrowCopyCommandValidator.cs"),
            """
            namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;

            internal sealed partial class BorrowCopyCommandValidator
            {
                partial void ValidateCrossFieldRules(object message, System.Collections.Generic.List<object> failures)
                {
                }

                private bool IsReady() => true;
            }
            """);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(findings, candidate => candidate.Code == "generated-partial-unauthorized"
            && candidate.Message.Contains("BorrowCopyCommandValidator", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("BorrowCopyCommandValidator", StringComparison.Ordinal));
    }

    /// <summary>A partial handler companion under <c>customHandler: true</c> declaring <c>HandleAsync</c> beside its generated handler reports generated-partial-unauthorized at blocking level S instead of standing in the custom handler slot.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandlerCompanionDeclaringHandleAsyncUnderCustomHandlerReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "\nsync:\n- kind: query-handlers\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n  persistenceDialect: marten\n");
        var listYaml = Path.Combine(
            temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "list-loans", "list-loans.yaml");
        if (!File.ReadAllText(listYaml).Contains("customHandler: true", StringComparison.Ordinal))
        {
            PatchFirst(listYaml, "kind: query\n", "kind: query\ncustomHandler: true\n");
        }
        var handlerDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "ListLoans");
        File.WriteAllText(
            Path.Combine(handlerDir, "ListLoansQueryHandler.cs"),
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ListLoans.Inputs;
            using Library.Lending.Application.UseCases.Loans.ListLoans.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ListLoans;

            internal sealed partial class ListLoansQueryHandler
            {
                private partial Task<ListLoansQueryResult> ExecuteAsync(ListLoansQuery query, CancellationToken cancellationToken) =>
                    Task.FromResult(new ListLoansQueryResult([], []));

                public Task<ListLoansQueryResult> HandleAsync(ListLoansQuery query, CancellationToken cancellationToken) =>
                    throw new NotImplementedException();
            }
            """);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("ListLoansQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("ListLoansQueryHandler.cs", finding.Message);
    }

    /// <summary>A partial module companion declaring the generated <c>AddServices</c> wiring method beside its generated module entry reports a blocking finding instead of standing in the custom module adapter wiring slot.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleCompanionDeclaringGeneratedWiringMethodReportsBlockingFinding()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTarget(temp.Path, "module-wiring");
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        File.WriteAllText(
            Path.Combine(moduleFolder, "LendingModule.cs"),
            """
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;

            namespace Library.Lending;

            public partial class LendingModule
            {
                public void AddServices(IServiceCollection services, IConfiguration configuration)
                {
                }

                partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration)
                {
                }
            }
            """);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => (candidate.Code == "generated-partial-unauthorized" || candidate.Code == "sync-suppressed")
                && candidate.Message.Contains("LendingModule.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
    }

    /// <summary>Candidate discovery finds hand-written files under the convention-derived folders when the model declares no sync targets and the normal plan renders no files.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CandidateFilesFindsCandidatesWhenDeclaredSyncIsEmpty()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        Assert.NotEmpty(model.Config.Sync);
        ClearDeclaredSync(model.Config);
        Assert.Empty(model.Config.Sync);

        var candidate = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "ScribbleNote.cs");
        File.WriteAllText(
            candidate,
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\ninternal sealed class ScribbleNote { }\n");

        var candidates = SyncAudit.CandidateFiles(
            model,
            new SyncPlan.SyncBuildOptions(),
            new SyncPlan.Plan([], [], []));

        Assert.Contains(Path.GetFullPath(candidate), candidates);
    }

    /// <summary>A hand-written partial type whose <c>partial</c> modifier exists for a standard .NET Roslyn source generator such as <c>[GeneratedRegex]</c> is not reported as <c>generated-partial-unauthorized</c>.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialTypeWithGeneratedRegexAttributeIsNotReportedAsUnauthorizedPartial()
    {
        using var temp = ModelFixture.Prepare("small");
        var helperDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Parsing");
        Directory.CreateDirectory(helperDir);
        var helperFile = Path.Combine(helperDir, "CodePatternHelper.cs");
        File.WriteAllText(
            helperFile,
            """
            using System.Text.RegularExpressions;

            namespace Library.Lending.Infrastructure.Parsing;

            internal sealed partial class CodePatternHelper
            {
                [GeneratedRegex("^[A-Z0-9]+$")]
                private static partial Regex Pattern();
            }
            """);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(
            findings,
            f => f.Code == "generated-partial-unauthorized"
                && f.Message.Contains("CodePatternHelper.cs", StringComparison.Ordinal));
    }

    /// <summary>Appends the typed-ids, use-case-messages and validators sync targets to the prepared fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void AppendValidatorTargets(string root) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            sync:
            - kind: typed-ids
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

    /// <summary>Appends one dotnet sync target for a module kind to the prepared fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="kind">The sync target kind.</param>
    static void AppendTarget(string root, string kind) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            $"\nsync:\n- kind: {kind}\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{{Module}}\n  namespace: Library.{{Module}}\n");

    /// <summary>Replaces the first occurrence of one text in one fixture file, requiring the text to be present.</summary>
    /// <param name="path">The fixture file to patch.</param>
    /// <param name="oldText">The text to replace, first occurrence only.</param>
    /// <param name="newText">The replacement text.</param>
    static void PatchFirst(string path, string oldText, string newText)
    {
        var text = File.ReadAllText(path);
        var index = text.IndexOf(oldText, StringComparison.Ordinal);
        Assert.True(index >= 0, $"patch anchor missing in {path}: {oldText}");
        File.WriteAllText(path, text[..index] + newText + text[(index + oldText.Length)..]);
    }

    /// <summary>Clears the declared sync targets of one loaded config, leaving the convention-derived targets in force.</summary>
    /// <param name="config">The loaded consumer config.</param>
    static void ClearDeclaredSync(ConsumerConfig config)
    {
        var setter = typeof(ConsumerConfig).GetProperty(nameof(ConsumerConfig.Sync))!.GetSetMethod(nonPublic: true);
        Assert.NotNull(setter);
        setter!.Invoke(config, [Array.Empty<SyncTarget>()]);
    }
}

