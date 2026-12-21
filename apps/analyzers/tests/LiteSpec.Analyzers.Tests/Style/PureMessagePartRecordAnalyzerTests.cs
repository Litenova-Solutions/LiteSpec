using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Style;

/// <summary>Tests for LS3009, pure message part data types in Inputs and Outputs folders.</summary>
public sealed class PureMessagePartRecordAnalyzerTests
{
    /// <summary>LS3009 reports a sealed class output with a non-trivial method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports a sealed class output with a non-trivial method")]
    public Task ReportsASealedClassOutputWithANonTrivialMethod() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Outputs;

            public sealed class SubmitExpenseResult
            {
                /// <summary>Creates a new <see cref="SubmitExpenseResult"/>.</summary>
                /// <param name="amount">The submitted amount.</param>
                public SubmitExpenseResult(int amount)
                {
                    Amount = amount;
                }

                /// <summary>The submitted amount.</summary>
                public int Amount { get; init; }

                public int {|LS3009:Doubled|}()
                {
                    var doubled = Amount * 2;
                    return doubled;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Outputs/SubmitExpenseResult.cs");

    /// <summary>LS3009 reports a sealed class input with a loop method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports a sealed class input with a loop method")]
    public Task ReportsASealedClassInputWithALoopMethod() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

            public sealed class SubmitExpenseInput
            {
                /// <summary>Creates a new <see cref="SubmitExpenseInput"/>.</summary>
                /// <param name="personIds">The person identities to include.</param>
                public SubmitExpenseInput(string[] personIds)
                {
                    PersonIds = personIds;
                }

                /// <summary>The person identities to include.</summary>
                public string[] PersonIds { get; init; }

                public int {|LS3009:CountPeople|}()
                {
                    var count = 0;
                    foreach (var personId in PersonIds)
                    {
                        count += personId.Length;
                    }

                    return count;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs");

    /// <summary>LS3009 reports a sealed class input with a throw expression method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports a sealed class input with a throw expression method")]
    public Task ReportsASealedClassInputWithAThrowExpressionMethod() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

            public sealed class SubmitExpenseInput
            {
                /// <summary>Creates a new <see cref="SubmitExpenseInput"/>.</summary>
                /// <param name="amount">The submitted amount.</param>
                public SubmitExpenseInput(int amount)
                {
                    Amount = amount;
                }

                /// <summary>The submitted amount.</summary>
                public int Amount { get; init; }

                public int {|LS3009:RequirePositive|}() => throw new System.InvalidOperationException("Amount must be positive.");
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs");

    /// <summary>LS3009 reports an async method on a sealed class input.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports an async method on a sealed class input")]
    public Task ReportsAnAsyncMethodOnASealedClassInput() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            using System.Threading.Tasks;

            namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

            public sealed class SubmitExpenseInput
            {
                /// <summary>Creates a new <see cref="SubmitExpenseInput"/>.</summary>
                /// <param name="amount">The submitted amount.</param>
                public SubmitExpenseInput(int amount)
                {
                    Amount = amount;
                }

                /// <summary>The submitted amount.</summary>
                public int Amount { get; init; }

                public async Task<int> {|LS3009:LoadAsync|}() => await Task.FromResult(Amount);
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs");

    /// <summary>LS3009 reports a sealed class input that injects a repository service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports a sealed class input that injects a service")]
    public Task ReportsASealedClassInputThatInjectsAService() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

                    public sealed class SubmitExpenseInput
                    {
                        private readonly IExpenseRepository _repository;

                        public SubmitExpenseInput({|LS3009:IExpenseRepository|} repository)
                        {
                            _repository = repository;
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3009 reports a record input with a service parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports a record input with a service parameter")]
    public Task ReportsARecordInputWithAServiceParameter() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

                    public sealed record SubmitExpenseInput({|LS3009:IExpenseRepository|} Repository);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3009 reports a sealed class input with a service primary constructor parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports a sealed class input with a service primary constructor parameter")]
    public Task ReportsASealedClassInputWithAClassPrimaryConstructorServiceParameter() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

                    public sealed class SubmitExpenseInput({|LS3009:IExpenseRepository|} repository)
                    {
                        /// <summary>The injected expense repository.</summary>
                        public IExpenseRepository Repository { get; } = repository;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3009 reports a command in a Contracts folder with a non-trivial method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports a command in a Contracts folder with a non-trivial method")]
    public Task ReportsACommandInContractsFolderWithANonTrivialMethod() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.Contracts;

            public sealed class SubmitExpenseCommand
            {
                /// <summary>Creates a new <see cref="SubmitExpenseCommand"/>.</summary>
                /// <param name="amount">The submitted amount.</param>
                public SubmitExpenseCommand(int amount)
                {
                    Amount = amount;
                }

                /// <summary>The submitted amount.</summary>
                public int Amount { get; init; }

                public int {|LS3009:Doubled|}()
                {
                    var doubled = Amount * 2;
                    return doubled;
                }
            }
            """, path: "Claimwick.Spending/Application/Contracts/SubmitExpenseCommand.cs");

    /// <summary>LS3009 accepts a pure sealed class data type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 accepts a pure sealed class data type")]
    public Task AcceptsAPureSealedClassDataType() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

            public sealed class SubmitExpenseInput
            {
                /// <summary>Creates a new <see cref="SubmitExpenseInput"/>.</summary>
                /// <param name="amount">The submitted amount.</param>
                /// <param name="description">The expense description.</param>
                public SubmitExpenseInput(int amount, string description)
                {
                    Amount = amount;
                    Description = description;
                }

                /// <summary>The submitted amount.</summary>
                public int Amount { get; init; }

                /// <summary>The expense description.</summary>
                public string Description { get; init; }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs");

    /// <summary>LS3009 accepts a trivial expression method on a sealed class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 accepts a trivial expression method on a sealed class")]
    public Task AcceptsATrivialExpressionMethodOnASealedClass() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Outputs;

            public sealed class SubmitExpenseResult
            {
                /// <summary>Creates a new <see cref="SubmitExpenseResult"/>.</summary>
                /// <param name="amount">The submitted amount.</param>
                public SubmitExpenseResult(int amount)
                {
                    Amount = amount;
                }

                /// <summary>The submitted amount.</summary>
                public int Amount { get; init; }

                public int Doubled() => Amount * 2;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Outputs/SubmitExpenseResult.cs");

    /// <summary>LS3009 allows a static cross-module command dispatch factory on a sealed class command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 allows a static cross-module command dispatch factory on a sealed class command")]
    public Task AllowsCrossModuleDispatchFactoryOnASealedClassCommand() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Identity.Contracts.People.EraseIdentity.Inputs;

            public sealed class CommandMediationSettings
            {
                public string Identity { get; init; } = string.Empty;
            }

            public sealed class EraseIdentityCommand
            {
                /// <summary>Creates a new <see cref="EraseIdentityCommand"/>.</summary>
                /// <param name="personId">The person identity to erase.</param>
                public EraseIdentityCommand(string personId)
                {
                    PersonId = personId;
                }

                /// <summary>The person identity to erase.</summary>
                public string PersonId { get; init; }

                public static (EraseIdentityCommand Command, CommandMediationSettings Settings) ForSystem(System.Guid tenantId, string personId)
                {
                    if (tenantId == System.Guid.Empty)
                    {
                        throw new System.ArgumentException("Tenant identity is required.", nameof(tenantId));
                    }

                    var command = new EraseIdentityCommand(personId);
                    var settings = new CommandMediationSettings { Identity = "system" };
                    return (command, settings);
                }

                public static string {|LS3009:FormatPerson|}(string personId)
                {
                    var trimmed = personId.Trim();
                    return trimmed.ToUpperInvariant();
                }
            }
            """, assemblyName: "Claimwick.Identity.Contracts", path: "Claimwick.Identity.Contracts/People/EraseIdentity/Inputs/EraseIdentityCommand.cs");

    /// <summary>LS3009 ignores an interface in an Inputs folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 ignores an interface in an Inputs folder")]
    public Task IgnoresAnInterfaceInInputsFolder() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

            public interface IExpenseQuery
            {
                int Load()
                {
                    var loaded = 1;
                    return loaded;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Inputs/IExpenseQuery.cs");

    /// <summary>LS3009 ignores a record struct in an Inputs folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 ignores a record struct in an Inputs folder")]
    public Task IgnoresARecordStructInInputsFolder() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

            public readonly record struct ExpenseAmountInput(decimal Amount)
            {
                public decimal Doubled()
                {
                    var doubled = Amount * 2;
                    return doubled;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Inputs/ExpenseAmountInput.cs");

    /// <summary>LS3009 ignores a nested type in an Inputs folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 ignores a nested type in an Inputs folder")]
    public Task IgnoresANestedTypeInInputsFolder() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

            public sealed class SubmitExpenseInput
            {
                /// <summary>Creates a new <see cref="SubmitExpenseInput"/>.</summary>
                /// <param name="amount">The submitted amount.</param>
                public SubmitExpenseInput(int amount)
                {
                    Amount = amount;
                }

                /// <summary>The submitted amount.</summary>
                public int Amount { get; init; }

                public sealed class AmountLine
                {
                    public int Doubled()
                    {
                        var doubled = 2;
                        return doubled;
                    }
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs");

    /// <summary>LS3009 ignores behavior outside Inputs and Outputs folders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 ignores behavior outside Inputs and Outputs folders")]
    public Task IgnoresBehaviorOutsideInputsAndOutputsFolders() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class SubmitExpenseCalculator
            {
                public int Doubled(int amount)
                {
                    var doubled = amount * 2;
                    return doubled;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCalculator.cs");
}
