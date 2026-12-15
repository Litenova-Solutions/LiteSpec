using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1025, the closed-set Code and FromCode contract.</summary>
public sealed class ClosedSetContractAnalyzerTests
{
    /// <summary>LS1025 accepts an abstract closed-set record with a Code property and a FromCode factory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS1025 accepts a closed-set record with Code and FromCode")]
    public Task AcceptsAClosedSetWithCodeAndFromCode() =>
        Verify.AnalyzerAsync<ClosedSetContractAnalyzer>("""
            namespace Claimwick.Spending;

            public abstract record RefundOutcome
            {
                public abstract string Code { get; }

                public static RefundOutcome FromCode(string code) => code switch
                {
                    "pending" => new RefundPendingOutcome(),
                    "succeeded" => new RefundSucceededOutcome(),
                    _ => throw new System.ArgumentException("Unknown refund outcome.", nameof(code)),
                };
            }

            public sealed record RefundPendingOutcome : RefundOutcome
            {
                public override string Code => "pending";
            }

            public sealed record RefundSucceededOutcome : RefundOutcome
            {
                public override string Code => "succeeded";
            }
            """, path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS1025 accepts an abstract closed-set record with a Code property and a TryFromCode factory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS1025 accepts a closed-set record with Code and TryFromCode")]
    public Task AcceptsAClosedSetWithCodeAndTryFromCode() =>
        Verify.AnalyzerAsync<ClosedSetContractAnalyzer>("""
            namespace Claimwick.Spending;

            public abstract record RefundOutcome
            {
                public abstract string Code { get; }

                public static bool TryFromCode(string code, out RefundOutcome result)
                {
                    switch (code)
                    {
                        case "pending":
                            result = new RefundPendingOutcome();
                            return true;
                        case "succeeded":
                            result = new RefundSucceededOutcome();
                            return true;
                        default:
                            result = null!;
                            return false;
                    }
                }
            }

            public sealed record RefundPendingOutcome : RefundOutcome
            {
                public override string Code => "pending";
            }

            public sealed record RefundSucceededOutcome : RefundOutcome
            {
                public override string Code => "succeeded";
            }
            """, path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS1025 reports an abstract closed-set record with sealed cases and no Code property or factory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS1025 reports a closed-set record without Code or FromCode")]
    public Task ReportsAClosedSetWithoutCodeOrFactory() =>
        Verify.AnalyzerAsync<ClosedSetContractAnalyzer>("""
            namespace Claimwick.Spending;

            public abstract record {|LS1025:RefundOutcome|};

            public sealed record RefundPendingOutcome : RefundOutcome;

            public sealed record RefundSucceededOutcome : RefundOutcome;
            """, path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS1025 reports an abstract closed-set record with a Code property and no factory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS1025 reports a closed-set record with Code and no factory")]
    public Task ReportsAClosedSetWithCodeAndNoFactory() =>
        Verify.AnalyzerAsync<ClosedSetContractAnalyzer>("""
            namespace Claimwick.Spending;

            public abstract record {|LS1025:RefundOutcome|}
            {
                public abstract string Code { get; }
            }

            public sealed record RefundPendingOutcome : RefundOutcome
            {
                public override string Code => "pending";
            }

            public sealed record RefundSucceededOutcome : RefundOutcome
            {
                public override string Code => "succeeded";
            }
            """, path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS1025 reports an abstract closed-set record with a FromCode factory and no Code property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS1025 reports a closed-set record with FromCode and no Code")]
    public Task ReportsAClosedSetWithAFactoryAndNoCode() =>
        Verify.AnalyzerAsync<ClosedSetContractAnalyzer>("""
            namespace Claimwick.Spending;

            public abstract record {|LS1025:RefundOutcome|}
            {
                public static RefundOutcome FromCode(string code) => code switch
                {
                    "pending" => new RefundPendingOutcome(),
                    _ => throw new System.ArgumentException("Unknown refund outcome.", nameof(code)),
                };
            }

            public sealed record RefundPendingOutcome : RefundOutcome;

            public sealed record RefundSucceededOutcome : RefundOutcome;
            """, path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS1025 ignores an abstract record with no sealed case.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS1025 ignores an abstract record with no sealed case")]
    public Task IgnoresAnAbstractRecordWithNoSealedCase() =>
        Verify.AnalyzerAsync<ClosedSetContractAnalyzer>("""
            namespace Claimwick.Spending;

            public abstract record RefundOutcome;

            public record RefundPendingOutcome : RefundOutcome;
            """, path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS1025 ignores a sealed case record.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS1025 ignores a sealed case record")]
    public Task IgnoresASealedCaseRecord() =>
        Verify.AnalyzerAsync<ClosedSetContractAnalyzer>("""
            namespace Claimwick.Spending;

            public abstract record RefundOutcome
            {
                public abstract string Code { get; }

                public static RefundOutcome FromCode(string code) => code switch
                {
                    "pending" => new RefundPendingOutcome(),
                    _ => throw new System.ArgumentException("Unknown refund outcome.", nameof(code)),
                };
            }

            public sealed record RefundPendingOutcome : RefundOutcome
            {
                public override string Code => "pending";
            }
            """, path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS1025 stays quiet outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact(DisplayName = "LS1025 stays quiet outside Domain")]
    public Task StaysQuietOutsideDomain() =>
        Verify.AnalyzerAsync<ClosedSetContractAnalyzer>("""
            namespace Claimwick.Spending;

            public abstract record RefundOutcome;

            public sealed record RefundPendingOutcome : RefundOutcome;
            """, path: "Claimwick.Spending/Application/Source.cs");
}
