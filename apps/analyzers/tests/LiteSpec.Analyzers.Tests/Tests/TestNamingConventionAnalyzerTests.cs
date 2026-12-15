using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4009, test and support naming conventions.</summary>
public sealed class TestNamingConventionAnalyzerTests
{
    /// <summary>LS4009 accepts a scenario test class with a closed test role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a scenario test class with a closed test role suffix")]
    public Task AcceptsAScenarioTestClassWithAClosedTestRoleSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class SubmitExpenseScenarioTests
            {
                [Fact]
                public void SubmitWhenDraftMarksSubmitted()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "SubmitExpenseScenarioTests.cs");

    /// <summary>LS4009 accepts a transitions test class with a closed test role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a transitions test class with a closed test role suffix")]
    public Task AcceptsATransitionsTestClassWithAClosedTestRoleSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class ExpenseTransitionsTests
            {
                [Fact]
                public void DraftToApprovedIsAllowed()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "ExpenseTransitionsTests.cs");

    /// <summary>LS4009 accepts a plumbing test class with a closed test role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a plumbing test class with a closed test role suffix")]
    public Task AcceptsAPlumbingTestClassWithAClosedTestRoleSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class TenantIsolationPlumbingTests
            {
                [Fact]
                public void TenantRowsStaySeparated()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "TenantIsolationPlumbingTests.cs");

    /// <summary>LS4009 accepts a withheld test class with a closed test role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a withheld test class with a closed test role suffix")]
    public Task AcceptsAWithheldTestClassWithAClosedTestRoleSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class ExpenseWithheldTests
            {
                [Fact]
                public void WithheldCaseHolds()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "ExpenseWithheldTests.cs");

    /// <summary>LS4009 accepts a flow feature test class with a closed test role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a flow feature test class with a closed test role suffix")]
    public Task AcceptsAFlowFeatureTestClassWithAClosedTestRoleSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class SubmitAndApproveExpenseFlowFeatureTests
            {
                [Fact]
                public void SubmitThenApprovePaysOut()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "SubmitAndApproveExpenseFlowFeatureTests.cs");

    /// <summary>LS4009 accepts an entries scenario test class; the words after Entries carry no lettered fragment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts an entries scenario test class with no lettered entries fragment")]
    public Task AcceptsAnEntriesScenarioTestClassWithNoLetteredEntriesFragment() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class BooksEntriesScenarioTests
            {
                [Fact]
                public void BookedEntriesHold()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "BooksEntriesScenarioTests.cs");

    /// <summary>LS4009 accepts a test class whose name holds Another as one word; Another carries no Other word.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a test class whose name holds Another as one word")]
    public Task AcceptsATestClassWhoseNameHoldsAnotherAsOneWord() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class AnotherExpenseScenarioTests
            {
                [Fact]
                public void AnotherExpenseHolds()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "AnotherExpenseScenarioTests.cs");

    /// <summary>LS4009 accepts a nested private helper class inside a valid test class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a nested private helper class inside a valid test class")]
    public Task AcceptsANestedPrivateHelperClassInsideAValidTestClass() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class SubmitExpenseScenarioTests
            {
                [Fact]
                public void SubmitWhenDraftMarksSubmitted()
                {
                }

                private sealed class ExpenseHelpers
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "SubmitExpenseScenarioTests.cs");

    /// <summary>LS4009 accepts a template database support type; Database is one word and carries no Base word.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a template database support type with no Base word")]
    public Task AcceptsATemplateDatabaseSupportTypeWithNoBaseWord() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class ShopTemplateDatabase
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/ShopTemplateDatabase.cs");

    /// <summary>LS4009 accepts a world builder support type with a closed support suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a world builder support type with a closed support suffix")]
    public Task AcceptsAWorldBuilderSupportTypeWithAClosedSupportSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class ExpenseWorldBuilder
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/ExpenseWorldBuilder.cs");

    /// <summary>LS4009 accepts a port stub support type with a closed support suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a port stub support type with a closed support suffix")]
    public Task AcceptsAPortStubSupportTypeWithAClosedSupportSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class IdentityProviderPortStub
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/IdentityProviderPortStub.cs");

    /// <summary>LS4009 accepts an extensions support type with a closed support suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts an extensions support type with a closed support suffix")]
    public Task AcceptsAnExtensionsSupportTypeWithAClosedSupportSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public static class FakeTimeProviderExtensions
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/FakeTimeProviderExtensions.cs");

    /// <summary>LS4009 accepts a YAML loader support type with a closed support suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a YAML loader support type with a closed support suffix")]
    public Task AcceptsAYamlLoaderSupportTypeWithAClosedSupportSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class WithheldYamlLoader
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/WithheldYamlLoader.cs");

    /// <summary>LS4009 accepts an HTTP driver support type with a closed support suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts an HTTP driver support type with a closed support suffix")]
    public Task AcceptsAnHttpDriverSupportTypeWithAClosedSupportSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class ExpensesHttpDriver
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/ExpensesHttpDriver.cs");

    /// <summary>LS4009 accepts a loader beside its companion case spec record; each type ends in a closed support suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a loader beside its companion case spec record")]
    public Task AcceptsALoaderBesideItsCompanionCaseSpecRecord() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class WithheldYamlLoader
            {
            }

            internal sealed record WithheldCaseSpec;
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/WithheldYamlLoader.cs");

    /// <summary>LS4009 reports a test class that ends in no closed test role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a test class that ends in no closed test role suffix")]
    public Task ReportsATestClassThatEndsInNoClosedTestRoleSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class {|LS4009:SubmitExpenseTests|}
            {
                [Fact]
                public void SubmitWhenDraftMarksSubmitted()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "SubmitExpenseTests.cs");

    /// <summary>LS4009 reports a test class whose name carries a numbered part fragment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a test class whose name carries a numbered part fragment")]
    public Task ReportsATestClassWhoseNameCarriesANumberedPartFragment() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class {|LS4009:ApproveExpensePart1ScenarioTests|}
            {
                [Fact]
                public void ApproveWhenDraftMarksApproved()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "ApproveExpensePart1ScenarioTests.cs");

    /// <summary>LS4009 reports a test class whose name carries the core scenario fragment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a test class whose name carries the core scenario fragment")]
    public Task ReportsATestClassWhoseNameCarriesTheCoreScenarioFragment() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class {|LS4009:ChangeExpenseCoreScenarioTests|}
            {
                [Fact]
                public void ChangeWhenDraftMarksChanged()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "ChangeExpenseCoreScenarioTests.cs");

    /// <summary>LS4009 reports a test class whose name carries a lettered entries fragment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a test class whose name carries a lettered entries fragment")]
    public Task ReportsATestClassWhoseNameCarriesALetteredEntriesFragment() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class {|LS4009:BooksEntriesAWithheldTests|}
            {
                [Fact]
                public void BookedEntriesHold()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "BooksEntriesAWithheldTests.cs");

    /// <summary>LS4009 reports a support type whose name carries the helpers word.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a support type whose name carries the helpers word")]
    public Task ReportsASupportTypeWhoseNameCarriesTheHelpersWord() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class {|LS4009:ExpenseHelpers|}
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/ExpenseHelpers.cs");

    /// <summary>LS4009 reports a test class whose name carries the test base fragment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a test class whose name carries the test base fragment")]
    public Task ReportsATestClassWhoseNameCarriesTheTestBaseFragment() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class {|LS4009:ExpenseTestBase|}
            {
                [Fact]
                public void SubmitWhenDraftMarksSubmitted()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "ExpenseTestBase.cs");

    /// <summary>LS4009 reports a test class whose name carries the other word as a standalone word.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a test class whose name carries the other word as a standalone word")]
    public Task ReportsATestClassWhoseNameCarriesTheOtherWordAsAStandaloneWord() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class {|LS4009:ExpenseOtherWithheldTests|}
            {
                [Fact]
                public void WithheldCaseHolds()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "ExpenseOtherWithheldTests.cs");

    /// <summary>LS4009 reports a support type that ends in no closed support role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a support type that ends in no closed support role suffix")]
    public Task ReportsASupportTypeThatEndsInNoClosedSupportRoleSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class {|LS4009:ExpenseFactoryBag|}
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/ExpenseFactoryBag.cs");

    /// <summary>LS4009 reports a support type whose name carries the stuff word.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a support type whose name carries the stuff word")]
    public Task ReportsASupportTypeWhoseNameCarriesTheStuffWord() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class {|LS4009:ExpenseSupportStuff|}
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/ExpenseSupportStuff.cs");

    /// <summary>LS4009 reports a test class whose name matches no part of its file name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a test class whose name matches no part of its file name")]
    public Task ReportsATestClassWhoseNameMatchesNoPartOfItsFileName() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class {|LS4009:SubmitExpenseScenarioTests|}
            {
                [Fact]
                public void SubmitWhenDraftMarksSubmitted()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "WrongFileName.cs");

    /// <summary>LS4009 ignores a generated file, even when its type name ends in no closed test role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 ignores a generated file with a non-closed test role suffix")]
    public Task IgnoresAGeneratedFileWithANonClosedTestRoleSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class SubmitExpenseTests
            {
                [Fact]
                public void SubmitWhenDraftMarksSubmitted()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Acceptance.Tests", path: "SubmitExpenseTests.generated.cs");

    /// <summary>LS4009 ignores a non-closed test name outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 ignores a non-closed test name outside test projects")]
    public Task IgnoresANonClosedTestNameOutsideTestProjects() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public sealed class SubmitExpenseTests
            {
                [Fact]
                public void SubmitWhenDraftMarksSubmitted()
                {
                }
            }

            public sealed class FactAttribute : Attribute;
            """, assemblyName: "Shop.Orders", path: "Shop.Orders/Domain/SubmitExpenseTests.cs");

    /// <summary>LS4009 reports a support type that ends in the bare harness suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a support type ending in the bare harness suffix")]
    public Task ReportsASupportTypeEndingInTheBareHarnessSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class {|LS4009:FooHarness|}
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/FooHarness.cs");

    /// <summary>LS4009 accepts a support type that ends in the closed outbox test harness suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a support type ending in the closed outbox test harness suffix")]
    public Task AcceptsASupportTypeEndingInTheClosedOutboxTestHarnessSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class ClaimwickOutboxTestHarness
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/ClaimwickOutboxTestHarness.cs");

    /// <summary>LS4009 reports an interface whose name carries the helpers word.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports an interface whose name carries the helpers word")]
    public Task ReportsAnInterfaceWhoseNameCarriesTheHelpersWord() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public interface {|LS4009:IOrderHelpers|}
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/IOrderHelpers.cs");

    /// <summary>LS4009 reports an interface-prefixed support class that ends in no closed support suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports an interface-prefixed support class with no closed support suffix")]
    public Task ReportsAnInterfacePrefixedSupportClassWithNoClosedSupportSuffix() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            public sealed class {|LS4009:InternalStubThing|}
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/InternalStubThing.cs");

    /// <summary>LS4009 reports a file-scoped class whose name carries the helpers word.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a file-scoped class whose name carries the helpers word")]
    public Task ReportsAFileScopedClassWhoseNameCarriesTheHelpersWord() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            namespace Shop.Orders.Tests.Support;

            file class {|LS4009:OrderHelpers|}
            {
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Support/OrderHelpers.cs");

    /// <summary>LS4009 accepts a dotted support file whose stem names its primary type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a dotted support file whose stem names its primary type")]
    public Task AcceptsADottedSupportFileWhoseStemNamesItsPrimaryType() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class SubmitExpenseScenarioTests
            {
                [Fact]
                public void Submitting_a_draft_succeeds()
                {
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "SubmitExpenseScenarioTests.Support.cs");

    /// <summary>LS4009 accepts a FlowSteps type in its Flows home.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 accepts a FlowSteps type in its Flows home")]
    public Task AcceptsAFlowStepsTypeInItsFlowsHome() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests.Flows.ApproveExpense;

            public sealed class ApproveExpenseFlowSteps
            {
                public void Given_an_extant_expense() { }
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/Flows/ApproveExpense/ApproveExpenseFlowSteps.cs");

    /// <summary>LS4009 reports a FlowSteps type outside its Flows home.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact(DisplayName = "LS4009 reports a FlowSteps type outside its Flows home")]
    public Task ReportsAFlowStepsTypeOutsideItsFlowsHome() =>
        Verify.AnalyzerAsync<TestNamingConventionAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class {|LS4009:ApproveExpenseFlowSteps|}
            {
                public void Given_an_extant_expense() { }
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/ApproveExpenseFlowSteps.cs");
}
