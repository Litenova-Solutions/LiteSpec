using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the write-undeclared, result-undeclared and effect-undeclared checks against hand-built models.</summary>
public sealed class CodeCheckTests
{
    /// <summary>Handler Taking An Undeclared Repository Reports.</summary>
    /// <proves>litespec/core/use-cases#name-every-aggregate-a-use-case-writes-or-reads</proves>
    [Fact]
    public void HandlerTakingAnUndeclaredRepositoryReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Repositories: [new CodeRepository("IHoldRepository", file, 5)]));

        Assert.Contains("write-undeclared", TestModel.Codes(model));
    }

    /// <summary>Handler Taking A Declared Repository Passes.</summary>
    /// <proves>litespec/core/use-cases#name-every-aggregate-a-use-case-writes-or-reads</proves>
    [Fact]
    public void HandlerTakingADeclaredRepositoryPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command", "reads": ["aggregate/lending.hold"]}"""),
            TestModel.Record("aggregate", "aggregate/lending.hold", Path.Combine(temp.Path, "hold.yaml"), """{"states": [{"name": "Waiting", "meaning": "The hold waits."}]}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Repositories: [new CodeRepository("IHoldRepository", file, 5)]));

        Assert.DoesNotContain("write-undeclared", TestModel.Codes(model));
    }

    /// <summary>Repository Serves The Aggregate Its Implementation Marks.</summary>
    /// <proves>litespec/core/use-cases#name-every-aggregate-a-use-case-writes-or-reads</proves>
    [Fact]
    public void RepositoryServesTheAggregateItsImplementationMarks()
    {
        using var temp = TestCli.Temp("checks");
        var handlerFile = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var repositoryFile = Path.Combine(temp.Path, "LoanBookRepository.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command", "writes": ["aggregate/lending.loan"]}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", Path.Combine(temp.Path, "loan.yaml"), """{"states": [{"name": "Open", "meaning": "The loan runs."}]}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", handlerFile,
            Repositories: [new CodeRepository("ILoanBookRepository", handlerFile, 5)]));
        model.Code.RepositoryImplementations.Add(new CodeRepositoryImplementation("ILoanBookRepository", "LoanBookRepository", repositoryFile, 3));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.Technical, "LoanBookRepository", null, repositoryFile, 3,
            [new CodeMark("aggregate/lending.loan", MarkStyle.Xml, MarkVerb.Implements, repositoryFile, 2)],
            InTests: false));

        Assert.DoesNotContain("write-undeclared", TestModel.Codes(model));
    }

    /// <summary>Handler Producing An Undeclared Literal Reports.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void HandlerProducingAnUndeclaredLiteralReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Refusals: [new CodeRefusal("lending.ghost-refusal", file, 9)]));

        Assert.Contains("result-undeclared", TestModel.Codes(model));
    }

    /// <summary>Handler Throwing An Undeclared Type Reports.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void HandlerThrowingAnUndeclaredTypeReports()
    {
        using var temp = TestCli.Temp("checks");
        var handlerFile = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""));
        model.Code.Literals.Add(new CodeLiteral(
            "lending.ghost-refusal", Path.Combine(temp.Path, "LoanGhostRefusalException.cs"), 8, "LoanGhostRefusalException"));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", handlerFile,
            Thrown: [new CodeThrown("LoanGhostRefusalException", handlerFile, 11)]));

        Assert.Contains("result-undeclared", TestModel.Codes(model));
    }

    /// <summary>Handler Producing A Declared Code Passes.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void HandlerProducingADeclaredCodePasses()
    {
        using var temp = TestCli.Temp("checks");
        var handlerFile = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""),
            TestModel.Record(
                "result",
                "result/borrow-copy.copy-unavailable",
                Path.Combine(temp.Path, "borrow.md"),
                """{"outcome": "refusal", "refusal": "refusal/lending.copy-not-available", "meaning": "The copy is unavailable."}"""));
        model.Code.Literals.Add(new CodeLiteral(
            "lending.copy-not-available", Path.Combine(temp.Path, "CopyNotAvailableException.cs"), 8, "CopyNotAvailableException"));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", handlerFile,
            Thrown: [new CodeThrown("CopyNotAvailableException", handlerFile, 11)]));

        Assert.DoesNotContain("result-undeclared", TestModel.Codes(model));
    }

    /// <summary>Permission Grant Allows The Forbidden Code.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void PermissionGrantAllowsTheForbiddenCode()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command", "access": {"auth": ["session"], "grant": "permission/borrow-copy", "tenant": "own"}}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Refusals: [new CodeRefusal("authorization.forbidden", file, 9)]));

        Assert.DoesNotContain("result-undeclared", TestModel.Codes(model));
    }

    /// <summary>Custom Refusals Codes Are Allowed.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void CustomRefusalsCodesAreAllowed()
    {
        using var temp = TestCli.Temp("checks");
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec/project.yaml"),
            """{"refusals": {"forbidden": "library.forbidden", "invalidInput": "library.invalid"}}""");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command", "access": {"auth": ["session"], "grant": "permission/borrow-copy", "tenant": "own"}}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Refusals: [new CodeRefusal("library.forbidden", file, 9)]));

        Assert.DoesNotContain("result-undeclared", TestModel.Codes(model));
    }

    /// <summary>Handler Dispatching An Undeclared Command Reports.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void HandlerDispatchingAnUndeclaredCommandReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Dispatches: [new CodeDispatch("runs", "PurgeLoansCommand", "", file, 13)]));

        Assert.Contains("effect-undeclared", TestModel.Codes(model));
    }

    /// <summary>Handler Dispatching A Command Reports Even When An Effect Names It, Because A Use Case Runs Nothing.</summary>
    /// <proves>litespec/core/use-cases#declare-every-effect-with-one-verb-and-its-timing</proves>
    [Fact]
    public void HandlerDispatchingACommandReportsEvenWhenAnEffectNamesIt()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command", "effects": [{"sends": "notification/lending.loan-due", "timing": "after-commit"}]}"""),
            TestModel.Record("use-case", "use-case/lending.purge-loans", Path.Combine(temp.Path, "purge.yaml"), """{"kind": "command"}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Dispatches: [new CodeDispatch("runs", "PurgeLoansCommand", "", file, 13)]));

        Assert.Contains("effect-undeclared", TestModel.Codes(model));
    }

    /// <summary>A publish call in a handler reports undeclared, because no record declares an event publish.</summary>
    /// <proves>litespec/core/edges#publish-every-outbound-integration-event-from-the-event-it-translates</proves>
    [Fact]
    public void HandlerPublishingAnEventReportsUndeclared()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-borrowed"]}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Dispatches: [new CodeDispatch("publishes", "LoanBorrowedIntegrationEvent", "", file, 13)]));

        Assert.Contains("effect-undeclared", TestModel.Codes(model));
    }

    /// <summary>Reaction Dispatching Against Runs Passes.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void ReactionDispatchingAgainstRunsPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "LoanBorrowedReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""),
            TestModel.Record("reaction", "reaction/lending.notify-on-borrow", Path.Combine(temp.Path, "notify.yaml"), """{"triggeredBy": ["domain-event/loan.loan-borrowed"], "effects": [{"runs": "use-case/lending.borrow-copy", "timing": "async"}]}"""));
        model.Code.Reactions.Add(new CodeReaction(
            "LoanBorrowedReaction", file, 3, null, "reaction/lending.notify-on-borrow",
            Dispatches: [new CodeDispatch("runs", "BorrowCopyCommand", "", file, 9)]));

        Assert.DoesNotContain("effect-undeclared", TestModel.Codes(model));
    }

    /// <summary>Reaction Dispatching Against An Effects Entry Passes.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void ReactionDispatchingAgainstAnEffectsEntryPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "LoanBorrowedReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""),
            TestModel.Record("reaction", "reaction/lending.notify-on-borrow", Path.Combine(temp.Path, "notify.yaml"), """{"triggeredBy": ["domain-event/loan.loan-borrowed"], "effects": [{"runs": "use-case/lending.borrow-copy"}]}"""));
        model.Code.Reactions.Add(new CodeReaction(
            "LoanBorrowedReaction", file, 3, null, "reaction/lending.notify-on-borrow",
            Dispatches: [new CodeDispatch("runs", "BorrowCopyCommand", "", file, 9)]));

        Assert.DoesNotContain("effect-undeclared", TestModel.Codes(model));
    }

    /// <summary>Untagged Reaction In A Use Case Folder Answers To The Use Case Effects.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void UntaggedReactionInAUseCaseFolderAnswersToTheUseCaseEffects()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyOnRequestReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.purge-loans", Path.Combine(temp.Path, "purge.yaml"), """{"kind": "command"}"""));
        model.Code.Reactions.Add(new CodeReaction(
            "BorrowCopyOnRequestReaction", file, 3, "use-case/lending.borrow-copy",
            Dispatches: [new CodeDispatch("runs", "BorrowCopyCommand", "", file, 9), new CodeDispatch("runs", "PurgeLoansCommand", "", file, 12)]));

        var undeclared = Checker.Check(model).Findings.Where(finding => finding.Code == "effect-undeclared").ToList();

        Assert.Single(undeclared);
        Assert.Contains("PurgeLoansCommand", undeclared[0].Message);
    }

    /// <summary>Reaction Calling A Declared Operation Passes.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void ReactionCallingADeclaredOperationPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "PushPassOnLoanReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("reaction", "reaction/lending.push-pass-on-loan", Path.Combine(temp.Path, "push.yaml"), """{"triggeredBy": ["domain-event/loan.loan-borrowed"], "effects": [{"calls": "external-system/wallet#push"}]}"""));
        model.Code.Reactions.Add(new CodeReaction(
            "PushPassOnLoanReaction", file, 3, null, "reaction/lending.push-pass-on-loan",
            Dispatches: [new CodeDispatch("calls", "PushAsync", "IWalletPasses", file, 9)]));

        Assert.DoesNotContain("effect-undeclared", TestModel.Codes(model));
    }

    /// <summary>Handler Dispatching Through A Helper Names The Helper.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void HandlerDispatchingThroughAHelperNamesTheHelper()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Dispatches: [new CodeDispatch("runs", "PurgeLoansCommand", "", file, 13, "LoanFanout.RetryAsync")]));

        var finding = Assert.Single(
            Checker.Check(model).Findings,
            found => found.Code == "effect-undeclared");

        Assert.Contains("via 'LoanFanout.RetryAsync'", finding.Message);
    }

    /// <summary>Handler Dispatching Directly Names No Helper.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void HandlerDispatchingDirectlyNamesNoHelper()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command", file,
            Dispatches: [new CodeDispatch("runs", "PurgeLoansCommand", "", file, 13)]));

        var finding = Assert.Single(
            Checker.Check(model).Findings,
            found => found.Code == "effect-undeclared");

        Assert.DoesNotContain(" via '", finding.Message);
    }

    /// <summary>An event translator type reads as an event translator, and a plain class takes no kind.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void EventTranslatorTypeReadsAsEventTranslator()
    {
        var translator = TypeAtPath("Shop/Translators/LoanBorrowedTranslator.cs", """
            public interface IDomainEventTranslator<TEvent>;
            public sealed class LoanBorrowed;
            public sealed class LoanBorrowedTranslator : IDomainEventTranslator<LoanBorrowed>;
            """, "LoanBorrowedTranslator");
        var plain = TypeAtPath("Shop/Translators/PlainTranslator.cs", """
            public sealed class PlainTranslator
            {
                public void Translate()
                {
                }
            }
            """, "PlainTranslator");

        Assert.Equal(CodeKind.EventTranslator, KindReader.KindOf(translator, KindContext.Empty));
        Assert.Null(KindReader.KindOf(plain, KindContext.Empty));
    }

    /// <summary>A DbContext type and a derived context read as module parts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void DbContextTypesReadAsModuleParts()
    {
        var context = TypeAtPath("Shop/Infrastructure/Persistence/ShopDbContext.cs", """
            public class DbContext;
            public sealed class ShopDbContext : DbContext;
            """, "ShopDbContext");
        var derived = TypeAtPath("Shop/Infrastructure/Persistence/DerivedDbContext.cs", """
            public sealed class DerivedContext : ShopDbContext;
            """, "DerivedContext");
        var plain = TypeAtPath("Shop/Plain.cs", """
            public sealed class PlainStore
            {
                public void Load()
                {
                }
            }
            """, "PlainStore");

        Assert.Equal(CodeKind.ModulePart, KindReader.KindOf(context, KindContext.Empty));
        Assert.Equal(CodeKind.ModulePart, KindReader.KindOf(derived, KindContext.Empty));
        Assert.Null(KindReader.KindOf(plain, KindContext.Empty));
    }

    /// <summary>A Domain Rulebooks catalog with a rule mark reads as a domain service, and a type named for a rule table keeps the rule table kind.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void DomainRulebookCatalogReadsAsDomainService()
    {
        var catalog = TypeAtPath("Shop/Lending/Domain/Rulebooks/LoanCatalog.cs", """
            /// <implements>rule/lending.loan-period</implements>
            public sealed class LoanCatalog
            {
                public void Check()
                {
                }
            }
            """, "LoanCatalog");
        var table = TypeAtPath("Shop/Lending/Domain/Rulebooks/LoanPeriodRuleTable.cs", """
            public sealed class LoanPeriodRuleTable;
            """, "LoanPeriodRuleTable");

        Assert.Equal(CodeKind.DomainService, KindReader.KindOf(catalog, KindContext.Empty, "Library.Lending"));
        Assert.Equal(CodeKind.RuleTable, KindReader.KindOf(table, KindContext.Empty, "Library.Lending"));
    }

    /// <summary>A Platform Rulebooks composition type reads as a technical class.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void PlatformRulebookCompositionReadsAsTechnical()
    {
        var composition = TypeAtPath("Shop/Platform/Rulebooks/RatesComposition.cs", """
            public sealed class RatesComposition
            {
                public void Compose()
                {
                }
            }
            """, "RatesComposition");
        var marked = TypeAtPath("Shop/Platform/Rulebooks/RatesCatalog.cs", """
            /// <implements>rulebook/lending.rates</implements>
            public sealed class RatesCatalog;
            """, "RatesCatalog");

        Assert.Equal(CodeKind.Technical, KindReader.KindOf(composition, KindContext.Empty, "Library.Platform"));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(marked, KindContext.Empty));
    }

    /// <summary>An event translator symbol reads as an event translator, and a plain class symbol takes no kind.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void EventTranslatorSymbolReadsAsEventTranslator()
    {
        const string code = """
            public interface IDomainEventTranslator<TEvent>;
            public sealed class LoanBorrowed;
            public sealed class LoanBorrowedTranslator : IDomainEventTranslator<LoanBorrowed>;
            public sealed class PlainTranslator
            {
                public void Translate()
                {
                }
            }
            """;

        Assert.Equal(CodeKind.EventTranslator, KindReader.KindOf(SymbolAtPath("Shop/Translators/LoanBorrowedTranslator.cs", code, "LoanBorrowedTranslator"), KindContext.Empty));
        Assert.Null(KindReader.KindOf(SymbolAtPath("Shop/Translators/PlainTranslator.cs", code, "PlainTranslator"), KindContext.Empty));
    }

    /// <summary>A DbContext symbol and a derived context symbol read as module parts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void DbContextSymbolsReadAsModuleParts()
    {
        const string code = """
            public class DbContext;
            public class ShopDbContext : DbContext;
            public sealed class DerivedContext : ShopDbContext;
            public sealed class PlainStore
            {
                public void Load()
                {
                }
            }
            """;

        Assert.Equal(CodeKind.ModulePart, KindReader.KindOf(SymbolAtPath("Shop/Infrastructure/Persistence/ShopDbContext.cs", code, "ShopDbContext"), KindContext.Empty));
        Assert.Equal(CodeKind.ModulePart, KindReader.KindOf(SymbolAtPath("Shop/Infrastructure/Persistence/DerivedDbContext.cs", code, "DerivedContext"), KindContext.Empty));
        Assert.Null(KindReader.KindOf(SymbolAtPath("Shop/Plain.cs", code, "PlainStore"), KindContext.Empty));
    }

    /// <summary>A Domain Rulebooks catalog symbol with a rule mark reads as a domain service.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void DomainRulebookCatalogSymbolReadsAsDomainService()
    {
        var catalog = SymbolAtPath("Shop/Lending/Domain/Rulebooks/LoanCatalog.cs", """
            /// <implements>rule/lending.loan-period</implements>
            public sealed class LoanCatalog
            {
                public void Check()
                {
                }
            }
            """, "LoanCatalog");

        Assert.Equal(CodeKind.DomainService, KindReader.KindOf(catalog, KindContext.Empty, "Library.Lending"));
    }

    /// <summary>A Platform Rulebooks composition symbol reads as a technical class.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void PlatformRulebookCompositionSymbolReadsAsTechnical()
    {
        var composition = SymbolAtPath("Shop/Platform/Rulebooks/RatesComposition.cs", """
            public sealed class RatesComposition
            {
                public void Compose()
                {
                }
            }
            """, "RatesComposition");
        var marked = SymbolAtPath("Shop/Platform/Rulebooks/RatesCatalog.cs", """
            /// <implements>rulebook/lending.rates</implements>
            public sealed class RatesCatalog;
            """, "RatesCatalog");

        Assert.Equal(CodeKind.Technical, KindReader.KindOf(composition, KindContext.Empty, "Library.Platform"));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(marked, KindContext.Empty));
    }

    /// <summary>New mark kinds accept their facets and reject others, a process step facet accepts, and a migration follows mark accepts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void NewMarkKindsAcceptTheirFacets()
    {
        Assert.True(MarkRules.AcceptsFacet(CodeKind.EventTranslator, "domain-event/lending.loan-borrowed", "translation"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.EventTranslator, "domain-event/lending.loan-borrowed", "bogus"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ModulePart, "module/lending", "context"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.ModulePart, "module/lending", "translation"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ProcessPart, "process/lending.loan-flow", "state"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ProcessPart, "process/lending.loan-flow", "step-collect"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ProcessPart, "process/lending.loan-flow#step-collect", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.ProcessPart, "process/lending.loan-flow", "step-"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Technical, "rulebook/lending.rates", null));
        Assert.True(MarkRules.AcceptsFollows("migration/drop-loans-table"));
        Assert.False(MarkRules.AcceptsFollows("migration/"));
        Assert.Contains("migration", MarkRules.FollowsRecordTypes);
        Assert.True(MarkRules.IsRequired(CodeKind.ModulePart));
    }

    /// <summary>A frontend part takes use-case and screen records under its facets, and no other facet.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void FrontendPartAcceptsItsFacets()
    {
        Assert.Equal(["use-case", "screen"], MarkRules.RecordTypes(CodeKind.FrontendPart));
        Assert.Equal(
            ["query", "mutation", "form", "refusal-handler", "route", "cell", "permission-gate", "prefetch"],
            MarkRules.FacetsOf(CodeKind.FrontendPart));
        Assert.False(MarkRules.IsRequired(CodeKind.FrontendPart));
        Assert.False(MarkRules.ProvesImplementation(CodeKind.FrontendPart));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "use-case/lending.borrow-copy", "query"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "use-case/lending.borrow-copy", "mutation"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "use-case/lending.borrow-copy", "form"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "use-case/lending.borrow-copy", "refusal-handler"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "screen/lending.borrow-screen", "route"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "screen/lending.borrow-screen", "cell"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "screen/lending.borrow-screen", "permission-gate"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "screen/lending.borrow-screen", "prefetch"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "screen/lending.borrow-screen#cell", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "use-case/lending.borrow-copy", "route"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "screen/lending.borrow-screen", "query"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "use-case/lending.borrow-copy", "bogus"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.FrontendPart, "domain-event/lending.loan-borrowed", "query"));
    }

    /// <summary>Every valid proof plane accepts on a scenario or rule proves mark, and no other facet does.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ProvesMarksAcceptOnlyProofPlanes()
    {
        foreach (var plane in Identifiers.ProofPlanes)
        {
            Assert.True(MarkRules.AcceptsFacet(CodeKind.Test, "scenario/submit-expense.succeeds", plane));
            Assert.True(MarkRules.AcceptsFacet(CodeKind.Test, $"scenario/submit-expense.succeeds#{plane}", null));
            Assert.True(MarkRules.AcceptsFacet(CodeKind.BrowserTest, "rule/expense.approver-is-not-submitter", plane));
        }

        Assert.Equal(Identifiers.ProofPlanes, MarkRules.ProvesFacetsOf(CodeKind.Test));
        Assert.Equal(Identifiers.ProofPlanes, MarkRules.ProvesFacetsOf(CodeKind.BrowserTest));
        Assert.Empty(MarkRules.ProvesFacetsOf(CodeKind.Handler));
        Assert.Empty(MarkRules.FacetsOf(CodeKind.Test));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Test, "scenario/submit-expense.succeeds", "bogus"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Test, "scenario/submit-expense.succeeds#bogus", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Test, "scenario/submit-expense.succeeds", "inputs"));
    }

    /// <summary>An event translator carrying its translation mark reports no unknown mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void EventTranslatorTranslationMarkPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "LoanBorrowedTranslator.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/lending.loan-borrowed", Path.Combine(temp.Path, "loan-borrowed.yaml"), """{}"""));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.EventTranslator, "LoanBorrowedTranslator", null, file, 3,
            [new CodeMark("domain-event/lending.loan-borrowed", MarkStyle.Xml, MarkVerb.Implements, file, 2, "translation")],
            InTests: false));

        Assert.DoesNotContain("mark-unknown", TestModel.Codes(model));
    }

    /// <summary>A module part carrying its context mark reports no unknown mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ModulePartContextMarkPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "LibraryDbContext.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", Path.Combine(temp.Path, "lending.yaml"), """{}"""));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.ModulePart, "LibraryDbContext", null, file, 3,
            [new CodeMark("module/lending", MarkStyle.Xml, MarkVerb.Implements, file, 2, "context")],
            InTests: false));

        Assert.DoesNotContain("mark-unknown", TestModel.Codes(model));
    }

    /// <summary>A technical class carrying a rulebook mark passes, and a bogus facet on it reports.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void TechnicalRulebookMarkPassesAndBogusFacetReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "RatesComposition.cs");

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("rulebook", "rulebook/lending.rates", Path.Combine(temp.Path, "rates.yaml"), """{}"""));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.Technical, "RatesComposition", null, file, 3,
            [new CodeMark("rulebook/lending.rates", MarkStyle.Xml, MarkVerb.Implements, file, 2)],
            InTests: false));

        Assert.DoesNotContain("mark-unknown", TestModel.Codes(model));

        var bogus = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("rulebook", "rulebook/lending.rates", Path.Combine(temp.Path, "rates.yaml"), """{}"""));
        bogus.Code.Elements.Add(new MarkedElement(
            CodeKind.Technical, "RatesComposition", null, file, 3,
            [new CodeMark("rulebook/lending.rates", MarkStyle.Xml, MarkVerb.Implements, file, 2, "bogus")],
            InTests: false));

        Assert.Contains("mark-unknown", TestModel.Codes(bogus));
    }

    /// <summary>A domain service catalog carrying a rule mark reports no unknown mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void DomainServiceRuleMarkPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "LoanCatalog.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("rule", "rule/lending.loan-period", Path.Combine(temp.Path, "loan-period.yaml"), """{}"""));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.DomainService, "LoanCatalog", null, file, 3,
            [new CodeMark("rule/lending.loan-period", MarkStyle.Xml, MarkVerb.Implements, file, 2)],
            InTests: false));

        Assert.DoesNotContain("mark-unknown", TestModel.Codes(model));
    }

    /// <summary>A process step method mark naming a declared step passes, and one naming no step reports.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ProcessStepAnchorPassesAndGhostStepReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "LoanFlowOrchestrator.cs");

        var model = ProcessModel(temp.Path, file, "step-collect");
        Assert.DoesNotContain("mark-unknown", TestModel.Codes(model));

        var ghost = ProcessModel(temp.Path, file, "step-ghost");
        Assert.Contains("mark-unknown", TestModel.Codes(ghost));
    }

    /// <summary>A stray process step method mark naming a declared step passes, and one naming no step reports.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void StrayProcessStepAnchorPassesAndGhostStepReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "LoanFlowOrchestrator.cs");

        var model = StrayProcessModel(temp.Path, file, "step-collect");
        Assert.DoesNotContain("mark-unknown", TestModel.Codes(model));

        var ghost = StrayProcessModel(temp.Path, file, "step-ghost");
        Assert.Contains("mark-unknown", TestModel.Codes(ghost));
    }

    /// <summary>A type-level process step mark naming a declared step passes on a process part and a technical class, and one naming no step reports.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void TypeLevelProcessStepMarkPassesAndGhostStepReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "LoanFlowOrchestrator.cs");

        Assert.DoesNotContain("mark-unknown", TestModel.Codes(ProcessTypeModel(temp.Path, file, CodeKind.ProcessPart, "step-collect")));
        Assert.Contains("mark-unknown", TestModel.Codes(ProcessTypeModel(temp.Path, file, CodeKind.ProcessPart, "step-ghost")));
        Assert.DoesNotContain("mark-unknown", TestModel.Codes(ProcessTypeModel(temp.Path, file, CodeKind.Technical, "step-collect")));
        Assert.Contains("mark-unknown", TestModel.Codes(ProcessTypeModel(temp.Path, file, CodeKind.Technical, "step-ghost")));
    }

    /// <summary>A test proves mark carrying a valid proof plane reports no unknown mark, and one carrying an invalid plane reports.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void TestProvesPlaneMarksPassAndBogusPlaneReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "ProofScenarios.cs");

        foreach (var plane in Identifiers.ProofPlanes)
        {
            Assert.DoesNotContain("mark-unknown", TestModel.Codes(ProvesPlaneModel(temp.Path, file, plane)));
        }

        Assert.Contains("mark-unknown", TestModel.Codes(ProvesPlaneModel(temp.Path, file, "bogus")));
        Assert.Contains("mark-unknown", TestModel.Codes(ProvesPlaneModel(temp.Path, file, "1bad")));
    }

    /// <summary>A frontend part carrying its query mark reports no unknown mark, and one carrying a bogus facet reports.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void FrontendPartQueryMarkPassesAndBogusFacetReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "BorrowCopyQuery.ts");

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.FrontendPart, "BorrowCopyQuery", null, file, 3,
            [new CodeMark("use-case/lending.borrow-copy", MarkStyle.Xml, MarkVerb.Implements, file, 2, "query")],
            InTests: false));

        Assert.DoesNotContain("mark-unknown", TestModel.Codes(model));

        var bogus = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "borrow.yaml"), """{"kind": "command"}"""));
        bogus.Code.Elements.Add(new MarkedElement(
            CodeKind.FrontendPart, "BorrowCopyQuery", null, file, 3,
            [new CodeMark("use-case/lending.borrow-copy", MarkStyle.Xml, MarkVerb.Implements, file, 2, "bogus")],
            InTests: false));

        Assert.Contains("mark-unknown", TestModel.Codes(bogus));
    }

    /// <summary>An unmarked module part reports a missing mark, and an unmarked frontend part reports none.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void UnmarkedModulePartReportsAndUnmarkedFrontendPartPasses()
    {
        using var temp = TestCli.Temp("checks");
        var moduleFile = Path.Combine(temp.Path, "LibraryDbContext.cs");
        var moduleModel = TestModel.Model(TestModel.Config(temp.Path));
        moduleModel.Code.Elements.Add(new MarkedElement(
            CodeKind.ModulePart, "LibraryDbContext", null, moduleFile, 3, [], InTests: false));

        Assert.Contains("mark-missing", TestModel.Codes(moduleModel));

        var frontendFile = Path.Combine(temp.Path, "BorrowCopyQuery.ts");
        var frontendModel = TestModel.Model(TestModel.Config(temp.Path));
        frontendModel.Code.Elements.Add(new MarkedElement(
            CodeKind.FrontendPart, "BorrowCopyQuery", null, frontendFile, 3, [], InTests: false));

        Assert.DoesNotContain("mark-missing", TestModel.Codes(frontendModel));
    }

    /// <summary>A SQL migration dropping a table with a follows comment passes, and one without reports.</summary>
    /// <proves>litespec/core/backend-persistence#control-production-schema-changes</proves>
    [Fact]
    public void SqlMigrationFollowsCommentLinksDestructiveMigration()
    {
        using var temp = TestCli.Temp("checks");
        var folder = MigrationsFolder(temp.Path);
        File.WriteAllText(
            Path.Combine(folder, "DropLoans.sql"),
            "-- <follows>migration/drop-loans</follows>\nDROP TABLE Loans;\n");
        var linked = TestModel.Model(TestModel.Config(temp.Path));

        Assert.DoesNotContain("migration-destructive-unwaived", TestModel.Codes(linked));

        File.WriteAllText(Path.Combine(folder, "DropLoans.sql"), "DROP TABLE Loans;\n");
        var unlinked = TestModel.Model(TestModel.Config(temp.Path));

        Assert.Contains("migration-destructive-unwaived", TestModel.Codes(unlinked));
    }

    /// <summary>A code migration carrying a SQL follows comment passes, and one without reports.</summary>
    /// <proves>litespec/core/backend-persistence#control-production-schema-changes</proves>
    [Fact]
    public void CodeMigrationSqlFollowsCommentLinksDestructiveMigration()
    {
        using var temp = TestCli.Temp("checks");
        var folder = MigrationsFolder(temp.Path);
        File.WriteAllText(
            Path.Combine(folder, "DropLoans.cs"),
            "namespace Library.Lending.Infrastructure.Persistence.Migrations;\n\ninternal sealed class DropLoans\n{\n    internal void Up()\n    {\n        // -- <follows>migration/drop-loans</follows>\n        DropTable(\"Loans\");\n    }\n}\n");
        var linked = TestModel.Model(TestModel.Config(temp.Path));

        Assert.DoesNotContain("migration-destructive-unwaived", TestModel.Codes(linked));

        File.WriteAllText(
            Path.Combine(folder, "DropLoans.cs"),
            "namespace Library.Lending.Infrastructure.Persistence.Migrations;\n\ninternal sealed class DropLoans\n{\n    internal void Up()\n    {\n        DropTable(\"Loans\");\n    }\n}\n");
        var unlinked = TestModel.Model(TestModel.Config(temp.Path));

        Assert.Contains("migration-destructive-unwaived", TestModel.Codes(unlinked));
    }

    /// <summary>A model whose process step method carries the given step facet on a process part element.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="file">The orchestrator file path.</param>
    /// <param name="facet">The step facet the method mark carries.</param>
    /// <returns>The hand-built model.</returns>
    private static ProjectModel ProcessModel(string root, string file, string facet)
    {
        var model = TestModel.Model(
            TestModel.Config(root),
            TestModel.Record(
                "process", "process/lending.loan-flow", Path.Combine(root, "loan-flow.yaml"),
                """{"steps": [{"id": "collect", "runs": "use-case/lending.borrow-copy", "after": []}]}"""));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.ProcessPart, "LoanFlowOrchestrator", "Collect", file, 5,
            [new CodeMark("process/lending.loan-flow", MarkStyle.Xml, MarkVerb.Implements, file, 4, facet)],
            InTests: false));
        return model;
    }

    /// <summary>A model whose orchestrator step method carries the given step facet as a stray mark.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="file">The orchestrator file path.</param>
    /// <param name="facet">The step facet the method mark carries.</param>
    /// <returns>The hand-built model.</returns>
    private static ProjectModel StrayProcessModel(string root, string file, string facet)
    {
        var model = TestModel.Model(
            TestModel.Config(root),
            TestModel.Record(
                "process", "process/lending.loan-flow", Path.Combine(root, "loan-flow.yaml"),
                """{"steps": [{"id": "collect", "runs": "use-case/lending.borrow-copy", "after": []}]}"""));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.ProcessOrchestrator, "LoanFlowOrchestrator", null, file, 3,
            [new CodeMark("process/lending.loan-flow", MarkStyle.Xml, MarkVerb.Implements, file, 2)],
            InTests: false));
        model.Code.StrayMarks.Add(new StrayMark(
            "LoanFlowOrchestrator", "Collect", file, 5,
            [new CodeMark("process/lending.loan-flow", MarkStyle.Xml, MarkVerb.Implements, file, 4, facet)]));
        return model;
    }

    /// <summary>The Migrations folder of a scratch backend root, created on disk.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <returns>The Migrations folder path.</returns>
    private static string MigrationsFolder(string root)
    {
        var folder = Path.Combine(
            root, "apps", "api", "src", "Modules", "Library.Lending",
            "Infrastructure", "Persistence", "Migrations");
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>A model whose type carries the given step facet on a process record element.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="file">The type file path.</param>
    /// <param name="kind">The element kind carrying the mark.</param>
    /// <param name="facet">The step facet the type mark carries.</param>
    /// <returns>The hand-built model.</returns>
    private static ProjectModel ProcessTypeModel(string root, string file, CodeKind kind, string facet)
    {
        var model = TestModel.Model(
            TestModel.Config(root),
            TestModel.Record(
                "process", "process/lending.loan-flow", Path.Combine(root, "loan-flow.yaml"),
                """{"steps": [{"id": "collect", "runs": "use-case/lending.borrow-copy", "after": []}]}"""));
        model.Code.Elements.Add(new MarkedElement(
            kind, "LoanFlowOrchestrator", null, file, 3,
            [new CodeMark("process/lending.loan-flow", MarkStyle.Xml, MarkVerb.Implements, file, 2, facet)],
            InTests: false));
        return model;
    }

    /// <summary>A model whose test method proves a scenario under the given plane facet.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="file">The test file path.</param>
    /// <param name="facet">The plane facet the proves mark carries.</param>
    /// <returns>The hand-built model.</returns>
    private static ProjectModel ProvesPlaneModel(string root, string file, string facet)
    {
        var model = TestModel.Model(
            TestModel.Config(root),
            TestModel.Record(
                "scenario", "scenario/borrow-copy.borrowing-an-available-copy-succeeds", Path.Combine(root, "scenario.yaml"), """{}"""));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.Test, "ProofScenarios", "BorrowingAnAvailableCopySucceeds", file, 5,
            [new CodeMark("scenario/borrow-copy.borrowing-an-available-copy-succeeds", MarkStyle.Xml, MarkVerb.Proves, file, 4, facet)],
            InTests: true));
        return model;
    }

    /// <summary>The symbol of a named type, compiled from the code at the path.</summary>
    /// <param name="path">The file path the tree reads as.</param>
    /// <param name="code">The C# source text.</param>
    /// <param name="name">The simple type name to find.</param>
    /// <returns>The type symbol.</returns>
    private static INamedTypeSymbol SymbolAtPath(string path, string code, string name)
    {
        var tree = CSharpSyntaxTree.ParseText(code, path: path);
        var compilation = CSharpCompilation.Create(
            "Tests", [tree], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var model = compilation.GetSemanticModel(tree);
        var node = tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
            .First(type => type.Identifier.ValueText == name);

        return Assert.IsAssignableFrom<INamedTypeSymbol>(model.GetDeclaredSymbol(node));
    }

    /// <summary>One type declaration of a named type, parsed from the code at the path.</summary>
    /// <param name="path">The file path the tree reads as.</param>
    /// <param name="code">The C# source text.</param>
    /// <param name="name">The simple type name to find.</param>
    /// <returns>The type declaration.</returns>
    private static TypeDeclarationSyntax TypeAtPath(string path, string code, string name) =>
        CSharpSyntaxTree.ParseText(code, path: path).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
            .First(type => type.Identifier.ValueText == name);
}
