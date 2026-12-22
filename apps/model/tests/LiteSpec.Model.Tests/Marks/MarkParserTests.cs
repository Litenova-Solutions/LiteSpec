using System;
using LiteSpec.Model;

namespace LiteSpec.Model.Tests.Marks;

/// <summary>Tests for the shared mark text parser.</summary>
public sealed class MarkParserTests
{
    /// <summary>Tags read every verb with a trimmed id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Tags read every verb with a trimmed id")]
    public void TagsReadEveryVerb()
    {
        var marks = MarkParser.ReadTags(
            "<implements>  use-case/spending.submit-expense  </implements> " +
            "<proves>scenario/submit-expense.succeeds</proves> " +
            "<follows>decision/0002-keep-expenses-as-documents</follows>");

        Assert.Equal(3, marks.Count);
        Assert.Equal(MarkVerb.Implements, marks[0].Verb);
        Assert.Equal("use-case/spending.submit-expense", marks[0].RecordId);
        Assert.False(marks[0].FromAttribute);
        Assert.Equal(MarkVerb.Proves, marks[1].Verb);
        Assert.Equal("scenario/submit-expense.succeeds", marks[1].RecordId);
        Assert.Equal(MarkVerb.Follows, marks[2].Verb);
        Assert.Equal("decision/0002-keep-expenses-as-documents", marks[2].RecordId);
    }

    /// <summary>Tags in another case read no marks.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Tags in another case read no marks")]
    public void WrongCaseTagsReadNone()
    {
        Assert.Empty(MarkParser.ReadTags("<Implements>use-case/spending.submit-expense</Implements>"));
    }

    /// <summary>An unclosed, empty, or self-closing tag reads no mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An unclosed, empty, or self-closing tag reads no mark")]
    public void MalformedTagsReadNone()
    {
        Assert.Empty(MarkParser.ReadTags("<implements>use-case/spending.submit-expense"));
        Assert.Empty(MarkParser.ReadTags("<implements></implements>"));
        Assert.Empty(MarkParser.ReadTags("<implements>   </implements>"));
        Assert.Empty(MarkParser.ReadTags("<implements/>"));
    }

    /// <summary>Attributes read every verb with a trimmed id.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Attributes read every verb with a trimmed id")]
    public void AttributesReadEveryVerb()
    {
        var marks = MarkParser.ReadAttributes(
            "[Implements(\"  use-case/spending.submit-expense  \")] " +
            "[Proves(\"scenario/submit-expense.succeeds\")] " +
            "[Follows(\"decision/0002-keep-expenses-as-documents\")]");

        Assert.Equal(3, marks.Count);
        Assert.Equal(MarkVerb.Implements, marks[0].Verb);
        Assert.Equal("use-case/spending.submit-expense", marks[0].RecordId);
        Assert.True(marks[0].FromAttribute);
        Assert.Equal(MarkVerb.Proves, marks[1].Verb);
        Assert.Equal(MarkVerb.Follows, marks[2].Verb);
    }

    /// <summary>Attributes read through the generated qualifier and the Attribute suffix.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Attributes read through the generated qualifier and the Attribute suffix")]
    public void AttributesReadThroughGeneratedQualifier()
    {
        var marks = MarkParser.ReadAttributes(
            "[LiteSpec.Implements(\"use-case/spending.submit-expense\")] " +
            "[global::LiteSpec.ProvesAttribute(\"scenario/submit-expense.succeeds\")]");

        Assert.Equal(2, marks.Count);
        Assert.Equal("use-case/spending.submit-expense", marks[0].RecordId);
        Assert.Equal("scenario/submit-expense.succeeds", marks[1].RecordId);
    }

    /// <summary>Attributes qualified with another namespace read no marks.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Attributes qualified with another namespace read no marks")]
    public void DomainQualifiedAttributesReadNone()
    {
        Assert.Empty(MarkParser.ReadAttributes("[Spending.Implements(\"use-case/spending.submit-expense\")]"));
        Assert.Empty(MarkParser.ReadAttributes("[global::Spending.Follows(\"decision/0002-keep-expenses-as-documents\")]"));
    }

    /// <summary>Attributes read several entries of one list.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Attributes read several entries of one list")]
    public void AttributesReadSeveralEntries()
    {
        var marks = MarkParser.ReadAttributes("[Implements(\"use-case/spending.submit-expense\"), Proves(\"scenario/submit-expense.succeeds\")]");

        Assert.Equal(2, marks.Count);
        Assert.Equal("use-case/spending.submit-expense", marks[0].RecordId);
        Assert.Equal("scenario/submit-expense.succeeds", marks[1].RecordId);
    }

    /// <summary>An attribute without a quoted id reads no mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An attribute without a quoted id reads no mark")]
    public void MalformedAttributesReadNone()
    {
        Assert.Empty(MarkParser.ReadAttributes("[Implements]"));
        Assert.Empty(MarkParser.ReadAttributes("[Implements(42)]"));
        Assert.Empty(MarkParser.ReadAttributes("[Implements(\"\")]"));
        Assert.Empty(MarkParser.ReadAttributes("[Implements(\"  \")]"));
    }

    /// <summary>Both forms read in source order with their offsets.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Both forms read in source order with their offsets")]
    public void BothFormsReadInOrder()
    {
        var text = "[Implements(\"use-case/spending.submit-expense\")] <proves>scenario/submit-expense.succeeds</proves>";
        var marks = MarkParser.Read(text);

        Assert.Equal(2, marks.Count);
        Assert.True(marks[0].FromAttribute);
        Assert.False(marks[1].FromAttribute);
        Assert.True(marks[0].Index < marks[1].Index);
        Assert.Equal(1, marks[0].Index);
        Assert.Equal(text.IndexOf('<', StringComparison.Ordinal), marks[1].Index);
    }

    /// <summary>A null or empty text reads no marks.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A null or empty text reads no marks")]
    public void NullTextReadsNone()
    {
        Assert.Empty(MarkParser.Read(null));
        Assert.Empty(MarkParser.Read(""));
        Assert.Empty(MarkParser.ReadTags(null));
        Assert.Empty(MarkParser.ReadAttributes(null));
    }

    /// <summary>An implements tag with a facet splits the bare id from the facet.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An implements tag with a facet splits the bare id from the facet")]
    public void ImplementsTagWithFacetSplits()
    {
        var marks = MarkParser.ReadTags("<implements>use-case/spending.submit-expense#inputs</implements> <implements>use-case/spending.submit-expense</implements>");

        Assert.Equal(2, marks.Count);
        Assert.Equal("use-case/spending.submit-expense", marks[0].RecordId);
        Assert.Equal("use-case/spending.submit-expense#inputs", marks[0].RawId);
        Assert.Equal("inputs", marks[0].Facet);
        Assert.False(marks[0].HasMalformedFacet);
        Assert.False(marks[0].ProvesImplementation);
        Assert.Equal("use-case/spending.submit-expense", marks[1].RecordId);
        Assert.Null(marks[1].Facet);
        Assert.True(marks[1].ProvesImplementation);
    }

    /// <summary>A follows provision citation keeps its number sign whole.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A follows provision citation keeps its number sign whole")]
    public void FollowsProvisionKeepsNumberSign()
    {
        var mark = Assert.Single(MarkParser.ReadTags("<follows>litespec/core/scope#keep-one-bounded-context</follows>"));

        Assert.Equal("litespec/core/scope#keep-one-bounded-context", mark.RecordId);
        Assert.Equal("litespec/core/scope#keep-one-bounded-context", mark.RawId);
        Assert.Null(mark.Facet);
        Assert.False(mark.HasMalformedFacet);
        Assert.True(mark.ProvesImplementation);
    }

    /// <summary>An implements tag with a malformed facet keeps the raw id and proves nothing.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An implements tag with a malformed facet keeps the raw id and proves nothing")]
    public void MalformedFacetKeepsRawId()
    {
        var mark = Assert.Single(MarkParser.ReadTags("<implements>use-case/spending.submit-expense#Bad_Facet</implements>"));

        Assert.Equal("use-case/spending.submit-expense#Bad_Facet", mark.RecordId);
        Assert.Equal("use-case/spending.submit-expense#Bad_Facet", mark.RawId);
        Assert.Null(mark.Facet);
        Assert.True(mark.HasMalformedFacet);
        Assert.False(mark.ProvesImplementation);
    }

    /// <summary>An implements attribute with a facet splits the bare id from the facet.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An implements attribute with a facet splits the bare id from the facet")]
    public void ImplementsAttributeWithFacetSplits()
    {
        var mark = Assert.Single(MarkParser.ReadAttributes("[Implements(\"use-case/spending.submit-expense#validation\")]"));

        Assert.Equal("use-case/spending.submit-expense", mark.RecordId);
        Assert.Equal("use-case/spending.submit-expense#validation", mark.RawId);
        Assert.Equal("validation", mark.Facet);
        Assert.False(mark.ProvesImplementation);
    }
}
