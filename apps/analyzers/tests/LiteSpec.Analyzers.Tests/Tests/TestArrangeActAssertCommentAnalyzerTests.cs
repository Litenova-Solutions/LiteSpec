using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4010, Arrange, Act, and Assert phase comments in every test.</summary>
public sealed class TestArrangeActAssertCommentAnalyzerTests
{
    /// <summary>LS4010 accepts a plain Fact test with the three phase comments in order.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a plain Fact test with phase comments in order")]
    public Task AcceptsAPlainFactTestWithPhaseCommentsInOrder() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    // Arrange
                    var placed = false;

                    // Act
                    placed = true;

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 accepts a Theory test with the three phase comments in order.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a Theory test with phase comments in order")]
    public Task AcceptsATheoryTestWithPhaseCommentsInOrder() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class TheoryAttribute : Attribute;

            public sealed class OrderTests
            {
                [Theory]
                public void PlaceWithAmount(int amount)
                {
                    // Arrange
                    var placed = false;

                    // Act
                    placed = amount > 0;

                    // Assert
                    if (amount > 0 && !placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 accepts phase comments followed by a colon.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts phase comments followed by a colon")]
    public Task AcceptsPhaseCommentsFollowedByAColon() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    // Arrange:
                    var placed = false;

                    // Act:
                    placed = true;

                    // Assert:
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 accepts a ScenarioRunner test with phase comments before the Given, When, and Then calls in order.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a ScenarioRunner test with phase comments in order")]
    public Task AcceptsAScenarioRunnerTestWithPhaseCommentsInOrder() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class World
            {
            }

            public sealed class GivenScope
            {
                public void SeedDraftOrder() { }
            }

            public sealed class WhenScope
            {
                public void PlaceOrder() { }
            }

            public sealed class ThenScope
            {
                public void AssertPlaced() { }
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope, Task> then) => Task.CompletedTask;
            }

            public static class ScenarioRunner
            {
                public static Task RunAsync<TWorld>(TWorld world, Func<ScenarioContext<TWorld>, Task> run) =>
                    run(new ScenarioContext<TWorld>());
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlacedAsync()
                {
                    await ScenarioRunner.RunAsync(new World(), async context =>
                    {
                        // Arrange
                        await context.Given(given =>
                        {
                            given.SeedDraftOrder();
                            return Task.CompletedTask;
                        });

                        // Act
                        await context.When(when =>
                        {
                            when.PlaceOrder();
                            return Task.CompletedTask;
                        });

                        // Assert
                        await context.Then(then =>
                        {
                            then.AssertPlaced();
                            return Task.CompletedTask;
                        });
                    });
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 accepts a Scenario method without phase comments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a Scenario method without phase comments")]
    public Task AcceptsAScenarioMethodWithoutPhaseComments() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ScenarioAttribute : Attribute;

            public sealed class OrderScenarios
            {
                [Scenario]
                public void PlacingADraftOrderSucceeds()
                {
                    var placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }

                [Fact]
                [Scenario]
                public void PlacingADraftOrderRecordsTheFact()
                {
                    var placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 accepts a Fact test in a generated file without phase comments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a Fact test in a generated file without phase comments")]
    public Task AcceptsAFactTestInAGeneratedFileWithoutPhaseComments() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/OrderTests.generated.cs");

    /// <summary>LS4010 accepts a Fact test whose helper method carries no phase comments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a Fact test whose helper method carries no phase comments")]
    public Task AcceptsAFactTestWithAHelperMethodWithoutPhaseComments() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    // Arrange
                    var placed = false;

                    // Act
                    placed = MarkPlaced();

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }

                private static bool MarkPlaced() => true;
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 ignores a Fact method outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 ignores a Fact method outside test projects")]
    public Task IgnoresAFactMethodOutsideTestProjects() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Orders", path: "Shop.Orders/Domain/Source.cs");

    /// <summary>LS4010 accepts a Fact test that carries a GeneratedCode attribute without phase comments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a Fact test with a GeneratedCode attribute without phase comments")]
    public Task AcceptsAFactTestWithAGeneratedCodeAttributeWithoutPhaseComments() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class GeneratedCodeAttribute : Attribute
            {
                public GeneratedCodeAttribute(string tool, string version)
                {
                }
            }

            public sealed class OrderTests
            {
                [Fact]
                [GeneratedCode("Stub", "1.0")]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 accepts a Fact test in a file with an auto-generated header without phase comments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a Fact test in a file with an auto-generated header without phase comments")]
    public Task AcceptsAFactTestInAFileWithAnAutoGeneratedHeaderWithoutPhaseComments() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            // <auto-generated/>
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test with no phase comments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test with no phase comments")]
    public Task ReportsAFactTestWithNoPhaseComments() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    var placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test that misses the Act phase comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test that misses the Act phase comment")]
    public Task ReportsAFactTestThatMissesTheActPhaseComment() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    // Arrange
                    var placed = false;

                    // Assert
                    placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Theory test that misses the Assert phase comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Theory test that misses the Assert phase comment")]
    public Task ReportsATheoryTestThatMissesTheAssertPhaseComment() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class TheoryAttribute : Attribute;

            public sealed class OrderTests
            {
                [Theory]
                public void {|LS4010:PlaceWithAmount|}(int amount)
                {
                    // Arrange
                    var placed = false;

                    // Act
                    placed = amount > 0;
                    if (amount > 0 && !placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test with the Act phase comment before the Arrange phase comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test with Act before Arrange")]
    public Task ReportsAFactTestWithActBeforeArrange() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    // Act
                    var placed = true;

                    // Arrange
                    placed = true;

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test with the Assert phase comment before the Act phase comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test with Assert before Act")]
    public Task ReportsAFactTestWithAssertBeforeAct() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    // Arrange
                    var placed = false;

                    // Assert
                    if (placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }

                    // Act
                    placed = true;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test with an Actual result comment in place of the Act phase comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test with Actual result instead of Act")]
    public Task ReportsAFactTestWithActualResultInsteadOfAct() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    // Arrange
                    var placed = false;

                    // Actual result
                    placed = true;

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a ScenarioRunner test with the Act phase comment before the Arrange phase comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a ScenarioRunner test with Act before Arrange")]
    public Task ReportsAScenarioRunnerTestWithActBeforeArrange() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class World
            {
            }

            public sealed class GivenScope
            {
                public void SeedDraftOrder() { }
            }

            public sealed class WhenScope
            {
                public void PlaceOrder() { }
            }

            public sealed class ThenScope
            {
                public void AssertPlaced() { }
            }

            public sealed class ScenarioContext<TWorld>
            {
                public Task Given(Func<GivenScope, Task> given) => Task.CompletedTask;

                public Task When(Func<WhenScope, Task> when) => Task.CompletedTask;

                public Task Then(Func<ThenScope, Task> then) => Task.CompletedTask;
            }

            public static class ScenarioRunner
            {
                public static Task RunAsync<TWorld>(TWorld world, Func<ScenarioContext<TWorld>, Task> run) =>
                    run(new ScenarioContext<TWorld>());
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task {|LS4010:PlaceWhenDraftMarksPlacedAsync|}()
                {
                    await ScenarioRunner.RunAsync(new World(), async context =>
                    {
                        // Act
                        await context.When(when =>
                        {
                            when.PlaceOrder();
                            return Task.CompletedTask;
                        });

                        // Arrange
                        await context.Given(given =>
                        {
                            given.SeedDraftOrder();
                            return Task.CompletedTask;
                        });

                        // Assert
                        await context.Then(then =>
                        {
                            then.AssertPlaced();
                            return Task.CompletedTask;
                        });
                    });
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test with a second Act phase comment after the Assert phase comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test with a second Act after Assert")]
    public Task ReportsAFactTestWithASecondActAfterAssert() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    // Arrange
                    var placed = false;

                    // Act
                    placed = true;

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }

                    // Act
                    placed = false;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test whose phase comments sit inside a nested local function.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test with phase comments inside a nested local function")]
    public Task ReportsAFactTestWhosePhaseCommentsAreInsideANestedLocalFunction() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    Place();

                    static void Place()
                    {
                        // Arrange
                        var placed = false;

                        // Act
                        placed = true;

                        // Assert
                        if (!placed)
                        {
                            throw new InvalidOperationException("The order was not placed.");
                        }
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test with no act between the Act and Assert comments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test with no act between the Act and Assert comments")]
    public Task ReportsAFactTestWithNoActBetweenThePhaseComments() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    // Arrange
                    var placed = false;

                    // Act

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 reports a Fact test with no assertion after the Assert comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 reports a Fact test with no assertion after the Assert comment")]
    public Task ReportsAFactTestWithNoAssertionAfterTheAssertComment() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void {|LS4010:PlaceWhenDraftMarksPlaced|}()
                {
                    // Arrange
                    var placed = false;

                    // Act
                    placed = true;

                    // Assert
                    var checkedState = placed;
                    _ = checkedState;
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 accepts a local declaration act statement between the Act and Assert comments.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a local declaration act statement between Act and Assert")]
    public Task AcceptsALocalDeclarationActStatementBetweenActAndAssert() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftReturnsPlaced()
                {
                    // Arrange
                    var draft = true;

                    // Act
                    var placed = draft;

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4010 accepts a declarative RunScenarioAsync test whose when and then lambdas mark its phases.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "LS4010 accepts a declarative RunScenarioAsync test with when and then lambdas")]
    public Task AcceptsADeclarativeRunScenarioAsyncTestWithWhenAndThenLambdas() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class Runner
            {
                public Task RunScenarioAsync(params Func<object?, Task>[] steps) => Task.CompletedTask;
            }

            public sealed class StepDriver
            {
                public Task PlaceOrder() => Task.CompletedTask;
                public Task RequestSucceeds() => Task.CompletedTask;
            }

            public sealed class OrderScenarioTests
            {
                private readonly Runner _runner = new();
                private readonly StepDriver _steps = new();

                [Fact]
                public Task OrderPlacedSucceeds() => _runner.RunScenarioAsync(
                    when => _steps.PlaceOrder(),
                    then => _steps.RequestSucceeds());
            }
            """, assemblyName: "Shop.Acceptance.Tests");
}
