using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS2095, serialization and persistence attributes in Domain.</summary>
public sealed class DomainSerializationAttributeAnalyzerTests
{
    /// <summary>The attribute surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System;

        namespace TestAttrs
        {
            public sealed class JsonIgnoreAttribute : Attribute
            {
            }

            public sealed class JsonPropertyNameAttribute : Attribute
            {
                public JsonPropertyNameAttribute(string name)
                {
                }
            }

            public sealed class JsonConverterAttribute : Attribute
            {
            }

            public sealed class BsonElementAttribute : Attribute
            {
                public BsonElementAttribute(string name)
                {
                }
            }

            public sealed class ColumnAttribute : Attribute
            {
                public ColumnAttribute(string name)
                {
                }
            }

            public sealed class TableAttribute : Attribute
            {
            }

            public sealed class KeyAttribute : Attribute
            {
            }

            public sealed class ForeignKeyAttribute : Attribute
            {
                public ForeignKeyAttribute(string name)
                {
                }
            }

            public sealed class IndexAttribute : Attribute
            {
            }

            public sealed class NotMappedAttribute : Attribute
            {
            }
        }
        """;

    /// <summary>LS2095 reports JsonIgnore on a Domain property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 reports JsonIgnore on a Domain property")]
    public Task ReportsJsonIgnoreOnAProperty() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/TestAttrs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using TestAttrs;

                    namespace Claimwick.Spending.Domain.Expenses;

                    internal sealed class Expense
                    {
                        [{|LS2095:JsonIgnore|}]
                        internal string Name { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2095 reports JsonPropertyName with the Attribute suffix written out.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 reports JsonPropertyNameAttribute on a Domain field")]
    public Task ReportsJsonPropertyNameAttributeOnAField() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/TestAttrs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using TestAttrs;

                    namespace Claimwick.Spending.Domain.Expenses;

                    internal sealed class Expense
                    {
                        [{|LS2095:JsonPropertyNameAttribute|}("name")]
                        internal string name = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2095 reports a Bson attribute on a Domain method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 reports BsonElement on a Domain method")]
    public Task ReportsABsonAttributeOnAMethod() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/TestAttrs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using TestAttrs;

                    namespace Claimwick.Spending.Domain.Expenses;

                    internal sealed class Expense
                    {
                        [{|LS2095:BsonElement|}("name")]
                        internal string Name() => string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2095 reports a persistence attribute on a Domain type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 reports Column on a Domain type")]
    public Task ReportsAPersistenceAttributeOnAType() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/TestAttrs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using TestAttrs;

                    namespace Claimwick.Spending.Domain.Expenses;

                    [{|LS2095:Column|}("expenses")]
                    internal sealed class Expense
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2095 reports Serializable on a Domain type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 reports Serializable on a Domain type")]
    public Task ReportsSerializableOnAType() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using System;

                    namespace Claimwick.Spending.Domain.Expenses;

                    [{|LS2095:Serializable|}]
                    internal sealed class Expense
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2095 reports Key, Table, ForeignKey, Index, and NotMapped attributes in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 reports Key, Table, ForeignKey, Index, and NotMapped in Domain")]
    public Task ReportsTheExactForbiddenAttributes() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/TestAttrs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using TestAttrs;

                    namespace Claimwick.Spending.Domain.Expenses;

                    [{|LS2095:Table|}]
                    internal sealed class Expense
                    {
                        [{|LS2095:Key|}]
                        internal string Id { get; init; } = string.Empty;

                        [{|LS2095:ForeignKey|}("parent")]
                        internal string ParentId { get; init; } = string.Empty;

                        [{|LS2095:Index|}]
                        internal string Name { get; init; } = string.Empty;

                        [{|LS2095:NotMapped|}]
                        internal string Cached { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2095 reports a forbidden attribute on a Domain parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 reports JsonIgnore on a Domain parameter")]
    public Task ReportsAForbiddenAttributeOnAParameter() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/TestAttrs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using TestAttrs;

                    namespace Claimwick.Spending.Domain.Expenses;

                    internal sealed class Expense
                    {
                        internal static Expense Create([{|LS2095:JsonIgnore|}] string name) => new();
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2095 accepts ordinary attributes in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 accepts ordinary attributes in Domain")]
    public Task AcceptsOrdinaryAttributes() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using System;

                    namespace Claimwick.Spending.Domain.Expenses;

                    internal sealed class Expense
                    {
                        [Obsolete]
                        internal string Name { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2095 stays quiet outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS2095 stays quiet outside Domain")]
    public Task StaysQuietOutsideDomain() =>
        Verify.AnalyzerAsync<DomainSerializationAttributeAnalyzer>(
            [
                ("Claimwick.Spending/Domain/TestAttrs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/ExpenseView.cs", """
                    using TestAttrs;

                    namespace Claimwick.Spending.Application.Expenses;

                    internal sealed class ExpenseView
                    {
                        [JsonIgnore]
                        internal string Name { get; init; } = string.Empty;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
