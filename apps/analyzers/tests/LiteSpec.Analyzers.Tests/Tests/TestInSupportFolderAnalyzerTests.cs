using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4008, test methods declared inside a Support folder.</summary>
public sealed class TestInSupportFolderAnalyzerTests
{
    /// <summary>LS4008 reports a Fact method declared inside a Support folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#keep-support-folders-free-of-tests</proves>
    [Fact(DisplayName = "LS4008 reports a Fact method declared inside a Support folder")]
    public Task ReportsAFactDeclaredInsideASupportFolder() =>
        Verify.AnalyzerAsync<TestInSupportFolderAnalyzer>("""
            using System;

            namespace Claimwick.Expenses.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class TenantIsolationTests
            {
                [Fact]
                public void {|LS4008:SubmitExpenseStaysInsideTenantScope|}()
                {
                }
            }
            """, assemblyName: "Claimwick.Expenses.Tests", path: "Support/TenantIsolationTests.cs");

    /// <summary>LS4008 reports a Theory method declared inside a Support host folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#keep-support-folders-free-of-tests</proves>
    [Fact(DisplayName = "LS4008 reports a Theory method declared inside a Support host folder")]
    public Task ReportsATheoryDeclaredInsideASupportHostFolder() =>
        Verify.AnalyzerAsync<TestInSupportFolderAnalyzer>("""
            using System;

            namespace Claimwick.Expenses.Tests;

            public sealed class TheoryAttribute : Attribute;

            public sealed class ParityTests
            {
                [Theory]
                public void {|LS4008:BookCountMatchesAcrossHosts|}(int copies)
                {
                }
            }
            """, assemblyName: "Claimwick.Expenses.Tests", path: "Support/Host/ParityTests.cs");

    /// <summary>LS4008 reports a Scenario method declared inside a nested Support folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#keep-support-folders-free-of-tests</proves>
    [Fact(DisplayName = "LS4008 reports a Scenario method declared inside a nested Support folder")]
    public Task ReportsAScenarioDeclaredInsideANestedSupportFolder() =>
        Verify.AnalyzerAsync<TestInSupportFolderAnalyzer>("""
            using System;

            namespace Claimwick.Expenses.Tests;

            public sealed class ScenarioAttribute : Attribute;

            public sealed class ExpenseHelperTests
            {
                [Scenario]
                public void {|LS4008:SubmitExpenseWhenDraft|}()
                {
                }
            }
            """, assemblyName: "Claimwick.Expenses.Tests", path: "Expenses/Support/ExpenseHelperTests.cs");

    /// <summary>LS4008 accepts a helper class declared inside a Support folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#keep-support-folders-free-of-tests</proves>
    [Fact(DisplayName = "LS4008 accepts a helper class declared inside a Support folder")]
    public Task AcceptsAHelperClassDeclaredInsideASupportFolder() =>
        Verify.AnalyzerAsync<TestInSupportFolderAnalyzer>("""
            using System;

            namespace Claimwick.Expenses.Tests;

            public sealed class ExpenseWorldBuilder
            {
                public string BuildExpense()
                {
                    return "expense";
                }

                public void SeedExpense()
                {
                }
            }
            """, assemblyName: "Claimwick.Expenses.Tests", path: "Support/ExpenseWorldBuilder.cs");

    /// <summary>LS4008 accepts a Fact method declared outside a Support folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#keep-support-folders-free-of-tests</proves>
    [Fact(DisplayName = "LS4008 accepts a Fact method declared outside a Support folder")]
    public Task AcceptsAFactDeclaredOutsideASupportFolder() =>
        Verify.AnalyzerAsync<TestInSupportFolderAnalyzer>("""
            using System;

            namespace Claimwick.Expenses.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class TenantIsolationPlumbingTests
            {
                [Fact]
                public void SubmitExpenseStaysInsideTenantScope()
                {
                }
            }
            """, assemblyName: "Claimwick.Expenses.Tests", path: "Plumbing/TenantIsolationPlumbingTests.cs");

    /// <summary>LS4008 ignores a Fact method inside a Support folder outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#keep-support-folders-free-of-tests</proves>
    [Fact(DisplayName = "LS4008 ignores a Fact method inside a Support folder outside test projects")]
    public Task IgnoresAFactInsideASupportFolderOutsideTestProjects() =>
        Verify.AnalyzerAsync<TestInSupportFolderAnalyzer>("""
            using System;

            namespace Claimwick.Expenses;

            public sealed class FactAttribute : Attribute;

            public sealed class ExpenseHelperTests
            {
                [Fact]
                public void SubmitExpenseWhenDraft()
                {
                }
            }
            """, assemblyName: "Claimwick.Expenses", path: "Support/ExpenseHelperTests.cs");
}
