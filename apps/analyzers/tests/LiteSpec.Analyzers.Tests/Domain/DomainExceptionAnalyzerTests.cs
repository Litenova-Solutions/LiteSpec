using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1005 and LS1006, Domain exceptions.</summary>
public sealed class DomainExceptionAnalyzerTests
{
    /// <summary>LS1005 reports a throw of a non-Domain exception.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 reports a throw of a non-Domain exception")]
    public Task ReportsThrowOfNonDomainException() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public sealed class Order
            {
                public void Place()
                {
                    throw {|LS1005:new InvalidOperationException()|};
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1005 reports a throw expression in a coalescing expression.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 reports a throw expression in a coalescing expression")]
    public Task ReportsThrowExpressionInCoalescing() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public sealed class Order
            {
                public Order(string? name)
                {
                    Name = name ?? throw {|LS1005:new InvalidOperationException("A name is required.")|};
                }

                public string Name { get; }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1005 accepts a throw of a DomainException subclass.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 accepts a throw of a DomainException subclass")]
    public Task AcceptsThrowOfDomainException() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>(
            [
                ("Shop.Spending/Domain/Orders/Order.cs", """
                    using System;

                    namespace Shop.Orders;

                    public abstract class DomainException(string message) : Exception(message);

                    public sealed class Order
                    {
                        public void Place(bool placed)
                        {
                            if (placed)
                            {
                                throw new OrderAlreadyPlacedException();
                            }
                        }
                    }
                    """),
                ("Shop.Spending/Domain/Orders/Exceptions/OrderAlreadyPlacedException.generated.cs", """
                    using System;

                    namespace Shop.Orders;

                    public sealed class OrderAlreadyPlacedException() : DomainException("The order is already placed.");
                    """),
            ]);

    /// <summary>LS1005 accepts argument guards and unreachable throws.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 accepts argument guards and unreachable throws")]
    public Task AcceptsArgumentGuards() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public sealed class Order
            {
                public Order(string name, int quantity)
                {
                    ArgumentNullException.ThrowIfNull(name);
                    if (quantity <= 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(quantity));
                    }

                    Name = name;
                }

                public string Name { get; }

                public int Reject()
                {
                    throw new System.Diagnostics.UnreachableException();
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1005 accepts a rethrow and a thrown caught variable.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 accepts a rethrow and a thrown caught variable")]
    public Task AcceptsRethrowAndCaughtVariable() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public sealed class Order
            {
                public void Place(Action action)
                {
                    try
                    {
                        action();
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        throw exception;
                    }
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1005 and LS1006 ignore breaches outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 and LS1006 ignore breaches outside Domain")]
    public Task IgnoreBreachesOutsideDomain() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message);

            public class OrderRuleException : DomainException
            {
                public OrderRuleException() : base("Broken.") { }
            }

            public sealed class OrderEndpoint
            {
                public void Place()
                {
                    throw new InvalidOperationException();
                }
            }
            """, assemblyName: "Shop.WebApi");

    /// <summary>LS1006 reports an unsealed exception deriving indirectly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 reports an unsealed exception deriving indirectly")]
    public Task ReportsUnsealedIndirectException() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message);

            public abstract class OrderException(string message) : DomainException(message);

            public class {|LS1006:OrderRuleException|} : OrderException
            {
                public OrderRuleException() : base("Broken.") { }
            }
            """, path: "Shop.Spending/Domain/Orders/Exceptions/OrderRuleException.cs");

    /// <summary>LS1006 reports a sealed exception with no Code property below a base that declares one.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 reports a sealed exception with no Code property")]
    public Task ReportsSealedExceptionWithoutCode() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message)
            {
                public virtual string Code => "order-rule";
            }

            public sealed class {|LS1006:OrderRuleDomainException|} : DomainException
            {
                public OrderRuleDomainException() : base("Broken.") { }
            }
            """, path: "Shop.Spending/Domain/Orders/Exceptions/OrderRuleDomainException.cs");

    /// <summary>LS1006 accepts a sealed exception with a Code property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 accepts a sealed exception with a Code property")]
    public Task AcceptsSealedExceptionWithCode() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message)
            {
                public virtual string Code => "order-rule";
            }

            public sealed class OrderRuleDomainException : DomainException
            {
                public OrderRuleDomainException() : base("Broken.") { }

                public override string Code => "order-rule-broken";
            }
            """, path: "Shop.Spending/Domain/Orders/Exceptions/OrderRuleDomainException.generated.cs");

    /// <summary>LS1006 accepts a sealed exception and an abstract intermediate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 accepts a sealed exception and an abstract intermediate")]
    public Task AcceptsSealedExceptionAndAbstractIntermediate() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message);

            public abstract class OrderException(string message) : DomainException(message);

            public sealed class OrderAlreadyPlacedException() : OrderException("The order is already placed.");
            """, path: "Shop.Spending/Domain/Orders/Exceptions/OrderAlreadyPlacedException.generated.cs");


    /// <summary>LS1006 reports an unsealed exception once.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 reports an unsealed exception once")]
    public Task ReportsAnUnsealedExceptionOnce() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message);

            public class {|LS1006:OrderRuleFailure|} : DomainException
            {
                public OrderRuleFailure() : base("Broken.") { }
            }
            """, path: "Shop.Spending/Domain/Orders/Exceptions/OrderRuleFailure.cs");

    /// <summary>LS1006 reports a nested sealed exception with a Code property in an Exceptions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 reports a nested sealed exception with a Code property")]
    public Task ReportsNestedSealedExceptionWithCode() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message)
            {
                public virtual string Code => "order-rule";
            }

            public sealed class Order
            {
                public sealed class {|LS1006:OrderRuleDomainException|} : DomainException
                {
                    public OrderRuleDomainException() : base("Broken.") { }

                    public override string Code => "order-rule-broken";
                }
            }
            """, path: "Shop.Spending/Domain/Orders/Exceptions/Order.cs");

    /// <summary>LS1006 reports a top-level sealed exception with a Code property outside the Exceptions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 reports a top-level sealed exception outside the Exceptions folder")]
    public Task ReportsTopLevelExceptionOutsideExceptionsFolder() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message)
            {
                public virtual string Code => "order-rule";
            }

            public sealed class {|LS1006:OrderRuleDomainException|} : DomainException
            {
                public OrderRuleDomainException() : base("Broken.") { }

                public override string Code => "order-rule-broken";
            }
            """, path: "Shop.Spending/Domain/Orders/OrderRuleDomainException.cs");

    /// <summary>LS1006 reports a top-level sealed exception with a Code property in a nested subfolder of Exceptions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 reports a top-level sealed exception in a nested Exceptions subfolder")]
    public Task ReportsTopLevelExceptionInNestedExceptionsSubfolder() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message)
            {
                public virtual string Code => "order-rule";
            }

            public sealed class {|LS1006:OrderRuleDomainException|} : DomainException
            {
                public OrderRuleDomainException() : base("Broken.") { }

                public override string Code => "order-rule-broken";
            }
            """, path: "Shop.Spending/Domain/Orders/Exceptions/Sub/OrderRuleDomainException.cs");

    /// <summary>LS1006 accepts a top-level sealed exception with a Code property directly in a flat Exceptions folder in a generated file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 accepts a top-level sealed exception in a flat Exceptions generated file")]
    public Task AcceptsTopLevelExceptionInFlatExceptionsGeneratedFile() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Orders;

            public abstract class DomainException(string message) : Exception(message)
            {
                public virtual string Code => "order-rule";
            }

            public sealed class OrderRuleDomainException : DomainException
            {
                public OrderRuleDomainException() : base("Broken.") { }

                public override string Code => "order-rule-broken";
            }
            """, path: "Shop.Spending/Domain/Orders/Exceptions/OrderRuleDomainException.generated.cs");

    /// <summary>LS1005 accepts a conditional of two DomainExceptions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 accepts a conditional of two DomainExceptions")]
    public Task AcceptsConditionalOfTwoDomainExceptions() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>(
            [
                ("Shop.Spending/Domain/AccessCodes/AccessCode.cs", """
                    using System;

                    namespace Shop.Access;

                    public abstract class DomainException(string message) : Exception(message);

                    public sealed class AccessCode
                    {
                        public void Reject(bool retired)
                        {
                            throw retired ? new AccessCodeRetiredException() : new AccessCodeExhaustedException();
                        }
                    }
                    """),
                ("Shop.Spending/Domain/AccessCodes/Exceptions/AccessCodeRetiredException.generated.cs", """
                    using System;

                    namespace Shop.Access;

                    public sealed class AccessCodeRetiredException() : DomainException("The access code is retired.");
                    """),
                ("Shop.Spending/Domain/AccessCodes/Exceptions/AccessCodeExhaustedException.generated.cs", """
                    using System;

                    namespace Shop.Access;

                    public sealed class AccessCodeExhaustedException() : DomainException("The access code is exhausted.");
                    """),
            ]);

    /// <summary>LS1005 reports the non-Domain branch of a conditional throw.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 reports the non-Domain branch of a conditional throw")]
    public Task ReportsNonDomainBranchOfConditionalThrow() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>(
            [
                ("Shop.Spending/Domain/AccessCodes/AccessCode.cs", """
                    using System;

                    namespace Shop.Access;

                    public abstract class DomainException(string message) : Exception(message);

                    public sealed class AccessCode
                    {
                        public void Reject(bool retired)
                        {
                            throw retired ? new AccessCodeRetiredException() : {|LS1005:new InvalidOperationException()|};
                        }
                    }
                    """),
                ("Shop.Spending/Domain/AccessCodes/Exceptions/AccessCodeRetiredException.generated.cs", """
                    using System;

                    namespace Shop.Access;

                    public sealed class AccessCodeRetiredException() : DomainException("The access code is retired.");
                    """),
            ]);

    /// <summary>LS1005 accepts a switch expression of DomainExceptions.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 accepts a switch expression of DomainExceptions")]
    public Task AcceptsSwitchExpressionOfDomainExceptions() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>(
            [
                ("Shop.Spending/Domain/AccessCodes/AccessCode.cs", """
                    using System;

                    namespace Shop.Access;

                    public abstract class DomainException(string message) : Exception(message);

                    public sealed class AccessCode
                    {
                        public void Reject(int kind)
                        {
                            throw kind switch
                            {
                                0 => new AccessCodeRetiredException(),
                                _ => new AccessCodeExhaustedException(),
                            };
                        }
                    }
                    """),
                ("Shop.Spending/Domain/AccessCodes/Exceptions/AccessCodeRetiredException.generated.cs", """
                    using System;

                    namespace Shop.Access;

                    public sealed class AccessCodeRetiredException() : DomainException("The access code is retired.");
                    """),
                ("Shop.Spending/Domain/AccessCodes/Exceptions/AccessCodeExhaustedException.generated.cs", """
                    using System;

                    namespace Shop.Access;

                    public sealed class AccessCodeExhaustedException() : DomainException("The access code is exhausted.");
                    """),
            ]);

    /// <summary>LS1005 accepts a coalescing throw of a DomainException.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 accepts a coalescing throw of a DomainException")]
    public Task AcceptsCoalescingThrowOfDomainException() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>(
            [
                ("Shop.Spending/Domain/AccessCodes/AccessCode.cs", """
                    using System;

                    namespace Shop.Access;

                    public abstract class DomainException(string message) : Exception(message);

                    public sealed class AccessCode
                    {
                        public void Reject(Exception? cause)
                        {
                            throw cause ?? new AccessCodeExhaustedException();
                        }
                    }
                    """),
                ("Shop.Spending/Domain/AccessCodes/Exceptions/AccessCodeExhaustedException.generated.cs", """
                    using System;

                    namespace Shop.Access;

                    public sealed class AccessCodeExhaustedException() : DomainException("The access code is exhausted.");
                    """),
            ]);

    /// <summary>LS1005 reports the non-Domain branch of a coalescing throw.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1005 reports the non-Domain branch of a coalescing throw")]
    public Task ReportsNonDomainBranchOfCoalescingThrow() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Access;

            public sealed class AccessCode
            {
                public void Reject(Exception? cause)
                {
                    throw cause ?? {|LS1005:new InvalidOperationException()|};
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1005 stays quiet for a startup failure in a rulebook model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#check-shape-at-compile-time-and-dates-at-startup</proves>
    [Fact(DisplayName = "LS1005 stays quiet for a startup failure in a rulebook model")]
    public Task StaysQuietForAStartupFailureInARulebookModel() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Claimwick.Travel;

            public sealed class TravelRegistry
            {
                public void Validate(bool registered)
                {
                    if (!registered)
                    {
                        throw new InvalidOperationException("No travel set is registered.");
                    }
                }
            }
            """, assemblyName: "Claimwick.Travel", path: "src/Rulebooks/Claimwick.Travel/TravelRegistry.cs");

    /// <summary>LS1006 accepts a top-level sealed exception in a Kernel Domain/Exceptions folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 accepts a top-level sealed exception in a Kernel Domain/Exceptions folder")]
    public Task AcceptsKernelExceptionInFlatDomainExceptionsFolder() =>
        Verify.AnalyzerAsync<DomainExceptionAnalyzer>("""
            using System;

            namespace Shop.Kernel.Domain.Exceptions;

            public abstract class DomainException(string message) : Exception(message)
            {
                public abstract string Code { get; }
            }

            public sealed class UnknownRecordDomainException : DomainException
            {
                public UnknownRecordDomainException() : base("Unknown.") { }

                public override string Code => "shop.unknown-record";
            }
            """, assemblyName: "Shop.Kernel", path: "Shop.Kernel/Domain/Exceptions/UnknownRecordDomainException.cs");

    /// <summary>LS1006 formats the diagnostic message with the offending type name instead of leaving a literal placeholder.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact(DisplayName = "LS1006 formats the message with the offending type name")]
    public void FormatsMessageWithTypeName()
    {
        var formatted = string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            LiteSpec.Analyzers.Rules.Descriptors.LS1006.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "SampleDomainException");

        Assert.Contains("SampleDomainException", formatted, StringComparison.Ordinal);
        Assert.DoesNotContain("{0}", formatted, StringComparison.Ordinal);
    }
}
