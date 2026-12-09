using LiteSpec.Analyzers.Rules.Layers.Rulebooks;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2040, a rulebook key built from a string literal.</summary>
public sealed class RulebookKeyLiteralAnalyzerTests
{
    /// <summary>The rulebook model key the tests build.</summary>
    private const string KeyFile = "src/Rulebooks/Claimwick.Travel/Keys/CountryKey.cs";

    /// <summary>The rulebook model key source the tests build.</summary>
    private const string KeySource = """
        namespace Claimwick.Travel.Keys;

        public readonly record struct CountryKey(string Code)
        {
            public static CountryKey Parse(string code) => new(code);

            public static CountryKey From(string code) => new(code);
        }
        """;

    /// <summary>LS2040 reports a rulebook key constructed from a string literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-rules-by-role-and-date</proves>
    [Fact(DisplayName = "LS2040 reports a rulebook key constructed from a string literal")]
    public Task ReportsAKeyConstructedFromALiteral() =>
        Verify.AnalyzerAsync<RulebookKeyLiteralAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Travel.Keys;

                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public void Handle()
                        {
                            var key = new {|LS2040:CountryKey|}("FR");
                        }
                    }
                    """),
                (KeyFile, KeySource),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2040 reports a rulebook key parsed from a string literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-rules-by-role-and-date</proves>
    [Fact(DisplayName = "LS2040 reports a rulebook key parsed from a string literal")]
    public Task ReportsAKeyParsedFromALiteral() =>
        Verify.AnalyzerAsync<RulebookKeyLiteralAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Travel.Keys;

                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public void Handle()
                        {
                            var key = CountryKey.{|LS2040:Parse|}("FR");
                        }
                    }
                    """),
                (KeyFile, KeySource),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2040 reports a rulebook key read from a string literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-rules-by-role-and-date</proves>
    [Fact(DisplayName = "LS2040 reports a rulebook key read from a string literal")]
    public Task ReportsAKeyReadFromALiteral() =>
        Verify.AnalyzerAsync<RulebookKeyLiteralAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Travel.Keys;

                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public void Handle()
                        {
                            var key = CountryKey.{|LS2040:From|}("FR");
                        }
                    }
                    """),
                (KeyFile, KeySource),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2040 reports a marker key built from a string literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-rules-by-role-and-date</proves>
    [Fact(DisplayName = "LS2040 reports a marker key built from a string literal")]
    public Task ReportsAMarkerKeyBuiltFromALiteral() =>
        Verify.AnalyzerAsync<RulebookKeyLiteralAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal interface IRulebookKey
                    {
                    }

                    internal readonly record struct RegionKey(string Code) : IRulebookKey;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public void Handle()
                        {
                            var key = new {|LS2040:RegionKey|}("north");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2040 accepts a rulebook key passed in with no literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-rules-by-role-and-date</proves>
    [Fact(DisplayName = "LS2040 accepts a rulebook key passed in with no literal")]
    public Task AcceptsAKeyPassedInWithNoLiteral() =>
        Verify.AnalyzerAsync<RulebookKeyLiteralAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Travel.Keys;

                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public string Handle(CountryKey key)
                        {
                            return key.Code;
                        }
                    }
                    """),
                (KeyFile, KeySource),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2040 accepts a rulebook key built from a variable.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-rules-by-role-and-date</proves>
    [Fact(DisplayName = "LS2040 accepts a rulebook key built from a variable")]
    public Task AcceptsAKeyBuiltFromAVariable() =>
        Verify.AnalyzerAsync<RulebookKeyLiteralAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Travel.Keys;

                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public CountryKey Handle(string code)
                        {
                            return new CountryKey(code);
                        }
                    }
                    """),
                (KeyFile, KeySource),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2040 stays quiet for a key type outside a rulebook model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-rules-by-role-and-date</proves>
    [Fact(DisplayName = "LS2040 stays quiet for a key type outside a rulebook model")]
    public Task StaysQuietForAKeyTypeOutsideAModel() =>
        Verify.AnalyzerAsync<RulebookKeyLiteralAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed record CacheKey(string Value);

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public void Handle()
                        {
                            var key = new CacheKey("spending");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2040 stays quiet inside a variant set.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-rules-by-role-and-date</proves>
    [Fact(DisplayName = "LS2040 stays quiet inside a variant set")]
    public Task StaysQuietInsideAVariantSet() =>
        Verify.AnalyzerAsync<RulebookKeyLiteralAnalyzer>(
            [
                ("src/Rulebooks/Claimwick.Travel.France/Rates/FranceRates.cs", """
                    using Claimwick.Travel.Keys;

                    namespace Claimwick.Travel.France.Rates;

                    public sealed class FranceRates
                    {
                        public CountryKey Default()
                        {
                            return new CountryKey("FR");
                        }
                    }
                    """),
                (KeyFile, KeySource),
            ],
            assemblyName: "Claimwick.Spending");
}
