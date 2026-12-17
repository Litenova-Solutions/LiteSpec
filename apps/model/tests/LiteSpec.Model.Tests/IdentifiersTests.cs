using System;
using System.Text.RegularExpressions;
using LiteSpec.Model;

namespace LiteSpec.Model.Tests;

/// <summary>Proves every identifier pattern matches its shape and rejects the rest.</summary>
public sealed class IdentifiersTests
{
    /// <summary>The named pattern matches the sample exactly when expected.</summary>
    /// <param name="name">The identifier kind name that selects the pattern.</param>
    /// <param name="sample">The sample text the pattern runs against.</param>
    /// <param name="expected">The expected result for the case.</param>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory]
    [InlineData("citation", "see use-case/lending.borrow-copy.", true)]
    [InlineData("citation", "no records here", false)]
    [InlineData("shared", "litespec/core/scope#keep-one-bounded-context", true)]
    [InlineData("shared", "litespec/core/scope", false)]
    [InlineData("domain-event", "domain-event/expense.submitted", true)]
    [InlineData("domain-event", "domain-event/expense", false)]
    [InlineData("refusal", "lending.copy-not-available", true)]
    [InlineData("refusal", "lending", false)]
    [InlineData("implements", "<implements>use-case/lending.borrow-copy</implements>", true)]
    [InlineData("implements", "use-case/lending.borrow-copy", false)]
    [InlineData("proves", "<proves>scenario/borrow-copy.borrowed</proves>", true)]
    [InlineData("proves", "<proves>use-case/lending.borrow-copy</proves>", false)]
    [InlineData("heading", "### Keep Shared UI in One Package", true)]
    [InlineData("heading", "## Standards", false)]
    public void PatternMatchesExpectedSamples(string name, string sample, bool expected)
    {
        Regex pattern = name switch
        {
            "citation" => Identifiers.Citation,
            "shared" => Identifiers.SharedCitation(),
            "domain-event" => Identifiers.DomainEventId,
            "refusal" => Identifiers.RefusalCode(),
            "implements" => Identifiers.ImplementsTag,
            "proves" => Identifiers.ProvesTag,
            "heading" => Identifiers.ProvisionHeading,
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };

        Assert.Equal(expected, pattern.IsMatch(sample));
    }

    /// <summary>A decision name opens with its four-digit number.</summary>
    /// <param name="name">The identifier kind name that selects the pattern.</param>
    /// <param name="decision">Whether the name belongs to a decision.</param>
    /// <param name="expected">The expected result for the case.</param>
    /// <proves>litespec/core/language#use-the-declared-record-identifier-grammar</proves>
    [Theory]
    [InlineData("0001-loan-period", true, true)]
    [InlineData("01-loan-period", true, false)]
    [InlineData("00001-loan-period", true, false)]
    [InlineData("loan-period", true, false)]
    [InlineData("borrow-copy", false, true)]
    public void DecisionNameOpensWithFourDigits(string name, bool decision, bool expected)
    {
        Assert.Equal(expected, Identifiers.ValidName(name, decision));
    }

    /// <summary>TrySplitFacet splits only an implements facet and rejects malformed ones.</summary>
    /// <param name="raw">The identifier as written.</param>
    /// <param name="verb">The mark verb.</param>
    /// <param name="expectedValid">The expected result for the case.</param>
    /// <param name="expectedBase">The expected bare identifier.</param>
    /// <param name="expectedFacet">The expected facet, or null.</param>
    /// <proves>litespec/core/language#use-the-declared-record-identifier-grammar</proves>
    [Theory(DisplayName = "TrySplitFacet splits only an implements facet and rejects malformed ones")]
    [InlineData("use-case/spending.submit-expense", MarkVerb.Implements, true, "use-case/spending.submit-expense", null)]
    [InlineData("use-case/spending.submit-expense#inputs", MarkVerb.Implements, true, "use-case/spending.submit-expense", "inputs")]
    [InlineData("use-case/spending.submit-expense#query-string", MarkVerb.Implements, true, "use-case/spending.submit-expense", "query-string")]
    [InlineData("external-system/payments#charge-card", MarkVerb.Implements, true, "external-system/payments", "charge-card")]
    [InlineData("litespec/core/scope#keep-one-bounded-context", MarkVerb.Follows, true, "litespec/core/scope#keep-one-bounded-context", null)]
    [InlineData("scenario/submit-expense.succeeds#arrival", MarkVerb.Proves, true, "scenario/submit-expense.succeeds", "arrival")]
    [InlineData("scenario/submit-expense.succeeds#domain", MarkVerb.Proves, true, "scenario/submit-expense.succeeds", "domain")]
    [InlineData("scenario/submit-expense.succeeds#integration", MarkVerb.Proves, true, "scenario/submit-expense.succeeds", "integration")]
    [InlineData("scenario/submit-expense.succeeds#http", MarkVerb.Proves, true, "scenario/submit-expense.succeeds", "http")]
    [InlineData("scenario/submit-expense.succeeds#live", MarkVerb.Proves, true, "scenario/submit-expense.succeeds", "live")]
    [InlineData("litespec/core/scope#keep-one-bounded-context", MarkVerb.Proves, true, "litespec/core/scope#keep-one-bounded-context", null)]
    [InlineData("lending/conventions#some-convention", MarkVerb.Proves, true, "lending/conventions#some-convention", null)]
    [InlineData("cast/library.readers#ada", MarkVerb.Seeds, true, "cast/library.readers#ada", null)]
    [InlineData("use-case/spending.submit-expense#", MarkVerb.Implements, false, "use-case/spending.submit-expense#", null)]
    [InlineData("lending/conventions#some-convention", MarkVerb.Implements, true, "lending/conventions#some-convention", null)]
    [InlineData("litespec/core/language#some-provision", MarkVerb.Implements, true, "litespec/core/language#some-provision", null)]
    [InlineData("use-case/spending.submit-expense#inputs#outputs", MarkVerb.Implements, false, "use-case/spending.submit-expense#inputs#outputs", null)]
    [InlineData("use-case/spending.submit-expense#Inputs", MarkVerb.Implements, false, "use-case/spending.submit-expense#Inputs", null)]
    [InlineData("use-case/spending.submit-expense#1inputs", MarkVerb.Implements, false, "use-case/spending.submit-expense#1inputs", null)]
    [InlineData("use-case/spending.submit-expense#in_puts", MarkVerb.Implements, false, "use-case/spending.submit-expense#in_puts", null)]
    [InlineData("#inputs", MarkVerb.Implements, false, "#inputs", null)]
    public void TrySplitFacetSplitsImplementsOnly(string raw, MarkVerb verb, bool expectedValid, string expectedBase, string? expectedFacet)
    {
        var valid = Identifiers.TrySplitFacet(raw, verb, out var baseId, out var facet);

        Assert.Equal(expectedValid, valid);
        Assert.Equal(expectedBase, baseId);
        Assert.Equal(expectedFacet, facet);
    }

    /// <summary>TrySplitFacet rejects a null identifier.</summary>
    /// <proves>litespec/core/language#use-the-declared-record-identifier-grammar</proves>
    [Fact(DisplayName = "TrySplitFacet rejects a null identifier")]
    public void TrySplitFacetRejectsNull() =>
        Assert.Throws<ArgumentNullException>(() => Identifiers.TrySplitFacet(null!, MarkVerb.Implements, out _, out _));
}
