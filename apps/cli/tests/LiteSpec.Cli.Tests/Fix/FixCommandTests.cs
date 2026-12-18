using LiteSpec.Cli.Fix;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Fix;

/// <summary>Proves the four Roslyn cutover codemods and the fix command wiring, with compile checks on the rewritten code.</summary>
public sealed class FixCommandTests
{
    /// <summary>The contract stubs a validator compiles against.</summary>
    const string ValidatorContracts = """
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Library.Borrowing;

        internal interface ICommandValidator<T>
        {
            Task<Validity> ValidateAsync(T message, CancellationToken cancellationToken = default);
        }

        internal sealed class Validity
        {
            internal static readonly Validity Valid = new();

            internal static Validity Invalid(List<ValidationFailure> failures) => new();
        }

        internal sealed class ValidationFailure
        {
            internal ValidationFailure(string message)
            {
            }
        }
        """;

    /// <summary>A generated-style validator half that declares the companion hook.</summary>
    const string GeneratedValidator = """
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Library.Borrowing;

        internal sealed partial class BorrowCopyCommandValidator : ICommandValidator<BorrowCopyCommand>
        {
            public Task<Validity> ValidateAsync(BorrowCopyCommand message, CancellationToken cancellationToken = default)
            {
                var failures = new List<ValidationFailure>();
                ValidateAdditional(message, failures);
                return Task.FromResult(failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures));
            }

            partial void ValidateAdditional(BorrowCopyCommand message, List<ValidationFailure> failures);
        }
        """;

    /// <summary>The repository source with standard and custom methods.</summary>
    const string RepositorySource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Library.Persistence;

        internal sealed class Loan
        {
            internal required LoanId Id { get; init; }
        }

        internal readonly record struct LoanId(Guid Value);

        internal sealed class LoanNotFoundException : Exception
        {
        }

        internal interface ILoanRepository
        {
        }

        internal class LoanRepositoryBase
        {
            protected Task<Loan> LoadRequiredAsync<TException>(LoanId id, CancellationToken cancellationToken)
                where TException : Exception, new() => throw new TException();

            protected Task<Loan?> LoadOptionalAsync(LoanId id, CancellationToken cancellationToken) => Task.FromResult<Loan?>(null);

            protected void Stage(Loan loan)
            {
            }

            protected void StageRemoval(Loan loan)
            {
            }
        }

        internal sealed class LoanRepository : LoanRepositoryBase, ILoanRepository
        {
            public Task<Loan> GetByIdAsync(LoanId id, CancellationToken cancellationToken) =>
                LoadRequiredAsync<LoanNotFoundException>(id, cancellationToken);

            public async Task<IReadOnlyList<Loan>> FindOverdueAsync(CancellationToken cancellationToken)
            {
                await Task.Delay(0, cancellationToken);
                return [];
            }

            public void Store(Loan loan) => Stage(loan);
        }
        """;

    /// <summary>The contract stubs a handler compiles against.</summary>
    const string HandlerContracts = """
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Auditing.Abstractions
        {
            internal interface IAuditScope
            {
                void WithProperty(string name, object? value);
            }
        }

        namespace Library.Borrowing
        {
            internal interface ICommandHandler<TCommand, TResult>
            {
                Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
            }
        }
        """;

    /// <summary>Positional message constructions become object initializers naming the record parameters, and the result compiles against an init-style declaration.</summary>
    [Fact]
    public void MessagesToInitRewritesPositionalConstructions()
    {
        const string declaration = """
            namespace Library.Borrowing;

            internal sealed record BorrowCopyCommand(string BorrowerName, int Copies);
            """;
        const string usage = """
            using Library.Borrowing;

            namespace Library.Borrowing;

            internal static class Maker
            {
                internal static BorrowCopyCommand Make(string borrower) => new BorrowCopyCommand(borrower, 2);
            }
            """;
        var index = MessagesToInitRewriter.IndexOf([CSharpSyntaxTree.ParseText(declaration, cancellationToken: TestContext.Current.CancellationToken), CSharpSyntaxTree.ParseText(usage, cancellationToken: TestContext.Current.CancellationToken)]);
        var rewritten = MessagesToInitRewriter.Rewrite(usage, index);

        Assert.Contains("new BorrowCopyCommand { BorrowerName = borrower, Copies = 2 }", rewritten);

        const string initDeclaration = """
            namespace Library.Borrowing;

            internal sealed record BorrowCopyCommand
            {
                public required string BorrowerName { get; init; }

                public required int Copies { get; init; }
            }
            """;
        AssertCompiles(initDeclaration, rewritten);
    }

    /// <summary>Constructions that already initialize, pass nothing, use named arguments, or miss the arity stay untouched.</summary>
    [Fact]
    public void MessagesToInitSkipsInitializedEmptyNamedAndArityMismatch()
    {
        const string source = """
            namespace Library.Borrowing;

            internal sealed record BorrowCopyCommand(string BorrowerName, int Copies);

            internal static class Maker
            {
                internal static BorrowCopyCommand Initialized(string borrower) =>
                    new BorrowCopyCommand { BorrowerName = borrower, Copies = 2 };

                internal static BorrowCopyCommand Empty() => new BorrowCopyCommand();

                internal static BorrowCopyCommand Named(string borrower) =>
                    new BorrowCopyCommand(BorrowerName: borrower, Copies: 2);

                internal static BorrowCopyCommand Short(string borrower) => new BorrowCopyCommand(borrower);
            }
            """;
        var index = MessagesToInitRewriter.IndexOf([CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)]);
        Assert.Equal(source, MessagesToInitRewriter.Rewrite(source, index));
    }

    /// <summary>Comments inside a positional argument list survive the conversion.</summary>
    [Fact]
    public void MessagesToInitPreservesComments()
    {
        const string declaration = """
            namespace Library.Borrowing;

            internal sealed record BorrowCopyCommand(string BorrowerName, int Copies);
            """;
        const string usage = """
            using Library.Borrowing;

            namespace Library.Borrowing;

            internal static class Maker
            {
                // The borrower who takes the copy.
                internal static BorrowCopyCommand Make(string borrower) => new BorrowCopyCommand(/* first */ borrower, 2);
            }
            """;
        var index = MessagesToInitRewriter.IndexOf([CSharpSyntaxTree.ParseText(declaration, cancellationToken: TestContext.Current.CancellationToken)]);
        var rewritten = MessagesToInitRewriter.Rewrite(usage, index);
        Assert.Contains("/* first */", rewritten);
        Assert.Contains("BorrowerName = borrower", rewritten);
    }

    /// <summary>Custom validator checks move into a ValidateAdditional companion while structural checks are deleted, and the pair compiles with a generated-style validator.</summary>
    [Fact]
    public void SplitValidatorsMovesCustomChecksAndDeletesStructural()
    {
        var rewritten = SplitValidatorsRewriter.Rewrite(ValidatorSource(custom: true));

        Assert.DoesNotContain("ValidateAsync", rewritten);
        Assert.DoesNotContain("IsNullOrWhiteSpace", rewritten);
        Assert.Contains("partial void ValidateAdditional(BorrowCopyCommand message, List<ValidationFailure> failures)", rewritten);
        Assert.Contains("_window.IsOpen(message)", rewritten);
        AssertCompiles(ValidatorContracts, rewritten, GeneratedValidator);
    }

    /// <summary>A validator with only structural checks loses ValidateAsync and gains no companion body, and still compiles beside the generated half.</summary>
    [Fact]
    public void SplitValidatorsAllStructuralLeavesNoCustomHook()
    {
        var rewritten = SplitValidatorsRewriter.Rewrite(ValidatorSource(custom: false));

        Assert.DoesNotContain("ValidateAsync", rewritten);
        Assert.DoesNotContain("IsNullOrWhiteSpace", rewritten);
        Assert.DoesNotContain("ValidateAdditional", rewritten);
        AssertCompiles(ValidatorContracts, rewritten, GeneratedValidator);
    }

    /// <summary>A custom check that awaits keeps the hand-written validator untouched, because the companion hook is synchronous.</summary>
    [Fact]
    public void SplitValidatorsSkipsAwaitingCustomChecks()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Borrowing;

            internal sealed class BorrowCopyCommand
            {
                public string? BorrowerName { get; init; }
            }

            internal sealed class BorrowCopyCommandValidator : ICommandValidator<BorrowCopyCommand>
            {
                private readonly ILoanWindow _window;

                internal BorrowCopyCommandValidator(ILoanWindow window) => _window = window;

                public async Task<Validity> ValidateAsync(BorrowCopyCommand message, CancellationToken cancellationToken = default)
                {
                    var failures = new List<ValidationFailure>();

                    if (!await _window.IsOpenAsync(message, cancellationToken))
                    {
                        failures.Add(new ValidationFailure("closed"));
                    }

                    return failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures);
                }
            }

            internal interface ILoanWindow
            {
                Task<bool> IsOpenAsync(BorrowCopyCommand message, CancellationToken cancellationToken);
            }
            """;
        var skipped = new List<string>();
        Assert.Equal(source, SplitValidatorsRewriter.Rewrite(source, skipped));
        Assert.Contains("awaits", Assert.Single(skipped));
    }

    /// <summary>Non-validator files (event decisions, refusal codes, and classes without ICommandValidator/IQueryValidator) are left untouched.</summary>
    [Fact]
    public void SplitValidatorsLeavesNonValidatorFilesUntouched()
    {
        const string eventDecisions = """
            namespace Library.Borrowing;

            internal static class BorrowingEventDecisions
            {
                public static string Decide(string kind) => kind;
            }
            """;
        const string refusalCodes = """
            namespace Library.Borrowing;

            internal static class BorrowingRefusalCodes
            {
                public const string Closed = "borrowing.closed";
            }
            """;
        const string helperValidator = """
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Borrowing;

            internal sealed class HelperValidator
            {
                public Task<Validity> ValidateAsync(string value, CancellationToken cancellationToken = default) =>
                    Task.FromResult(Validity.Invalid(new ValidationFailure(value)));
            }
            """;

        using var temp = TestCli.Temp("fix-split-non-validators");
        WriteProject(temp.Path);
        var decisionsPath = WriteCs(temp.Path, "src/App/BorrowingEventDecisions.cs", eventDecisions);
        var refusalsPath = WriteCs(temp.Path, "src/App/BorrowingRefusalCodes.cs", refusalCodes);
        var helperPath = WriteCs(temp.Path, "src/App/HelperValidator.cs", helperValidator);

        var result = TestCli.Run("fix", "--split-validators", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("0 file(s) changed", result.Stdout);
        Assert.Equal(eventDecisions, File.ReadAllText(decisionsPath));
        Assert.Equal(refusalCodes, File.ReadAllText(refusalsPath));
        Assert.Equal(helperValidator, File.ReadAllText(helperPath));
    }

    /// <summary>An inline Validity.Invalid return adds the failure to failures before returning, renames custom parameter names to match ValidateAdditional, and compiles cleanly.</summary>
    [Fact]
    public void SplitValidatorsPreservesInlineInvalidFailuresAndCompilesCleanly()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Borrowing;

            internal sealed class BorrowCopyCommand
            {
                public string? BorrowerName { get; init; }
            }

            internal sealed class BorrowCopyCommandValidator : ICommandValidator<BorrowCopyCommand>
            {
                private readonly ILoanWindow _window;

                internal BorrowCopyCommandValidator(ILoanWindow window) => _window = window;

                public Task<Validity> ValidateAsync(BorrowCopyCommand command, CancellationToken cancellationToken = default)
                {
                    ArgumentNullException.ThrowIfNull(command);
                    var errors = new List<ValidationFailure>();

                    if (string.IsNullOrWhiteSpace(command.BorrowerName))
                    {
                        errors.Add(new ValidationFailure("required"));
                    }

                    if (!_window.IsOpen(command))
                        return Task.FromResult(Validity.Invalid(new ValidationFailure("closed")));

                    return Task.FromResult(errors.Count == 0 ? Validity.Valid : Validity.Invalid(errors));
                }
            }

            internal interface ILoanWindow
            {
                bool IsOpen(BorrowCopyCommand message);
            }
            """;

        var skipped = new List<string>();
        var rewritten = SplitValidatorsRewriter.Rewrite(source, skipped);

        Assert.Empty(skipped);
        Assert.DoesNotContain("ValidateAsync", rewritten);
        Assert.Contains("partial void ValidateAdditional(BorrowCopyCommand message, List<ValidationFailure> failures)", rewritten);
        Assert.Contains("if (!_window.IsOpen(message))", rewritten);
        Assert.Contains("failures.Add(new ValidationFailure(\"closed\"));", rewritten);
        Assert.Contains("return;", rewritten);
        AssertCompiles(ValidatorContracts, rewritten, GeneratedValidator);
    }

    /// <summary>Validators whose ValidateAsync control flow cannot be converted safely are skipped untouched instead of emitting broken C#.</summary>
    [Fact]
    public void SplitValidatorsSkipsUnsafeControlFlowUntouched()
    {
        const string earlyValidBeforeStructural = """
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Borrowing;

            internal sealed class BorrowCopyCommand
            {
                public string? BorrowerName { get; init; }
            }

            internal sealed class BorrowCopyCommandValidator : ICommandValidator<BorrowCopyCommand>
            {
                private readonly ILoanWindow _window;

                internal BorrowCopyCommandValidator(ILoanWindow window) => _window = window;

                public Task<Validity> ValidateAsync(BorrowCopyCommand message, CancellationToken cancellationToken = default)
                {
                    if (_window.IsOpen(message))
                    {
                        return Task.FromResult(Validity.Valid);
                    }

                    var failures = new List<ValidationFailure>();

                    if (string.IsNullOrWhiteSpace(message.BorrowerName))
                    {
                        failures.Add(new ValidationFailure("required"));
                    }

                    return Task.FromResult(failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures));
                }
            }

            internal interface ILoanWindow
            {
                bool IsOpen(BorrowCopyCommand message);
            }
            """;
        var skippedEarly = new List<string>();
        Assert.Equal(earlyValidBeforeStructural, SplitValidatorsRewriter.Rewrite(earlyValidBeforeStructural, skippedEarly));
        Assert.Single(skippedEarly);

        const string unknownInvalidArg = """
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Borrowing;

            internal sealed class BorrowCopyCommand
            {
                public string? BorrowerName { get; init; }
            }

            internal sealed class BorrowCopyCommandValidator : ICommandValidator<BorrowCopyCommand>
            {
                private readonly ILoanWindow _window;

                internal BorrowCopyCommandValidator(ILoanWindow window) => _window = window;

                public Task<Validity> ValidateAsync(BorrowCopyCommand message, CancellationToken cancellationToken = default)
                {
                    if (!_window.IsOpen(message))
                    {
                        return Task.FromResult(Validity.Invalid(_window.BuildFailures()));
                    }

                    return Task.FromResult(Validity.Valid);
                }
            }

            internal interface ILoanWindow
            {
                bool IsOpen(BorrowCopyCommand message);
                List<ValidationFailure> BuildFailures();
            }
            """;
        var skippedArg = new List<string>();
        Assert.Equal(unknownInvalidArg, SplitValidatorsRewriter.Rewrite(unknownInvalidArg, skippedArg));
        Assert.Single(skippedArg);
    }

    /// <summary>Standard CRUD methods with standard bodies are deleted while a custom query method stays verbatim, and the result compiles.</summary>
    [Fact]
    public void PartializeRepositoriesRemovesStandardCrudAndKeepsCustomQueries()
    {
        const string source = RepositorySource;
        var rewritten = PartializeRepositoriesRewriter.Rewrite(source);

        Assert.Contains("partial class LoanRepository", rewritten);
        Assert.DoesNotContain("GetByIdAsync", rewritten);
        Assert.DoesNotContain("public void Store", rewritten);
        Assert.Contains("FindOverdueAsync", rewritten);
        AssertCompiles(rewritten);
    }

    /// <summary>A standard-named method with a custom body is kept; only the class becomes partial.</summary>
    [Fact]
    public void PartializeRepositoriesKeepsCustomBodyWithStandardName()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Persistence;

            internal sealed class Loan
            {
                internal required LoanId Id { get; init; }
            }

            internal readonly record struct LoanId(Guid Value);

            internal sealed class LoanRepository
            {
                public Task<Loan> GetByIdAsync(LoanId id, CancellationToken cancellationToken)
                {
                    var found = new List<Loan>();
                    return Task.FromResult(found[0]);
                }
            }
            """;
        var rewritten = PartializeRepositoriesRewriter.Rewrite(source);

        Assert.Contains("partial class LoanRepository", rewritten);
        Assert.Contains("public Task<Loan> GetByIdAsync", rewritten);
        Assert.Contains("var found = new List<Loan>();", rewritten);
    }

    /// <summary>The configured repository prefix renames the class and its references; an unset target renames nothing.</summary>
    [Fact]
    public void PartializeRepositoriesRenamesToConfiguredPrefix()
    {
        Assert.Equal(
            "MartenLoanRepository",
            PartializeRepositoriesRewriter.DesiredNameOf(
                "LoanRepository",
                new PartializeRepositoriesRewriter.PrefixOptions(true, "Marten", false, null)));
        Assert.Equal(
            "LoanRepository",
            PartializeRepositoriesRewriter.DesiredNameOf(
                "MartenLoanRepository",
                new PartializeRepositoriesRewriter.PrefixOptions(true, "", false, null)));
        Assert.Null(PartializeRepositoriesRewriter.DesiredNameOf(
            "LoanRepository",
            new PartializeRepositoriesRewriter.PrefixOptions(false, null, false, null)));

        var rewritten = PartializeRepositoriesRewriter.Rewrite(
            RepositorySource,
            new Dictionary<string, string>(StringComparer.Ordinal) { ["LoanRepository"] = "MartenLoanRepository" });
        Assert.Contains("class MartenLoanRepository", rewritten);
        AssertCompiles(rewritten);
    }

    /// <summary>Inline audit calls move into a ConfigureAudit companion; handler and companion compile together.</summary>
    [Fact]
    public void ExtractAuditHooksMovesCallsToCompanion()
    {
        var (rewritten, companion, handlerName) = ExtractAuditHooksRewriter.Rewrite(HandlerSource());

        Assert.Equal("BorrowCopyCommandHandler", handlerName);
        Assert.Contains("ConfigureAudit(command, loan, _audit);", rewritten);
        Assert.DoesNotContain("_audit.WithProperty", rewritten);
        Assert.Contains("partial void ConfigureAudit(BorrowCopyCommand command, Loan loan, IAuditScope auditScope);", rewritten);
        Assert.NotNull(companion);
        Assert.Contains("partial void ConfigureAudit(BorrowCopyCommand command, Loan loan, IAuditScope auditScope)", companion);
        Assert.Contains("auditScope.WithProperty(\"loanId\", loan.Id);", companion);
        AssertCompiles(HandlerContracts, rewritten, companion!);
    }

    /// <summary>A handler without inline audit calls is untouched and produces no companion.</summary>
    [Fact]
    public void ExtractAuditHooksSkipsHandlerWithoutAuditCalls()
    {
        var source = HandlerSource().Replace("        _audit.WithProperty(\"loanId\", loan.Id);\n", "", StringComparison.Ordinal);
        var (rewritten, companion, _) = ExtractAuditHooksRewriter.Rewrite(source);
        Assert.Equal(source, rewritten);
        Assert.Null(companion);
    }

    /// <summary>An audit call reading a local other than the message and the aggregate keeps the handler untouched.</summary>
    [Fact]
    public void ExtractAuditHooksSkipsCallsReadingUnmovedLocals()
    {
        var source = HandlerSource().Replace(
            "        _audit.WithProperty(\"loanId\", loan.Id);",
            "        var reason = command.BorrowerName;\n        _audit.WithProperty(\"reason\", reason);",
            StringComparison.Ordinal);
        var skipped = new List<string>();
        var (rewritten, companion, _) = ExtractAuditHooksRewriter.Rewrite(source, skipped);
        Assert.Equal(source, rewritten);
        Assert.Null(companion);
        Assert.Contains("other than the message", Assert.Single(skipped));
    }

    /// <summary>The fix command rewrites a consumer file for the messages mode and reports the change.</summary>
    [Fact]
    public void FixCommandMessagesModeRewritesConsumerFiles()
    {
        using var temp = TestCli.Temp("fix-messages");
        WriteProject(temp.Path);
        WriteCs(temp.Path, "src/App/BorrowCopyCommand.cs", """
            namespace Library.Borrowing;

            internal sealed record BorrowCopyCommand(string BorrowerName, int Copies);
            """);
        var usage = WriteCs(temp.Path, "src/App/Maker.cs", """
            using Library.Borrowing;

            namespace Library.Borrowing;

            internal static class Maker
            {
                internal static BorrowCopyCommand Make(string borrower) => new BorrowCopyCommand(borrower, 2);
            }
            """);

        var result = TestCli.Run("fix", "--messages-to-init", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("--messages-to-init", result.Stdout);
        Assert.Contains("new BorrowCopyCommand { BorrowerName = borrower, Copies = 2 }", File.ReadAllText(usage));
    }

    /// <summary>A dry run reports the change without writing the file.</summary>
    [Fact]
    public void FixCommandDryRunLeavesFilesUnchanged()
    {
        using var temp = TestCli.Temp("fix-dry");
        WriteProject(temp.Path);
        WriteCs(temp.Path, "src/App/BorrowCopyCommand.cs", """
            namespace Library.Borrowing;

            internal sealed record BorrowCopyCommand(string BorrowerName, int Copies);
            """);
        var usage = WriteCs(temp.Path, "src/App/Maker.cs", """
            using Library.Borrowing;

            namespace Library.Borrowing;

            internal static class Maker
            {
                internal static BorrowCopyCommand Make(string borrower) => new BorrowCopyCommand(borrower, 2);
            }
            """);
        var before = File.ReadAllText(usage);

        var result = TestCli.Run("fix", "--messages-to-init", "--dry-run", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("would change", result.Stdout);
        Assert.Equal(before, File.ReadAllText(usage));
    }

    /// <summary>The extract-audit-hooks mode writes the companion file beside the handler.</summary>
    [Fact]
    public void FixCommandExtractAuditWritesCompanionFile()
    {
        using var temp = TestCli.Temp("fix-audit");
        WriteProject(temp.Path);
        var handler = WriteCs(temp.Path, "src/App/BorrowCopyCommandHandler.cs", HandlerSource());

        var result = TestCli.Run("fix", "--extract-audit-hooks", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("ConfigureAudit(command, loan, _audit);", File.ReadAllText(handler));
        var companion = Path.Combine(temp.Path, "src", "App", "BorrowCopyCommandHandler.ConfigureAudit.cs");
        Assert.True(File.Exists(companion), $"Expected companion at {companion}; output was: {result.Stdout} {result.Stderr}");
        Assert.Contains("auditScope.WithProperty", File.ReadAllText(companion));
    }

    /// <summary>Running fix without a mode, or with two modes, is a usage error.</summary>
    [Fact]
    public void FixCommandRequiresExactlyOneMode()
    {
        using var temp = TestCli.Temp("fix-mode");
        WriteProject(temp.Path);

        var none = TestCli.Run("fix", "--root", temp.Path);
        Assert.Equal(2, none.Status);

        var two = TestCli.Run("fix", "--messages-to-init", "--split-validators", "--root", temp.Path);
        Assert.Equal(2, two.Status);
    }

    /// <summary>Builds the hand-written validator source, with or without its custom check.</summary>
    /// <param name="custom">Whether the custom window check is present.</param>
    /// <returns>The validator source text.</returns>
    static string ValidatorSource(bool custom)
    {
        var customBlock = custom
            ? """

                if (!_window.IsOpen(message))
                {
                    failures.Add(new ValidationFailure("closed"));
                    return Task.FromResult(Validity.Invalid(failures));
                }
            """
            : "";
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Borrowing;

            internal sealed class BorrowCopyCommand
            {
                public string? BorrowerName { get; init; }
            }

            internal sealed class BorrowCopyCommandValidator : ICommandValidator<BorrowCopyCommand>
            {
                private readonly ILoanWindow _window;

                internal BorrowCopyCommandValidator(ILoanWindow window) => _window = window;

                public Task<Validity> ValidateAsync(BorrowCopyCommand message, CancellationToken cancellationToken = default)
                {
                    ArgumentNullException.ThrowIfNull(message);
                    var failures = new List<ValidationFailure>();

                    if (string.IsNullOrWhiteSpace(message.BorrowerName))
                    {
                        failures.Add(new ValidationFailure("required"));
                    }
            {{customBlock}}
                    return Task.FromResult(failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures));
                }
            }

            internal interface ILoanWindow
            {
                bool IsOpen(BorrowCopyCommand message);
            }
            """;
    }

    /// <summary>The hand-written handler source with one inline audit call.</summary>
    /// <returns>The handler source text.</returns>
    static string HandlerSource() => """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using LiteBus.Auditing.Abstractions;

        namespace Library.Borrowing;

        internal sealed class BorrowCopyCommand
        {
            public required string BorrowerName { get; init; }
        }

        internal sealed record BorrowCopyResult;

        internal sealed class Loan
        {
            internal required string Id { get; init; }

            internal void Approve()
            {
            }
        }

        internal interface ILoanRepository
        {
            Task<Loan> GetByIdAsync(string id, CancellationToken cancellationToken);
        }

        internal sealed class BorrowCopyCommandHandler : ICommandHandler<BorrowCopyCommand, BorrowCopyResult>
        {
            private readonly ILoanRepository _loans;
            private readonly IAuditScope _audit;

            internal BorrowCopyCommandHandler(ILoanRepository loans, IAuditScope audit)
            {
                _loans = loans;
                _audit = audit;
            }

            public async Task<BorrowCopyResult> HandleAsync(BorrowCopyCommand command, CancellationToken cancellationToken)
            {
                Loan loan = await _loans.GetByIdAsync(command.BorrowerName, cancellationToken);
                loan.Approve();
                _audit.WithProperty("loanId", loan.Id);
                return new BorrowCopyResult();
            }
        }
        """;

    /// <summary>Writes a minimal consumer project file under the temp root.</summary>
    /// <param name="root">The temp consumer root.</param>
    static void WriteProject(string root)
    {
        var folder = Path.Combine(root, ".litespec");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "project.yaml"),
            "size: small\nshape: server\nstacks:\n  - dotnet\n");
    }

    /// <summary>Writes one C# file under the root and returns its path.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="relative">The forward-slash file path under the root.</param>
    /// <param name="text">The file text.</param>
    /// <returns>The full file path.</returns>
    static string WriteCs(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>Compiles the given sources together and fails when any error diagnostic appears.</summary>
    /// <param name="sources">The C# sources.</param>
    static void AssertCompiles(params string[] sources)
    {
        var trusted = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        var references = trusted.Split(Path.PathSeparator)
            .Where(path => path.EndsWith(".dll", StringComparison.Ordinal))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToList();
        var trees = sources.Select(source => CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)).Cast<SyntaxTree>().ToList();
        var compilation = CSharpCompilation.Create(
            "FixCodemodProbe",
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(errors.Count == 0, $"Expected no compile errors, got:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
    }
}
