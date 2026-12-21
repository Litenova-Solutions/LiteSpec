using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2064, the pure input validator rule.</summary>
public sealed class PureInputValidatorAnalyzerTests
{
    /// <summary>LS2064 reports a repository held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a repository held by a validator")]
    public Task ReportsARepositoryHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public interface ILoanRepository
            {
            }

            internal sealed class SubmitLoanCommandValidator({|LS2064:ILoanRepository|} loanRepository)
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 reports a document session held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a document session held by a validator")]
    public Task ReportsADocumentSessionHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public interface IDocumentSession
            {
            }

            internal sealed class SubmitLoanCommandValidator
            {
                private readonly {|LS2064:IDocumentSession|} session;

                public SubmitLoanCommandValidator({|LS2064:IDocumentSession|} session) => this.session = session;

                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 reports a read context held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a read context held by a validator")]
    public Task ReportsAReadContextHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public interface IReadDbContext
            {
            }

            internal sealed class SubmitLoanCommandValidator({|LS2064:IReadDbContext|} readContext)
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 reports a mediator held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a mediator held by a validator")]
    public Task ReportsAMediatorHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public interface ICommandMediator
            {
            }

            internal sealed class SubmitLoanCommandValidator({|LS2064:ICommandMediator|} commands)
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 reports a rulebook held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a rulebook held by a validator")]
    public Task ReportsARulebookHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public interface ILoanRulebook
            {
            }

            internal sealed class SubmitLoanCommandValidator({|LS2064:ILoanRulebook|} rulebook)
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 reports a port held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a port held by a validator")]
    public Task ReportsAPortHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>(
            [("Shop.Spending/Application/Validator.cs", """
                using System;
                using Shop.Loans.Ports;

                namespace Shop.Loans;

                public sealed record SubmitLoanCommand(string Amount);

                internal sealed class SubmitLoanCommandValidator({|LS2064:ILoanPort|} loanPort)
                {
                    public bool Validate(SubmitLoanCommand command)
                    {
                        if (command.Amount.Length == 0)
                        {
                            throw new ArgumentException("The amount is required.");
                        }

                        return true;
                    }
                }
                """),
            ("Shop.Spending/Application/Ports.cs", """
                namespace Shop.Loans.Ports;

                public interface ILoanPort
                {
                }
                """)]);

    /// <summary>LS2064 reports an empty validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports an empty validator")]
    public Task ReportsAnEmptyValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            internal sealed class {|LS2064:SubmitLoanCommandValidator|}
            {
                public Task ValidateAsync(SubmitLoanCommand command) => Task.CompletedTask;
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 accepts a validator declaring rules and holding nothing outer.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a validator declaring rules")]
    public Task AcceptsAValidatorDeclaringRules() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            internal sealed class SubmitLoanCommandValidator
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 reports a paged query with no validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a paged query with no validator")]
    public Task ReportsAPagedQueryWithNoValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            namespace Shop.Loans;

            public sealed record {|LS2064:ListLoansQuery|}(int Page, int PageSize);
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 reports a filtered query with no validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a filtered query with no validator")]
    public Task ReportsAFilteredQueryWithNoValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            namespace Shop.Loans;

            public sealed record {|LS2064:SearchLoansQuery|}(string StatusFilter);
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 accepts a paged query with a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a paged query with a validator")]
    public Task AcceptsAPagedQueryWithAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record ListLoansQuery(int Page, int PageSize);

            internal sealed class ListLoansQueryValidator
            {
                public bool Validate(ListLoansQuery query)
                {
                    if (query.Page < 1)
                    {
                        throw new ArgumentException("The page must be positive.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 accepts a plain query with no validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a plain query with no validator")]
    public Task AcceptsAPlainQueryWithNoValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            namespace Shop.Loans;

            public sealed record LoanByIdQuery(string LoanId);
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 accepts a repository held outside a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a repository held outside a validator")]
    public Task AcceptsARepositoryHeldOutsideAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public interface ILoanRepository
            {
            }

            internal sealed class SubmitLoanCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(SubmitLoanCommand command)
                {
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 accepts a validator that records failures through AddIfEmpty.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a validator recording failures through AddIfEmpty")]
    public Task AcceptsAValidatorRecordingFailuresThroughAddIfEmpty() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public sealed class ValidationErrors : List<string>
            {
                public void AddIfEmpty(string value, string message)
                {
                    if (value.Length == 0)
                    {
                        Add(message);
                    }
                }
            }

            internal sealed class SubmitLoanCommandValidator
            {
                public ValidationErrors Validate(SubmitLoanCommand command)
                {
                    var errors = new ValidationErrors();
                    errors.AddIfEmpty(command.Amount, "The amount is required.");
                    return errors;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 accepts a validator whose validation method calls a same-type helper that throws.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a validator delegating to a same-type helper")]
    public Task AcceptsAValidatorDelegatingToASameTypeHelper() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            internal sealed class SubmitLoanCommandValidator
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    InspectAmount(command);
                    return true;
                }

                private static void InspectAmount(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 accepts a validator inheriting its validation method from a base class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a validator inheriting its rules from a base class")]
    public Task AcceptsAValidatorInheritingRulesFromABaseClass() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            internal abstract class LoanCommandValidatorBase
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }

            internal sealed class SubmitLoanCommandValidator : LoanCommandValidatorBase
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 accepts a paged query whose validator sits in a nested Validators namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a paged query with a validator in a nested Validators namespace")]
    public Task AcceptsAPagedQueryWithAValidatorInANestedValidatorsNamespace() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>(
            [("Shop.Spending/Application/ListLoans.cs", """
                using System;

                namespace Shop.Loans;

                public sealed record ListLoansQuery(int Page, int PageSize);
                """),
            ("Shop.Spending/Application/Validators/ListLoansQueryValidator.cs", """
                using System;

                namespace Shop.Loans.Validators;

                internal sealed class ListLoansQueryValidator
                {
                    public bool Validate(ListLoansQuery query)
                    {
                        if (query.Page < 1)
                        {
                            throw new ArgumentException("The page must be positive.");
                        }

                        return true;
                    }
                }
                """)]);

    /// <summary>LS2064 stays silent outside Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 stays silent outside Application")]
    public Task StaysSilentOutsideApplication() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public interface ILoanRepository
            {
            }

            internal sealed class SubmitLoanCommandValidator(ILoanRepository loanRepository)
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS2064 accepts a paged query in Inputs whose validator lives in the parent use-case namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a paged query in Inputs whose validator lives in the parent use-case namespace")]
    public Task AcceptsPagedQueryInInputsWithParentNamespaceValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>(
            [
                ("Shop.Spending/Application/UseCases/Orders/ListOrders/Inputs/ListOrdersQuery.cs", """
                    namespace Shop.Spending.Application.UseCases.Orders.ListOrders.Inputs;

                    public sealed record ListOrdersQuery(int Limit);
                    """),
                ("Shop.Spending/Application/UseCases/Orders/ListOrders/ListOrdersQueryValidator.cs", """
                    using System;
                    using Shop.Spending.Application.UseCases.Orders.ListOrders.Inputs;

                    namespace Shop.Spending.Application.UseCases.Orders.ListOrders;

                    internal sealed class ListOrdersQueryValidator
                    {
                        public bool Validate(ListOrdersQuery query)
                        {
                            if (query.Limit <= 0)
                            {
                                throw new ArgumentOutOfRangeException(nameof(query));
                            }

                            return true;
                        }
                    }
                    """),
            ]);

    /// <summary>LS2064 accepts a sealed class session-named data carrier in an Inputs folder held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 accepts a sealed class session-named data carrier held by a validator")]
    public Task AcceptsASealedClassSessionDataCarrierHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Spending.Application.UseCases.SubmitLoan.Inputs;

            public sealed class LoanSession
            {
                public LoanSession(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            public sealed class SubmitLoanCommand
            {
                public SubmitLoanCommand(string amount)
                {
                    Amount = amount;
                }

                public string Amount { get; init; }
            }

            internal sealed class SubmitLoanCommandValidator(LoanSession loanSession)
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/UseCases/SubmitLoan/Inputs/Source.cs");

    /// <summary>LS2064 reports a sealed class session service with a method held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a sealed class session service held by a validator")]
    public Task ReportsASealedClassSessionServiceHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class LoanSession
            {
                public LoanSession(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }

                public string Describe() => LoanId;
            }

            public sealed class SubmitLoanCommand
            {
                public SubmitLoanCommand(string amount)
                {
                    Amount = amount;
                }

                public string Amount { get; init; }
            }

            internal sealed class SubmitLoanCommandValidator({|LS2064:LoanSession|} loanSession)
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2064 reports a method-less sealed class session service held by a validator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#separate-input-validation-from-invariants</proves>
    [Fact(DisplayName = "LS2064 reports a method-less sealed class session service held by a validator")]
    public Task ReportsAMethodLessSealedClassSessionServiceHeldByAValidator() =>
        Verify.AnalyzerAsync<PureInputValidatorAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class LoanSession
            {
                public LoanSession(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            public sealed class SubmitLoanCommand
            {
                public SubmitLoanCommand(string amount)
                {
                    Amount = amount;
                }

                public string Amount { get; init; }
            }

            internal sealed class SubmitLoanCommandValidator({|LS2064:LoanSession|} loanSession)
            {
                public bool Validate(SubmitLoanCommand command)
                {
                    if (command.Amount.Length == 0)
                    {
                        throw new ArgumentException("The amount is required.");
                    }

                    return true;
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
