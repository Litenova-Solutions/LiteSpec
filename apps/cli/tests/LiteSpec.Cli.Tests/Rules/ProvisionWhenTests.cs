using System.Text.Json;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> evaluates applicability conditions against the marked record.</summary>
public sealed class ProvisionWhenTests
{
    /// <summary>A command handler omits the upload and document-number provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesCommandHandlerOmitsUploadAndDocumentNumber()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("litespec/core/backend-api#bound-every-file-upload", result.Output);
        Assert.DoesNotContain("litespec/core/backend-api#store-every-upload-through-infrastructure", result.Output);
        Assert.DoesNotContain("litespec/core/backend-persistence#assign-document-numbers-from-a-sequence", result.Output);
    }

    /// <summary>A plain command prints no provision conditioned on another kind and keeps its judgment list short.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesPlainCommandOmitsEveryOtherKindCondition()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, result.Status);

        var conditional = ConditionalIds("query", "upload", "document-number", "erasure", "cross-module");

        Assert.NotEmpty(conditional);

        var returned = result.Output.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("- ", StringComparison.Ordinal))
            .Select(line => line[2..(line.IndexOf(':') > 2 ? line.IndexOf(':') : line.Length)].Trim())
            .Where(id => id.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var id in conditional)
        {
            Assert.DoesNotContain(id, returned);
        }

        Assert.True(
            JudgmentLines(result.Output) <= 40,
            "The judgment groups hold more than 40 lines.");
    }

    /// <summary>A use case taking a receipt keeps the upload provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesUploadUseCaseKeepsUploadProvisions()
    {
        using var fixture = PrepareLargeWithUseCase(
            "report-copy-damage",
            "use-case/lending.report-copy-damage",
            "Report Copy Damage",
            """
            - name: damagePhoto
              meaning: A photo of the damaged copy.
              type: id
              required: false
              origin: caller
              classification: internal
            """,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Copies/ReportCopyDamage/ReportCopyDamageCommandHandler.cs",
            "Library.Lending.Application.UseCases.Copies.ReportCopyDamage",
            "ReportCopyDamageCommandHandler");
        var root = fixture.Path;
        var result = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Copies/ReportCopyDamage/ReportCopyDamageCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-api#store-every-upload-through-infrastructure:", result.Output);
    }

    /// <summary>A use case issuing a payout number keeps the document-number provision.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesPayoutUseCaseKeepsDocumentNumberProvision()
    {
        using var fixture = PrepareLargeWithUseCase(
            "issue-loan-voucher",
            "use-case/lending.issue-loan-voucher",
            "Issue Loan Voucher",
            """
            - name: copyId
              meaning: The copy the reader borrowed.
              type: id
              required: true
              origin: caller
              classification: internal
            """,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/IssueLoanVoucher/IssueLoanVoucherCommandHandler.cs",
            "Library.Lending.Application.UseCases.Loans.IssueLoanVoucher",
            "IssueLoanVoucherCommandHandler");
        var root = fixture.Path;
        var result = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/IssueLoanVoucher/IssueLoanVoucherCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-persistence#assign-document-numbers-from-a-sequence:", result.Output);
    }

    /// <summary>A query and a command collapse different record provisions, each leaving the other kind out.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesQueryAndCommandCollapseDifferentProvisions()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var query = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/ListLoans/ListLoansQueryHandler.cs");
        var command = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, query.Status);
        Assert.Equal(0, command.Status);

        // 7.0.0 added command-only provisions (consistency, conflicts, replay), so the totals can match; the sets still differ.
        Assert.Contains("- litespec/core/backend-persistence#query-through-the-read-session:", query.Output);
        Assert.DoesNotContain("- litespec/core/backend-persistence#query-through-the-read-session:", command.Output);
        Assert.Contains("- litespec/core/backend-application#implement-one-outcome-path-per-command:", command.Output);
        Assert.DoesNotContain("- litespec/core/backend-application#implement-one-outcome-path-per-command:", query.Output);
    }

    /// <summary>An erasure use case collapses more than a command without erasure.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesErasureCollapsesMoreThanPlainCommand()
    {
        using var fixture = PrepareLargeWithUseCase(
            "erase-reader-data",
            "use-case/lending.erase-reader-data",
            "Erase Reader Data",
            """
            - name: readerId
              meaning: The reader whose data is erased.
              type: id
              required: true
              origin: caller
              classification: personal
            """,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Readers/EraseReaderData/EraseReaderDataCommandHandler.cs",
            "Library.Lending.Application.UseCases.Readers.EraseReaderData",
            "EraseReaderDataCommandHandler");
        var root = fixture.Path;
        var erasure = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Readers/EraseReaderData/EraseReaderDataCommandHandler.cs");
        var plain = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, erasure.Status);
        Assert.Equal(0, plain.Status);
        Assert.True(
            CollapsedCount(erasure.Output, "use-case/lending.erase-reader-data") > CollapsedCount(plain.Output, "use-case/lending.borrow-copy"),
            "The erasure handler collapses its erasure provisions while the plain command leaves them out.");
    }

    /// <summary>A command whose use case declares a queries edge keeps the cross-module provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesCrossModuleCommandKeepsCrossModuleProvisions()
    {
        using var root = CopyCrossModuleFixture(withQueries: true);
        var result = TestCli.Run(
            "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/ReimburseExpense/ReimburseExpenseCommandHandler.cs",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-application#ask-another-module-one-question-through-a-decision-port:", result.Output);
        Assert.Contains("- litespec/core/backend-application#send-cross-module-queries-and-commands-through-the-mediator:", result.Output);
        Assert.Contains("- litespec/core/backend-architecture#read-another-module-only-through-its-contracts:", result.Output);
        Assert.Contains("- litespec/core/backend-architecture#send-commands-and-queries-upstream:", result.Output);
    }

    /// <summary>A command whose use case declares no queries edge omits the cross-module provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesPlainCommandOmitsCrossModuleProvisions()
    {
        using var root = CopyCrossModuleFixture(withQueries: false);
        var result = TestCli.Run(
            "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/ReimburseExpense/ReimburseExpenseCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("litespec/core/backend-application#ask-another-module-one-question-through-a-decision-port", result.Output);
        Assert.DoesNotContain("litespec/core/backend-application#send-cross-module-queries-and-commands-through-the-mediator", result.Output);
        Assert.DoesNotContain("litespec/core/backend-architecture#read-another-module-only-through-its-contracts", result.Output);
        Assert.DoesNotContain("litespec/core/backend-architecture#send-commands-and-queries-upstream", result.Output);
    }

    /// <summary>A command whose use case declares a commands edge keeps the same cross-module provisions as a queries edge.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesCommandsEdgeCommandKeepsCrossModuleProvisions()
    {
        using var commands = CopyCrossModuleFixture(withQueries: false, withCommands: true);
        using var queries = CopyCrossModuleFixture(withQueries: true);
        using var plain = CopyCrossModuleFixture(withQueries: false);
        var handler = "apps/api/src/Demo/Billing/Invoicing/ReimburseExpense/ReimburseExpenseCommandHandler.cs";
        var commandsResult = TestCli.Run("rules", "--root", commands.Path, handler);
        var queriesResult = TestCli.Run("rules", "--root", queries.Path, handler);
        var plainResult = TestCli.Run("rules", "--root", plain.Path, handler);

        Assert.Equal(0, commandsResult.Status);
        Assert.Equal(0, queriesResult.Status);
        Assert.Equal(0, plainResult.Status);
        foreach (var provision in new[]
        {
            "litespec/core/backend-architecture#send-commands-and-queries-upstream",
            "litespec/core/backend-application#confirm-downstream-completion-through-an-upstream-command",
        })
        {
            Assert.Contains("- " + provision + ":", commandsResult.Output);
            Assert.Contains("- " + provision + ":", queriesResult.Output);
            Assert.DoesNotContain(provision, plainResult.Output);
        }
    }

    /// <summary>A record identifier prints conditional provisions with their condition shown.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesRecordIdShowsWhenCondition()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run("rules", "--root", root, "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-application#validate-query-input:", result.Output);
        Assert.Contains("when query", result.Output);
    }

    /// <summary>A path marking no record leaves conditional provisions out.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesUnmarkedPathOmitsConditionalProvisions()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/PlainCommandHandler.cs",
            "namespace Demo.Billing.Invoicing.SendInvoice;\ninternal sealed class PlainCommandHandler;\n");
        var result = TestCli.Run(
            "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/PlainCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("litespec/core/backend-api#store-every-upload-through-infrastructure", result.Output);
        Assert.DoesNotContain("litespec/core/backend-persistence#assign-document-numbers-from-a-sequence", result.Output);
    }

    /// <summary>A code path marking the named adoption decision keeps the audit-adoption provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesNamedDecisionKeepsAuditAdoption()
    {
        using var root = CopyDecisionsFixture(AuditBlock("decision/0007-adopt-audit-trail"));
        var named = TestCli.Run(
            "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/Audit/AuditTrailRenderer.cs");
        var other = TestCli.Run(
            "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/Audit/InvoiceRenderer.cs");

        Assert.Equal(0, named.Status);
        Assert.Equal(0, other.Status);
        Assert.Equal(
            CollapsedCount(other.Output, "decision/0008-render-invoices-as-pdf") + ConditionalIds("audit-adoption").Count,
            CollapsedCount(named.Output, "decision/0007-adopt-audit-trail"));
    }

    /// <summary>The audit-adoption provisions follow the decision the audit selection names.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesAuditAdoptionFollowsTheNamedDecision()
    {
        using var named = CopyDecisionsFixture(AuditBlock("decision/0008-render-invoices-as-pdf"));
        using var other = CopyDecisionsFixture(AuditBlock("decision/0007-adopt-audit-trail"));
        var marked = "apps/api/src/Demo/Billing/Invoicing/Audit/InvoiceRenderer.cs";
        var namedResult = TestCli.Run("rules", "--root", named.Path, marked);
        var otherResult = TestCli.Run("rules", "--root", other.Path, marked);

        Assert.Equal(0, namedResult.Status);
        Assert.Equal(0, otherResult.Status);
        Assert.Equal(
            CollapsedCount(otherResult.Output, "decision/0008-render-invoices-as-pdf") + ConditionalIds("audit-adoption").Count,
            CollapsedCount(namedResult.Output, "decision/0008-render-invoices-as-pdf"));
    }

    /// <summary>A decision record prints the audit-adoption provision with its condition shown, even unnamed.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesDecisionRecordShowsAuditAdoptionCondition()
    {
        using var root = CopyDecisionsFixture(AuditBlock("decision/0007-adopt-audit-trail"));
        var result = TestCli.Run("rules", "--root", root.Path, "decision/0008-render-invoices-as-pdf");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/audit#record-the-audit-adoption-decision:", result.Output);
        Assert.Contains("when audit-adoption", result.Output);
    }

    /// <summary>The audit extension selection naming the adoption decision, as YAML under selectedExtensions.</summary>
    /// <param name="decision">The adoption decision identifier.</param>
    /// <returns>The selection block.</returns>
    static string AuditBlock(string decision) => $"""
        - id: audit
          criterion: customer data needs an audit trail
          decision: {decision}
        """;


    /// <summary>Prepares the large fixture with one added command use case and a handler marking it.</summary>
    /// <param name="slug">The record file slug under the lending module folder.</param>
    /// <param name="id">The use case identifier.</param>
    /// <param name="title">The use case title.</param>
    /// <param name="inputs">The inputs block of the record.</param>
    /// <param name="handlerPath">The handler file path, with forward-slash segments.</param>
    /// <param name="handlerNamespace">The handler namespace.</param>
    /// <param name="handlerType">The handler type name.</param>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder PrepareLargeWithUseCase(string slug, string id, string title, string inputs, string handlerPath, string handlerNamespace, string handlerType)
    {
        var fixture = ModelFixture.Prepare("large");
        try
        {
            AddFixtureFile(
                fixture,
                $".litespec/behavior/modules/lending/{slug}.yaml",
                $"""
                type: use-case
                id: {id}
                title: {title}
                kind: command
                access:
                  grant: permission/report-copy-damage
                  tenant: own
                inputs:
                {inputs.TrimEnd()}
                """);
            AddFixtureFile(
                fixture,
                handlerPath,
                $"""
                namespace {handlerNamespace};

                /// <implements>{id}</implements>
                internal sealed class {handlerType};
                """);
            return fixture;
        }
        catch
        {
            fixture.Dispose();
            throw;
        }
    }

    /// <summary>Copies the rules-basic fixture with two decisions and two files marking them.</summary>
    /// <param name="extensions">The selectedExtensions block, or null to leave the selection empty.</param>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder CopyDecisionsFixture(string? extensions)
    {
        var source = TestCli.Fixture("rules-basic");
        var temp = TestCli.Temp("rules-decided-when");

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(temp.Path, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        if (extensions is not null)
        {
            var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
            File.WriteAllText(project, File.ReadAllText(project).Replace(
                "selectedExtensions: []",
                "selectedExtensions:\n" + extensions,
                StringComparison.Ordinal));
        }

        AddFixtureFile(
            temp,
            ".litespec/implementation/decisions/0007-adopt-audit-trail.yaml",
            """
            type: decision
            id: decision/0007-adopt-audit-trail
            title: Adopt Audit Trail
            choice: Pipeline producer
            reopenedWhen: The trail outgrows one store.
            """);
        AddFixtureFile(
            temp,
            ".litespec/implementation/decisions/0008-render-invoices-as-pdf.yaml",
            """
            type: decision
            id: decision/0008-render-invoices-as-pdf
            title: Render Invoices as PDF
            choice: PDF library
            reopenedWhen: Invoices stop needing a downloadable file.
            """);
        AddFixtureFile(
            temp,
            "apps/api/src/Demo/Billing/Invoicing/Audit/AuditTrailRenderer.cs",
            """
            namespace Demo.Billing.Invoicing.Audit;

            /// <summary>Renders the audit choice.</summary>
            /// <follows>decision/0007-adopt-audit-trail</follows>
            internal sealed class AuditTrailRenderer;
            """);
        AddFixtureFile(
            temp,
            "apps/api/src/Demo/Billing/Invoicing/Audit/InvoiceRenderer.cs",
            """
            namespace Demo.Billing.Invoicing.Audit;

            /// <summary>Renders the invoice choice.</summary>
            /// <follows>decision/0008-render-invoices-as-pdf</follows>
            internal sealed class InvoiceRenderer;
            """);

        return temp;
    }

    /// <summary>Copies the rules-basic fixture with a command use case and a handler marking it.</summary>
    /// <param name="withQueries">Whether the use case declares a queries edge to another module's public query.</param>
    /// <param name="withCommands">Whether the use case declares a commands edge to another module's public command.</param>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder CopyCrossModuleFixture(bool withQueries, bool withCommands = false)
    {
        var source = TestCli.Fixture("rules-basic");
        var temp = TestCli.Temp("rules-cross-module");

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(temp.Path, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        var record = """
            type: use-case
            id: use-case/billing.reimburse-expense
            title: Reimburse Expense
            kind: command
            """;

        if (withQueries)
        {
            record += """

                effects:
                - queries: use-case/billing.read-invoice
                  timing: inline
                """;
        }

        if (withCommands)
        {
            record += """

                effects:
                - runs: use-case/billing.approve-invoice
                  timing: inline
                """;
        }

        AddFixtureFile(temp, ".litespec/behavior/invoicing/reimburse-expense.yaml", record);
        AddFixtureFile(
            temp,
            "apps/api/src/Demo/Billing/Invoicing/ReimburseExpense/ReimburseExpenseCommandHandler.cs",
            """
            namespace Demo.Billing.Invoicing.ReimburseExpense;

            /// <implements>use-case/billing.reimburse-expense</implements>
            internal sealed class ReimburseExpenseCommandHandler;
            """);

        return temp;
    }

    /// <summary>Adds one file to a temporary consumer root.</summary>
    /// <param name="root">The temporary consumer root.</param>
    /// <param name="relative">The file path, with forward-slash segments.</param>
    /// <param name="contents">The file contents.</param>
    static void AddFixtureFile(TempFolder root, string relative, string contents)
    {
        var file = Path.Combine(root.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, contents);
    }

    /// <summary>How many provisions the collapsed line counts for the record.</summary>
    /// <param name="output">The rules output.</param>
    /// <param name="record">The record identifier.</param>
    /// <returns>The collapsed count, or -1 when the record has no collapsed line.</returns>
    static int CollapsedCount(string output, string record)
    {
        foreach (var line in output.Split('\n').Select(entry => entry.Trim()))
        {
            if (line.StartsWith(record + ":", StringComparison.Ordinal)
                && line.Contains(" provisions about the record;", StringComparison.Ordinal))
            {
                var rest = line[(record.Length + 1)..].Trim();
                var end = rest.IndexOf(" provisions about the record;", StringComparison.Ordinal);

                if (end > 0 && int.TryParse(rest[..end], out var count))
                {
                    return count;
                }
            }
        }

        return -1;
    }

    /// <summary>How many statement lines the judgment groups hold.</summary>
    /// <param name="output">The rules output.</param>
    /// <returns>The count of provision lines under Required, Defaults, Advisory and Patterns.</returns>
    static int JudgmentLines(string output)
    {
        var count = 0;
        var judging = false;

        foreach (var line in output.Split('\n').Select(entry => entry.Trim()))
        {
            if (line is "Required:" or "Defaults:" or "Advisory:" or "Patterns:")
            {
                judging = true;
                continue;
            }

            if (line is "Checked by a tool:" or "Concern-wide:" or "Decided:")
            {
                judging = false;
                continue;
            }

            if (judging && line.StartsWith("- ", StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The identifiers of every provision carrying one of the conditions.</summary>
    /// <param name="conditions">The applicability conditions.</param>
    /// <returns>The provision identifiers.</returns>
    static IReadOnlyList<string> ConditionalIds(params string[] conditions)
    {
        var wanted = conditions.ToHashSet(StringComparer.Ordinal);
        var ids = new List<string>();
        var file = Path.Combine(TestCli.Repository, "docs", "reference", "provisions.json");

        using var document = JsonDocument.Parse(File.ReadAllText(file));
        var root = document.RootElement;
        var items = root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("provisions", out var list)
            && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray()
                : Enumerable.Empty<JsonElement>();

        foreach (var item in items)
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var id = Field(item, "id");
            var when = Field(item, "when");

            if (id.Length > 0 && wanted.Contains(when))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    /// <summary>One string property of a JSON object, or empty when it holds none.</summary>
    /// <param name="item">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property text, or empty.</returns>
    static string Field(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>Copies the rules-basic fixture to a temporary root and adds one file.</summary>
    /// <param name="relative">The added file path, with forward-slash segments.</param>
    /// <param name="contents">The added file contents.</param>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder CopyFixtureWithFile(string relative, string contents)
    {
        var source = TestCli.Fixture("rules-basic");
        var temp = TestCli.Temp("rules-when");

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(temp.Path, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        var added = Path.Combine(temp.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(added)!);
        File.WriteAllText(added, contents);
        return temp;
    }
}
