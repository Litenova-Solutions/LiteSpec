using System.Text.Json;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Prepares the copied fixtures and reads the provision conditions the when tests run against.</summary>
static class ProvisionWhenSupport
{
    /// <summary>The audit extension selection naming the adoption decision, as YAML under selectedExtensions.</summary>
    /// <param name="decision">The adoption decision identifier.</param>
    /// <returns>The selection block.</returns>
    public static string AuditBlock(string decision) => $"""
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
    public static TempFolder PrepareLargeWithUseCase(string slug, string id, string title, string inputs, string handlerPath, string handlerNamespace, string handlerType)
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
    public static TempFolder CopyDecisionsFixture(string? extensions)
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
    public static TempFolder CopyCrossModuleFixture(bool withQueries, bool withCommands = false)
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
    public static void AddFixtureFile(TempFolder root, string relative, string contents)
    {
        var file = Path.Combine(root.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, contents);
    }

    /// <summary>How many provisions the collapsed line counts for the record.</summary>
    /// <param name="output">The rules output.</param>
    /// <param name="record">The record identifier.</param>
    /// <returns>The collapsed count, or -1 when the record has no collapsed line.</returns>
    public static int CollapsedCount(string output, string record)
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
    public static int JudgmentLines(string output)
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
    public static IReadOnlyList<string> ConditionalIds(params string[] conditions)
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
    public static string Field(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>Copies the rules-basic fixture to a temporary root and adds one file.</summary>
    /// <param name="relative">The added file path, with forward-slash segments.</param>
    /// <param name="contents">The added file contents.</param>
    /// <returns>The temporary consumer root.</returns>
    public static TempFolder CopyFixtureWithFile(string relative, string contents)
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
