using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2026, models duplicated across use case folders.</summary>
public sealed class DuplicateModelAnalyzerTests
{
    /// <summary>LS2026 reports identical records in two use case folders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 reports identical records in two use case folders")]
    public Task ReportsIdenticalRecordsInTwoUseCaseFolders() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal sealed record MoneyModel(decimal Amount, string Currency);
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed record {|LS2026:MoneyModel|}(decimal Amount, string Currency);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 accepts one record with no duplicate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 accepts one record with no duplicate")]
    public Task AcceptsOneRecordWithNoDuplicate() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed record MoneyModel(decimal Amount, string Currency);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 accepts the same name with different members.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 accepts the same name with different members")]
    public Task AcceptsTheSameNameWithDifferentMembers() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal sealed record MoneyModel(decimal Amount, string Currency);
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed record MoneyModel(decimal Amount);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 accepts identical records in one use case folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 accepts identical records in one use case folder")]
    public Task AcceptsIdenticalRecordsInOneUseCaseFolder() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/MoneyInput.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed record MoneyInput(decimal Amount, string Currency);
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyInput.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed record MoneyInput(decimal Amount, string Currency);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 reports identical sealed classes in two use case folders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 reports identical sealed classes in two use case folders")]
    public Task ReportsIdenticalClassesInTwoUseCaseFolders() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal sealed class MoneyModel
                    {
                        public MoneyModel(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class {|LS2026:MoneyModel|}
                    {
                        public MoneyModel(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 reports a class and a record with the same name and members in two use case folders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 reports a class and a record with the same name and members in two use case folders")]
    public Task ReportsClassAndRecordWithTheSameNameAndMembers() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal sealed class MoneyModel
                    {
                        public MoneyModel(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed record {|LS2026:MoneyModel|}(decimal Amount, string Currency);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 reports identical input parts in message folders of two use cases.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 reports identical input parts in message folders of two use cases")]
    public Task ReportsIdenticalInputPartsInMessageFolders() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/ApproveExpense/Inputs/MoneyInput.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ApproveExpense.Inputs;

                    internal sealed class MoneyInput
                    {
                        public MoneyInput(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/Inputs/MoneyInput.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense.Inputs;

                    internal sealed class {|LS2026:MoneyInput|}
                    {
                        public MoneyInput(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 reports identical transport parts in DTO folders of two use cases.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 reports identical transport parts in DTO folders of two use cases")]
    public Task ReportsIdenticalTransportPartsInDtoFolders() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/Requests/MoneyRequest.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense.Requests;

                    internal sealed class MoneyRequest
                    {
                        public MoneyRequest(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/Requests/MoneyRequest.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense.Requests;

                    internal sealed class {|LS2026:MoneyRequest|}
                    {
                        public MoneyRequest(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 reports identical values in value folders of two aggregates.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 reports identical values in value folders of two aggregates")]
    public Task ReportsIdenticalValuesInValueFolders() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Values/MoneyValue.cs", """
                    namespace Claimwick.Spending.Domain.Expenses.Values;

                    internal sealed class MoneyValue
                    {
                        public MoneyValue(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
                ("Claimwick.Spending/Domain/Invoices/Values/MoneyValue.cs", """
                    namespace Claimwick.Spending.Domain.Invoices.Values;

                    internal sealed class {|LS2026:MoneyValue|}
                    {
                        public MoneyValue(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 accepts identical sealed classes in one use case folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 accepts identical sealed classes in one use case folder")]
    public Task AcceptsIdenticalClassesInOneUseCaseFolder() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/MoneyInput.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class MoneyInput
                    {
                        public MoneyInput(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyInput.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class MoneyInput
                    {
                        public MoneyInput(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 accepts the same class name with different members.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 accepts the same class name with different members")]
    public Task AcceptsTheSameClassNameWithDifferentMembers() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal sealed class MoneyModel
                    {
                        public MoneyModel(decimal amount, string currency)
                        {
                            Amount = amount;
                            Currency = currency;
                        }

                        public decimal Amount { get; init; }

                        public string Currency { get; init; }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyModel.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class MoneyModel
                    {
                        public MoneyModel(decimal amount)
                        {
                            Amount = amount;
                        }

                        public decimal Amount { get; init; }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2026 accepts method bearing classes with the same name and members in two use case folders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2026 accepts method bearing classes with the same name and members in two use case folders")]
    public Task AcceptsMethodBearingClassesInTwoUseCaseFolders() =>
        Verify.AnalyzerAsync<DuplicateModelAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ApproveExpense/MoneyCalculator.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.ApproveExpense;

                    internal sealed class MoneyCalculator
                    {
                        public MoneyCalculator(decimal amount)
                        {
                            Amount = amount;
                        }

                        public decimal Amount { get; init; }

                        public decimal Total() => Amount;
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/MoneyCalculator.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class MoneyCalculator
                    {
                        public MoneyCalculator(decimal amount)
                        {
                            Amount = amount;
                        }

                        public decimal Amount { get; init; }

                        public decimal Total() => Amount;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
