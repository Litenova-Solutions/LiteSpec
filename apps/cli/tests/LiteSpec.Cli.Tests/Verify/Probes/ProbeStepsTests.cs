using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Verify.Adversarial;
using LiteSpec.Cli.Tests.Verify.Full;
using LiteSpec.Cli.Verify.Probes;

namespace LiteSpec.Cli.Tests.Verify.Probes;

/// <summary>Proves <c>litespec verify --probes</c> and <c>litespec verify --adversarial</c> run multi-step probes with saved values.</summary>
public sealed class ProbeStepsTests
{
    /// <summary>A two-step probe saves a string id from the first response and resolves it in the second path and body.</summary>
    [Fact]
    public void TwoStepProbeSavesStringIdIntoPathAndBody()
    {
        using var temp = ModelFixture.Prepare("small");
        AddScenario(temp.Path, "borrow-copy", """
            - id: scenario/borrow-copy.two-step-save
              title: Added Two Step Probe
              given: A reader holds a copy.
              when: The reader borrows the copy and extends the loan.
              then: The loan is extended.
              result: result/borrow-copy.borrowed
              probe:
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                    fields:
                    - path: /state
                      equals: lent
                  save:
                    loanId: /loanId
                - request:
                    method: POST
                    path: /api/loans/{loanId}/extend
                    body:
                      loanId: "{loanId}"
                  expect:
                    status: 200
                    fields:
                    - path: /state
                      equals: extended
            """);

        string seenBody = string.Empty;
        using var server = TestProbeServer.Start((request, body) =>
        {
            seenBody = body ?? string.Empty;
            return request.Url!.AbsolutePath switch
            {
                "/api/loans" => (201, """{"loanId":"l42","state":"lent"}"""),
                "/api/loans/l42/extend" => (200, """{"state":"extended"}"""),
                _ => (404, "{}"),
            };
        });
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Equal(["/api/loans", "/api/loans/l42/extend"], server.Paths.ToList());
        Assert.Contains("l42", seenBody, StringComparison.Ordinal);
    }

    /// <summary>A three-step probe saves a numeric value and a second string id into the paths and body of the later steps.</summary>
    [Fact]
    public void ThreeStepProbeSavesNumericAndStringValues()
    {
        using var temp = ModelFixture.Prepare("small");
        AddScenario(temp.Path, "borrow-copy", """
            - id: scenario/borrow-copy.three-step-save
              title: Added Three Step Probe
              given: A reader holds a copy.
              when: The reader borrows copies and reserves a room.
              then: The loan is reserved.
              result: result/borrow-copy.borrowed
              probe:
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                  save:
                    loanId: /loanId
                    copies: /availableCopies
                - request:
                    method: GET
                    path: /api/copies/{copies}
                  expect:
                    status: 200
                    fields:
                    - path: /state
                      equals: available
                  save:
                    room: /room
                - request:
                    method: POST
                    path: /api/loans/{loanId}/reserve
                    body:
                      copies: "{copies}"
                      room: "{room}"
                  expect:
                    status: 200
                    fields:
                    - path: /state
                      equals: reserved
            """);

        string seenBody = string.Empty;
        using var server = TestProbeServer.Start((request, body) =>
        {
            seenBody = body ?? string.Empty;
            return request.Url!.AbsolutePath switch
            {
                "/api/loans" => (201, """{"loanId":"l7","availableCopies":3,"state":"lent"}"""),
                "/api/copies/3" => (200, """{"room":"east","state":"available"}"""),
                "/api/loans/l7/reserve" => (200, """{"state":"reserved"}"""),
                _ => (404, "{}"),
            };
        });
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Equal(["/api/loans", "/api/copies/3", "/api/loans/l7/reserve"], server.Paths.ToList());
        Assert.Contains("\"3\"", seenBody, StringComparison.Ordinal);
        Assert.Contains("east", seenBody, StringComparison.Ordinal);
    }

    /// <summary>Saved values convert strings directly and numbers and booleans by their JSON text, and a missing pointer is an error.</summary>
    [Fact]
    public void ExtractSavedValuesConvertsScalarsAndRejectsMissingPointer()
    {
        var step = new ProbeStep(
            null,
            "POST",
            "/api/loans",
            null,
            201,
            null,
            [],
            new Dictionary<string, string> { ["loanId"] = "/loanId", ["copies"] = "/availableCopies", ["flag"] = "/flag" });

        ProbeEvaluation.ExtractSavedValues(step, """{"loanId":"l1","availableCopies":3,"flag":true}""", out var extracted, out var error);

        Assert.Null(error);
        Assert.Equal("l1", extracted["loanId"]);
        Assert.Equal("3", extracted["copies"]);
        Assert.Equal("true", extracted["flag"]);

        ProbeEvaluation.ExtractSavedValues(step, """{"loanId":"l1"}""", out _, out var missing);

        Assert.NotNull(missing);
        Assert.Contains("/availableCopies", missing, StringComparison.Ordinal);
    }

    /// <summary>The steps of one probe share one session per caller, and a later probe signs in fresh without the first probe cookies.</summary>
    [Fact]
    public void MultiStepProbeSharesSessionAndNextProbeIsIsolated()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AddSignIn(temp.Path);
        AddScenario(temp.Path, "borrow-copy", """
            - id: scenario/borrow-copy.shared-session
              title: Added Shared Session Probe
              given: A reader holds a copy.
              when: The reader borrows the copy and reads the loan.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                as: person/ava
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                  save:
                    loanId: /loanId
                - request:
                    method: GET
                    path: /api/loans/{loanId}
                  expect:
                    status: 200
                    fields:
                    - path: /state
                      equals: lent
            """);
        AddScenario(temp.Path, "extend-loan", """
            - id: scenario/extend-loan.after-shared-session
              title: Added Later Probe
              given: A reader holds a copy.
              when: The reader extends the loan.
              then: The loan is extended.
              result: result/extend-loan.extended
              probe:
                as: person/ava
                request:
                  method: POST
                  path: /api/loans/l1/extend
                expect:
                  status: 200
                  fields:
                  - path: /state
                    equals: lent
            """);

        var signInNumber = 0;
        using var server = TestProbeServer.Start((request, body) => request.Url!.AbsolutePath switch
        {
            "/api/loans" => (201, """{"loanId":"l1","state":"lent"}"""),
            "/api/loans/l1" => (200, """{"state":"lent"}"""),
            "/api/loans/l1/extend" => (200, """{"state":"lent"}"""),
            var path when path.StartsWith("/auth/", StringComparison.Ordinal) => (200, """{"signedIn":true}"""),
            _ => (404, "{}"),
        });
        server.ResponseCookie = request =>
        {
            var path = request.Url!.AbsolutePath;
            if (path.StartsWith("/auth/", StringComparison.Ordinal))
            {
                signInNumber++;
                return $"session=s{signInNumber}; path=/";
            }

            return path == "/api/loans" ? "workspace=step-one; path=/" : null;
        };
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Equal(2, server.Paths.Count(path => path.StartsWith("/auth/", StringComparison.Ordinal)));
        var calls = server.Paths.Zip(server.Headers).ToList();
        var read = Assert.Single(calls, call => call.First == "/api/loans/l1");
        Assert.Contains("session=s1", read.Second["Cookie"] ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("workspace=step-one", read.Second["Cookie"] ?? string.Empty, StringComparison.Ordinal);
        var later = Assert.Single(calls, call => call.First == "/api/loans/l1/extend");
        Assert.Contains("session=s2", later.Second["Cookie"] ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("workspace=step-one", later.Second["Cookie"] ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A save pointer missing from the response body is a probe-failed finding and no later step runs.</summary>
    [Fact]
    public void MissingSavePointerFailsAndStopsTheProbe()
    {
        using var temp = ModelFixture.Prepare("small");
        AddScenario(temp.Path, "borrow-copy", """
            - id: scenario/borrow-copy.missing-save
              title: Added Missing Save Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                  save:
                    loanId: /missingId
                - request:
                    method: GET
                    path: /api/loans/{loanId}
                  expect:
                    status: 200
            """);

        using var server = TestProbeServer.Start((request, body) => (201, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("[probe-failed]", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("/missingId", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("step 1", result.Stdout, StringComparison.Ordinal);
        Assert.Equal(["/api/loans"], server.Paths.ToList());
    }

    /// <summary>An unknown cast person on the second step is a usage error reported before anything is sent.</summary>
    [Fact]
    public void UnknownAsOnSecondStepExitsTwo()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AddScenario(temp.Path, "borrow-copy", """
            - id: scenario/borrow-copy.unknown-step-as
              title: Added Unknown Step Caller Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                as: person/ava
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                - as: person/ghost
                  request:
                    method: GET
                    path: /api/loans
                  expect:
                    status: 200
            """);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(2, result.Status);
        Assert.Contains("person/ghost", result.Stderr, StringComparison.Ordinal);
        Assert.Empty(server.Paths);
    }

    /// <summary>The access matrix replays the setup steps and then the final step with no session and the saved id in its path, and the wrong-role matrix replays the setup steps again before its person loop.</summary>
    [Fact]
    public void AdversarialAccessReplaysSetupAndAppliesToFinalStep()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AddScenario(temp.Path, "borrow-copy", """
            - id: scenario/borrow-copy.adversarial-steps
              title: Added Adversarial Steps Probe
              given: A reader holds a copy.
              when: The reader borrows the copy and reads the loan.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                as: person/ava
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                  save:
                    loanId: /loanId
                - request:
                    method: GET
                    path: /api/loans/{loanId}
                  expect:
                    status: 200
            """);

        using var server = TestProbeServer.Start((request, body) => request.Url!.AbsolutePath switch
        {
            "/api/loans" => (201, """{"loanId":"l9","state":"lent"}"""),
            "/api/loans/l9" => (200, """{"state":"lent"}"""),
            _ => (404, "{}"),
        });
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Equal(["access-limit-failed"], AdversarialFixture.ReportCodes(temp.Path));
        Assert.Equal(["/api/loans", "/api/loans/l9", "/api/loans"], server.Paths.ToList());
    }

    /// <summary>The race matrix replays the setup steps and then sends the final step five times with the saved id in its path.</summary>
    [Fact]
    public void AdversarialRaceReplaysSetupAndAppliesToFinalStep()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AdversarialFixture.PatchIdempotencyKey(temp.Path, "borrow-copy");
        AddScenario(temp.Path, "borrow-copy", """
            - id: scenario/borrow-copy.adversarial-race-steps
              title: Added Adversarial Race Steps Probe
              given: A reader holds a copy.
              when: The reader borrows the copy and extends the loan five times at once.
              then: The loan is extended once.
              result: result/borrow-copy.borrowed
              probe:
                as: person/ava
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                  save:
                    loanId: /loanId
                - request:
                    method: POST
                    path: /api/loans/{loanId}/extend
                    body:
                      note: hello
                  expect:
                    status: 200
            """);

        using var server = TestProbeServer.Start((request, body) => request.Url!.AbsolutePath switch
        {
            "/api/loans" => (201, """{"loanId":"l9","state":"lent"}"""),
            "/api/loans/l9/extend" => (500, """{"code":"extend.failed"}"""),
            _ => (404, "{}"),
        });
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("idempotency-failed", AdversarialFixture.ReportCodes(temp.Path));
        Assert.True(server.Paths.Count(path => path == "/api/loans") >= 2, "the setup step replays before the race matrix");
        Assert.True(
            server.Paths.Count(path => path == "/api/loans/l9/extend") >= 6,
            "the access replay and the five race repeats reach the final step with the saved id");
        Assert.All(server.Paths, path => Assert.NotEqual("/api/loans/{loanId}/extend", path));
    }

    /// <summary>The input matrix replays the setup steps fresh for each variant of the final step body, with the saved id in its path.</summary>
    [Fact]
    public void AdversarialInputReplaysSetupForEachVariantOfFinalStep()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AddScenario(temp.Path, "borrow-copy", """
            - id: scenario/borrow-copy.adversarial-input-steps
              title: Added Adversarial Input Steps Probe
              given: A reader holds a copy.
              when: The reader borrows the copy and extends the loan with a note.
              then: The loan is extended.
              result: result/borrow-copy.borrowed
              probe:
                as: person/ava
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                  save:
                    loanId: /loanId
                - request:
                    method: POST
                    path: /api/loans/{loanId}/extend
                    body:
                      note: hello
                  expect:
                    status: 200
            """);

        using var server = TestProbeServer.Start((request, body) => request.Url!.AbsolutePath switch
        {
            "/api/loans" => (201, """{"loanId":"l9","state":"lent"}"""),
            "/api/loans/l9/extend" when (body ?? string.Empty).Contains("12345", StringComparison.Ordinal) => (500, """{"code":"extend.failed"}"""),
            "/api/loans/l9/extend" when (body ?? string.Empty).Contains("hello", StringComparison.Ordinal) => (200, """{"state":"extended"}"""),
            "/api/loans/l9/extend" => (400, """{"code":"extend.refused"}"""),
            _ => (404, "{}"),
        });
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("input-handling-failed", AdversarialFixture.ReportCodes(temp.Path));
        Assert.True(server.Paths.Count(path => path == "/api/loans") >= 3, "the setup step replays for the access run and each input variant");
        Assert.All(
            server.Paths.Where(path => path.EndsWith("/extend", StringComparison.Ordinal)),
            path => Assert.Equal("/api/loans/l9/extend", path));
    }

    /// <summary>The record schema accepts a valid single-step probe and a valid multi-step probe with save pointers.</summary>
    [Fact]
    public void SchemaAcceptsSingleStepAndMultiStepProbes()
    {
        using var single = ModelFixture.Prepare("small");
        AddScenario(single.Path, "borrow-copy", """
            - id: scenario/borrow-copy.schema-single
              title: Added Schema Single Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                request:
                  method: GET
                  path: /api/loans
                expect:
                  status: 200
            """);
        var singleCheck = RunModelCheck(single.Path);
        Assert.DoesNotContain("\"record-invalid\"", singleCheck.Output, StringComparison.Ordinal);

        using var multi = ModelFixture.Prepare("small");
        AddScenario(multi.Path, "borrow-copy", """
            - id: scenario/borrow-copy.schema-multi
              title: Added Schema Multi Probe
              given: A reader holds a copy.
              when: The reader borrows the copy and reads the loan.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                steps:
                - request:
                    method: POST
                    path: /api/loans
                  expect:
                    status: 201
                  save:
                    loanId: /loanId
                - request:
                    method: GET
                    path: /api/loans/{loanId}
                  expect:
                    status: 200
            """);
        var multiCheck = RunModelCheck(multi.Path);
        Assert.DoesNotContain("\"record-invalid\"", multiCheck.Output, StringComparison.Ordinal);
    }

    /// <summary>The record schema rejects a probe holding both the single-step form and steps, and a probe with an empty steps list.</summary>
    [Fact]
    public void SchemaRejectsHybridAndEmptyStepsProbes()
    {
        using var hybrid = ModelFixture.Prepare("small");
        AddScenario(hybrid.Path, "borrow-copy", """
            - id: scenario/borrow-copy.schema-hybrid
              title: Added Schema Hybrid Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                request:
                  method: GET
                  path: /api/loans
                expect:
                  status: 200
                steps:
                - request:
                    method: GET
                    path: /api/loans
                  expect:
                    status: 200
            """);
        var hybridCheck = RunModelCheck(hybrid.Path);
        Assert.Equal(1, hybridCheck.Status);
        Assert.Contains("record-invalid", hybridCheck.Output, StringComparison.Ordinal);

        using var empty = ModelFixture.Prepare("small");
        AddScenario(empty.Path, "borrow-copy", """
            - id: scenario/borrow-copy.schema-empty-steps
              title: Added Schema Empty Steps Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                steps: []
            """);
        var emptyCheck = RunModelCheck(empty.Path);
        Assert.Equal(1, emptyCheck.Status);
        Assert.Contains("record-invalid", emptyCheck.Output, StringComparison.Ordinal);
    }

    /// <summary>Syncs the derived files, then runs the probe lane and captures its output.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="baseUrl">The base address.</param>
    /// <returns>The exit code and the two output streams.</returns>
    static CliResult RunVerify(string root, string baseUrl)
    {
        // The probe lane also checks the derived telemetry wiring against the
        // records, so the synced files must exist and match before it runs.
        FullVerifyCommandTests.RunSync(root);

        return TestCli.Run(["verify", "--probes", "--root", root, "--base-url", baseUrl]);
    }

    /// <summary>Runs the model check and captures its output.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The exit code and the output.</returns>
    static CliResult RunModelCheck(string root) =>
        TestCli.Run(["check", "--root", root, "--format", "json"]);

    /// <summary>Adds one scenario entry, holding a probe, to the use case.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="folder">The use-case folder, such as borrow-copy.</param>
    /// <param name="entry">The scenario entry YAML starting with "- id:".</param>
    static void AddScenario(string root, string folder, string entry)
    {
        var page = UseCaseFile(root, folder);
        var existing = File.ReadAllText(page);
        var hasScenarios = existing.Contains("\nscenarios:", StringComparison.Ordinal)
            || existing.StartsWith("scenarios:", StringComparison.Ordinal);
        var prefix = hasScenarios ? Environment.NewLine : $"{Environment.NewLine}scenarios:{Environment.NewLine}";
        File.AppendAllText(page, prefix + entry + Environment.NewLine);
    }

    /// <summary>Adds the verify sign-in block to the project file.</summary>
    /// <param name="root">The fixture root.</param>
    static void AddSignIn(string root)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}  signIn:{Environment.NewLine}  - method: GET{Environment.NewLine}    path: /auth/development/{{person}}{Environment.NewLine}");
    }

    /// <summary>The use-case record file of one folder.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="folder">The use-case folder.</param>
    /// <returns>The absolute record file path.</returns>
    static string UseCaseFile(string root, string folder) => folder switch
    {
        "borrow-copy" => Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"),
        _ => Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
    };
}
