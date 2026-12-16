using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Model.Tests.Roslyn;

/// <summary>Tests for reading marks in both styles from syntax.</summary>
public sealed class MarkReaderTests
{
    /// <summary>Both styles read the same id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Both styles read the same id")]
    public void BothStylesReadTheSameId()
    {
        var xml = TestTrees.First<ClassDeclarationSyntax>("""
            /// <implements>use-case/spending.submit-expense</implements>
            internal sealed class SubmitExpenseCommandHandler;
            """);
        var attribute = TestTrees.First<ClassDeclarationSyntax>("""
            [Implements("use-case/spending.submit-expense")]
            internal sealed class SubmitExpenseCommandHandler;
            """);

        var fromXml = Assert.Single(MarkReader.Read(xml));
        var fromAttribute = Assert.Single(MarkReader.Read(attribute));

        Assert.Equal("use-case/spending.submit-expense", fromXml.RecordId);
        Assert.Equal(fromXml.RecordId, fromAttribute.RecordId);
        Assert.Equal(MarkStyle.Xml, fromXml.Style);
        Assert.Equal(MarkStyle.Attribute, fromAttribute.Style);
        Assert.Equal(MarkVerb.Implements, fromXml.Verb);
        Assert.Equal(MarkVerb.Implements, fromAttribute.Verb);
    }

    /// <summary>Proves marks read the scenario in both styles.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Proves marks read the scenario in both styles")]
    public void ProvesMarksReadTheScenario()
    {
        var xml = TestTrees.First<MethodDeclarationSyntax>("""
            internal sealed class SubmitExpenseTests
            {
                /// <proves>scenario/submit-expense.submitting-with-a-receipt-succeeds</proves>
                public void SubmittingWithAReceiptSucceeds() { }
            }
            """);
        var attribute = TestTrees.First<MethodDeclarationSyntax>("""
            internal sealed class SubmitExpenseTests
            {
                [Proves("scenario/submit-expense.submitting-with-a-receipt-succeeds")]
                public void SubmittingWithAReceiptSucceeds() { }
            }
            """);

        var fromXml = Assert.Single(MarkReader.Read(xml));
        var fromAttribute = Assert.Single(MarkReader.Read(attribute));

        Assert.Equal("scenario/submit-expense.submitting-with-a-receipt-succeeds", fromXml.RecordId);
        Assert.Equal(fromXml.RecordId, fromAttribute.RecordId);
        Assert.Equal(MarkVerb.Proves, fromXml.Verb);
        Assert.Equal(MarkVerb.Proves, fromAttribute.Verb);
    }

    /// <summary>A tag split over lines reads the id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A tag split over lines reads the id")]
    public void TagSplitOverLinesReadsTheId()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            /// <implements>
            /// use-case/spending.submit-expense
            /// </implements>
            internal sealed class SubmitExpenseCommandHandler;
            """);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal("use-case/spending.submit-expense", mark.RecordId);
    }

    /// <summary>A tag split over lines reads the id without documentation mode.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A tag split over lines reads the id without documentation mode")]
    public void TagSplitOverLinesReadsTheIdWithoutDocumentationMode()
    {
        var tree = TestTrees.ParseWithoutDocumentation("""
            /// <implements>
            /// use-case/spending.submit-expense
            /// </implements>
            internal sealed class SubmitExpenseCommandHandler;
            """);
        var member = TestTrees.First<ClassDeclarationSyntax>(tree);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal("use-case/spending.submit-expense", mark.RecordId);
    }

    /// <summary>A tree parsed without documentation mode reads marks from comment text.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A tree parsed without documentation mode reads marks from comment text")]
    public void TreeWithoutDocumentationModeReadsMarks()
    {
        var tree = TestTrees.ParseWithoutDocumentation("""
            /// <implements>use-case/spending.submit-expense</implements>
            internal sealed class SubmitExpenseCommandHandler;
            """);
        var member = TestTrees.First<ClassDeclarationSyntax>(tree);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal("use-case/spending.submit-expense", mark.RecordId);
        Assert.Equal(MarkStyle.Xml, mark.Style);
    }

    /// <summary>Two marks on one method read in order.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Two marks on one method read in order")]
    public void TwoMarksOnOneMethodReadInOrder()
    {
        var method = TestTrees.First<MethodDeclarationSyntax>("""
            internal sealed class SubmitExpenseTests
            {
                /// <proves>scenario/submit-expense.submitting-with-a-receipt-succeeds</proves>
                /// <proves>scenario/submit-expense.submitting-twice-fails</proves>
                public void SubmittingExpenses() { }
            }
            """);

        var marks = MarkReader.Read(method);

        Assert.Equal(2, marks.Count);
        Assert.Equal("scenario/submit-expense.submitting-with-a-receipt-succeeds", marks[0].RecordId);
        Assert.Equal("scenario/submit-expense.submitting-twice-fails", marks[1].RecordId);
    }

    /// <summary>An attribute with a qualified name reads the id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An attribute with a qualified name reads the id")]
    public void QualifiedAttributeReadsTheId()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            [LiteSpec.Implements("use-case/spending.submit-expense")]
            internal sealed class SubmitExpenseCommandHandler;
            """);
        var global = TestTrees.First<ClassDeclarationSyntax>("""
            [global::LiteSpec.ImplementsAttribute("use-case/spending.submit-expense")]
            internal sealed class SubmitExpenseCommandHandler;
            """);

        var mark = Assert.Single(MarkReader.Read(member));
        var fromGlobal = Assert.Single(MarkReader.Read(global));

        Assert.Equal("use-case/spending.submit-expense", mark.RecordId);
        Assert.Equal("use-case/spending.submit-expense", fromGlobal.RecordId);
    }

    /// <summary>An attribute with the Attribute suffix reads the id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An attribute with the Attribute suffix reads the id")]
    public void AttributeSuffixReadsTheId()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            [ImplementsAttribute("use-case/spending.submit-expense")]
            internal sealed class SubmitExpenseCommandHandler;
            """);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal("use-case/spending.submit-expense", mark.RecordId);
        Assert.Equal(MarkStyle.Attribute, mark.Style);
    }

    /// <summary>An attribute qualified with another namespace reads no marks.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An attribute qualified with another namespace reads no marks")]
    public void DomainQualifiedAttributeReadsNone()
    {
        foreach (var code in new[]
        {
            """
            [Spending.Implements("use-case/spending.submit-expense")]
            internal sealed class SubmitExpenseCommandHandler;
            """,
            """
            [Spending.Follows("decision/0002-store-expenses-as-documents")]
            internal sealed class ExpenseRepository;
            """,
            """
            [global::Spending.ImplementsAttribute("use-case/spending.submit-expense")]
            internal sealed class SubmitExpenseCommandHandler;
            """,
        })
        {
            var member = TestTrees.First<ClassDeclarationSyntax>(code);

            Assert.Empty(MarkReader.Read(member));
        }
    }

    /// <summary>An unclosed tag reads as a mark with an empty id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An unclosed tag reads as a mark with an empty id")]
    public void UnclosedTagReadsAsEmptyMark()
    {
        var tree = TestTrees.ParseWithoutDocumentation("""
            /// <implements>use-case/spending.submit-expense
            internal sealed class SubmitExpenseCommandHandler;
            """);
        var member = TestTrees.First<ClassDeclarationSyntax>(tree);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal(string.Empty, mark.RecordId);
        Assert.False(mark.HasRecordId);
        Assert.Equal(MarkVerb.Implements, mark.Verb);
    }

    /// <summary>An empty tag reads as a mark with an empty id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An empty tag reads as a mark with an empty id")]
    public void EmptyTagReadsAsEmptyMark()
    {
        foreach (var code in new[]
        {
            """
            /// <implements></implements>
            internal sealed class SubmitExpenseCommandHandler;
            """,
            """
            /// <implements>   </implements>
            internal sealed class SubmitExpenseCommandHandler;
            """,
            """
            /// <implements/>
            internal sealed class SubmitExpenseCommandHandler;
            """,
        })
        {
            var member = TestTrees.First<ClassDeclarationSyntax>(code);

            var mark = Assert.Single(MarkReader.Read(member));

            Assert.Equal(string.Empty, mark.RecordId);
            Assert.False(mark.HasRecordId);
        }
    }

    /// <summary>A member without marks reads no marks.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A member without marks reads no marks")]
    public void MemberWithoutMarksReadsNone()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            /// <summary>Reimburses an approved expense.</summary>
            internal sealed class SubmitExpenseCommandHandler;
            """);

        Assert.Empty(MarkReader.Read(member));
    }

    /// <summary>A tag in another case reads no marks.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A tag in another case reads no marks")]
    public void WrongCaseTagReadsNone()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            /// <Implements>use-case/spending.submit-expense</Implements>
            internal sealed class SubmitExpenseCommandHandler;
            """);

        Assert.Empty(MarkReader.Read(member));
    }

    /// <summary>A plain comment tag is ignored when documentation is present.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A plain comment tag is ignored when documentation is present")]
    public void PlainCommentTagIgnoredWithDocumentation()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            /// <summary>Reimburses an approved expense.</summary>
            // <implements>use-case/spending.submit-expense</implements>
            internal sealed class SubmitExpenseCommandHandler;
            """);

        Assert.Empty(MarkReader.Read(member));
    }

    /// <summary>An attribute with a const reference reads as a mark with an empty id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An attribute with a const reference reads as a mark with an empty id")]
    public void ConstReferenceAttributeReadsAsEmptyMark()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            internal sealed class SubmitExpenseCommandHandler
            {
                private const string UseCase = "use-case/spending.submit-expense";
            }
            """);
        var marked = TestTrees.First<ClassDeclarationSyntax>("""
            [Implements(RecordIds.SubmitExpense)]
            internal sealed class SubmitExpenseCommandHandler;
            """);

        Assert.Empty(MarkReader.Read(member));
        var mark = Assert.Single(MarkReader.Read(marked));
        Assert.Equal(string.Empty, mark.RecordId);
        Assert.Equal(MarkStyle.Attribute, mark.Style);
    }

    /// <summary>An attribute without a string literal reads as a mark with an empty id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An attribute without a string literal reads as a mark with an empty id")]
    public void NonLiteralAttributeReadsAsEmptyMark()
    {
        foreach (var code in new[]
        {
            """
            [Implements]
            internal sealed class SubmitExpenseCommandHandler;
            """,
            """
            [Implements(42)]
            internal sealed class SubmitExpenseCommandHandler;
            """,
            """
            [Implements("")]
            internal sealed class SubmitExpenseCommandHandler;
            """,
        })
        {
            var member = TestTrees.First<ClassDeclarationSyntax>(code);

            var mark = Assert.Single(MarkReader.Read(member));

            Assert.Equal(string.Empty, mark.RecordId);
        }
    }

    /// <summary>Whitespace inside a mark is trimmed.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Whitespace inside a mark is trimmed")]
    public void WhitespaceInsideMarkIsTrimmed()
    {
        var xml = TestTrees.First<ClassDeclarationSyntax>("""
            /// <implements>  use-case/spending.submit-expense  </implements>
            internal sealed class SubmitExpenseCommandHandler;
            """);
        var attribute = TestTrees.First<ClassDeclarationSyntax>("""
            [Implements("  use-case/spending.submit-expense  ")]
            internal sealed class SubmitExpenseCommandHandler;
            """);

        Assert.Equal("use-case/spending.submit-expense", Assert.Single(MarkReader.Read(xml)).RecordId);
        Assert.Equal("use-case/spending.submit-expense", Assert.Single(MarkReader.Read(attribute)).RecordId);
    }

    /// <summary>A mark reports its 1-based line and identifier span.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A mark reports its 1-based line and identifier span")]
    public void MarkReportsLineAndSpan()
    {
        var tree = TestTrees.Parse("""
            namespace Shop.Orders;

            /// <implements>use-case/spending.submit-expense</implements>
            internal sealed class SubmitExpenseCommandHandler;
            """);
        var member = TestTrees.First<ClassDeclarationSyntax>(tree);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal(3, mark.Line);
        Assert.Equal("use-case/spending.submit-expense", tree.GetText(TestContext.Current.CancellationToken).ToString(mark.Span));
    }

    /// <summary>An attribute mark reports its literal span.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An attribute mark reports its literal span")]
    public void AttributeMarkReportsLiteralSpan()
    {
        var tree = TestTrees.Parse("""
            [Implements("use-case/spending.submit-expense")]
            internal sealed class SubmitExpenseCommandHandler;
            """);
        var member = TestTrees.First<ClassDeclarationSyntax>(tree);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal(1, mark.Line);
        Assert.Equal("use-case/spending.submit-expense", tree.GetText(TestContext.Current.CancellationToken).ToString(mark.Span));
    }

    /// <summary>Follows marks read the choice in both styles.</summary>
    /// <proves>litespec/core/system#point-every-technical-class-up-to-its-record-or-choice</proves>
    [Fact(DisplayName = "Follows marks read the choice in both styles")]
    public void FollowsMarksReadTheChoice()
    {
        var xml = TestTrees.First<ClassDeclarationSyntax>("""
            /// <follows>litespec/core/backend-persistence#commit-each-command-pipeline-once</follows>
            internal sealed class CommitStep;
            """);
        var attribute = TestTrees.First<ClassDeclarationSyntax>("""
            [Follows("decision/0002-store-expenses-as-documents")]
            internal sealed class ExpenseRepository;
            """);
        var suffixed = TestTrees.First<ClassDeclarationSyntax>("""
            [global::LiteSpec.FollowsAttribute("exception/export-review-bypass")]
            internal sealed class ExpenseExporter;
            """);

        var fromXml = Assert.Single(MarkReader.Read(xml));
        var fromAttribute = Assert.Single(MarkReader.Read(attribute));
        var fromSuffixed = Assert.Single(MarkReader.Read(suffixed));

        Assert.Equal("litespec/core/backend-persistence#commit-each-command-pipeline-once", fromXml.RecordId);
        Assert.Equal(MarkStyle.Xml, fromXml.Style);
        Assert.Equal(MarkVerb.Follows, fromXml.Verb);
        Assert.Equal("decision/0002-store-expenses-as-documents", fromAttribute.RecordId);
        Assert.Equal(MarkStyle.Attribute, fromAttribute.Style);
        Assert.Equal(MarkVerb.Follows, fromAttribute.Verb);
        Assert.Equal("exception/export-review-bypass", fromSuffixed.RecordId);
        Assert.Equal(MarkVerb.Follows, fromSuffixed.Verb);
    }

    /// <summary>Follows marks read from comment text without documentation mode.</summary>
    /// <proves>litespec/core/system#point-every-technical-class-up-to-its-record-or-choice</proves>
    [Fact(DisplayName = "Follows marks read from comment text without documentation mode")]
    public void FollowsMarksReadWithoutDocumentationMode()
    {
        var tree = TestTrees.ParseWithoutDocumentation("""
            /// <follows>decision/0002-store-expenses-as-documents</follows>
            internal sealed class ExpenseRepository;
            """);
        var member = TestTrees.First<ClassDeclarationSyntax>(tree);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal("decision/0002-store-expenses-as-documents", mark.RecordId);
        Assert.Equal(MarkVerb.Follows, mark.Verb);
        Assert.Equal(MarkStyle.Xml, mark.Style);
    }

    /// <summary>Follows marks read beside implements marks in order.</summary>
    /// <proves>litespec/core/system#point-every-technical-class-up-to-its-record-or-choice</proves>
    [Fact(DisplayName = "Follows marks read beside implements marks in order")]
    public void FollowsMarksReadBesideImplements()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            /// <implements>use-case/spending.submit-expense</implements>
            /// <follows>litespec/core/backend-persistence#commit-each-command-pipeline-once</follows>
            internal sealed class SubmitExpenseCommandHandler;
            """);

        var marks = MarkReader.Read(member);

        Assert.Equal(2, marks.Count);
        Assert.Equal(MarkVerb.Implements, marks[0].Verb);
        Assert.Equal("use-case/spending.submit-expense", marks[0].RecordId);
        Assert.Equal(MarkVerb.Follows, marks[1].Verb);
        Assert.Equal("litespec/core/backend-persistence#commit-each-command-pipeline-once", marks[1].RecordId);
    }

    /// <summary>An empty follows tag reads as a mark with an empty id.</summary>
    /// <proves>litespec/core/system#point-every-technical-class-up-to-its-record-or-choice</proves>
    [Fact(DisplayName = "An empty follows tag reads as a mark with an empty id")]
    public void EmptyFollowsTagReadsAsEmptyMark()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            /// <follows></follows>
            internal sealed class CommitStep;
            """);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal(string.Empty, mark.RecordId);
        Assert.False(mark.HasRecordId);
        Assert.Equal(MarkVerb.Follows, mark.Verb);
    }

    /// <summary>An implements mark with a facet splits the bare id in both styles.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An implements mark with a facet splits the bare id in both styles")]
    public void ImplementsFacetSplitsInBothStyles()
    {
        var xml = TestTrees.First<ClassDeclarationSyntax>("""
            /// <implements>use-case/spending.submit-expense#inputs</implements>
            internal sealed class SubmitExpenseCommand;
            """);
        var attribute = TestTrees.First<ClassDeclarationSyntax>("""
            [Implements("use-case/spending.submit-expense#inputs")]
            internal sealed class SubmitExpenseCommand;
            """);

        var fromXml = Assert.Single(MarkReader.Read(xml));
        var fromAttribute = Assert.Single(MarkReader.Read(attribute));

        Assert.Equal("use-case/spending.submit-expense", fromXml.RecordId);
        Assert.Equal("use-case/spending.submit-expense#inputs", fromXml.RawId);
        Assert.Equal("inputs", fromXml.Facet);
        Assert.False(fromXml.HasMalformedFacet);
        Assert.False(fromXml.ProvesImplementation);
        Assert.Equal(fromXml.RecordId, fromAttribute.RecordId);
        Assert.Equal("inputs", fromAttribute.Facet);
    }

    /// <summary>An implements mark with a malformed facet keeps the raw id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An implements mark with a malformed facet keeps the raw id")]
    public void MalformedFacetKeepsRawId()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            /// <implements>use-case/spending.submit-expense#Bad_Facet</implements>
            internal sealed class SubmitExpenseCommand;
            """);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal("use-case/spending.submit-expense#Bad_Facet", mark.RecordId);
        Assert.Equal("use-case/spending.submit-expense#Bad_Facet", mark.RawId);
        Assert.Null(mark.Facet);
        Assert.True(mark.HasMalformedFacet);
        Assert.False(mark.ProvesImplementation);
    }

    /// <summary>A follows provision mark keeps its number sign and carries no facet.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A follows provision mark keeps its number sign and carries no facet")]
    public void FollowsProvisionCarriesNoFacet()
    {
        var member = TestTrees.First<ClassDeclarationSyntax>("""
            /// <follows>litespec/core/scope#keep-one-bounded-context</follows>
            internal sealed class SpendingModule;
            """);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal("litespec/core/scope#keep-one-bounded-context", mark.RecordId);
        Assert.Equal("litespec/core/scope#keep-one-bounded-context", mark.RawId);
        Assert.Null(mark.Facet);
        Assert.True(mark.ProvesImplementation);
    }

    /// <summary>An external-system operation anchor on a method splits into system and operation.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An external-system operation anchor on a method splits into system and operation")]
    public void ExternalOperationAnchorSplits()
    {
        var method = TestTrees.First<MethodDeclarationSyntax>("""
            internal sealed class PaymentsAdapter
            {
                /// <implements>external-system/payments#charge-card</implements>
                public void ChargeCard() { }
            }
            """);

        var mark = Assert.Single(MarkReader.Read(method));

        Assert.Equal("external-system/payments", mark.RecordId);
        Assert.Equal("external-system/payments#charge-card", mark.RawId);
        Assert.Equal("charge-card", mark.Facet);
        Assert.False(mark.ProvesImplementation);
    }

    /// <summary>A seeds tag reads from comment text without documentation mode.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A seeds tag reads from comment text without documentation mode")]
    public void SeedsTagReadsWithoutDocumentationMode()
    {
        var tree = TestTrees.ParseWithoutDocumentation("""
            /// <seeds>cast/library.readers</seeds>
            internal sealed class ReaderSeeder;
            """);
        var member = TestTrees.First<ClassDeclarationSyntax>(tree);

        var mark = Assert.Single(MarkReader.Read(member));

        Assert.Equal(MarkVerb.Seeds, mark.Verb);
        Assert.Equal("cast/library.readers", mark.RecordId);
        Assert.Null(mark.Facet);
    }
}
