namespace LiteSpec.Cli.Tests.Model.Marks;

/// <summary>Proves the clean marks fixture reports none of the traceability findings.</summary>
public sealed class CleanMarksTests
{
    /// <summary>Gets every traceability finding code the CLI reports.</summary>
    public static TheoryData<string> TraceabilityCodes
    {
        get
        {
            TheoryData<string> data = new();

            foreach (var code in new[]
            {
                "mark-missing",
                "mark-unknown",
                "mark-count-invalid",
                "mark-folder-drift",
                "code-placement-drift",
                "act-event-undeclared",
                "act-event-unimplemented",
                "use-case-act-missing",
                "aggregate-unimplemented",
                "reaction-unimplemented",
                "job-unimplemented",
                "external-system-unimplemented",
                "use-case-endpoint-missing",
                "effect-unimplemented",
                "use-case-unreached",
            })
            {
                data.Add(code);
            }

            return data;
        }
    }

    /// <summary>Clean Fixture Reports No.</summary>
    /// <param name="code">The traceability finding code the case checks the clean fixture against.</param>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory]
    [MemberData(nameof(TraceabilityCodes))]
    // The MemberData values name each traceability code case.
    public void Clean_Fixture_Reports_No(string code)
    {
        using var fixture = MarksFixture.Prepare("clean");
        AlignGeneratedNames(fixture.Path);
        var findings = MarksFixture.Check(fixture.Path);

        Assert.DoesNotContain(code, findings.Select(finding => finding.Code));
    }

    /// <summary>Marked Rule Exception Proves Its Refusal Code.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void MarkedRuleExceptionProvesItsRefusalCode()
    {
        using var fixture = MarksFixture.Prepare("clean");
        var findings = MarksFixture.Check(fixture.Path);

        Assert.DoesNotContain(
            findings,
            finding => finding.Code == "refusal-unimplemented" && finding.Subject == "result/borrow-copy.copy-unavailable");
    }

    /// <summary>Renames the fixture copies that v7 placement expects as sealed generated files: port interfaces, the Inputs and Definitions files of a use case, and the Domain Exceptions files. It also moves the scenario test into the closed Library.AcceptanceTests project under its closed ScenarioTests suffix, and writes that project's matching project file when the fixture folder holds none.</summary>
    /// <param name="root">The prepared fixture folder holding the copies to rename.</param>
    static void AlignGeneratedNames(string root)
    {
        foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".generated.cs", StringComparison.Ordinal))
            {
                continue;
            }

            var segments = file.Split(Path.DirectorySeparatorChar);
            var isPortInterface = segments.Contains("Ports") && Path.GetFileName(file).StartsWith('I');
            if (isPortInterface || segments.Contains("Definitions") || segments.Contains("Inputs") || segments.Contains("Exceptions"))
            {
                File.Move(file, file[..^3] + ".generated.cs");
            }
        }

        var tests = Path.Combine(root, "apps", "api", "tests", "Library.Acceptance.Tests");
        var acceptance = Path.Combine(root, "apps", "api", "tests", "Library.AcceptanceTests");

        if (Directory.Exists(tests))
        {
            Directory.Move(tests, acceptance);
        }

        var projectFile = Path.Combine(acceptance, "Library.AcceptanceTests.csproj");

        if (Directory.Exists(acceptance) && !File.Exists(projectFile))
        {
            File.WriteAllText(projectFile, "<Project></Project>\n");
        }

        var scenario = Path.Combine(acceptance, "Lending", "Loans", "BorrowCopy", "BorrowCopyScenarios.cs");

        if (File.Exists(scenario))
        {
            var target = Path.Combine(Path.GetDirectoryName(scenario)!, "BorrowCopyScenarioTests.cs");
            File.WriteAllText(target, File.ReadAllText(scenario).Replace("class BorrowCopyScenarios", "class BorrowCopyScenarioTests", StringComparison.Ordinal));
            File.Delete(scenario);
        }
    }
}
