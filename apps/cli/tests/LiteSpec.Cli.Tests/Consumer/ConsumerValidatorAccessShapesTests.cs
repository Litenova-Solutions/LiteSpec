using static LiteSpec.Cli.Tests.Consumer.ConsumerValidatorTests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Consumer validator cases for the allowed shapes of a use case access block.</summary>
public sealed class ConsumerValidatorAccessShapesTests
{
    /// <summary>Use case access carrying a duration window, a self scope with its identity, and a cited precondition.</summary>
    /// <proves>litespec/core/access#limit-the-age-of-a-sign-in</proves>
    [Fact(DisplayName = "access carrying a window, a self scope, and a precondition")]
    public void AccessCarryingWindowScopeAndPrecondition()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            AccessUseCasePath,
            UseCaseWith(
                """"access":{"grant":"permission/cancel-order","tenant":"own","recentSignInWindow":"PT15M","scope":"self","identityInput":"customer","preconditions":["rule/order-claim.cancel-before-shipment-only"]}"""",
                """"inputs":[{"name":"orderId","meaning":"The order the customer cancels.","type":"id","identifies":"aggregate/orders.order-claim","required":true,"origin":"caller","classification":"internal"},{"name":"customer","meaning":"The customer canceling the order.","type":"id","identifies":"actor/customer","required":false,"origin":"verified-claim","verifiedBy":"entry-point/web","classification":"personal"}]""""));
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Access carrying an identity input without its self scope.</summary>
    /// <proves>litespec/core/access#name-the-caller-identity-of-a-self-scope</proves>
    [Fact(DisplayName = "access carrying an identity without its self scope")]
    public void AccessCarryingIdentityWithoutScope()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            AccessUseCasePath,
            UseCaseWith(""""access":{"grant":"permission/cancel-order","tenant":"own","identityInput":"customer"}""""));
        AssertProblem(RunConsumer(folder.Path), "missing required property 'scope'");
    }

    /// <summary>Access carrying a window that is neither a duration nor a setting.</summary>
    /// <proves>litespec/core/access#limit-the-age-of-a-sign-in</proves>
    [Fact(DisplayName = "access carrying a window outside durations and settings")]
    public void AccessCarryingWindowOutsideDurationsAndSettings()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            AccessUseCasePath,
            UseCaseWith(""""access":{"grant":"permission/cancel-order","tenant":"own","recentSignInWindow":"fifteen minutes"}""""));
        AssertProblem(RunConsumer(folder.Path), "access/recentSignInWindow");
    }
}
