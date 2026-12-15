using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Review;

/// <summary>Proves a test file past five hundred lines reports, one outside the multi-target folders proving several targets reports, and generated, Support, flow, seam and withheld files pass.</summary>
public sealed class TestClassSizeChecksTests
{
    /// <summary>File Spanning Five Hundred Lines Proving One Use Case Passes.</summary>
    [Fact]
    public void FileSpanningFiveHundredLinesProvingOneUseCasePasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Lending", "Loans", "BorrowCopy"), "BorrowCopyTests.cs", 500);
        Prove(model, file, "BorrowingAnAvailableCopySucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds");

        Assert.Empty(Run(model));
    }

    /// <summary>File Spanning Five Hundred One Lines Reports.</summary>
    [Fact]
    public void FileSpanningFiveHundredOneLinesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Lending", "Loans", "BorrowCopy"), "BorrowCopyTests.cs", 501);
        Prove(model, file, "BorrowingAnAvailableCopySucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds");

        var finding = Assert.Single(Run(model));
        Assert.Equal("test-class-oversized", finding.Code);
        Assert.Contains("spans 501 lines", finding.Message);
        Assert.Contains("500-line limit", finding.Message);
        Assert.Equal(file, finding.Path);
        Assert.Equal(1, finding.Line);
        Assert.Null(finding.Subject);
    }

    /// <summary>Generated File Spanning Five Hundred One Lines Passes.</summary>
    [Fact]
    public void GeneratedFileSpanningFiveHundredOneLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(temp.Path);
        WriteTestFile(temp.Path, Path.Combine("tests", "Lending", "Loans", "BorrowCopy"), "BorrowCopyTests.generated.cs", 501);

        Assert.Empty(Run(model));
    }

    /// <summary>Generated Suffix File Spanning Five Hundred One Lines Passes.</summary>
    [Fact]
    public void GeneratedSuffixFileSpanningFiveHundredOneLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(temp.Path);
        WriteTestFile(temp.Path, Path.Combine("tests", "Lending", "Loans", "BorrowCopy"), "BorrowCopyTests.g.cs", 501);

        Assert.Empty(Run(model));
    }

    /// <summary>Support File Spanning Five Hundred One Lines Passes.</summary>
    [Fact]
    public void SupportFileSpanningFiveHundredOneLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(temp.Path);
        WriteTestFile(temp.Path, Path.Combine("tests", "Support"), "BorrowCopySupport.cs", 501);

        Assert.Empty(Run(model));
    }

    /// <summary>File Proving Scenarios Of Two Use Cases Reports.</summary>
    [Fact]
    public void FileProvingScenariosOfTwoUseCasesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            UseCase(temp.Path, "use-case/lending.return-copy"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"),
            Scenario(temp.Path, "scenario/return-copy.returning-a-loaned-copy-succeeds"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Lending", "Loans"), "LoanTests.cs", 12);
        Prove(model, file, "BorrowingAnAvailableCopySucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds");
        Prove(model, file, "ReturningALoanedCopySucceeds", "scenario/return-copy.returning-a-loaned-copy-succeeds");

        var finding = Assert.Single(Run(model));
        Assert.Equal("test-class-oversized", finding.Code);
        Assert.Contains("2 distinct targets", finding.Message);
        Assert.Contains("use-case/lending.borrow-copy", finding.Message);
        Assert.Contains("use-case/lending.return-copy", finding.Message);
        Assert.Equal(file, finding.Path);
        Assert.Null(finding.Subject);
    }

    /// <summary>File Proving Scenarios Of Two Reactions Reports.</summary>
    [Fact]
    public void FileProvingScenariosOfTwoReactionsReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            Reaction(temp.Path, "reaction/lending.send-due-notice"),
            Reaction(temp.Path, "reaction/lending.send-overdue-notice"),
            Scenario(temp.Path, "scenario/send-due-notice.notice-sends"),
            Scenario(temp.Path, "scenario/send-overdue-notice.notice-sends"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Lending", "Notices"), "NoticeTests.cs", 12);
        Prove(model, file, "NoticeSendsWhenDue", "scenario/send-due-notice.notice-sends");
        Prove(model, file, "NoticeSendsWhenOverdue", "scenario/send-overdue-notice.notice-sends");

        var finding = Assert.Single(Run(model));
        Assert.Equal("test-class-oversized", finding.Code);
        Assert.Contains("2 distinct targets", finding.Message);
        Assert.Contains("reaction/lending.send-due-notice", finding.Message);
        Assert.Contains("reaction/lending.send-overdue-notice", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>File Proving Two Scenarios Of One Use Case Passes.</summary>
    [Fact]
    public void FileProvingTwoScenariosOfOneUseCasePasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-a-reserved-copy-succeeds"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Lending", "Loans", "BorrowCopy"), "BorrowCopyTests.cs", 12);
        Prove(model, file, "BorrowingAnAvailableCopySucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds");
        Prove(model, file, "BorrowingAReservedCopySucceeds", "scenario/borrow-copy.borrowing-a-reserved-copy-succeeds");

        Assert.Empty(Run(model));
    }

    /// <summary>Flows File Proving Two Use Cases Passes.</summary>
    [Fact]
    public void FlowsFileProvingTwoUseCasesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            UseCase(temp.Path, "use-case/lending.return-copy"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"),
            Scenario(temp.Path, "scenario/return-copy.returning-a-loaned-copy-succeeds"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Flows", "BorrowAndReturn"), "BorrowAndReturnHttpTests.cs", 12);
        Prove(model, file, "BorrowingAnAvailableCopySucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds");
        Prove(model, file, "ReturningALoanedCopySucceeds", "scenario/return-copy.returning-a-loaned-copy-succeeds");

        Assert.Empty(Run(model));
    }

    /// <summary>Seams File Proving Two Targets Passes.</summary>
    [Fact]
    public void SeamsFileProvingTwoTargetsPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            UseCase(temp.Path, "use-case/lending.return-copy"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"),
            Scenario(temp.Path, "scenario/return-copy.returning-a-loaned-copy-succeeds"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Seams", "LendingToCatalog"), "LoanBorrowedSeamContractTests.cs", 12);
        Prove(model, file, "BorrowingAnAvailableCopySucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds");
        Prove(model, file, "ReturningALoanedCopySucceeds", "scenario/return-copy.returning-a-loaned-copy-succeeds");

        Assert.Empty(Run(model));
    }

    /// <summary>File With Direct Proves Marks Of Two Use Cases Reports.</summary>
    [Fact]
    public void FileWithDirectProvesMarksOfTwoUseCasesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            UseCase(temp.Path, "use-case/lending.return-copy"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Lending", "Loans"), "LoanTests.cs", 12);
        Prove(model, file, "Borrowing", "use-case/lending.borrow-copy");
        Prove(model, file, "Returning", "use-case/lending.return-copy");

        var finding = Assert.Single(Run(model));
        Assert.Equal("test-class-oversized", finding.Code);
        Assert.Contains("2 distinct targets", finding.Message);
        Assert.Contains("use-case/lending.borrow-copy", finding.Message);
        Assert.Contains("use-case/lending.return-copy", finding.Message);
    }

    /// <summary>Withheld File Proving Two Use Cases Passes.</summary>
    [Fact]
    public void WithheldFileProvingTwoUseCasesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            UseCase(temp.Path, "use-case/lending.return-copy"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"),
            Scenario(temp.Path, "scenario/return-copy.returning-a-loaned-copy-succeeds"));
        var file = WriteTestFile(temp.Path, Path.Combine(".litespec", "proof", "withheld", "Lending"), "WithheldLoanTests.cs", 12);
        Prove(model, file, "BorrowingAnAvailableCopySucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds");
        Prove(model, file, "ReturningALoanedCopySucceeds", "scenario/return-copy.returning-a-loaned-copy-succeeds");

        Assert.Empty(Run(model));
    }

    /// <summary>Plumbing File Proving Two Use Cases Reports.</summary>
    [Fact]
    public void PlumbingFileProvingTwoUseCasesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            UseCase(temp.Path, "use-case/lending.borrow-copy"),
            UseCase(temp.Path, "use-case/lending.return-copy"),
            Scenario(temp.Path, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"),
            Scenario(temp.Path, "scenario/return-copy.returning-a-loaned-copy-succeeds"));
        var file = WriteTestFile(temp.Path, Path.Combine("tests", "Plumbing"), "LoanPlumbingTests.cs", 12);
        Prove(model, file, "BorrowingAnAvailableCopySucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds");
        Prove(model, file, "ReturningALoanedCopySucceeds", "scenario/return-copy.returning-a-loaned-copy-succeeds");

        var finding = Assert.Single(Run(model));
        Assert.Equal("test-class-oversized", finding.Code);
        Assert.Contains("2 distinct targets", finding.Message);
        Assert.Contains("use-case/lending.borrow-copy", finding.Message);
        Assert.Contains("use-case/lending.return-copy", finding.Message);
        Assert.Equal(file, finding.Path);
        Assert.Null(finding.Subject);
    }

    /// <summary>Runs the test class size check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The test class size findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        TestClassSizeChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "test-class-oversized").ToList();
    }

    /// <summary>A model holding the given records and no code yet.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="records">The records the model holds.</param>
    /// <returns>The project model holding the loaded configuration and records.</returns>
    static ProjectModel Model(string root, params Record[] records) => TestModel.Model(TestModel.Config(root), records);

    /// <summary>One command use case record.</summary>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <param name="id">The use case identifier.</param>
    /// <returns>The use case record.</returns>
    static Record UseCase(string root, string id) =>
        TestModel.Record("use-case", id, RecordFile(root, id), """{"kind": "command"}""");

    /// <summary>One reaction record.</summary>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <param name="id">The reaction identifier.</param>
    /// <returns>The reaction record.</returns>
    static Record Reaction(string root, string id) =>
        TestModel.Record("reaction", id, RecordFile(root, id), """{"triggeredBy": ["domain-event/loan.loan-borrowed"]}""");

    /// <summary>One scenario record of the home its identifier names.</summary>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <param name="id">The scenario identifier.</param>
    /// <returns>The scenario record.</returns>
    static Record Scenario(string root, string id)
    {
        var home = id.Split('/')[1].Split('.')[0];

        return TestModel.Record(
            "scenario",
            id,
            RecordFile(root, id),
            """{"given": "A copy sits available.", "when": "The subject runs.", "then": "The outcome holds.", "result": "result/""" + home + """.done"}""");
    }

    /// <summary>The record file path of one identifier: its type folder and its name, under the fixture root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="id">The record identifier.</param>
    /// <returns>The record file path.</returns>
    static string RecordFile(string root, string id) => Path.Combine(root, id.Replace('/', Path.DirectorySeparatorChar) + ".yaml");

    /// <summary>Adds one test element carrying one proves mark for the given record.</summary>
    /// <param name="model">The project model holding the marked test.</param>
    /// <param name="file">The test file the element sits in.</param>
    /// <param name="method">The test method name.</param>
    /// <param name="recordId">The record the proves mark names.</param>
    static void Prove(ProjectModel model, string file, string method, string recordId) =>
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.Test, "LoanTests", method, file, 3,
            [new CodeMark(recordId, MarkStyle.Xml, MarkVerb.Proves, file, 1)], InTests: true));

    /// <summary>Writes one test file holding the given number of comment lines under a folder relative to the fixture root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="folder">The folder path relative to the fixture root.</param>
    /// <param name="file">The file name.</param>
    /// <param name="lines">How many lines the file holds.</param>
    /// <returns>The full path of the written file.</returns>
    static string WriteTestFile(string root, string folder, string file, int lines)
    {
        var absolute = Path.Combine(root, folder);
        Directory.CreateDirectory(absolute);
        File.WriteAllText(Path.Combine(absolute, file), TextOfLines(lines));

        return Path.Combine(absolute, file);
    }

    /// <summary>One file text holding the given number of comment lines, with no ending on the last line.</summary>
    /// <param name="lines">How many lines the text holds.</param>
    /// <returns>The file text.</returns>
    static string TextOfLines(int lines) =>
        string.Join("\n", Enumerable.Range(0, lines).Select(index => "// line " + index));

    /// <summary>Writes the fixture project with the tests folder declared as the test root.</summary>
    /// <param name="root">The fixture root folder.</param>
    static void WriteProject(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            {"stacks": ["dotnet"], "stackConfig": {"dotnet": {"modules": ["src"]}},
             "paths": {"testRoots": ["tests"]}}
            """);
    }
}
