using LiteSpec.Analyzers.CodeFixes;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.CodeFixes;

/// <summary>Tests the missing switch arm fix: the added arms, and the Fix All policy.</summary>
public sealed class AddMissingSwitchArmCodeFixTests
{
    /// <summary>Add missing switch arm adds the one sealed case left to the discard arm.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact(DisplayName = "Add missing switch arm adds the one sealed case left to the discard arm")]
    public Task AddsTheOneSealedCaseLeftToTheDiscardArm() =>
        Verify.CodeFixAsync<ExhaustiveSwitchAnalyzer, AddMissingSwitchArmCodeFixProvider>(
            """
            namespace Shop.Orders;

            public abstract record OrderState;

            public sealed record OrderDraftState : OrderState;

            public sealed record OrderPlacedState : OrderState;

            public sealed record OrderCancelledState : OrderState;

            public sealed class OrderRouter
            {
                public string Describe(OrderState state) => state switch
                {
                    OrderDraftState draft => "draft",
                    OrderPlacedState placed => "placed",
                    _ => "other",
                };
            }
            """,
            """
            namespace Shop.Orders;

            public abstract record OrderState;

            public sealed record OrderDraftState : OrderState;

            public sealed record OrderPlacedState : OrderState;

            public sealed record OrderCancelledState : OrderState;

            public sealed class OrderRouter
            {
                public string Describe(OrderState state) => state switch
                {
                    OrderDraftState draft => "draft",
                    OrderPlacedState placed => "placed",
                    global::Shop.Orders.OrderCancelledState => throw new global::System.InvalidOperationException("Case 'OrderCancelledState' is not handled."),
                    _ => "other",
                };
            }
            """,
            "Add missing switch arm",
            [], "Shop.Spending", path: "Shop.Spending/Domain/Source.cs");

    /// <summary>Add missing switch arms adds every sealed case left to the discard arm.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact(DisplayName = "Add missing switch arms adds every sealed case left to the discard arm")]
    public Task AddsEverySealedCaseLeftToTheDiscardArm() =>
        Verify.CodeFixAsync<ExhaustiveSwitchAnalyzer, AddMissingSwitchArmCodeFixProvider>(
            """
            namespace Shop.Orders;

            public abstract record OrderState;

            public sealed record OrderDraftState : OrderState;

            public sealed record OrderPlacedState : OrderState;

            public sealed record OrderCancelledState : OrderState;

            public sealed class OrderRouter
            {
                public string Describe(OrderState state) => state switch
                {
                    OrderDraftState draft => "draft",
                    _ => "other",
                };
            }
            """,
            """
            namespace Shop.Orders;

            public abstract record OrderState;

            public sealed record OrderDraftState : OrderState;

            public sealed record OrderPlacedState : OrderState;

            public sealed record OrderCancelledState : OrderState;

            public sealed class OrderRouter
            {
                public string Describe(OrderState state) => state switch
                {
                    OrderDraftState draft => "draft",
                    global::Shop.Orders.OrderCancelledState => throw new global::System.InvalidOperationException("Case 'OrderCancelledState' is not handled."),
                    global::Shop.Orders.OrderPlacedState => throw new global::System.InvalidOperationException("Case 'OrderPlacedState' is not handled."),
                    _ => "other",
                };
            }
            """,
            "Add 2 missing switch arms",
            [], "Shop.Spending", path: "Shop.Spending/Domain/Source.cs");

    /// <summary>Add missing switch arm adds a section for the case left to the default label.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact(DisplayName = "Add missing switch arm adds a section for the case left to the default label")]
    public Task AddsASectionForTheCaseLeftToTheDefaultLabel() =>
        Verify.CodeFixAsync<ExhaustiveSwitchAnalyzer, AddMissingSwitchArmCodeFixProvider>(
            """
            namespace Shop.Orders;

            public abstract record OrderState;

            public sealed record OrderDraftState : OrderState;

            public sealed record OrderPlacedState : OrderState;

            public sealed record OrderCancelledState : OrderState;

            public sealed class OrderRouter
            {
                public string Describe(OrderState state)
                {
                    switch (state)
                    {
                        case OrderDraftState draft:
                            return "draft";
                        case OrderPlacedState placed:
                            return "placed";
                        default:
                            return "other";
                    }

                    return "other";
                }
            }
            """,
            """
            namespace Shop.Orders;

            public abstract record OrderState;

            public sealed record OrderDraftState : OrderState;

            public sealed record OrderPlacedState : OrderState;

            public sealed record OrderCancelledState : OrderState;

            public sealed class OrderRouter
            {
                public string Describe(OrderState state)
                {
                    switch (state)
                    {
                        case OrderDraftState draft:
                            return "draft";
                        case OrderPlacedState placed:
                            return "placed";
                        case global::Shop.Orders.OrderCancelledState:
                            throw new global::System.InvalidOperationException("Case 'OrderCancelledState' is not handled.");
                        default:
                            return "other";
                    }

                    return "other";
                }
            }
            """,
            "Add missing switch arm",
            [], "Shop.Spending", path: "Shop.Spending/Domain/Source.cs");

    /// <summary>Add missing switch arm adds the nested case left to the discard arm.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "Add missing switch arm adds the nested case left to the discard arm")]
    public Task AddsTheNestedCaseLeftToTheDiscardArm() =>
        Verify.CodeFixAsync<ExhaustiveSwitchAnalyzer, AddMissingSwitchArmCodeFixProvider>(
            """
            namespace Shop.Orders;

            public abstract record EntryKind
            {
                public sealed record Asset : EntryKind;

                public sealed record Closing : EntryKind;

                public sealed record Cost : EntryKind;
            }

            public sealed class EntryRouter
            {
                public string Describe(EntryKind kind) => kind switch
                {
                    EntryKind.Asset => "asset",
                    EntryKind.Closing => "closing",
                    _ => throw new System.InvalidOperationException(),
                };
            }
            """,
            """
            namespace Shop.Orders;

            public abstract record EntryKind
            {
                public sealed record Asset : EntryKind;

                public sealed record Closing : EntryKind;

                public sealed record Cost : EntryKind;
            }

            public sealed class EntryRouter
            {
                public string Describe(EntryKind kind) => kind switch
                {
                    EntryKind.Asset => "asset",
                    EntryKind.Closing => "closing",
                    global::Shop.Orders.EntryKind.Cost => throw new global::System.InvalidOperationException("Case 'Cost' is not handled."),
                    _ => throw new System.InvalidOperationException(),
                };
            }
            """,
            "Add missing switch arm",
            [], "Shop.Spending", path: "Shop.Spending/Domain/Source.cs");

    /// <summary>Fix All adds the missing arms in two switches.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact(DisplayName = "Fix All adds the missing arms in two switches")]
    public Task FixAllAddsTheMissingArmsInTwoSwitches() =>
        Verify.CodeFixAllAsync<ExhaustiveSwitchAnalyzer, AddMissingSwitchArmCodeFixProvider>(
            [
                ("Shop.Spending/Domain/OrderRouter.cs", """
                    namespace Shop.Orders;

                    public abstract record OrderState;

                    public sealed record OrderDraftState : OrderState;

                    public sealed record OrderPlacedState : OrderState;

                    public sealed class OrderRouter
                    {
                        public string Describe(OrderState state) => state switch
                        {
                            OrderDraftState draft => "draft",
                            _ => "other",
                        };
                    }
                    """),
                ("Shop.Spending/Domain/RefundRouter.cs", """
                    namespace Shop.Orders;

                    public abstract record RefundOutcome;

                    public sealed record RefundPendingOutcome : RefundOutcome;

                    public sealed record RefundFailedOutcome : RefundOutcome;

                    public sealed class RefundRouter
                    {
                        public string Describe(RefundOutcome outcome) => outcome switch
                        {
                            RefundPendingOutcome pending => "pending",
                            _ => "other",
                        };
                    }
                    """),
            ],
            [
                ("Shop.Spending/Domain/OrderRouter.cs", """
                    namespace Shop.Orders;

                    public abstract record OrderState;

                    public sealed record OrderDraftState : OrderState;

                    public sealed record OrderPlacedState : OrderState;

                    public sealed class OrderRouter
                    {
                        public string Describe(OrderState state) => state switch
                        {
                            OrderDraftState draft => "draft",
                            global::Shop.Orders.OrderPlacedState => throw new global::System.InvalidOperationException("Case 'OrderPlacedState' is not handled."),
                            _ => "other",
                        };
                    }
                    """),
                ("Shop.Spending/Domain/RefundRouter.cs", """
                    namespace Shop.Orders;

                    public abstract record RefundOutcome;

                    public sealed record RefundPendingOutcome : RefundOutcome;

                    public sealed record RefundFailedOutcome : RefundOutcome;

                    public sealed class RefundRouter
                    {
                        public string Describe(RefundOutcome outcome) => outcome switch
                        {
                            RefundPendingOutcome pending => "pending",
                            global::Shop.Orders.RefundFailedOutcome => throw new global::System.InvalidOperationException("Case 'RefundFailedOutcome' is not handled."),
                            _ => "other",
                        };
                    }
                    """),
            ],
            [],
            "AddMissingSwitchArm",
            "Shop.Spending");

    /// <summary>A switch that handles every sealed case reports nothing, so no fix is offered.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact(DisplayName = "A switch that handles every sealed case reports nothing")]
    public Task IgnoresACompleteSwitch() =>
        Verify.AnalyzerAsync<ExhaustiveSwitchAnalyzer>(
            """
            namespace Shop.Orders;

            public abstract record OrderState;

            public sealed record OrderDraftState : OrderState;

            public sealed record OrderPlacedState : OrderState;

            public sealed class OrderRouter
            {
                public string Describe(OrderState state) => state switch
                {
                    OrderDraftState draft => "draft",
                    OrderPlacedState placed => "placed",
                    _ => "other",
                };
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>Add missing switch arm offers Fix All.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact(DisplayName = "Add missing switch arm offers Fix All")]
    public void OffersFixAll()
    {
        Assert.NotNull(new AddMissingSwitchArmCodeFixProvider().GetFixAllProvider());
    }
}
