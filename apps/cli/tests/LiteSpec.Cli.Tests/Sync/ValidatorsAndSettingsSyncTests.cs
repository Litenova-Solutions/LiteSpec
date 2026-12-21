using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> emits structural validators and typed settings accessors enforcing all declared rules.</summary>
public sealed class ValidatorsAndSettingsSyncTests
{
    private const string SharedTestContracts = """
        #pragma warning disable CS1591
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Messaging.Abstractions
        {
            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
            public sealed class MessageContractAttribute(string name, int version) : Attribute
            {
                public string Name { get; } = name;
                public int Version { get; } = version;
            }

            public sealed record ValidationFailure(string ErrorMessage, string PropertyName, string ErrorCode);

            public sealed class Validity
            {
                public static Validity Valid { get; } = new(true, []);
                public bool IsValid { get; }
                public IReadOnlyList<ValidationFailure> Failures { get; }

                private Validity(bool isValid, IReadOnlyList<ValidationFailure> failures)
                {
                    IsValid = isValid;
                    Failures = failures;
                }

                public static Validity Invalid(IReadOnlyList<ValidationFailure> failures) => new(false, failures);
            }
        }

        namespace LiteBus.Commands.Abstractions
        {
            using LiteBus.Messaging.Abstractions;

            public interface ICommand<out TResult>;

            public interface ICommandValidator<in TCommand>
            {
                Task<Validity> ValidateAsync(TCommand command, CancellationToken cancellationToken = default);
            }
        }

        namespace LiteBus.Queries.Abstractions
        {
            using LiteBus.Messaging.Abstractions;

            public interface IQuery<out TResult>;

            public interface IQueryValidator<in TQuery>
            {
                Task<Validity> ValidateAsync(TQuery query, CancellationToken cancellationToken = default);
            }
        }

        namespace Library.Kernel.Values
        {
            public interface ITypedId
            {
                Guid Value { get; }
            }

            public readonly record struct Money(decimal Amount, string Currency);
        }
        """;

    [Fact]
    public void CommandValidatorCompilesAndEnforcesAllStructuralChecksAndValidateCrossFieldRules()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: typed-ids
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var useCaseFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "aggregates",
            "loans",
            "use-cases",
            "submit-claim",
            "submit-claim.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(useCaseFile)!);
        File.WriteAllText(
            useCaseFile,
            """
            type: use-case
            id: use-case/lending.submit-claim
            title: Submit claim
            summary: Files a library damage claim with receipt and line items.
            kind: command
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan being claimed.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            - name: correlationId
              meaning: Caller correlation identifier.
              type: id
              identifies: term/lending.correlation
              required: true
              origin: caller
              classification: internal
            - name: reason
              meaning: Claim reason text.
              type: text
              required: true
              origin: caller
              classification: internal
            - name: channel
              meaning: Submission channel.
              type: choice
              choices:
              - desk
              - portal
              required: true
              origin: caller
              classification: internal
            - name: receipt
              meaning: Scanned PDF receipt.
              type: file
              contentTypes:
              - application/pdf
              maxSize: 5 KB
              required: true
              origin: caller
              classification: internal
            - name: lines
              meaning: Claimed line items.
              type: list
              required: true
              origin: caller
              classification: internal
              items:
                unique:
                - itemCode
                fields:
                - name: itemCode
                  type: text
                  required: true
                  meaning: Line item code.
                - name: details
                  type: object
                  required: true
                  meaning: Line details group.
                  fields:
                  - name: description
                    type: text
                    required: true
                    meaning: Item description.
                  - name: kind
                    type: choice
                    choices:
                    - repair
                    - replace
                    required: true
                    meaning: Replacement kind.
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators"));
        var supportFiles = plan.Files
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages")).Files)
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "typed-ids")).Files)
            .ToList();
        Assert.Empty(plan.Errors);

        var validatorFile = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SubmitClaimCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed partial class SubmitClaimCommandValidator : ICommandValidator<SubmitClaimCommand>", validatorFile.Content);
        Assert.Contains("private const long MaxReceiptBytes = 5120L;", validatorFile.Content);
        Assert.Contains("ValidateCrossFieldRules(message, failures);", validatorFile.Content);
        Assert.Contains("failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures)", validatorFile.Content);

        var additionalHook = """
            #nullable enable
            using System.Collections.Generic;
            using LiteBus.Messaging.Abstractions;
            using Library.Lending.Application.UseCases.Loans.SubmitClaim.Inputs;

            namespace Library.Lending.Application.UseCases.Loans.SubmitClaim;

            internal sealed partial class SubmitClaimCommandValidator
            {
                partial void ValidateCrossFieldRules(SubmitClaimCommand message, List<ValidationFailure> failures)
                {
                    if (message.Reason == "forbidden-word")
                    {
                        failures.Add(new ValidationFailure("Reason cannot be forbidden-word.", nameof(message.Reason), "custom-reason"));
                    }
                }
            }
            """;

        var sources = new List<string> { SharedTestContracts, validatorFile.Content, additionalHook };
        sources.AddRange(supportFiles
            .Where(file => file.AbsolutePath.EndsWith("LoanId.generated.cs", StringComparison.Ordinal)
                || file.AbsolutePath.Contains("SubmitClaim", StringComparison.Ordinal)
                && !file.AbsolutePath.EndsWith("SubmitClaimCommandValidator.generated.cs", StringComparison.Ordinal))
            .Select(file => file.Content));

        var assembly = CompileProbe("ValidatorsProbe", sources.ToArray());
        var loanIdType = assembly.GetType("Library.Lending.Domain.Loans.Identifiers.LoanId")!;
        var loanId = loanIdType.GetMethod("New")!.Invoke(null, null)!;
        var emptyLoanId = Activator.CreateInstance(loanIdType)!;

        var rowDetailsType = assembly.GetType("Library.Lending.Application.UseCases.Loans.SubmitClaim.Inputs.SubmitClaimCommandLineRowDetails")!;
        var rowType = assembly.GetType("Library.Lending.Application.UseCases.Loans.SubmitClaim.Inputs.SubmitClaimCommandLineRow")!;
        var cmdType = assembly.GetType("Library.Lending.Application.UseCases.Loans.SubmitClaim.Inputs.SubmitClaimCommand")!;
        var validatorType = assembly.GetType("Library.Lending.Application.UseCases.Loans.SubmitClaim.SubmitClaimCommandValidator")!;
        var validator = Activator.CreateInstance(validatorType)!;

        var validDetails = Activator.CreateInstance(rowDetailsType, "Cover torn", "repair")!;
        var validRow = Activator.CreateInstance(rowType, "ITEM-1", validDetails)!;
        var validRows = CreateTypedList(rowType, validRow);
        var pdfBytes = "%PDF-1.4 sample"u8.ToArray();

        // Positive case: all structural rules satisfied -> Validity.Valid.
        var validCommand = Activator.CreateInstance(
            cmdType,
            loanId,
            Guid.NewGuid(),
            "Damaged spine",
            "desk",
            pdfBytes,
            validRows)!;
        var (isValid, failures) = RunValidateAsync(validator, validCommand);
        Assert.True(isValid, string.Join("; ", failures));
        Assert.Empty(failures);

        // Negative case: empty typed ID, empty Guid, blank text, bad choice, oversized non-PDF file, duplicate unique row, missing nested field, and custom ValidateCrossFieldRules failure.
        var badDetails = Activator.CreateInstance(rowDetailsType, " ", "unknown-kind")!;
        var dupRow1 = Activator.CreateInstance(rowType, "DUP-1", validDetails)!;
        var dupRow2 = Activator.CreateInstance(rowType, "DUP-1", badDetails)!;
        var badRows = CreateTypedList(rowType, dupRow1, dupRow2);
        var oversizedBadBytes = new byte[6000];
        var invalidCommand = Activator.CreateInstance(
            cmdType,
            emptyLoanId,
            Guid.Empty,
            "   ",
            "fax",
            oversizedBadBytes,
            badRows)!;
        var (badValid, badFailures) = RunValidateAsync(validator, invalidCommand);
        Assert.False(badValid);
        Assert.Contains(badFailures, f => f.PropertyName == "LoanId" && f.ErrorCode == "required");
        Assert.Contains(badFailures, f => f.PropertyName == "CorrelationId" && f.ErrorCode == "required");
        Assert.Contains(badFailures, f => f.PropertyName == "Reason" && f.ErrorCode == "required");
        Assert.Contains(badFailures, f => f.PropertyName == "Channel" && f.ErrorCode == "invalid-choice");
        Assert.Contains(badFailures, f => f.PropertyName == "Receipt" && f.ErrorCode == "file-too-large");
        Assert.Contains(badFailures, f => f.PropertyName == "Receipt" && f.ErrorCode == "invalid-content-type");
        Assert.Contains(badFailures, f => f.PropertyName == "Lines[1]" && f.ErrorCode == "duplicate");
        Assert.Contains(badFailures, f => f.PropertyName == "Lines[1].Details.Description" && f.ErrorCode == "required");
        Assert.Contains(badFailures, f => f.PropertyName == "Lines[1].Details.Kind" && f.ErrorCode == "invalid-choice");

        // ValidateCrossFieldRules hook runs even when structural checks pass.
        var hookCommand = Activator.CreateInstance(
            cmdType,
            loanId,
            Guid.NewGuid(),
            "forbidden-word",
            "portal",
            pdfBytes,
            validRows)!;
        var (hookValid, hookFailures) = RunValidateAsync(validator, hookCommand);
        Assert.False(hookValid);
        Assert.Contains(hookFailures, f => f.PropertyName == "Reason" && f.ErrorCode == "custom-reason");
    }

    /// <summary>A hand-written command whose declared identity properties are a typed identifier, a Guid, and a nullable typed identifier emits presence checks matching those declared types and compiles cleanly.</summary>
    [Fact]
    public void HandWrittenTypedIdPropertyEmitsDefaultPresenceCheckAndCompiles()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var handWrittenCommand = """
            #pragma warning disable CS1591
            #nullable enable
            using System;

            namespace Library.Lending.Application.UseCases.Loans.ClaimTicket.Inputs;

            internal sealed record ClaimTicketCommand(TicketId Ticket, Guid CorrelationId, TicketId? BackupTicket);

            public readonly record struct TicketId(Guid Value)
            {
                public static TicketId New() => new(Guid.NewGuid());
            }
            """;
        var inputsFolder = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "UseCases",
            "Loans",
            "ClaimTicket",
            "Inputs");
        Directory.CreateDirectory(inputsFolder);
        File.WriteAllText(Path.Combine(inputsFolder, "ClaimTicketCommand.cs"), handWrittenCommand);

        var useCaseFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "aggregates",
            "loans",
            "use-cases",
            "claim-ticket",
            "claim-ticket.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(useCaseFile)!);
        File.WriteAllText(
            useCaseFile,
            """
            type: use-case
            id: use-case/lending.claim-ticket
            title: Claim ticket
            summary: Files a ticket claim.
            kind: command
            via:
            - entry-point/library-app
            inputs:
            - name: ticket
              meaning: The ticket being claimed.
              type: id
              held: opaque
              required: true
              origin: caller
              classification: internal
            - name: correlationId
              meaning: Caller correlation identifier.
              type: id
              required: true
              origin: caller
              classification: internal
            - name: backupTicket
              meaning: The backup ticket being claimed.
              type: id
              held: opaque
              required: true
              origin: caller
              classification: internal
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators"));
        Assert.Empty(plan.Errors);

        var validatorFile = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("ClaimTicketCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("if (message.Ticket == default)", validatorFile.Content);
        Assert.DoesNotContain("message.Ticket == Guid.Empty", validatorFile.Content);
        Assert.Contains("if (message.CorrelationId == Guid.Empty)", validatorFile.Content);
        Assert.Contains("if (message.BackupTicket is null || message.BackupTicket == default)", validatorFile.Content);

        var assembly = CompileProbe(
            "HandWrittenTypedIdValidatorProbe",
            [SharedTestContracts, validatorFile.Content, handWrittenCommand]);
        var ticketIdType = assembly.GetType("Library.Lending.Application.UseCases.Loans.ClaimTicket.Inputs.TicketId")!;
        var ticketId = ticketIdType.GetMethod("New")!.Invoke(null, null)!;
        var cmdType = assembly.GetType("Library.Lending.Application.UseCases.Loans.ClaimTicket.Inputs.ClaimTicketCommand")!;
        var validatorType = assembly.GetType("Library.Lending.Application.UseCases.Loans.ClaimTicket.ClaimTicketCommandValidator")!;
        var validator = Activator.CreateInstance(validatorType)!;

        var validCommand = Activator.CreateInstance(cmdType, ticketId, Guid.NewGuid(), ticketId)!;
        var (isValid, failures) = RunValidateAsync(validator, validCommand);
        Assert.True(isValid, string.Join("; ", failures));
        Assert.Empty(failures);

        var invalidCommand = Activator.CreateInstance(
            cmdType,
            Activator.CreateInstance(ticketIdType)!,
            Guid.Empty,
            null)!;
        var (badValid, badFailures) = RunValidateAsync(validator, invalidCommand);
        Assert.False(badValid);
        Assert.Contains(badFailures, f => f.PropertyName == "Ticket" && f.ErrorCode == "required");
        Assert.Contains(badFailures, f => f.PropertyName == "CorrelationId" && f.ErrorCode == "required");
        Assert.Contains(badFailures, f => f.PropertyName == "BackupTicket" && f.ErrorCode == "required");
    }

    [Fact]
    public void QueryValidatorRendersIQueryValidatorAndSkipsEmptyOrOverriddenValidators()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        // Query with choice input -> gets IQueryValidator<TQuery>.
        var searchFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "use-cases",
            "search-catalog",
            "search-catalog.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(searchFile)!);
        File.WriteAllText(
            searchFile,
            """
            type: use-case
            id: use-case/lending.search-catalog
            title: Search catalog
            summary: Searches catalog items by status.
            kind: query
            via:
            - entry-point/library-app
            inputs:
            - name: status
              meaning: Optional status filter.
              type: choice
              choices:
              - available
              - checked-out
              required: false
              origin: caller
              classification: internal
            """);

        // Query with zero structural rules and no ValidateCrossFieldRules -> omitted.
        var emptyFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "use-cases",
            "empty-status",
            "empty-status.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(emptyFile)!);
        File.WriteAllText(
            emptyFile,
            """
            type: use-case
            id: use-case/lending.empty-status
            title: Empty status
            summary: Returns empty status.
            kind: query
            via:
            - entry-point/library-app
            """);

        // Query with zero structural rules but hand-written ValidateCrossFieldRules -> emitted.
        var pingFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "use-cases",
            "ping-lending",
            "ping-lending.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(pingFile)!);
        File.WriteAllText(
            pingFile,
            """
            type: use-case
            id: use-case/lending.ping-lending
            title: Ping lending
            summary: Returns lending status.
            kind: query
            via:
            - entry-point/library-app
            """);

        // Hand-written full validator on BorrowCopy overrides generated validator.
        var borrowDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "UseCases",
            "Loans",
            "BorrowCopy");
        Directory.CreateDirectory(borrowDir);
        File.WriteAllText(
            Path.Combine(borrowDir, "BorrowCopyCommandValidator.cs"),
            """
            namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;

            internal sealed class BorrowCopyCommandValidator
            {
            }
            """);

        // Hand-written partial companion implementing ValidateCrossFieldRules on a no-input query still keeps generated validator active.
        var pingValidatorDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "UseCases",
            "Module",
            "PingLending");
        Directory.CreateDirectory(pingValidatorDir);
        File.WriteAllText(
            Path.Combine(pingValidatorDir, "PingLendingQueryValidator.cs"),
            """
            using System.Collections.Generic;
            using LiteBus.Messaging.Abstractions;
            using Library.Lending.Application.UseCases.Module.PingLending.Inputs;

            namespace Library.Lending.Application.UseCases.Module.PingLending;

            internal sealed partial class PingLendingQueryValidator
            {
                partial void ValidateCrossFieldRules(PingLendingQuery message, List<ValidationFailure> failures)
                {
                }
            }
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators"));
        var supportFiles = plan.Files
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages")).Files)
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "typed-ids")).Files)
            .ToList();
        Assert.Empty(plan.Errors);

        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.EndsWith("BorrowCopyCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.EndsWith("EmptyStatusQueryValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, f => f.AbsolutePath.EndsWith("PingLendingQueryValidator.generated.cs", StringComparison.Ordinal));

        var queryValidator = Assert.Single(
            plan.Files,
            f => f.AbsolutePath.EndsWith("SearchCatalogQueryValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed partial class SearchCatalogQueryValidator : IQueryValidator<SearchCatalogQuery>", queryValidator.Content);

        var sources = new List<string> { SharedTestContracts, queryValidator.Content };
        sources.AddRange(supportFiles
            .Where(f => f.AbsolutePath.Contains("SearchCatalog", StringComparison.Ordinal)
                && !f.AbsolutePath.EndsWith("SearchCatalogQueryValidator.generated.cs", StringComparison.Ordinal))
            .Select(f => f.Content));

        var assembly = CompileProbe("QueryValidatorProbe", sources.ToArray());
        var queryType = assembly.GetType("Library.Lending.Application.UseCases.Module.SearchCatalog.Inputs.SearchCatalogQuery")!;
        var validatorType = assembly.GetType("Library.Lending.Application.UseCases.Module.SearchCatalog.SearchCatalogQueryValidator")!;
        var validator = Activator.CreateInstance(validatorType)!;

        // Null optional choice is valid; allowed choice is valid; disallowed choice is invalid.
        Assert.True(RunValidateAsync(validator, Activator.CreateInstance(queryType, [null])!).IsValid);
        Assert.True(RunValidateAsync(validator, Activator.CreateInstance(queryType, ["available"])!).IsValid);
        var bad = RunValidateAsync(validator, Activator.CreateInstance(queryType, ["archived"])!);
        Assert.False(bad.IsValid);
        Assert.Contains(bad.Failures, f => f.PropertyName == "Status" && f.ErrorCode == "invalid-choice");
    }

    [Fact]
    public void ValidatorReportsSyncErrorsForInvalidMaxSizeOrMissingUniqueField()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var useCaseFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "use-cases",
            "bad-upload",
            "bad-upload.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(useCaseFile)!);
        File.WriteAllText(
            useCaseFile,
            """
            type: use-case
            id: use-case/lending.bad-upload
            title: Bad upload
            summary: Tests invalid file size and missing unique key.
            kind: command
            inputs:
            - name: attachment
              meaning: Uploaded file.
              type: file
              contentTypes:
              - application/pdf
              maxSize: 5 TB
              required: true
              origin: caller
              classification: internal
            - name: rows
              meaning: Line rows.
              type: list
              required: true
              origin: caller
              classification: internal
              items:
                unique:
                - missingField
                fields:
                - name: code
                  type: text
                  required: true
                  meaning: Row code.
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators"));

        Assert.Contains(plan.Errors, e => e.Contains("invalid maxSize '5 TB'", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, e => e.Contains("missingField", StringComparison.Ordinal));
    }

    [Fact]
    public void SettingsAccessorsCompileAndEnforceRefuseTruncateDegradeAndDefaultsAtReadTime()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: settings-accessors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        WriteSetting(
            temp.Path,
            "max-renewals",
            """
            type: setting
            id: setting/lending.max-renewals
            title: Max renewals
            meaning: Maximum times a loan can be renewed.
            value:
              type: integer
              default: 5
              range: 1-10
              unit: renewals
              outOfRange: refuse
            setBy: operator
            configurationPath: Lending:MaxRenewals
            """);

        WriteSetting(
            temp.Path,
            "reminder-delay",
            """
            type: setting
            id: setting/lending.reminder-delay
            title: Reminder delay
            meaning: Wait before sending an overdue reminder.
            value:
              type: duration
              default: PT15M
              range: PT1M-PT24H
              unit: minutes
              outOfRange: truncate
            setBy: operator
            configurationPath: Lending:Notifications:ReminderDelay
            """);

        WriteSetting(
            temp.Path,
            "grace-fee-cap",
            """
            type: setting
            id: setting/lending.grace-fee-cap
            title: Grace fee cap
            meaning: Maximum capped overdue fee.
            value:
              type: money
              default:
                amount: 25.00
                currency: EUR
              bounds:
                min: 0
                max: 500
                inclusive: false
              outOfRange: degrade
            setBy: tenant
            """);

        WriteSetting(
            temp.Path,
            "overdue-mode",
            """
            type: setting
            id: setting/lending.overdue-mode
            title: Overdue mode
            meaning: Overdue enforcement mode.
            value:
              type: choice
              default: strict
              choices:
              - strict
              - lenient
              outOfRange: degrade
            setBy: tenant
            """);

        WriteSetting(
            temp.Path,
            "fast-checkout",
            """
            type: setting
            id: setting/lending.fast-checkout
            title: Fast checkout
            meaning: Enables streamlined self-checkout.
            value:
              type: boolean
            setBy: product
            rollout:
              kind: feature-flag
              defaultEnabled: true
              expiresOn: 2026-06-01
              owner: lending-team
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "settings-accessors"));
        Assert.Empty(plan.Errors);
        Assert.Equal(5, plan.Files.Count);

        var maxRenewalsFile = Assert.Single(plan.Files, f => f.AbsolutePath.EndsWith("MaxRenewalsSettingAccessor.generated.cs", StringComparison.Ordinal));
        Assert.Contains("public const string SectionName = \"Lending\";", maxRenewalsFile.Content);
        Assert.Contains("public const string ConfigurationPath = \"Lending:MaxRenewals\";", maxRenewalsFile.Content);
        Assert.Contains("/// <implements>setting/lending.max-renewals</implements>", maxRenewalsFile.Content);

        var reminderDelayFile = Assert.Single(plan.Files, f => f.AbsolutePath.EndsWith("ReminderDelaySettingAccessor.generated.cs", StringComparison.Ordinal));
        Assert.Contains("public const string SectionName = \"Lending:Notifications\";", reminderDelayFile.Content);

        var sources = new List<string> { SharedTestContracts };
        sources.AddRange(plan.Files.Select(f => f.Content));
        var assembly = CompileProbe("SettingsProbe", sources.ToArray());

        // 1. integer + outOfRange: refuse
        var maxRenewalsType = assembly.GetType("Library.Lending.Application.Settings.MaxRenewalsSettingAccessor")!;
        var resolveMaxRenewals = maxRenewalsType.GetMethod("Resolve")!;
        Assert.Equal(5, (int)resolveMaxRenewals.Invoke(null, [null])!);
        Assert.Equal(7, (int)resolveMaxRenewals.Invoke(null, [7])!);
        var ex = Assert.Throws<TargetInvocationException>(() => resolveMaxRenewals.Invoke(null, [11]));
        Assert.IsType<ArgumentOutOfRangeException>(ex.InnerException);
        var boundInstance = Activator.CreateInstance(maxRenewalsType)!;
        maxRenewalsType.GetProperty("MaxRenewals")!.SetValue(boundInstance, 3);
        Assert.Equal(3, (int)maxRenewalsType.GetMethod("Read")!.Invoke(boundInstance, null)!);

        // 2. duration + outOfRange: truncate
        var reminderType = assembly.GetType("Library.Lending.Application.Settings.ReminderDelaySettingAccessor")!;
        var resolveReminder = reminderType.GetMethod("Resolve")!;
        Assert.Equal(TimeSpan.FromMinutes(15), (TimeSpan)resolveReminder.Invoke(null, [null])!);
        Assert.Equal(TimeSpan.FromMinutes(1), (TimeSpan)resolveReminder.Invoke(null, [TimeSpan.FromSeconds(5)])!);
        Assert.Equal(TimeSpan.FromHours(24), (TimeSpan)resolveReminder.Invoke(null, [TimeSpan.FromHours(48)])!);
        Assert.Equal(TimeSpan.FromHours(2), (TimeSpan)resolveReminder.Invoke(null, [TimeSpan.FromHours(2)])!);

        // 3. money + exclusive bounds + outOfRange: degrade
        var moneyType = assembly.GetType("Library.Kernel.Values.Money")!;
        var feeCapType = assembly.GetType("Library.Lending.Application.Settings.GraceFeeCapSettingAccessor")!;
        var resolveFeeCap = feeCapType.GetMethod("Resolve")!;
        var defaultFee = resolveFeeCap.Invoke(null, [null])!;
        Assert.Equal(25m, (decimal)moneyType.GetProperty("Amount")!.GetValue(defaultFee)!);
        var atZero = Activator.CreateInstance(moneyType, 0m, "EUR")!;
        var degradedAtZero = resolveFeeCap.Invoke(null, [atZero])!;
        Assert.Equal(25m, (decimal)moneyType.GetProperty("Amount")!.GetValue(degradedAtZero)!);
        var inBounds = Activator.CreateInstance(moneyType, 100m, "EUR")!;
        var accepted = resolveFeeCap.Invoke(null, [inBounds])!;
        Assert.Equal(100m, (decimal)moneyType.GetProperty("Amount")!.GetValue(accepted)!);

        // 4. choice + outOfRange: degrade
        var modeType = assembly.GetType("Library.Lending.Application.Settings.OverdueModeSettingAccessor")!;
        var resolveMode = modeType.GetMethod("Resolve")!;
        Assert.Equal("strict", (string)resolveMode.Invoke(null, [null])!);
        Assert.Equal("lenient", (string)resolveMode.Invoke(null, ["lenient"])!);
        Assert.Equal("strict", (string)resolveMode.Invoke(null, ["invalid-mode"])!);

        // 5. boolean rollout
        var checkoutType = assembly.GetType("Library.Lending.Application.Settings.FastCheckoutSettingAccessor")!;
        Assert.True((bool)checkoutType.GetMethod("Resolve")!.Invoke(null, [null])!);
        Assert.False((bool)checkoutType.GetMethod("Resolve")!.Invoke(null, [false])!);
        var isExpired = checkoutType.GetMethod("IsRolloutExpired")!;
        Assert.False((bool)isExpired.Invoke(null, [new DateOnly(2026, 6, 1)])!);
        Assert.True((bool)isExpired.Invoke(null, [new DateOnly(2026, 6, 2)])!);
    }

    [Fact]
    public void SettingsAccessorsRejectInvalidDeclarationsAndThrowWhenDefaultMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: settings-accessors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        WriteSetting(
            temp.Path,
            "broken-range",
            """
            type: setting
            id: setting/lending.broken-range
            title: Broken range
            value:
              type: integer
              range: 50-10
              outOfRange: refuse
            setBy: product
            """);

        WriteSetting(
            temp.Path,
            "broken-policy",
            """
            type: setting
            id: setting/lending.broken-policy
            title: Broken policy
            value:
              type: integer
              default: 1
              outOfRange: panic
            setBy: product
            """);

        WriteSetting(
            temp.Path,
            "required-count",
            """
            type: setting
            id: setting/lending.required-count
            title: Required count
            value:
              type: integer
              range: 1-5
              outOfRange: refuse
            setBy: product
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "settings-accessors"));

        Assert.Contains(plan.Errors, e => e.Contains("broken-range", StringComparison.Ordinal) && e.Contains("minimum exceeds maximum", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, e => e.Contains("broken-policy", StringComparison.Ordinal) && e.Contains("outOfRange 'panic'", StringComparison.Ordinal));

        var validFile = Assert.Single(plan.Files, f => f.AbsolutePath.EndsWith("RequiredCountSettingAccessor.generated.cs", StringComparison.Ordinal));
        var assembly = CompileProbe("SettingsMissingDefaultProbe", SharedTestContracts, validFile.Content);
        var type = assembly.GetType("Library.Lending.Application.Settings.RequiredCountSettingAccessor")!;
        var ex = Assert.Throws<TargetInvocationException>(() => type.GetMethod("Resolve")!.Invoke(null, [null]));
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    /// <summary>A setting accessor without a summary falls back to a descriptive sentence naming the setting, never the bare record identifier, and opens with the unified header.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SettingsAccessorWithEmptySummaryUsesDescriptiveFallbackNotBareId()
    {
        var spec = new SettingsAccessorsRenderer.SettingAccessorSpec(
            SettingId: "setting/lending.reminder-delay",
            Module: "lending",
            Name: "reminder-delay",
            Summary: "",
            ValueType: "integer",
            UseInt64: false,
            HasDefault: true,
            DefaultLiteral: "5",
            Unit: null,
            Choices: [],
            Bounds: null,
            OutOfRange: "refuse",
            SetBy: "operator",
            ConfigurationPath: null,
            RolloutExpiresOn: null);

        var text = SettingsAccessorsRenderer.RenderDotnet(spec, "Library.Lending.Application.Settings", "Library");

        Assert.StartsWith("// Written by litespec sync from the records. Edit the records, then run litespec sync.\n// <auto-generated/>\n#nullable enable\n", text);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.Contains("<summary>Typed accessor for the reminder-delay setting (setting/lending.reminder-delay).</summary>", text);
        Assert.DoesNotContain("<summary>setting/lending.reminder-delay</summary>", text);
        Assert.DoesNotContain("using System;", text);
        Assert.DoesNotContain("using System.Collections.Generic;", text);
    }

    /// <summary>A money setting accessor keeps the Kernel.Values using its body needs after trimming.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SettingsAccessorMoneyKeepsKernelValuesUsing()
    {
        var spec = new SettingsAccessorsRenderer.SettingAccessorSpec(
            SettingId: "setting/lending.money-cap",
            Module: "lending",
            Name: "money-cap",
            Summary: "Money cap.",
            ValueType: "money",
            UseInt64: false,
            HasDefault: true,
            DefaultLiteral: "new Money(10m, \"USD\")",
            Unit: null,
            Choices: [],
            Bounds: null,
            OutOfRange: "refuse",
            SetBy: "operator",
            ConfigurationPath: null,
            RolloutExpiresOn: null);

        var text = SettingsAccessorsRenderer.RenderDotnet(spec, "Library.Lending.Application.Settings", "Library");

        Assert.Contains("using Library.Kernel.Values;", text);
    }

    [Fact]
    public void ValidatorHandlesScalarFileAndChoiceListsCompositeUniqueKeysAndObjectInputs()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var useCaseFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "use-cases",
            "bulk-attach",
            "bulk-attach.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(useCaseFile)!);
        File.WriteAllText(
            useCaseFile,
            """
            type: use-case
            id: use-case/lending.bulk-attach
            title: Bulk attach
            summary: Attaches scanned files, unique tags, composite rows, and metadata object.
            kind: command
            inputs:
            - name: scans
              meaning: Scanned PNG attachments.
              type: list
              required: true
              origin: caller
              classification: internal
              items:
                type: file
                contentTypes:
                - image/png
                maxSize: 1 KB
            - name: tags
              meaning: Unique tag choices.
              type: list
              required: true
              origin: caller
              classification: internal
              items:
                type: choice
                choices:
                - urgent
                - damage
                unique: true
            - name: entries
              meaning: Composite-keyed entries.
              type: list
              required: true
              origin: caller
              classification: internal
              items:
                unique:
                - category
                - code
                fields:
                - name: category
                  type: text
                  required: true
                  meaning: Entry category.
                - name: code
                  type: text
                  required: true
                  meaning: Entry code.
            - name: metadata
              meaning: Optional metadata group.
              type: object
              required: false
              origin: caller
              classification: internal
              fields:
              - name: source
                type: text
                required: true
                meaning: Source label.
              - name: priority
                type: choice
                choices:
                - normal
                - high
                required: true
                meaning: Priority choice.
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators"));
        var supportFiles = plan.Files
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages")).Files)
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "typed-ids")).Files)
            .ToList();
        Assert.Empty(plan.Errors);

        var validatorFile = Assert.Single(
            plan.Files,
            f => f.AbsolutePath.EndsWith("BulkAttachCommandValidator.generated.cs", StringComparison.Ordinal));

        var sources = new List<string> { SharedTestContracts, validatorFile.Content };
        sources.AddRange(supportFiles
            .Where(f => f.AbsolutePath.Contains("BulkAttach", StringComparison.Ordinal)
                && !f.AbsolutePath.EndsWith("BulkAttachCommandValidator.generated.cs", StringComparison.Ordinal))
            .Select(f => f.Content));

        var assembly = CompileProbe("ValidatorsCompositeProbe", sources.ToArray());
        var entryType = assembly.GetType("Library.Lending.Application.UseCases.Loans.BulkAttach.Inputs.BulkAttachCommandEntryRow")
            ?? assembly.GetType("Library.Lending.Application.UseCases.Module.BulkAttach.Inputs.BulkAttachCommandEntryRow")!;
        var metaType = assembly.GetType("Library.Lending.Application.UseCases.Module.BulkAttach.Inputs.BulkAttachCommandMetadata")!;
        var cmdType = assembly.GetType("Library.Lending.Application.UseCases.Module.BulkAttach.Inputs.BulkAttachCommand")!;
        var validatorType = assembly.GetType("Library.Lending.Application.UseCases.Module.BulkAttach.BulkAttachCommandValidator")!;
        var validator = Activator.CreateInstance(validatorType)!;

        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 };
        var validScans = new List<byte[]> { pngHeader };
        var validTags = new List<string> { "urgent", "damage" };
        var validEntries = CreateTypedList(
            entryType,
            Activator.CreateInstance(entryType, "cat-a", "01")!,
            Activator.CreateInstance(entryType, "cat-a", "02")!);
        var validMeta = Activator.CreateInstance(metaType, "scanner", "high")!;
        var validCmd = Activator.CreateInstance(cmdType, validScans, validTags, validEntries, validMeta)!;

        Assert.True(RunValidateAsync(validator, validCmd).IsValid);

        // Negative: bad PNG + oversized, duplicate + invalid choice in tags, duplicate composite entry, invalid metadata object.
        var badScans = new List<byte[]> { new byte[2000] };
        var badTags = new List<string> { "urgent", "urgent", "bogus" };
        var badEntries = CreateTypedList(
            entryType,
            Activator.CreateInstance(entryType, "cat-a", "01")!,
            Activator.CreateInstance(entryType, "cat-a", "01")!);
        var badMeta = Activator.CreateInstance(metaType, "", "low")!;
        var badCmd = Activator.CreateInstance(cmdType, badScans, badTags, badEntries, badMeta)!;

        var badResult = RunValidateAsync(validator, badCmd);
        Assert.False(badResult.IsValid);
        Assert.Contains(badResult.Failures, f => f.PropertyName == "Scans[0]" && f.ErrorCode == "file-too-large");
        Assert.Contains(badResult.Failures, f => f.PropertyName == "Scans[0]" && f.ErrorCode == "invalid-content-type");
        Assert.Contains(badResult.Failures, f => f.PropertyName == "Tags[1]" && f.ErrorCode == "duplicate");
        Assert.Contains(badResult.Failures, f => f.PropertyName == "Tags[2]" && f.ErrorCode == "invalid-choice");
        Assert.Contains(badResult.Failures, f => f.PropertyName == "Entries[1]" && f.ErrorCode == "duplicate");
        Assert.Contains(badResult.Failures, f => f.PropertyName == "Metadata.Source" && f.ErrorCode == "required");
        Assert.Contains(badResult.Failures, f => f.PropertyName == "Metadata.Priority" && f.ErrorCode == "invalid-choice");
    }

    [Fact]
    public void SettingsAccessorsSupportTruncateOnIntegerAndMoneyRefuseOnChoiceAndHandWrittenSuppression()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: settings-accessors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        WriteSetting(
            temp.Path,
            "batch-size",
            """
            type: setting
            id: setting/lending.batch-size
            title: Batch size
            value:
              type: integer
              default: 50
              range: 10..200
              unit: items
              outOfRange: truncate
            setBy: operator
            configurationPath: Lending:BatchSize
            """);

        WriteSetting(
            temp.Path,
            "fine-step",
            """
            type: setting
            id: setting/lending.fine-step
            title: Fine step
            value:
              type: money
              default:
                amount: 5.00
                currency: USD
              bounds:
                min: 1
                max: 50
              outOfRange: truncate
            setBy: product
            """);

        WriteSetting(
            temp.Path,
            "strict-choice",
            """
            type: setting
            id: setting/lending.strict-choice
            title: Strict choice
            value:
              type: choice
              default: alpha
              choices:
              - alpha
              - beta
              outOfRange: refuse
            setBy: product
            """);

        WriteSetting(
            temp.Path,
            "custom-overridden",
            """
            type: setting
            id: setting/lending.custom-overridden
            title: Custom overridden
            value:
              type: text
              default: hello
            setBy: product
            """);

        var settingsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Settings");
        Directory.CreateDirectory(settingsDir);
        File.WriteAllText(
            Path.Combine(settingsDir, "CustomOverriddenSettingAccessor.cs"),
            """
            namespace Library.Lending.Application.Settings;

            internal sealed class CustomOverriddenSettingAccessor
            {
            }
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "settings-accessors"));
        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.EndsWith("CustomOverriddenSettingAccessor.generated.cs", StringComparison.Ordinal));

        var sources = new List<string> { SharedTestContracts };
        sources.AddRange(plan.Files.Select(f => f.Content));
        var assembly = CompileProbe("SettingsExtraProbe", sources.ToArray());

        var batchType = assembly.GetType("Library.Lending.Application.Settings.BatchSizeSettingAccessor")!;
        Assert.Equal(10, (int)batchType.GetMethod("Resolve")!.Invoke(null, [2])!);
        Assert.Equal(200, (int)batchType.GetMethod("Resolve")!.Invoke(null, [999])!);

        var moneyType = assembly.GetType("Library.Kernel.Values.Money")!;
        var fineType = assembly.GetType("Library.Lending.Application.Settings.FineStepSettingAccessor")!;
        var lowTrunc = fineType.GetMethod("Resolve")!.Invoke(null, [Activator.CreateInstance(moneyType, 0.25m, "USD")])!;
        var highTrunc = fineType.GetMethod("Resolve")!.Invoke(null, [Activator.CreateInstance(moneyType, 99m, "USD")])!;
        Assert.Equal(1m, (decimal)moneyType.GetProperty("Amount")!.GetValue(lowTrunc)!);
        Assert.Equal(50m, (decimal)moneyType.GetProperty("Amount")!.GetValue(highTrunc)!);

        var strictType = assembly.GetType("Library.Lending.Application.Settings.StrictChoiceSettingAccessor")!;
        Assert.Equal("beta", (string)strictType.GetMethod("Resolve")!.Invoke(null, ["beta"])!);
        var ex = Assert.Throws<TargetInvocationException>(() => strictType.GetMethod("Resolve")!.Invoke(null, ["gamma"]));
        Assert.IsType<ArgumentOutOfRangeException>(ex.InnerException);
    }

    [Fact]
    public void CrossModuleCommandValidatorImportsContractsNamespaceAndCompiles()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: typed-ids
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var useCaseFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "aggregates",
            "loans",
            "use-cases",
            "submit-claim",
            "submit-claim.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(useCaseFile)!);
        File.WriteAllText(
            useCaseFile,
            """
            type: use-case
            id: use-case/lending.submit-claim
            title: Submit claim
            summary: Files a library damage claim from another module.
            kind: command
            via:
            - module/catalog
            inputs:
            - name: loanId
              meaning: The loan being claimed.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            - name: reason
              meaning: Claim reason text.
              type: text
              required: true
              origin: caller
              classification: internal
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators"));
        var supportFiles = plan.Files
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages")).Files)
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "typed-ids")).Files)
            .ToList();
        Assert.Empty(plan.Errors);

        var validatorFile = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SubmitClaimCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Contracts.Loans.SubmitClaim.Inputs;", validatorFile.Content);
        Assert.DoesNotContain("Application.UseCases.Loans.SubmitClaim.Inputs", validatorFile.Content);

        const string mediationStubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;

            namespace LiteBus.Messaging.Abstractions
            {
                public sealed record ExecutionIdentity(string? TenantId, Guid? UserId)
                {
                    public static ExecutionIdentity System { get; } = new(null, null);
                }
            }

            namespace LiteBus.Commands.Abstractions
            {
                using LiteBus.Messaging.Abstractions;

                public sealed class CommandMediationSettings
                {
                    public ExecutionIdentity? Identity { get; init; }
                }
            }
            """;

        // The generated LoanId is internal in Domain, which a public Contracts message cannot expose (CS0051);
        // the probe therefore stubs a public LoanId in the same Domain identifiers namespace.
        const string loanIdStub = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using Library.Kernel.Values;

            namespace Library.Lending.Domain.Loans.Identifiers
            {
                public readonly record struct LoanId(Guid Value) : ITypedId
                {
                    public static LoanId New() => new(Guid.CreateVersion7());
                }
            }
            """;

        var sources = new List<string> { SharedTestContracts, mediationStubs, loanIdStub, validatorFile.Content };
        sources.AddRange(supportFiles
            .Where(file => file.AbsolutePath.Contains("SubmitClaim", StringComparison.Ordinal)
                && !file.AbsolutePath.EndsWith("SubmitClaimCommandValidator.generated.cs", StringComparison.Ordinal))
            .Select(file => file.Content));

        var assembly = CompileProbe("CrossModuleValidatorProbe", sources.ToArray());
        var loanIdType = assembly.GetType("Library.Lending.Domain.Loans.Identifiers.LoanId")!;
        var loanId = loanIdType.GetMethod("New")!.Invoke(null, null)!;
        var cmdType = assembly.GetType("Library.Lending.Contracts.Loans.SubmitClaim.Inputs.SubmitClaimCommand")!;
        var validatorType = assembly.GetType("Library.Lending.Application.UseCases.Loans.SubmitClaim.SubmitClaimCommandValidator")!;
        var validator = Activator.CreateInstance(validatorType)!;

        var command = Activator.CreateInstance(cmdType, loanId, "Damaged cover")!;
        var (isValid, failures) = RunValidateAsync(validator, command);
        Assert.True(isValid, string.Join("; ", failures));
    }

    [Fact]
    public void DiskContractsInputsFolderValidatorImportsContractsNamespace()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var contractsInputs = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Contracts",
            "Loans",
            "ManualCheck",
            "Inputs");
        Directory.CreateDirectory(contractsInputs);
        File.WriteAllText(
            Path.Combine(contractsInputs, "ManualCheckCommand.cs"),
            "namespace Library.Lending.Contracts.Loans.ManualCheck.Inputs;\n\npublic sealed record ManualCheckCommand(string Note);\n");

        var useCaseFile = Path.Combine(
            temp.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "aggregates",
            "loans",
            "use-cases",
            "manual-check",
            "manual-check.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(useCaseFile)!);
        File.WriteAllText(
            useCaseFile,
            """
            type: use-case
            id: use-case/lending.manual-check
            title: Manual check
            summary: Checks a loan manually.
            kind: command
            inputs:
            - name: note
              meaning: Check note.
              type: text
              required: true
              origin: caller
              classification: internal
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators"));
        Assert.Empty(plan.Errors);

        var validatorFile = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("ManualCheckCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Contracts.Loans.ManualCheck.Inputs;", validatorFile.Content);
        Assert.DoesNotContain("Application.UseCases.Loans.ManualCheck.Inputs", validatorFile.Content);
    }

    [Fact]
    public void CaseInsensitiveUseCaseFolderSuppressesAndDerivedMessageEmitsValidator()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var aggDir = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "whatsapp-connections");
        Directory.CreateDirectory(aggDir);
        File.WriteAllText(
            Path.Combine(aggDir, "aggregate.yaml"),
            """
            type: aggregate
            id: aggregate/lending.whatsapp-connection
            title: WhatsApp Connection
            """);

        void WriteCommand(string stem, string id)
        {
            var dir = Path.Combine(aggDir, "use-cases", stem);
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, $"{stem}.yaml"),
                $$"""
                type: use-case
                id: {{id}}
                title: {{stem}}
                kind: command
                inputs:
                - name: phoneNumber
                  meaning: The phone number.
                  type: text
                  required: true
                  origin: caller
                  classification: internal
                """);
        }

        WriteCommand("connect-whatsapp", "use-case/lending.connect-whatsapp");
        WriteCommand("disconnect-whatsapp", "use-case/lending.disconnect-whatsapp");
        WriteCommand("missing-whatsapp", "use-case/lending.missing-whatsapp");

        // 1. Hand-written ConnectWhatsAppCommandValidator in acronym-cased folder suppresses ConnectWhatsappCommandValidator.
        var connectDir = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "UseCases",
            "WhatsAppConnections",
            "ConnectWhatsApp");
        Directory.CreateDirectory(Path.Combine(connectDir, "Inputs"));
        File.WriteAllText(
            Path.Combine(connectDir, "Inputs", "ConnectWhatsAppCommand.cs"),
            "namespace Library.Lending.Application.UseCases.WhatsAppConnections.ConnectWhatsApp.Inputs;\n\npublic sealed record ConnectWhatsAppCommand(string PhoneNumber);\n");
        File.WriteAllText(
            Path.Combine(connectDir, "ConnectWhatsAppCommandValidator.cs"),
            """
            namespace Library.Lending.Application.UseCases.WhatsAppConnections.ConnectWhatsApp;

            internal sealed class ConnectWhatsAppCommandValidator
            {
            }
            """);

        // 2. Hand-written DisconnectWhatsAppCommand (acronym casing) without hand-written validator -> emits validator targeting DisconnectWhatsAppCommand.
        var disconnectInputs = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "UseCases",
            "WhatsAppConnections",
            "DisconnectWhatsApp",
            "Inputs");
        Directory.CreateDirectory(disconnectInputs);
        File.WriteAllText(
            Path.Combine(disconnectInputs, "DisconnectWhatsAppCommand.cs"),
            "namespace Library.Lending.Application.UseCases.WhatsAppConnections.DisconnectWhatsApp.Inputs;\n\npublic sealed record DisconnectWhatsAppCommand(string PhoneNumber);\n");

        // 3. MissingWhatsappCommand has no hand-written message, but the derived use-case-messages
        // target emits its message in a full sync, so its validator emits too.
        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, f => Path.GetFileName(f.AbsolutePath).StartsWith("ConnectWhatsappCommandValidator", StringComparison.OrdinalIgnoreCase));
        var missingValidator = Assert.Single(
            plan.Files,
            f => f.AbsolutePath.EndsWith("MissingWhatsappCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("ICommandValidator<MissingWhatsappCommand>", missingValidator.Content);

        var disconnectValidator = Assert.Single(
            plan.Files,
            f => f.AbsolutePath.EndsWith("DisconnectWhatsAppCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("ICommandValidator<DisconnectWhatsAppCommand>", disconnectValidator.Content);
        Assert.Contains("using Library.Lending.Application.UseCases.WhatsAppConnections.DisconnectWhatsApp.Inputs;", disconnectValidator.Content);
    }

    private static void WriteSetting(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "settings", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{name}.yaml"), yaml);
    }

    private static object CreateTypedList(Type elementType, params object[] items)
    {
        var listType = typeof(List<>).MakeGenericType(elementType);
        var list = (IList)Activator.CreateInstance(listType)!;

        foreach (var item in items)
        {
            list.Add(item);
        }

        return list;
    }

    private static (bool IsValid, List<(string PropertyName, string ErrorCode, string ErrorMessage)> Failures) RunValidateAsync(
        object validator,
        object message)
    {
        var method = validator.GetType().GetMethod("ValidateAsync")!;
        var task = (Task)method.Invoke(validator, [message, CancellationToken.None])!;
        task.GetAwaiter().GetResult();
        var validity = task.GetType().GetProperty("Result")!.GetValue(task)!;
        var isValid = (bool)validity.GetType().GetProperty("IsValid")!.GetValue(validity)!;
        var rawFailures = (IEnumerable)validity.GetType().GetProperty("Failures")!.GetValue(validity)!;
        var failures = new List<(string PropertyName, string ErrorCode, string ErrorMessage)>();

        foreach (var item in rawFailures)
        {
            var itemType = item!.GetType();
            failures.Add((
                (string)itemType.GetProperty("PropertyName")!.GetValue(item)!,
                (string)itemType.GetProperty("ErrorCode")!.GetValue(item)!,
                (string)itemType.GetProperty("ErrorMessage")!.GetValue(item)!));
        }

        return (isValid, failures);
    }

    private static Assembly CompileProbe(string name, params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            name,
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));

        var context = new ProbeContext();
        return context.LoadFromStream(new MemoryStream(stream.ToArray()));
    }

    private sealed class ProbeContext : AssemblyLoadContext
    {
        public ProbeContext()
            : base("ValidatorsAndSettingsProbe", isCollectible: false)
        {
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (Default.Assemblies.Any(loaded => string.Equals(loaded.GetName().Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            var path = Path.Combine(AppContext.BaseDirectory, assemblyName.Name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }
}
