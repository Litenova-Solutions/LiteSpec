using LiteSpec.Analyzers.Rules.Tests;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Tests;

/// <summary>Tests for LS4006, polling and sleep waits in tests.</summary>
public sealed class TestPollingWaitAnalyzerTests
{
    /// <summary>LS4006 reports a test that waits with Task.Delay.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a test that waits with Task.Delay")]
    public Task ReportsATestThatWaitsWithTaskDelay() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    await Task.{|LS4006:Delay|}(50);
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 reports a test that waits with Thread.Sleep.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a test that waits with Thread.Sleep")]
    public Task ReportsATestThatWaitsWithThreadSleep() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    Thread.{|LS4006:Sleep|}(50);
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 reports a test that waits with Thread.SpinWait.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a test that waits with Thread.SpinWait")]
    public Task ReportsATestThatWaitsWithThreadSpinWait() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    Thread.{|LS4006:SpinWait|}(10);
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 reports a test that waits with a SpinWait.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a test that waits with a SpinWait")]
    public Task ReportsATestThatWaitsWithASpinWait() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var spinWait = new SpinWait();
                    spinWait.{|LS4006:SpinOnce|}();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 reports a test that waits with EventuallyAsync.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a test that waits with EventuallyAsync")]
    public Task ReportsATestThatWaitsWithEventuallyAsync() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public static class Poller
            {
                public static Task EventuallyAsync(Func<bool> condition) => Task.CompletedTask;
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    await Poller.{|LS4006:EventuallyAsync|}(() => true);
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 reports a test that waits with a PollAsync method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a test that waits with a PollAsync method")]
    public Task ReportsATestThatWaitsWithAPollAsyncMethod() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderPoller
            {
                public Task PollForConditionAsync() => Task.CompletedTask;
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var poller = new OrderPoller();
                    await poller.{|LS4006:PollForConditionAsync|}();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 reports a helper in a test file that waits with Thread.Sleep.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a helper in a test file that waits with Thread.Sleep")]
    public Task ReportsAHelperInATestFileThatWaitsWithThreadSleep() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    WaitForOrderToSettle();
                }

                private static void WaitForOrderToSettle()
                {
                    Thread.{|LS4006:Sleep|}(50);
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 accepts a test that drains the outbox deterministically.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 accepts a test that drains the outbox deterministically")]
    public Task AcceptsATestThatDrainsTheOutboxDeterministically() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OutboxHarness
            {
                public Task DrainToSettledAsync() => Task.CompletedTask;
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var harness = new OutboxHarness();
                    await harness.DrainToSettledAsync();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 accepts a Delay method on a type other than Task.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 accepts a Delay method on a type other than Task")]
    public Task AcceptsADelayMethodOnATypeOtherThanTask() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderSleeper
            {
                public Task Delay() => Task.CompletedTask;
            }

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var sleeper = new OrderSleeper();
                    await sleeper.Delay();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 accepts a PollOnce method that does not end in Async.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 accepts a PollOnce method that does not end in Async")]
    public Task AcceptsAPollOnceMethodThatDoesNotEndInAsync() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderPoller
            {
                public bool PollOnce() => true;
            }

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var poller = new OrderPoller();
                    poller.PollOnce();
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 ignores a sleep wait outside test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 ignores a sleep wait outside test projects")]
    public Task IgnoresASleepWaitOutsideTestProjects() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    await Task.Delay(50);
                }
            }
            """, assemblyName: "Shop.Orders", path: "Shop.Orders/Domain/Source.cs");

    /// <summary>LS4006 reports a WhenAny timeout loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a WhenAny timeout loop")]
    public Task ReportsAWhenAnyTimeoutLoop() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var placed = false;
                    while (!placed)
                    {
                        var done = await Task.{|LS4006:WhenAny|}(RefreshAsync(), Task.{|LS4006:Delay|}(10));
                        placed = done.IsCompletedSuccessfully;
                    }
                }

                private static Task RefreshAsync() => Task.CompletedTask;
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 reports a SpinWait busy loop.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 reports a SpinWait busy loop")]
    public Task ReportsASpinWaitBusyLoop() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public void PlaceWhenDraftMarksPlaced()
                {
                    var placed = false;
                    var spinWait = new SpinWait();
                    while (!placed)
                    {
                        spinWait.{|LS4006:SpinOnce|}();
                        placed = true;
                    }
                }
            }
            """, assemblyName: "Shop.Acceptance.Tests");

    /// <summary>LS4006 accepts a WhenAny race outside a loop with no delay.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact(DisplayName = "LS4006 accepts a WhenAny race outside a loop with no delay")]
    public Task AcceptsAWhenAnyRaceOutsideALoop() =>
        Verify.AnalyzerAsync<TestPollingWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Shop.Orders.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class OrderTests
            {
                [Fact]
                public async Task PlaceWhenDraftMarksPlaced()
                {
                    var first = RefreshAsync("first");
                    var second = RefreshAsync("second");
                    var done = await Task.WhenAny(first, second);
                    _ = done;
                }

                private static Task RefreshAsync(string name) => Task.CompletedTask;
            }
            """, assemblyName: "Shop.Acceptance.Tests");
}
