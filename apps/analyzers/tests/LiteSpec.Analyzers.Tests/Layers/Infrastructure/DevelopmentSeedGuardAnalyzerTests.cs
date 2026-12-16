using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2069, the development seed guard.</summary>
public sealed class DevelopmentSeedGuardAnalyzerTests
{
    /// <summary>The Infrastructure file of the seed project, which every test below compiles.</summary>
    private const string SeedPath = "Claimwick.Spending/Infrastructure/Seeds/ExpenseSeed.cs";

    /// <summary>LS2069 reports a seed type compiled into a build without DEBUG.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2069 reports a seed type compiled into a build without DEBUG")]
    public Task ReportsASeedTypeWithoutDebug() =>
        Verify.AnalyzerAsync<DevelopmentSeedGuardAnalyzer>(
            [(SeedPath, """
                namespace Claimwick.Spending.Infrastructure.Seeds;

                /// <summary>Seeds one library borrower for local runs. <seeds>person/ava</seeds></summary>
                internal sealed class {|LS2069:ExpenseSeed|}
                {
                }
                """)],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2069 reports a seed type even when the project generates no documentation file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2069 reports a seed type even when the project generates no documentation file")]
    public Task ReportsASeedTypeWithoutADocumentationFile() =>
        Verify.AnalyzerAsync<DevelopmentSeedGuardAnalyzer>(
            [(SeedPath, """
                namespace Claimwick.Spending.Infrastructure.Seeds;

                /// <seeds>person/ava</seeds>
                internal sealed class {|LS2069:ExpenseSeed|}
                {
                }
                """)],
            assemblyName: "Claimwick.Spending",
            documentationFile: false);

    /// <summary>LS2069 accepts a seed type compiled into a build that defines DEBUG.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2069 accepts a seed type compiled into a build that defines DEBUG")]
    public Task AcceptsASeedTypeWithDebug() =>
        Verify.AnalyzerAsync<DevelopmentSeedGuardAnalyzer>(
            [(SeedPath, """
                namespace Claimwick.Spending.Infrastructure.Seeds;

                /// <summary>Seeds one library borrower for local runs. <seeds>person/ava</seeds></summary>
                internal sealed class ExpenseSeed
                {
                }
                """)],
            assemblyName: "Claimwick.Spending",
            preprocessorSymbols: ["DEBUG"]);

    /// <summary>LS2069 accepts a seed type wrapped in a DEBUG guard in a build without DEBUG, where the compiler strips it.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2069 accepts a seed type wrapped in a DEBUG guard in a build without DEBUG")]
    public Task AcceptsADebugGuardedSeedType() =>
        Verify.AnalyzerAsync<DevelopmentSeedGuardAnalyzer>(
            [(SeedPath, """
                namespace Claimwick.Spending.Infrastructure.Seeds;

                #if DEBUG
                /// <summary>Seeds one library borrower for local runs. <seeds>person/ava</seeds></summary>
                internal sealed class ExpenseSeed
                {
                }
                #endif
                """)],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2069 reports every declaration kind carrying a seeds mark without DEBUG.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2069 reports every declaration kind carrying a seeds mark without DEBUG")]
    public Task ReportsEveryDeclarationKindWithoutDebug() =>
        Verify.AnalyzerAsync<DevelopmentSeedGuardAnalyzer>(
            [(SeedPath, """
                namespace Claimwick.Spending.Infrastructure.Seeds;

                /// <summary>Holds one seeded borrower. <seeds>person/ava</seeds></summary>
                internal sealed record {|LS2069:SeedBorrower|}(string PersonId);

                /// <summary>Stands in for the seeded borrower. <seeds>person/ava</seeds></summary>
                internal interface {|LS2069:ISeedBorrower|}
                {
                }
                """)],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2069 reports a seed type carrying a Seeds attribute without DEBUG.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2069 reports a seed type carrying a Seeds attribute without DEBUG")]
    public Task ReportsASeedTypeWithASeedsAttribute() =>
        Verify.AnalyzerAsync<DevelopmentSeedGuardAnalyzer>(
            [(SeedPath, """
                using System;

                namespace Claimwick.Spending.Infrastructure.Seeds;

                public sealed class SeedsAttribute(string entry) : Attribute
                {
                }

                [Seeds("person/ava")]
                internal sealed class {|LS2069:ExpenseSeed|}
                {
                }
                """)],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2069 accepts a type without a seeds mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2069 accepts a type without a seeds mark")]
    public Task AcceptsATypeWithoutASeedsMark() =>
        Verify.AnalyzerAsync<DevelopmentSeedGuardAnalyzer>(
            [(SeedPath, """
                namespace Claimwick.Spending.Infrastructure.Seeds;

                /// <summary>Loads seeded borrowers through the identity provider.</summary>
                internal sealed class BorrowerLoader
                {
                }
                """)],
            assemblyName: "Claimwick.Spending");
}
