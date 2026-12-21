using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves sync writes the screen contract for each list, detail, report, form, and workbench query.</summary>
public sealed class SyncScreenContractTests
{
    /// <summary>A list whose rows list a text code as unique names that code as its identity, and renders every caller input beside its filters.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ListContractUsesTheUniqueFieldOfAnyTypeAsItsIdentityAndListsEveryCallerInput()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteQueryRecord(temp.Path, "list-loans-by-code", """
            type: use-case
            id: use-case/lending.list-loans-by-code
            title: List Loans By Code
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: code
              meaning: The loan code to match.
              type: text
              required: false
              origin: caller
              classification: internal
            - name: state
              meaning: The loan state to list.
              type: choice
              choices:
              - Active
              - Returned
              required: false
              origin: caller
              classification: internal
            outputs:
              include:
                rows:
                  fields:
                  - name: rows
                    type: list
                    items:
                      fields:
                      - name: code
                        type: text
                        required: true
                        meaning: The loan code.
                      - name: loan
                        type: id
                        identifies: aggregate/lending.loan
                        required: true
                        meaning: The loan identity.
                      - name: dueDate
                        type: date
                        required: true
                        meaning: The day the loan is due.
                      unique:
                      - code
                    meaning: "One row per loan: its code and due date."
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            paging:
              mode: pages
              order: Due date, earliest first.
              cursor: The due date and code of the last row.
              defaultLimit: 25
              maxLimit: 100
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader lists loans by code.
            results:
            - id: result/list-loans-by-code.listed
              title: Listed
              outcome: success
              meaning: The loans are listed.
            """);
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """
            data:
            - name: code
              type: text
              meaning: The loan code.
            - name: dueDate
              type: date
              meaning: The day the loan is due.
            """);
        SyncCommandTests.WriteScreenRecord(temp.Path, "loan-code-list", "/loans/by-code", "list", ["use-case/lending.list-loans-by-code"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "loan-code-list"));
        Assert.Contains("    identity: \"code\",\n", text);
        Assert.Contains("{ name: \"code\", kind: \"text\", required: false },", text);
        Assert.Contains("{ name: \"state\", kind: \"choice\", required: false, choices: [\"Active\", \"Returned\"] },", text);
        Assert.Contains("{ name: \"state\", choices: [\"Active\", \"Returned\"] as const },", text);
    }

    /// <summary>A detail route with two parameters reads the first matching query in record order, by the aggregate its parameter names.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailContractReadsInRecordOrderByTheAggregateItsParameterNames()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteQueryRecord(temp.Path, "list-loan-copies", """
            type: use-case
            id: use-case/lending.list-loan-copies
            title: List Loan Copies
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan whose copies are listed.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                copies:
                  fields:
                  - name: copies
                    type: list
                    items:
                      fields:
                      - name: copy
                        type: id
                        identifies: aggregate/lending.copy
                        required: true
                        meaning: The copy on loan.
                      - name: shelf
                        type: text
                        required: true
                        meaning: The shelf holding the copy.
                    meaning: "One row per copy on loan."
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader lists the copies on a loan.
            results:
            - id: result/list-loan-copies.listed
              title: Listed
              outcome: success
              meaning: The copies are listed.
            """);
        SyncCommandTests.WriteQueryRecord(temp.Path, "read-loan", """
            type: use-case
            id: use-case/lending.read-loan
            title: Read loan
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loan
              meaning: The loan to read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                loan:
                  fields:
                  - name: dueDate
                    type: date
                    required: true
                    meaning: The day the loan is due.
                  - name: state
                    type: choice
                    choices:
                    - Active
                    - Returned
                    required: true
                    meaning: The loan state.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens one loan.
            results:
            - id: result/read-loan.read
              title: Read
              outcome: success
              meaning: The loan is read.
            """);
        SyncCommandTests.WriteQueryRecord(temp.Path, "read-copy", """
            type: use-case
            id: use-case/lending.read-copy
            title: Read copy
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: copyId
              meaning: The copy to read.
              type: id
              identifies: aggregate/lending.copy
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                copy:
                  fields:
                  - name: shelf
                    type: text
                    required: true
                    meaning: The shelf holding the copy.
                  classification: internal
                  reads:
                  - aggregate/lending.copy
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens one copy.
            results:
            - id: result/read-copy.read
              title: Read
              outcome: success
              meaning: The copy is read.
            """);
        SyncCommandTests.WriteScreenRecord(
            temp.Path,
            "loan-copy-record",
            "/loans/{loanId}/copies/{copyId}",
            "detail",
            ["use-case/lending.list-loan-copies", "use-case/lending.read-loan", "use-case/lending.read-copy"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "loan-copy-record"));
        Assert.Contains("    read: \"use-case/lending.read-loan\",\n    identity: \"loanId\",\n", text);
        Assert.Contains("{ name: \"dueDate\", kind: \"date\" },", text);
        Assert.Contains("{ name: \"state\", kind: \"status\" },", text);
        Assert.DoesNotContain("read: \"use-case/lending.list-loan-copies\"", text);
        Assert.DoesNotContain("read: \"use-case/lending.read-copy\"", text);
    }

    /// <summary>A detail read skips a query whose output holds a file and a query with no scalar fact, and reads the next qualifying query.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailContractSkipsQueriesWithAFileOrWithoutAScalarFact()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteQueryRecord(temp.Path, "read-loan-receipt", """
            type: use-case
            id: use-case/lending.read-loan-receipt
            title: Read Loan Receipt
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan whose receipt is read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                receipt:
                  fields:
                  - name: receipt
                    type: file
                    contentTypes:
                    - application/pdf
                    maxSize: 5 MB
                    required: true
                    meaning: The scanned receipt.
                  - name: dueDate
                    type: date
                    required: true
                    meaning: The day the loan is due.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens the receipt of one loan.
            results:
            - id: result/read-loan-receipt.read
              title: Read
              outcome: success
              meaning: The receipt is read.
            """);
        SyncCommandTests.WriteQueryRecord(temp.Path, "read-loan-history", """
            type: use-case
            id: use-case/lending.read-loan-history
            title: Read Loan History
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan whose history is read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                history:
                  fields:
                  - name: history
                    type: object
                    fields:
                    - name: note
                      type: text
                      required: true
                      meaning: The latest note.
                    required: true
                    meaning: The loan history.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens the history of one loan.
            results:
            - id: result/read-loan-history.read
              title: Read
              outcome: success
              meaning: The history is read.
            """);
        SyncCommandTests.WriteQueryRecord(temp.Path, "read-loan", """
            type: use-case
            id: use-case/lending.read-loan
            title: Read loan
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loanId
              meaning: The loan to read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                loan:
                  fields:
                  - name: dueDate
                    type: date
                    required: true
                    meaning: The day the loan is due.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens one loan.
            results:
            - id: result/read-loan.read
              title: Read
              outcome: success
              meaning: The loan is read.
            """);
        SyncCommandTests.WriteScreenRecord(
            temp.Path,
            "loan-record",
            "/loans/{loanId}",
            "detail",
            ["use-case/lending.read-loan-receipt", "use-case/lending.read-loan-history", "use-case/lending.read-loan"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "loan-record"));
        Assert.Contains("    read: \"use-case/lending.read-loan\",\n    identity: \"loanId\",\n", text);
        Assert.DoesNotContain("read: \"use-case/lending.read-loan-receipt\"", text);
        Assert.DoesNotContain("read: \"use-case/lending.read-loan-history\"", text);
    }

    /// <summary>An unpaged list query with a caller scope identifier is a report, and every qualifying report renders in record order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReportContractIncludesUnpagedListQueriesInRecordOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteQueryRecord(temp.Path, "reader-loan-report", """
            type: use-case
            id: use-case/lending.reader-loan-report
            title: Reader Loan Report
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: readerId
              meaning: The reader whose loans are reported.
              type: id
              identifies: actor/reader
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                rows:
                  fields:
                  - name: rows
                    type: list
                    items:
                      fields:
                      - name: loan
                        type: id
                        identifies: aggregate/lending.loan
                        required: true
                        meaning: The loan identity.
                      - name: dueDate
                        type: date
                        required: true
                        meaning: The day the loan is due.
                    meaning: "One row per loan for the reader."
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader reports their loans.
            results:
            - id: result/reader-loan-report.reported
              title: Reported
              outcome: success
              meaning: The loans are reported.
            """);
        SyncCommandTests.WriteQueryRecord(temp.Path, "loans-for-reader", """
            type: use-case
            id: use-case/lending.loans-for-reader
            title: Loans For Reader
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: readerId
              meaning: The reader whose loans are listed.
              type: id
              identifies: actor/reader
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                rows:
                  fields:
                  - name: rows
                    type: list
                    items:
                      fields:
                      - name: loan
                        type: id
                        identifies: aggregate/lending.loan
                        required: true
                        meaning: The loan identity.
                      - name: daysOverdue
                        type: integer
                        required: true
                        meaning: The days the loan is overdue.
                    meaning: "One row per loan for the reader."
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader lists their loans.
            results:
            - id: result/loans-for-reader.listed
              title: Listed
              outcome: success
              meaning: The loans are listed.
            """);
        SyncCommandTests.WriteScreenRecord(
            temp.Path,
            "loan-report",
            "/reports/loans",
            "report",
            ["use-case/lending.reader-loan-report", "use-case/lending.loans-for-reader"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "loan-report"));
        var reportsAt = text.IndexOf("  reports: [", StringComparison.Ordinal);

        Assert.Contains("  report: {\n    query: \"use-case/lending.reader-loan-report\",\n", text);
        Assert.Contains("{ name: \"readerId\", kind: \"id\", required: true, identifies: \"actor/reader\" },", text);
        Assert.Contains("{ name: \"daysOverdue\", kind: \"quantity\" },", text);
        Assert.True(reportsAt >= 0, "The reports array renders.");
        Assert.True(
            text.IndexOf("use-case/lending.reader-loan-report", reportsAt, StringComparison.Ordinal)
                < text.IndexOf("use-case/lending.loans-for-reader", reportsAt, StringComparison.Ordinal),
            "The reports render in record order.");
    }

    /// <summary>A form screen renders every offered command in record order beside its first command as the form.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FormContractListsEveryCommandInRecordOrderBesideTheFirst()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteScreenRecord(
            temp.Path,
            "loan-actions",
            "/loans/{loanId}/actions",
            "form",
            ["use-case/lending.return-copy", "use-case/lending.extend-loan"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "loan-actions"));
        var formsAt = text.IndexOf("  forms: [", StringComparison.Ordinal);

        Assert.Contains("  form: {\n    command: \"use-case/lending.return-copy\",\n", text);
        Assert.True(formsAt >= 0, "The forms array renders.");
        Assert.True(
            text.IndexOf("use-case/lending.return-copy", formsAt, StringComparison.Ordinal)
                < text.IndexOf("use-case/lending.extend-loan", formsAt, StringComparison.Ordinal),
            "The forms render in record order.");
    }

    /// <summary>A workbench that offers no read renders its decisions and declared modes with no read facts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WorkbenchContractRendersDecisionsAndModesWithoutARead()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteScreenRecord(
            temp.Path,
            "loan-review",
            "/loans/{loanId}/review",
            "workbench",
            ["use-case/lending.extend-loan", "use-case/lending.return-copy"],
            """
            modes:
            - name: extend
              label: Extend
              offers:
              - use-case/lending.extend-loan
            - name: return
              label: Return
              offers:
              - use-case/lending.return-copy
            """);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(ScreenModuleFile(temp.Path, "loan-review"));
        Assert.Contains("  workbench: {", text);
        Assert.Contains("command: \"use-case/lending.extend-loan\",", text);
        Assert.Contains("command: \"use-case/lending.return-copy\",", text);
        Assert.Contains("{ name: \"extend\", label: \"Extend\", offers: [\"use-case/lending.extend-loan\"] as const },", text);
        Assert.Contains("{ name: \"return\", label: \"Return\", offers: [\"use-case/lending.return-copy\"] as const },", text);
        Assert.DoesNotContain("read: \"use-case", text);
    }

    /// <summary>A detail query carrying scalar facts alongside a paged child list matches a suffix-named route parameter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncDetailEmitsContractForQueriesWithChildListsAndSuffixMatchedParameters()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteQueryRecord(
            temp.Path,
            "read-loan-ledger",
            """
            type: use-case
            id: use-case/lending.read-loan-ledger
            title: Read loan ledger
            summary: A reader sees one loan's header facts and its paged activity rows.
            kind: query
            access:
              grant: permission/borrow-copy
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loan
              meaning: The loan to read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                ledger:
                  fields:
                  - name: balance
                    meaning: Current fine balance.
                    type: money
                  - name: events
                    meaning: Activity rows for this loan.
                    type: list
                    items:
                      fields:
                      - name: note
                        meaning: Event note.
                        type: text
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            paging:
              mode: pages
              order: Recorded day, oldest first.
              cursor: The date and identity of the last row.
              defaultLimit: 25
              maxLimit: 100
            """);
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """
            data:
            - name: loan
              type: id
              identifies: aggregate/lending.loan
              meaning: The loan identity.
            - name: recordedDay
              type: date
              meaning: The recorded day.
            - name: balance
              type: money
              meaning: Current fine balance.
            - name: events
              type: list
              items:
                fields:
                - name: note
                  type: text
                  meaning: Event note.
              meaning: Activity rows for this loan.
            """);
        SyncCommandTests.WriteScreenRecord(
            temp.Path,
            "loan-ledger",
            "/loans/{loanCode}",
            "detail",
            ["use-case/lending.read-loan-ledger"]);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var contracts = File.ReadAllText(ScreenModuleFile(temp.Path, "loan-ledger"));
        Assert.Contains("\"screen/library-app.loan-ledger\"", contracts);
        Assert.Contains("read: \"use-case/lending.read-loan-ledger\"", contracts);
        Assert.Contains("identity: \"loanCode\"", contracts);
        Assert.Contains("{ name: \"balance\", kind: \"money\" }", contracts);
    }

    /// <summary>Model render scopes the frontend records file to the entry point and reachable modules and emits per-record facets.</summary>
    /// <proves>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</proves>
    [Fact]
    public void RecordsFileIsScopedToTheFrontendAndEmitsPerRecordFacets()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace(
                "  platform: svelte\n",
                "  platform: svelte\n  entryPoint: entry-point/library-app\n",
                StringComparison.Ordinal));
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteScreen(temp.Path);

        var catalogUseCase = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "catalog", "aggregates", "titles", "use-cases", "list-titles");
        Directory.CreateDirectory(catalogUseCase);
        File.WriteAllText(
            Path.Combine(catalogUseCase, "list-titles.yaml"),
            "type: use-case\n"
            + "id: use-case/catalog.list-titles\n"
            + "title: List Titles\n"
            + "kind: query\n"
            + "access:\n"
            + "  grant: permission/read-loans\n"
            + "  tenant: own\n"
            + "via:\n"
            + "- entry-point/admin-app\n"
            + "outputs:\n"
            + "  include:\n"
            + "    rows:\n"
            + "      fields:\n"
            + "      - name: rows\n"
            + "        type: list\n"
            + "        items:\n"
            + "          fields:\n"
            + "          - name: title\n"
            + "            type: text\n"
            + "            required: true\n"
            + "            meaning: The title.\n"
            + "        meaning: One row per title.\n"
            + "      classification: internal\n"
            + "      reads:\n"
            + "      - aggregate/lending.loan\n"
            + "      freshness:\n"
            + "        mode: immediate\n"
            + "audit:\n"
            + "  exemptBecause: Read-only query whose output contains no sensitive personal data export.\n"
            + "steps:\n"
            + "- statement: The reader lists titles.\n"
            + "results:\n"
            + "- id: result/list-titles.listed\n"
            + "  title: Listed\n"
            + "  outcome: success\n"
            + "  meaning: The titles are listed.\n"
            + "scenarios:\n"
            + "- id: scenario/list-titles.listing-titles-succeeds\n"
            + "  title: Listing Titles Succeeds\n"
            + "  given: An admin opens titles.\n"
            + "  when: The admin lists titles.\n"
            + "  then: The titles are listed.\n"
            + "  result: result/list-titles.listed\n");

        var adminEntry = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "admin-app");
        Directory.CreateDirectory(adminEntry);
        File.WriteAllText(
            Path.Combine(adminEntry, "entry-point.yaml"),
            "type: entry-point\n"
            + "id: entry-point/admin-app\n"
            + "title: Admin App\n"
            + "summary: The admin application.\n"
            + "kind: browser\n");
        var adminScreen = Path.Combine(adminEntry, "screens", "title-list");
        Directory.CreateDirectory(adminScreen);
        File.WriteAllText(
            Path.Combine(adminScreen, "title-list.yaml"),
            "type: screen\n"
            + "id: screen/admin-app.title-list\n"
            + "title: Title List\n"
            + "summary: An admin sees titles.\n"
            + "route: /titles\n"
            + "archetype: list\n"
            + "offers:\n"
            + "- use-case/catalog.list-titles\n");

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var records = File.ReadAllText(Path.Combine(temp.Path, "apps", "web", "src", "lib", "app", "litespec-records.ts"));

        Assert.Contains("\"use-case/lending.list-loans\"", records);
        Assert.Contains("\"use-case/lending.borrow-copy\"", records);
        Assert.Contains("\"screen/library-app.loan-list\"", records);
        Assert.DoesNotContain("use-case/catalog.list-titles", records);
        Assert.DoesNotContain("screen/admin-app.title-list", records);

        Assert.Contains("\"rule/loan.extended-before-due\"", records);
        Assert.Contains("\"requirement/borrowing.max-active-loans\"", records);
        Assert.DoesNotContain("scenario/list-titles.listing-titles-succeeds", records);

        Assert.Contains("export interface LiteSpecFacets {", records);
        Assert.Contains("\"use-case/lending.list-loans\": \"query\" | \"form\" | \"refusal-handler\";", records);
        Assert.Contains("\"use-case/lending.borrow-copy\": \"mutation\" | \"form\" | \"refusal-handler\";", records);
        Assert.Contains("\"screen/library-app.loan-list\": \"route\" | \"cell\" | \"permission-gate\" | \"prefetch\";", records);
        Assert.Contains("export interface LiteSpecFacetedMark<Id extends keyof LiteSpecFacets> { readonly implements: Id; readonly facet: LiteSpecFacets[Id]; }", records);
        Assert.Contains("export type ProofPlane = \"domain\" | \"integration\" | \"http\" | \"live\";", records);
        Assert.Contains("export function proves(id: ProofTargetId, plane?: ProofPlane)", records);
        Assert.Contains("export function screen(id: ScreenId)", records);
    }

    /// <summary>The per-screen contract module sync writes for one screen of the library app frontend, which carries the screen body the barrel assembles.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="screenName">The screen record name after the library-app entry point prefix.</param>
    /// <returns>The absolute path of the per-screen contract module.</returns>
    private static string ScreenModuleFile(string root, string screenName) =>
        Path.Combine(root, "apps", "web", "src", "lib", "app", "screen-contracts", $"library-app-{screenName}.generated.ts");

    /// <summary>Sync writes the split screen contract files to disk: each screen contract in its own module, with the barrel assembling the screens map and the shared module holding the shared types.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SplitScreenContractFilesCarryEachScreenContract()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        SyncCommandTests.MakeBrowserEntryPoint(temp.Path);
        SyncCommandTests.WriteQueryRecord(temp.Path, "read-loan", """
            type: use-case
            id: use-case/lending.read-loan
            title: Read loan
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: loan
              meaning: The loan to read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                loan:
                  fields:
                  - name: dueDate
                    type: date
                    required: true
                    meaning: The day the loan is due.
                  - name: state
                    type: choice
                    choices:
                    - Active
                    - Returned
                    required: true
                    meaning: The loan state.
                  classification: internal
                  reads:
                  - aggregate/lending.loan
                  freshness:
                    mode: immediate
            audit:
              exemptBecause: Read-only query whose output contains no sensitive personal data export.
            steps:
            - statement: The reader opens one loan.
            results:
            - id: result/read-loan.read
              title: Read
              outcome: success
              meaning: The loan is read.
            """);
        SyncCommandTests.WriteScreenRecord(
            temp.Path,
            "loan-record",
            "/loans/{loanId}",
            "detail",
            ["use-case/lending.read-loan"]);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var frontend = model.Config.Frontends.First(candidate => candidate.Platform == "svelte");

        var barrel = File.ReadAllText(Path.Combine(frontend.FrameRoot, "screen-contracts.generated.ts"));
        var shared = File.ReadAllText(Path.Combine(frontend.FrameRoot, "screen-contracts", "shared.generated.ts"));
        var detail = File.ReadAllText(Path.Combine(frontend.FrameRoot, "screen-contracts", "library-app-loan-record.generated.ts"));
        Assert.Contains("\"screen/library-app.loan-record\": libraryAppLoanRecordContract,", barrel);
        Assert.Contains("export type ScreenId = keyof typeof screens;", shared);
        Assert.Contains("    read: \"use-case/lending.read-loan\",\n    identity: \"loanId\",", detail);
        Assert.Contains("{ name: \"dueDate\", kind: \"date\" },", detail);
        Assert.Contains("export type LoanRecordDetail = Record<typeof libraryAppLoanRecordContract[\"detail\"][\"facts\"][number][\"name\"], TemplateValue>;", detail);
        Assert.DoesNotContain("read: \"use-case/lending.read-loan\"", barrel);
        Assert.All([barrel, shared, detail], text => Assert.Contains("/** @implements screen/library-app.loan-record */", text));
    }
}
