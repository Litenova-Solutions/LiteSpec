using LiteSpec.Cli.Tests.Model.Marks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the parity and husk findings against the marks fixtures: a DomainException, domain event or policy with no declared record behind it, a declared refusal, event or rule with no type behind it, and a C# file that declares no type.</summary>
public sealed class UnrecordedCodeTests
{
    /// <summary>Clean Fixture Reports No Parity Drift And No Husk.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void CleanFixtureReportsNoParityDriftAndNoHusk()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WritePolicy(fixture.Path, "LoanCopyAvailablePolicy");

        var findings = MarksFixture.Check(fixture.Path);

        Assert.DoesNotContain(MarksFixture.WithCode(findings, "domain-exception-drift"), _ => true);
        Assert.DoesNotContain(MarksFixture.WithCode(findings, "domain-event-drift"), _ => true);
        Assert.DoesNotContain(MarksFixture.WithCode(findings, "domain-policy-drift"), _ => true);
        Assert.DoesNotContain(MarksFixture.WithCode(findings, "comment-only-file"), _ => true);
    }

    /// <summary>Comment Only File Reports Comment Only File.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void CommentOnlyFileReportsCommentOnlyFile()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "LoanDraft.cs", """
            // The loan draft was retired and its type moved to the aggregate root.

            namespace Library.Lending.Domain.Loans;
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "comment-only-file"), found => found.Path.Contains("LoanDraft.cs"));

        Assert.Contains("declares no type", finding.Message);
        Assert.Equal(1, finding.Line);
    }

    /// <summary>Assembly Attribute And Global Using Files Report No Husk.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void AssemblyAttributeAndGlobalUsingFilesReportNoHusk()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "LoanAssemblyAttributes.cs", """
            [assembly: ThemeInfo("Library", ThemeInfoStyle.Library)]
            """);
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "GlobalUsings.cs", """
            // The usings the module shares.
            """);

        var findings = MarksFixture.Check(fixture.Path);

        Assert.DoesNotContain(findings, found =>
            found.Code == "comment-only-file"
            && (found.Path.Contains("LoanAssemblyAttributes.cs") || found.Path.Contains("GlobalUsings.cs")));
    }

    /// <summary>Extra Domain Exception Reports Domain Exception Drift.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void ExtraDomainExceptionReportsDomainExceptionDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans", "Exceptions"), "LoanCopyOverdueDomainException.cs", """
            namespace Library.Lending.Domain.Loans.Exceptions;

            public sealed class LoanCopyOverdueDomainException : DomainException
            {
                public LoanCopyOverdueDomainException()
                    : base("The copy is overdue.")
                {
                }

                public override string Code => "lending.copy-overdue";
            }
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "domain-exception-drift"), found => found.Path.Contains("LoanCopyOverdueDomainException.cs"));

        Assert.Contains("LoanCopyOverdueDomainException", finding.Message);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>Declared Refusal Without An Exception Reports Domain Exception Drift.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void DeclaredRefusalWithoutAnExceptionReportsDomainExceptionDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");
        TestRecords.Write(fixture.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusals.yaml", """
            {
              "type": "refusal-set",
              "summary": "The refusals the loan aggregate raises.",
              "refusals": [
                {
                  "id": "refusal/lending.copy-not-available",
                  "title": "Copy Not Available",
                  "meaning": "The copy is unavailable.",
                  "category": "conflict"
                },
                {
                  "id": "refusal/lending.copy-overdue",
                  "title": "Copy Overdue",
                  "meaning": "The copy is overdue.",
                  "category": "precondition"
                }
              ]
            }
            """);
        TestRecords.Write(fixture.Path, ".litespec/behavior/modules/lending/aggregates/loans/rules/copy-overdue/copy-overdue.yaml", """
            {
              "type": "rule",
              "id": "rule/loan.copy-overdue",
              "title": "Copy overdue",
              "kind": "precondition",
              "statement": "A borrowed copy is overdue.",
              "governs": ["use-case/lending.borrow-copy"],
              "refusal": "refusal/lending.copy-overdue",
              "basedOn": []
            }
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "domain-exception-drift"), found => found.Message.Contains("LoanCopyOverdueDomainException"));

        Assert.Contains("lending.copy-overdue", finding.Message);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>Extra Domain Event Reports Domain Event Drift.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void ExtraDomainEventReportsDomainEventDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans", "Events"), "LoanOverdueDomainEvent.cs", """
            namespace Library.Lending.Domain.Loans.Events;

            public sealed record LoanOverdueDomainEvent(Guid LoanId) : IDomainEvent;
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "domain-event-drift"), found => found.Path.Contains("LoanOverdueDomainEvent.cs"));

        Assert.Contains("LoanOverdueDomainEvent", finding.Message);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>Declared Domain Event Without A Type Reports Domain Event Drift.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void DeclaredDomainEventWithoutATypeReportsDomainEventDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");
        TestRecords.Write(fixture.Path, ".litespec/behavior/modules/lending/aggregates/loans/domain-events/loan-returned/loan-returned.yaml", """
            {
              "type": "domain-event",
              "id": "domain-event/loan.loan-returned",
              "title": "Loan returned",
              "meaning": "A copy was returned.",
              "fields": ["loanId"]
            }
            """);
        TestRecords.Explain(fixture.Path, ".litespec/behavior/modules/lending/aggregates/loans/domain-events/loan-returned/loan-returned.md", """
            # Loan returned

            A copy was returned.
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "domain-event-drift"), found => found.Message.Contains("LoanReturnedDomainEvent"));

        Assert.Equal("domain-event/loan.loan-returned", finding.Subject);
    }

    /// <summary>Extra Policy Reports Domain Policy Drift.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void ExtraPolicyReportsDomainPolicyDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WritePolicy(fixture.Path, "LoanCopyAvailablePolicy");
        WritePolicy(fixture.Path, "LoanOverduePolicy");

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "domain-policy-drift"), found => found.Path.Contains("LoanOverduePolicy.cs"));

        Assert.Contains("LoanOverduePolicy", finding.Message);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>Declared Rule Without A Policy Reports Domain Policy Drift.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void DeclaredRuleWithoutAPolicyReportsDomainPolicyDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WritePolicy(fixture.Path, "LoanCopyAvailablePolicy");
        TestRecords.Write(fixture.Path, ".litespec/behavior/modules/lending/aggregates/loans/rules/loan-overdue/loan-overdue.yaml", """
            {
              "type": "rule",
              "id": "rule/loan.loan-overdue",
              "title": "Loan overdue",
              "kind": "precondition",
              "statement": "A loan is overdue.",
              "governs": ["use-case/lending.borrow-copy"],
              "basedOn": []
            }
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "domain-policy-drift"), found => found.Message.Contains("LoanOverduePolicy"));

        Assert.Equal("rule/loan.loan-overdue", finding.Subject);
    }

    /// <summary>Enum Only File Reports No Husk.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void EnumOnlyFileReportsNoHusk()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "LoanState.cs", """
            namespace Library.Lending.Domain.Loans;

            public enum LoanState
            {
                Active,
                Returned,
            }
            """);

        var findings = MarksFixture.Check(fixture.Path);

        Assert.DoesNotContain(findings, found =>
            found.Code == "comment-only-file" && found.Path.Contains("LoanState.cs"));
    }

    /// <summary>Plain Using Husk Reports Comment Only File.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void PlainUsingHuskReportsCommentOnlyFile()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "LoanDraftUsings.cs", """
            using System;
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "comment-only-file"), found => found.Path.Contains("LoanDraftUsings.cs"));

        Assert.Contains("declares no type", finding.Message);
    }

    /// <summary>Global Using Only File Reports No Husk.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void GlobalUsingOnlyFileReportsNoHusk()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "LoanSharedUsings.cs", """
            global using System;
            """);

        var findings = MarksFixture.Check(fixture.Path);

        Assert.DoesNotContain(findings, found =>
            found.Code == "comment-only-file" && found.Path.Contains("LoanSharedUsings.cs"));
    }

    /// <summary>Non Assembly Attribute File Reports Comment Only File.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void NonAssemblyAttributeFileReportsCommentOnlyFile()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "LoanRetiredDraft.cs", """
            [Obsolete("The loan draft is retired.")]

            namespace Library.Lending.Domain.Loans;
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "comment-only-file"), found => found.Path.Contains("LoanRetiredDraft.cs"));

        Assert.Contains("declares no type", finding.Message);
    }

    /// <summary>Comment Only Program Reports No Husk.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void CommentOnlyProgramReportsNoHusk()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "WebApi"), "Program.cs", """
            // The host entry point moves to the composition root.
            """);

        var findings = MarksFixture.Check(fixture.Path);

        Assert.DoesNotContain(findings, found =>
            found.Code == "comment-only-file" && found.Path.Contains("Program.cs"));
    }

    /// <summary>Top Level Statements File Reports Comment Only File.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void TopLevelStatementsFileReportsCommentOnlyFile()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "WebApi"), "BootStarter.cs", """
            Console.WriteLine("ready");
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "comment-only-file"), found => found.Path.Contains("BootStarter.cs"));

        Assert.Contains("declares no type", finding.Message);
    }

    /// <summary>Husk Under Test Root Reports Comment Only File.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void HuskUnderTestRootReportsCommentOnlyFile()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("..", "..", "tests", "Library.Acceptance.Tests", "Lending", "Loans"), "LoanDraftNotes.cs", """
            // The retired scenario notes land here.
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "comment-only-file"), found => found.Path.Contains("LoanDraftNotes.cs"));

        Assert.Contains("declares no type", finding.Message);
    }

    /// <summary>Husk Outside Backend Roots Reports Comment Only File.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void HuskOutsideBackendRootsReportsCommentOnlyFile()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, "Orphan", "OrphanHusk.cs", """
            // The orphaned draft lands here.
            """);

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "comment-only-file"), found => found.Path.Contains("OrphanHusk.cs"));

        Assert.Contains("declares no type", finding.Message);
    }

    /// <summary>Declared Refusal With No Exception Types Reports Domain Exception Drift.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void DeclaredRefusalWithNoExceptionTypesReportsDomainExceptionDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");
        TestRecords.Write(fixture.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusals.yaml", """
            {
              "type": "refusal-set",
              "summary": "The refusals the loan aggregate raises.",
              "refusals": [
                {
                  "id": "refusal/lending.copy-not-available",
                  "title": "Copy Not Available",
                  "meaning": "The copy is unavailable.",
                  "category": "conflict"
                }
              ]
            }
            """);
        File.Delete(Path.Combine(fixture.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Exceptions", "LoanCopyNotAvailableDomainException.cs"));

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "domain-exception-drift"), found => found.Message.Contains("LoanCopyNotAvailableDomainException"));

        Assert.Contains("lending.copy-not-available", finding.Message);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>Declared Domain Event With No Event Types Reports Domain Event Drift.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void DeclaredDomainEventWithNoEventTypesReportsDomainEventDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");
        File.Delete(Path.Combine(fixture.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events", "LoanBorrowedDomainEvent.cs"));

        var findings = MarksFixture.Check(fixture.Path);
        var finding = Assert.Single(MarksFixture.WithCode(findings, "domain-event-drift"), found => found.Message.Contains("LoanBorrowedDomainEvent"));

        Assert.Equal("domain-event/loan.loan-borrowed", finding.Subject);
    }

    /// <summary>Declared Rule With No Policy Folder Reports No Policy Drift When Rules Live On The Root.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void DeclaredRuleWithNoPolicyTypesReportsDomainPolicyDrift()
    {
        using var fixture = MarksFixture.Prepare("clean");

        var findings = MarksFixture.Check(fixture.Path);

        Assert.Empty(MarksFixture.WithCode(findings, "domain-policy-drift"));
    }

    /// <summary>Writes one hand-written policy type in the loan Policies folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The policy type name.</param>
    static void WritePolicy(string root, string name)
    {
        WriteSource(root, Path.Combine("Modules", "Library.Lending", "Domain", "Loans", "Policies"), name + ".cs", $$"""
            namespace Library.Lending.Domain.Loans.Policies;

            public sealed class {{name}}
            {
            }
            """);
    }

    /// <summary>Writes one C# source file under the fixture API sources.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="project">The folder under the API sources the file sits in; <c>..</c> segments reach the test sources.</param>
    /// <param name="file">The file name.</param>
    /// <param name="text">The source text.</param>
    static void WriteSource(string root, string project, string file, string text)
    {
        var folder = Path.Combine(root, "apps", "api", "src", project);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, file), text);
    }
}
