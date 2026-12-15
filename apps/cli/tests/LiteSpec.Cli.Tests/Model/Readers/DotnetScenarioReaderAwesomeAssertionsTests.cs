using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet.Scenarios;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Readers;

/// <summary>Proves the scenario reader recognizes AwesomeAssertions assertions and their refusal codes.</summary>
public sealed class DotnetScenarioReaderAwesomeAssertionsTests
{
    /// <summary>Test Should Be Records A Refusal Code.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestShouldBeRecordsARefusalCode()
    {
        using var temp = TestCli.Temp("reader-awesome-should-be");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenPlacedIsRefused()
                {
                    var result = new OrderResult();
                    result.Code.Should().Be(OrderRefusalCodes.AlreadyPlaced);
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.True(scenario.HasNonTrivialAssertion);
        Assert.True(scenario.HasNonStatusAssertion);
        Assert.Contains("OrderRefusalCodes.AlreadyPlaced", scenario.AssertedCodes);
        Assert.DoesNotContain("OrderRefusalCodes.AlreadyPlaced", scenario.NegatedCodes);
    }

    /// <summary>Test Be Equivalent To Records A Refusal Code.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestBeEquivalentToRecordsARefusalCode()
    {
        using var temp = TestCli.Temp("reader-awesome-be-equivalent");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenPlacedIsRefused()
                {
                    var codes = new[] { "placed" };
                    codes.Should().BeEquivalentTo(new[] { OrderRefusalCodes.AlreadyPlaced });
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.True(scenario.HasNonTrivialAssertion);
        Assert.Contains("OrderRefusalCodes.AlreadyPlaced", scenario.AssertedCodes);
    }

    /// <summary>Test Contain Single Is A Concrete Assertion.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestContainSingleIsAConcreteAssertion()
    {
        using var temp = TestCli.Temp("reader-awesome-contain-single");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenDraftMarksPlaced()
                {
                    var codes = new[] { "placed" };
                    codes.Should().ContainSingle();
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.True(scenario.HasNonTrivialAssertion);
        Assert.True(scenario.HasNonStatusAssertion);
    }

    /// <summary>Test Throw Async Where Records A Refusal Code.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestThrowAsyncWhereRecordsARefusalCode()
    {
        using var temp = TestCli.Temp("reader-awesome-throw-async-where");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using System;
            using System.Threading.Tasks;
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public async Task PlacingWhenPlacedIsRefused()
                {
                    Func<Task> act = () => Task.CompletedTask;
                    await act.Should().ThrowAsync<OrderRefusedException>().Where(exception => exception.Code == OrderRefusalCodes.AlreadyPlaced);
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.True(scenario.HasNonTrivialAssertion);
        Assert.Contains("OrderRefusalCodes.AlreadyPlaced", scenario.AssertedCodes);
        Assert.Contains("OrderRefusedException", scenario.AssertedCodes);
    }

    /// <summary>Test Throw Exactly Which Records A Refusal Code.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestThrowExactlyWhichRecordsARefusalCode()
    {
        using var temp = TestCli.Temp("reader-awesome-throw-exactly");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using System;
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenPlacedIsRefused()
                {
                    Action act = () => { };
                    act.Should().ThrowExactly<OrderRefusedException>().Which.Code.Should().Be(OrderRefusalCodes.AlreadyPlaced);
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.Contains("OrderRefusalCodes.AlreadyPlaced", scenario.AssertedCodes);
        Assert.Contains("OrderRefusedException", scenario.AssertedCodes);
    }

    /// <summary>Test Assertion Scope Keeps Should Assertions Concrete.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestAssertionScopeKeepsShouldAssertionsConcrete()
    {
        using var temp = TestCli.Temp("reader-awesome-assertion-scope");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using AwesomeAssertions;
            using AwesomeAssertions.Execution;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenPlacedIsRefused()
                {
                    using var scope = new AssertionScope();
                    var result = new OrderResult();
                    result.Code.Should().Be(OrderRefusalCodes.AlreadyPlaced);
                    _ = scope;
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.True(scenario.HasNonTrivialAssertion);
        Assert.Contains("OrderRefusalCodes.AlreadyPlaced", scenario.AssertedCodes);
    }

    /// <summary>Test Not Be Refusal Code Stays Negated.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestNotBeRefusalCodeStaysNegated()
    {
        using var temp = TestCli.Temp("reader-awesome-not-be");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenPlacedIsRefused()
                {
                    var exception = new OrderRefusedException();
                    exception.Code.Should().NotBe(OrderRefusalCodes.AlreadyPlaced);
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.DoesNotContain("OrderRefusalCodes.AlreadyPlaced", scenario.AssertedCodes);
        Assert.Contains("OrderRefusalCodes.AlreadyPlaced", scenario.NegatedCodes);
    }

    /// <summary>Test Literal Be True Is Trivial.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestLiteralBeTrueIsTrivial()
    {
        using var temp = TestCli.Temp("reader-awesome-be-true");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenDraftMarksPlaced()
                {
                    true.Should().BeTrue();
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.False(scenario.HasNonTrivialAssertion);
        Assert.False(scenario.HasNonStatusAssertion);
    }

    /// <summary>Test Literal Should Be Is Trivial.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestLiteralShouldBeIsTrivial()
    {
        using var temp = TestCli.Temp("reader-awesome-should-be-trivial");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenDraftMarksPlaced()
                {
                    1.Should().Be(1);
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.False(scenario.HasNonTrivialAssertion);
        Assert.False(scenario.HasNonStatusAssertion);
    }

    /// <summary>Test Status Only Should Be Is Not A Non Status Assertion.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TestStatusOnlyShouldBeIsNotANonStatusAssertion()
    {
        using var temp = TestCli.Temp("reader-awesome-status-only");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "PlaceOrderTests.cs", """
            using AwesomeAssertions;

            namespace Library.Acceptance.Tests;

            public sealed class PlaceOrderTests
            {
                /// <proves>scenario/orders.placing-succeeds</proves>
                [Fact]
                public void PlacingWhenPlacedIsRefused()
                {
                    response.StatusCode.Should().Be(404);
                }
            }
            """);

        var scenario = Assert.Single(Read(temp.Path).Scenarios);

        Assert.True(scenario.HasAssertion);
        Assert.True(scenario.HasNonTrivialAssertion);
        Assert.False(scenario.HasNonStatusAssertion);
        Assert.Contains(404, scenario.Statuses);
    }

    static TestRead Read(string root) => new DotnetScenarioReader().Read(ConsumerConfig.Load(root));

    static void WriteProject(string root) =>
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            """
            {"stacks": ["dotnet"],
              "paths": {"testRoots": ["tests/Acceptance"]},
              "stackConfig": {"dotnet": {
                "modules": "src/App", "webapi": "src/WebApi"}}}
            """);

    static void WriteSource(string root, string file, string text)
    {
        var folder = Path.Combine(root, "tests", "Acceptance");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, file), text);
    }
}
