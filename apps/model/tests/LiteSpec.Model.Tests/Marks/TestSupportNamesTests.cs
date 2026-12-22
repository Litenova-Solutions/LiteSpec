using LiteSpec.Model;

namespace LiteSpec.Model.Tests.Marks;

/// <summary>Tests for the shared test-support name reading.</summary>
public sealed class TestSupportNamesTests
{
    /// <summary>A path with a Support folder segment is a support path.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A path with a Support folder segment is a support path")]
    public void SupportFolderPathIsSupport()
    {
        Assert.True(TestSupportNames.IsSupportPath("Billing/Tests/Support/ChargeDuesSteps.cs"));
        Assert.True(TestSupportNames.IsSupportPath("Billing\\Tests\\Support\\ChargeDuesSteps.cs"));
        Assert.True(TestSupportNames.IsSupportPath("billing/tests/support/ChargeDuesSteps.cs"));
        Assert.True(TestSupportNames.IsSupportPath("Support/ChargeDuesSteps.cs"));
    }

    /// <summary>A path with no Support segment, or no path at all, is not a support path.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A path with no Support segment is not a support path")]
    public void NonSupportPathIsNotSupport()
    {
        Assert.False(TestSupportNames.IsSupportPath("Billing/Application/ChargeDues.cs"));
        Assert.False(TestSupportNames.IsSupportPath("Billing/MySupport/ChargeDues.cs"));
        Assert.False(TestSupportNames.IsSupportPath("Billing/SupportFiles/ChargeDues.cs"));
        Assert.False(TestSupportNames.IsSupportPath(null));
        Assert.False(TestSupportNames.IsSupportPath(string.Empty));
    }

    /// <summary>Every test-support suffix marks an exempt type name.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Every test-support suffix marks an exempt type name")]
    public void SupportSuffixesAreExempt()
    {
        foreach (var name in new[]
        {
            "SubmitExpenseSteps",
            "ExpenseCollectionFixture",
            "OutboxTestHarness",
            "DemoWorldBuilder",
            "ExpenseIdFactory",
            "PersistencePlumbingTests",
            "SerializationParityTests",
            "LedgerConcurrencyTests",
            "AuditAppendOnlyTriggerTests",
        })
        {
            Assert.True(TestSupportNames.IsExemptTestTypeName(name), name);
        }
    }

    /// <summary>A production type name is not exempt, and suffix matching is case sensitive.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A production type name is not exempt")]
    public void ProductionNamesAreNotExempt()
    {
        Assert.False(TestSupportNames.IsExemptTestTypeName("SubmitExpenseCommandHandler"));
        Assert.False(TestSupportNames.IsExemptTestTypeName("ExpenseFactoryHolder"));
        Assert.False(TestSupportNames.IsExemptTestTypeName("expensesteps"));
        Assert.False(TestSupportNames.IsExemptTestTypeName("Stepper"));
    }

    /// <summary>The combined reading accepts either the path or the name.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "The combined reading accepts either the path or the name")]
    public void CombinedReadingAcceptsEither()
    {
        Assert.True(TestSupportNames.IsExemptTestSupport("Tests/Support/World.cs", "World"));
        Assert.True(TestSupportNames.IsExemptTestSupport("Tests/World.cs", "DemoWorldBuilder"));
        Assert.False(TestSupportNames.IsExemptTestSupport("Tests/World.cs", "World"));
        Assert.False(TestSupportNames.IsExemptTestSupport(null, "World"));
    }

    /// <summary>The compensation record field name is compensation.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "The compensation record field name is compensation")]
    public void CompensationFieldName()
    {
        Assert.Equal("compensation", RecordFields.Compensation);
    }
}
