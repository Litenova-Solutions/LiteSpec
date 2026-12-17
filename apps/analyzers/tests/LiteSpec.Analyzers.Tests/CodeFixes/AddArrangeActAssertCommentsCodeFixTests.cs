using LiteSpec.Analyzers.CodeFixes;
using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.CodeFixes;

/// <summary>Tests the phase comment fix: the added comments, the reordering, and the Fix All policy.</summary>
public sealed class AddArrangeActAssertCommentsCodeFixTests
{
    /// <summary>Add missing phase comments adds all three comments to a test that marks none.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "Add missing phase comments adds all three comments to a test that marks none")]
    public Task AddsAllThreeCommentsToATestThatMarksNone() =>
        Verify.CodeFixAsync<TestArrangeActAssertCommentAnalyzer, AddArrangeActAssertCommentsCodeFixProvider>(
            """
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
            """,
            """
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    // Arrange
                    // Act
                    var placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                    // Assert
                }
            }
            """,
            "Add missing phase comments",
            [], "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/OrderTests.cs");

    /// <summary>Add missing phase comments adds the Act comment before the Assert comment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "Add missing phase comments adds the Act comment before the Assert comment")]
    public Task AddsTheActCommentBeforeTheAssertComment() =>
        Verify.CodeFixAsync<TestArrangeActAssertCommentAnalyzer, AddArrangeActAssertCommentsCodeFixProvider>(
            """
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

                    // Assert
                    placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """,
            """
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
                    // Assert
                    placed = true;
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """,
            "Add missing phase comments",
            [], "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/OrderTests.cs");

    /// <summary>Add missing phase comments adds the Assert comment before the closing brace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "Add missing phase comments adds the Assert comment before the closing brace")]
    public Task AddsTheAssertCommentBeforeTheClosingBrace() =>
        Verify.CodeFixAsync<TestArrangeActAssertCommentAnalyzer, AddArrangeActAssertCommentsCodeFixProvider>(
            """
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
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """,
            """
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
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                    // Assert
                }
            }
            """,
            "Add missing phase comments",
            [], "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/OrderTests.cs");

    /// <summary>Add missing phase comments adds the Arrange comment before the first statement.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "Add missing phase comments adds the Arrange comment before the first statement")]
    public Task AddsTheArrangeCommentBeforeTheFirstStatement() =>
        Verify.CodeFixAsync<TestArrangeActAssertCommentAnalyzer, AddArrangeActAssertCommentsCodeFixProvider>(
            """
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    // Act
                    var placed = true;

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """,
            """
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    // Arrange
                    // Act
                    var placed = true;

                    // Assert
                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """,
            "Add missing phase comments",
            [], "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/OrderTests.cs");

    /// <summary>Put phase comments in order rewrites out-of-order comments in phase order.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "Put phase comments in order rewrites out-of-order comments in phase order")]
    public Task PutsOutOfOrderPhaseCommentsInOrder() =>
        Verify.CodeFixAsync<TestArrangeActAssertCommentAnalyzer, AddArrangeActAssertCommentsCodeFixProvider>(
            """
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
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
            """,
            """
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    // Arrange
                    // Act
                    // Assert
                    var placed = true;

                    placed = true;

                    if (!placed)
                    {
                        throw new InvalidOperationException("The order was not placed.");
                    }
                }
            }
            """,
            "Put phase comments in order",
            [], "Shop.Acceptance.Tests", path: "Shop.Acceptance.Tests/OrderTests.cs");

    /// <summary>Fix All adds the missing phase comments in two tests.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "Fix All adds the missing phase comments in two tests")]
    public Task FixAllAddsTheMissingPhaseCommentsInTwoTests() =>
        Verify.CodeFixAllAsync<TestArrangeActAssertCommentAnalyzer, AddArrangeActAssertCommentsCodeFixProvider>(
            [
                ("Shop.Acceptance.Tests/OrderTests.cs", """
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
                    """),
                ("Shop.Acceptance.Tests/RefundTests.cs", """
                    using System;

                    namespace Shop.Orders.Tests;

                    public sealed class FactAttribute : Attribute;

                    public sealed class RefundTests
                    {
                        [Fact]
                        public void RefundWhenPlacedMarksRefunded()
                        {
                            var refunded = true;
                            if (!refunded)
                            {
                                throw new InvalidOperationException("The order was not refunded.");
                            }
                        }
                    }
                    """),
            ],
            [
                ("Shop.Acceptance.Tests/OrderTests.cs", """
                    using System;

                    namespace Shop.Orders.Tests;

                    public sealed class FactAttribute : Attribute;

                    public sealed class OrderTests
                    {
                        [Fact]
                        public void PlaceWhenDraftMarksPlaced()
                        {
                            // Arrange
                            // Act
                            var placed = true;
                            if (!placed)
                            {
                                throw new InvalidOperationException("The order was not placed.");
                            }
                            // Assert
                        }
                    }
                    """),
                ("Shop.Acceptance.Tests/RefundTests.cs", """
                    using System;

                    namespace Shop.Orders.Tests;

                    public sealed class FactAttribute : Attribute;

                    public sealed class RefundTests
                    {
                        [Fact]
                        public void RefundWhenPlacedMarksRefunded()
                        {
                            // Arrange
                            // Act
                            var refunded = true;
                            if (!refunded)
                            {
                                throw new InvalidOperationException("The order was not refunded.");
                            }
                            // Assert
                        }
                    }
                    """),
            ],
            [],
            "AddArrangeActAssertComments",
            "Shop.Acceptance.Tests");

    /// <summary>A test with the three phase comments in order reports nothing, so no fix is offered.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "A test with the three phase comments in order reports nothing")]
    public Task IgnoresATestWithCommentsInOrder() =>
        Verify.AnalyzerAsync<TestArrangeActAssertCommentAnalyzer>(
            """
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

    /// <summary>Add phase comments offers Fix All.</summary>
    /// <proves>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</proves>
    [Fact(DisplayName = "Add phase comments offers Fix All")]
    public void OffersFixAll()
    {
        Assert.NotNull(new AddArrangeActAssertCommentsCodeFixProvider().GetFixAllProvider());
    }
}
