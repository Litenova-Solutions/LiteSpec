using System.Net;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Verify.Full;
using LiteSpec.Cli.Verify.Probes;

namespace LiteSpec.Cli.Tests.Verify.Probes;

/// <summary>Proves <c>litespec verify --probes</c> runs scenario probes against the running product.</summary>
public sealed class VerifyCommandTests
{
    /// <summary>An anonymous probe passes when the host answers the expected status and fields.</summary>
    [Fact]
    public void ProbePassesWhenStatusAndFieldsMatch()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-succeeds", 200, "/state", "lent");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent","loanId":"l1"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        var report = JsonNode.Parse(File.ReadAllText(ReportPath(temp.Path)))!.AsObject();
        Assert.Empty(report["findings"]!.AsArray());
    }

    /// <summary>A probe fails when the host answers another status than the probe expects.</summary>
    [Fact]
    public void ProbeFailsWhenStatusDiffers()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-succeeds", 200, "/state", "lent");

        using var server = TestProbeServer.Start((request, body) => (404, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("[probe-failed]", result.Stdout);
        var report = JsonNode.Parse(File.ReadAllText(ReportPath(temp.Path)))!.AsObject();
        Assert.Equal("probe-failed", report["findings"]![0]!["code"]!.GetValue<string>());
    }

    /// <summary>A probe fails when a field holds another value than the probe expects.</summary>
    [Fact]
    public void ProbeFailsWhenFieldDiffers()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-succeeds", 200, "/state", "lent");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lost"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("[probe-failed]", result.Stdout);
    }

    /// <summary>A probe passes when the problem code equals the expected refusal.</summary>
    [Fact]
    public void ProbePassesWhenRefusalCodeMatches()
    {
        using var temp = ModelFixture.Prepare("small");
        AddRefusalProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-refused", 409, "lending.copy-not-available");

        using var server = TestProbeServer.Start((request, body) => (409, """{"code":"lending.copy-not-available","title":"Copy unavailable"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
    }

    /// <summary>A probe fails when the problem carries another code and type than the expected refusal.</summary>
    [Fact]
    public void ProbeFailsWhenRefusalDiffers()
    {
        using var temp = ModelFixture.Prepare("small");
        AddRefusalProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-refused", 409, "lending.copy-not-available");

        using var server = TestProbeServer.Start((request, body) => (409, """{"code":"lending.other","title":"Other"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("[probe-failed]", result.Stdout);
    }

    /// <summary>A probe is unreachable when no host answers the base address.</summary>
    [Fact]
    public void ProbeReportsUnreachableWhenHostRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-succeeds", 200, "/state", "lent");

        var dead = $"http://127.0.0.1:{FreePort()}";
        var result = RunVerify(temp.Path, dead);

        Assert.Equal(1, result.Status);
        Assert.Contains("[probe-unreachable]", result.Stdout);
    }

    /// <summary>A probe naming no cast person is a usage error reported before anything is sent.</summary>
    [Fact]
    public void ProbeReportsUsageErrorWhenAsNamesNoPerson()
    {
        using var temp = ModelFixture.Prepare("small");
        AddNamedProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-succeeds", "person/unknown", 200);

        var hits = 0;
        using var server = TestProbeServer.Start((request, body) => { hits++; return (200, """{"state":"lent"}"""); });
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(2, result.Status);
        Assert.Equal(0, hits);
        Assert.Contains("person/unknown", result.Stderr);
    }

    /// <summary>With a use-case filter only the probes of that use case run.</summary>
    [Fact]
    public void ProbeRunsOnlySelectedUseCase()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-succeeds", 200, "/state", "lent");
        AddAnonymousProbe(temp.Path, "extend-loan", "scenario/extend-loan.extending-succeeds", 200, "/state", "lent");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl, "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        var probes = JsonNode.Parse(File.ReadAllText(ReportPath(temp.Path)))!["probes"]!.AsArray();
        var probe = Assert.Single(probes);
        Assert.Equal("use-case/lending.borrow-copy", probe!["useCase"]!.GetValue<string>());
    }

    /// <summary>A probe resolves path and body placeholders from the verify values.</summary>
    [Fact]
    public void ProbeResolvesValuesInPathAndBody()
    {
        using var temp = ModelFixture.Prepare("small");
        AddValues(temp.Path, "loan", "l1");
        AddValuesProbe(temp.Path);

        string seenPath = string.Empty;
        string seenBody = string.Empty;
        using var server = TestProbeServer.Start((request, body) =>
        {
            seenPath = request.Url!.AbsolutePath;
            seenBody = body ?? string.Empty;
            return (200, """{"state":"lent"}""");
        });
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Equal("/api/loans/l1", seenPath);
        Assert.Contains("l1", seenBody);
    }

    /// <summary>The values command output fills a probe path and overrides a fixed value of the same name.</summary>
    [Fact]
    public void ValuesFromOverlaysTheFixedValues()
    {
        using var temp = ModelFixture.Prepare("small");
        AddValuesBlock(temp.Path, "    loan: l1", ValuesCommand("process.stdout.write(JSON.stringify({loan:'l2'}))"));
        AddValuesProbe(temp.Path);

        string seenPath = string.Empty;
        using var server = TestProbeServer.Start((request, body) =>
        {
            seenPath = request.Url!.AbsolutePath;
            return (200, """{"state":"lent"}""");
        });
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Equal("/api/loans/l2", seenPath);
    }

    /// <summary>The values command reads the base address the probes run against from LITESPEC_BASE_URL.</summary>
    [Fact]
    public void ValuesCommandReadsTheBaseAddress()
    {
        using var temp = ModelFixture.Prepare("small");
        AddValuesBlock(temp.Path, "    loan: l1", ValuesCommand("process.stdout.write(JSON.stringify({loan:new URL(process.env.LITESPEC_BASE_URL).port}))"));
        AddValuesProbe(temp.Path);

        string seenPath = string.Empty;
        using var server = TestProbeServer.Start((request, body) =>
        {
            seenPath = request.Url!.AbsolutePath;
            return (200, """{"state":"lent"}""");
        });
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Equal($"/api/loans/{new Uri(server.BaseUrl).Port}", seenPath);
    }

    /// <summary>A values command that fails reports one unreachable finding naming verify.valuesFrom and sends nothing.</summary>
    [Fact]
    public void FailingValuesCommandReportsUnreachable()
    {
        using var temp = ModelFixture.Prepare("small");
        AddValuesBlock(temp.Path, "    loan: l1", ValuesCommand("process.exit(3)"));
        AddValuesProbe(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Equal(1, CountOccurrences(result.Stdout, "[probe-unreachable]"));
        Assert.Contains("verify.valuesFrom", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("could not sign", result.Stdout, StringComparison.Ordinal);
        Assert.Empty(server.Paths);
        var report = JsonNode.Parse(File.ReadAllText(ReportPath(temp.Path)))!.AsObject();
        Assert.Single(report["findings"]!.AsArray());
        Assert.All(
            report["probes"]!.AsArray(),
            probe => Assert.Equal("unreachable", probe!["result"]!.GetValue<string>()));
    }

    /// <summary>A values command that fails for several probes still reports the shared failure once.</summary>
    [Fact]
    public void FailingValuesCommandForManyProbesReportsOnce()
    {
        using var temp = ModelFixture.Prepare("small");
        AddValuesBlock(temp.Path, "    loan: l1", ValuesCommand("process.stderr.write('values seed exploded'); process.exit(3)"));
        AddValuesProbe(temp.Path);
        AddAnonymousProbe(temp.Path, "extend-loan", "scenario/extend-loan.extending-succeeds", 200, "/state", "lent");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Equal(1, CountOccurrences(result.Stdout, "[probe-unreachable]"));
        Assert.Equal(1, CountOccurrences(result.Stdout, "values seed exploded"));
        Assert.Contains("verify.valuesFrom", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("could not sign", result.Stdout, StringComparison.Ordinal);
        Assert.Empty(server.Paths);
    }

    /// <summary>Collecting 0 probes exits 1 by default and passes with --allow-empty.</summary>
    [Fact]
    public void ZeroProbesExitsOneUnlessAllowEmpty()
    {
        using var temp = ModelFixture.Prepare("small");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var none = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, none.Status);
        Assert.Contains("0 probes", none.Stdout, StringComparison.Ordinal);
        Assert.Empty(server.Paths);

        var allowed = TestCli.Run(["verify", "--probes", "--root", temp.Path, "--base-url", server.BaseUrl, "--allow-empty"]);

        Assert.Equal(0, allowed.Status);
        Assert.Contains("All 0 probes passed.", allowed.Stdout, StringComparison.Ordinal);
        Assert.Empty(server.Paths);
    }

    /// <summary>A use-case filter that selects no probes exits 1 by default.</summary>
    [Fact]
    public void UseCaseWithZeroProbesExitsOne()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.borrowing-succeeds", 200, "/state", "lent");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl, "use-case/lending.extend-loan");

        Assert.Equal(1, result.Status);
        Assert.Contains("0 probes", result.Stdout, StringComparison.Ordinal);
        Assert.Empty(server.Paths);
    }

    /// <summary>Counts the occurrences of one value in a text.</summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The value to count.</param>
    /// <returns>The occurrence count.</returns>
    static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        int found;

        while ((found = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index = found + value.Length;
        }

        return count;
    }

    /// <summary>A values command that prints no JSON object reports the probe as unreachable.</summary>
    [Fact]
    public void ValuesCommandWithoutJsonObjectReportsUnreachable()
    {
        using var temp = ModelFixture.Prepare("small");
        AddValuesBlock(temp.Path, "    loan: l1", ValuesCommand("process.stdout.write('[1]')"));
        AddValuesProbe(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("[probe-unreachable]", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>A node command line that runs the script, quoted for both the Windows shell and sh.</summary>
    /// <param name="script">The JavaScript to run.</param>
    /// <returns>The command line.</returns>
    static string ValuesCommand(string script) => $"node -e \"{script}\"";

    /// <summary>Adds the verify block with fixed values and a values command.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="values">The fixed value lines, indented under values.</param>
    /// <param name="command">The values command.</param>
    static void AddValuesBlock(string root, string values, string command)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        var quoted = command.Replace("'", "''", StringComparison.Ordinal);
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}  values:{Environment.NewLine}{values}{Environment.NewLine}  valuesFrom: '{quoted}'{Environment.NewLine}");
    }

    /// <summary>A sign-in answered with a redirect counts as signed in; the command does not follow it.</summary>
    [Fact]
    public void SignInRedirectCountsAsSignedIn()
    {
        using var temp = ModelFixture.Prepare("small");
        AddCast(temp.Path);
        AddSignIn(temp.Path);
        AddNamedProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.after-redirect", "person/ava", 200);

        using var server = TestProbeServer.Start((request, body) => request.Url!.AbsolutePath switch
        {
            var path when path.StartsWith("/auth/", StringComparison.Ordinal) => (302, "/"),
            "/" => (404, "{}"),
            _ => (200, """{"state":"lent"}"""),
        });
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("/", server.Paths);
    }

    /// <summary>A secure session cookie from a loopback host goes back on the probe, as a browser sends it to localhost.</summary>
    [Fact]
    public void SecureCookieFromLoopbackGoesBackOnTheProbe()
    {
        using var temp = ModelFixture.Prepare("small");
        AddCast(temp.Path);
        AddSignIn(temp.Path);
        AddNamedProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.with-session", "person/ava", 200);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        server.SignInCookie = "__Host-library-session=abc; path=/; secure; samesite=lax; httponly";
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        var probe = server.Headers.Last();
        Assert.Contains("__Host-library-session=abc", probe["Cookie"] ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A person signed in sends no cookie that another person's sign-in set.</summary>
    [Fact]
    public void AnonymousProbeSendsNoSessionCookie()
    {
        using var temp = ModelFixture.Prepare("small");
        AddCast(temp.Path);
        AddSignIn(temp.Path);
        AddNamedProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.with-session", "person/ava", 200);
        AddAnonymousProbe(temp.Path, "extend-loan", "scenario/extend-loan.anonymous", 200, "/state", "lent");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        server.SignInCookie = "__Host-library-session=abc; path=/; secure; samesite=lax; httponly";
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Contains(server.Headers, headers => headers["Cookie"] is null);
    }

    /// <summary>The verify headers go on every sign-in and probe request.</summary>
    [Fact]
    public void VerifyHeadersGoOnEveryRequest()
    {
        using var temp = ModelFixture.Prepare("small");
        AddCast(temp.Path);
        AddSignIn(temp.Path);
        File.AppendAllText(Path.Combine(temp.Path, ".litespec", "project.yaml"), $"  headers:{Environment.NewLine}    X-Library-Request: '1'{Environment.NewLine}");
        AddNamedProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.with-header", "person/ava", 200);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Equal(2, server.Headers.Count);
        Assert.All(server.Headers, headers => Assert.Equal("1", headers["X-Library-Request"]));
    }

    /// <summary>Without verify headers no extra header is sent.</summary>
    [Fact]
    public void NoVerifyHeadersSendsNone()
    {
        using var temp = ModelFixture.Prepare("small");
        AddCast(temp.Path);
        AddSignIn(temp.Path);
        AddNamedProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.without-header", "person/ava", 200);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.All(server.Headers, headers => Assert.Null(headers["X-Library-Request"]));
    }

    /// <summary>Two mutating probes for the same person receive fresh independent sessions so cookies mutated by probe 1 do not bleed into probe 2.</summary>
    [Fact]
    public void TwoProbesForSamePersonReceiveIndependentSessions()
    {
        using var temp = ModelFixture.Prepare("small");
        AddCast(temp.Path);
        AddSignIn(temp.Path);
        AddNamedProbeWithMethod(temp.Path, "borrow-copy", "scenario/borrow-copy.first-borrow", "person/ava", "POST", 200);
        AddNamedProbeWithMethod(temp.Path, "extend-loan", "scenario/extend-loan.first-extend", "person/ava", "POST", 200);

        var signInNumber = 0;
        var probeNumber = 0;
        using var server = TestProbeServer.Start((request, body) =>
        {
            if (request.Url!.AbsolutePath.StartsWith("/auth/", StringComparison.Ordinal))
            {
                return (200, """{"signedIn":true}""");
            }

            return (200, """{"state":"lent"}""");
        });
        server.ResponseCookie = request =>
        {
            if (request.Url!.AbsolutePath.StartsWith("/auth/", StringComparison.Ordinal))
            {
                signInNumber++;
                return $"session=s{signInNumber}; path=/";
            }

            probeNumber++;
            return probeNumber == 1 ? "workspace=closed; path=/" : null;
        };

        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        var signIns = server.Paths.Count(path => path.StartsWith("/auth/", StringComparison.Ordinal));
        Assert.Equal(2, signIns);

        var probeHeaders = server.Headers
            .Where((_, index) => !server.Paths.ElementAt(index).StartsWith("/auth/", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(2, probeHeaders.Count);
        Assert.Contains("session=s1", probeHeaders[0]["Cookie"] ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("session=s2", probeHeaders[1]["Cookie"] ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("workspace=closed", probeHeaders[1]["Cookie"] ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Read probes for one cast person sign in once and reuse the cached sign-in cookies.</summary>
    [Fact]
    public void ReadProbesForSamePersonSignInOnce()
    {
        using var temp = ModelFixture.Prepare("small");
        AddCast(temp.Path);
        AddSignIn(temp.Path);
        AddNamedProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.read-one", "person/ava", 200);
        AddNamedProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.read-two", "person/ava", 200);
        AddNamedProbe(temp.Path, "extend-loan", "scenario/extend-loan.read-three", "person/ava", 200);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        server.ResponseCookie = request => request.Url!.AbsolutePath.StartsWith("/auth/", StringComparison.Ordinal)
            ? "session=cached; path=/"
            : null;
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Equal(1, server.Paths.Count(path => path.StartsWith("/auth/", StringComparison.Ordinal)));

        var probeHeaders = server.Headers
            .Where((_, index) => !server.Paths.ElementAt(index).StartsWith("/auth/", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(3, probeHeaders.Count);
        Assert.All(probeHeaders, headers => Assert.Contains("session=cached", headers["Cookie"] ?? string.Empty, StringComparison.Ordinal));
    }

    /// <summary>Parallel read probes report findings in the original probe order, not completion order.</summary>
    [Fact]
    public void ParallelReadProbesKeepFindingOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.order-one", 200, "/state", "lent");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.order-two", 200, "/state", "lent");
        AddAnonymousProbe(temp.Path, "extend-loan", "scenario/extend-loan.order-three", 201, "/state", "lent");

        using var server = TestProbeServer.Start((request, body) => (500, """{"state":"boom"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        var report = JsonNode.Parse(File.ReadAllText(ReportPath(temp.Path)))!.AsObject();
        var expected = report["probes"]!.AsArray().Select(probe => probe!["scenario"]!.GetValue<string>()).ToList();
        var actual = report["findings"]!.AsArray().Select(finding => finding!["subject"]!.GetValue<string>()).Distinct().ToList();
        Assert.Equal(expected, actual);
    }

    /// <summary>Only read methods and non-auth refusal probes may reuse a cached sign-in.</summary>
    [Fact]
    public void CachedSignInClassification()
    {
        Assert.True(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("GET", "/api/loans", 200)));
        Assert.True(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("HEAD", "/api/loans", 200)));
        Assert.True(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("POST", "/api/loans", 409)));
        Assert.True(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("DELETE", "/api/loans/l1", 403)));
        Assert.False(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("POST", "/api/loans", 200)));
        Assert.False(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("POST", "/api/loans", 500)));
        Assert.False(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("GET", "/auth/development", 200)));
        Assert.False(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("POST", "/api/sessions", 401)));
        Assert.False(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("GET", "/account/sign-in", 404)));
        Assert.False(ProbeSession.IsReadOnlyOrStatelessRefusal(ClassificationProbe("POST", "/account/logout", 409)));
    }

    /// <summary>Builds one probe case for the cached sign-in classification.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The request path.</param>
    /// <param name="status">The expected status.</param>
    /// <returns>The probe case.</returns>
    static ProbeCase ClassificationProbe(string method, string path, int status) => new(
        "scenario/borrow-copy.classification",
        "use-case/lending.borrow-copy",
        "borrow-copy.yaml",
        1,
        "person/ava",
        method,
        path,
        null,
        status,
        null,
        []);

    /// <summary>The verify.cleanup hook executes even when a probe fails and receives LITESPEC_BASE_URL.</summary>
    [Fact]
    public void CleanupRunsEvenWhenProbeFailsAndReceivesBaseUrl()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.failing", 200, "/state", "lent");
        var marker = Path.Combine(temp.Path, "cleanup-ran.txt");
        var cleanupScript = ValuesCommand(
            $"require('fs').writeFileSync('{marker.Replace("\\", "\\\\", StringComparison.Ordinal)}', process.env.LITESPEC_BASE_URL || '')");
        var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}  cleanup: '{cleanupScript.Replace("'", "''", StringComparison.Ordinal)}'{Environment.NewLine}");

        using var server = TestProbeServer.Start((request, body) => (500, """{"error":"boom"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("[probe-failed]", result.Stdout, StringComparison.Ordinal);
        Assert.True(File.Exists(marker), "cleanup marker file");
        Assert.Equal(server.BaseUrl, File.ReadAllText(marker));
    }

    /// <summary>A non-zero verify.cleanup exit fails the run without hiding probe findings.</summary>
    [Fact]
    public void NonZeroCleanupFailsRun()
    {
        using var temp = ModelFixture.Prepare("small");
        AddAnonymousProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.passing", 200, "/state", "lent");
        var cleanupScript = ValuesCommand("process.stderr.write('cleanup failed'); process.exit(4)");
        var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}  cleanup: '{cleanupScript.Replace("'", "''", StringComparison.Ordinal)}'{Environment.NewLine}");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = RunVerify(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Contains("[probe-cleanup-failed]", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Verify help lists the full form, its adversarial, factory and format options, and the persistence and production stages the full run includes.</summary>
    [Fact]
    public void HelpListsEveryVerifyFormAndFullOption()
    {
        var result = TestCli.Run("verify", "--help");

        Assert.Equal(0, result.Status);
        Assert.Contains("--full", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("--adversarial", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("--ui-url", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("--concurrency", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("every skip flag is refused", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("--factory", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("--format json", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("persistence compatibility check", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("production smoke", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Syncs the derived files, then runs the probe lane and captures its output.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="baseUrl">The base address.</param>
    /// <param name="useCase">The use-case filter, or null.</param>
    /// <returns>The exit code and the two output streams.</returns>
    static CliResult RunVerify(string root, string baseUrl, string? useCase = null)
    {
        // The probe lane also checks the derived telemetry wiring against the
        // records, so the synced files must exist and match before it runs.
        FullVerifyCommandTests.RunSync(root);

        string[] args = useCase is null
            ? ["verify", "--probes", "--root", root, "--base-url", baseUrl]
            : ["verify", "--probes", "--root", root, "--base-url", baseUrl, "--use-case", useCase];

        return TestCli.Run(args);
    }

    /// <summary>Adds one anonymous probe scenario to the use case.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="folder">The use-case folder, such as borrow-copy.</param>
    /// <param name="scenario">The scenario id.</param>
    /// <param name="status">The expected status.</param>
    /// <param name="path">The field path.</param>
    /// <param name="equals">The expected value.</param>
    static void AddAnonymousProbe(string root, string folder, string scenario, int status, string path, string equals)
    {
        var page = UseCaseFile(root, folder);
        var result = folder == "borrow-copy" ? "result/borrow-copy.borrowed" : "result/extend-loan.extended";
        AppendScenarioEntry(page, $"""
            - id: {scenario}
              title: Added Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: {result}
              probe:
                request:
                  method: GET
                  path: /api/loans
                expect:
                  status: {status}
                  fields:
                  - path: {path}
                    equals: {equals}
            """);
    }

    /// <summary>Adds one refusal probe scenario to the use case.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="folder">The use-case folder.</param>
    /// <param name="scenario">The scenario id.</param>
    /// <param name="status">The expected status.</param>
    /// <param name="refusal">The expected refusal.</param>
    static void AddRefusalProbe(string root, string folder, string scenario, int status, string refusal)
    {
        var page = UseCaseFile(root, folder);
        var result = folder == "borrow-copy" ? "result/borrow-copy.copy-unavailable" : "result/extend-loan.extension-refused";
        File.AppendAllText(page, $"""
            {Environment.NewLine}scenarios:
            - id: {scenario}
              title: Added Refusal Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is unavailable.
              result: {result}
              probe:
                request:
                  method: GET
                  path: /api/loans
                expect:
                  status: {status}
                  refusal: {refusal}
            """);
    }

    /// <summary>Adds one named read probe scenario to the use case.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="folder">The use-case folder.</param>
    /// <param name="scenario">The scenario id.</param>
    /// <param name="person">The cast person id.</param>
    /// <param name="status">The expected status.</param>
    static void AddNamedProbe(string root, string folder, string scenario, string person, int status) =>
        AddNamedProbeWithMethod(root, folder, scenario, person, "GET", status);

    /// <summary>Adds one named probe scenario with the given method to the use case.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="folder">The use-case folder.</param>
    /// <param name="scenario">The scenario id.</param>
    /// <param name="person">The cast person id.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="status">The expected status.</param>
    static void AddNamedProbeWithMethod(string root, string folder, string scenario, string person, string method, int status)
    {
        var page = UseCaseFile(root, folder);
        var result = folder == "borrow-copy" ? "result/borrow-copy.borrowed" : "result/extend-loan.extended";
        AppendScenarioEntry(page, $"""
            - id: {scenario}
              title: Added Named Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: {result}
              probe:
                as: {person}
                request:
                  method: {method}
                  path: /api/loans
                expect:
                  status: {status}
            """);
    }

    /// <summary>Appends one scenario YAML entry to a use-case file, writing the scenarios header only once.</summary>
    /// <param name="page">The use-case YAML file path.</param>
    /// <param name="entry">The scenario entry YAML starting with "- id:".</param>
    static void AppendScenarioEntry(string page, string entry)
    {
        var existing = File.ReadAllText(page);
        var hasScenarios = existing.Contains("\nscenarios:", StringComparison.Ordinal)
            || existing.StartsWith("scenarios:", StringComparison.Ordinal);
        var prefix = hasScenarios ? Environment.NewLine : $"{Environment.NewLine}scenarios:{Environment.NewLine}";
        File.AppendAllText(page, prefix + entry);
    }

    /// <summary>Adds the verify values block naming one fixed value.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="name">The value name.</param>
    /// <param name="value">The value.</param>
    static void AddValues(string root, string name, string value)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}  values:{Environment.NewLine}    {name}: {value}{Environment.NewLine}");
    }

    /// <summary>Adds one values probe resolving the loan value in its path and body.</summary>
    /// <param name="root">The fixture root.</param>
    static void AddValuesProbe(string root)
    {
        var page = UseCaseFile(root, "borrow-copy");
        File.AppendAllText(page, $$"""
            {{Environment.NewLine}}scenarios:
            - id: scenario/borrow-copy.values-probe
              title: Added Values Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                request:
                  method: POST
                  path: /api/loans/{loan}
                  body:
                    loanId: "{loan}"
                expect:
                  status: 200
                  fields:
                  - path: /state
                    equals: lent
            """);
    }

    /// <summary>Adds one cast person the probes can name.</summary>
    /// <param name="root">The fixture root.</param>
    static void AddCast(string root)
    {
        var cast = Path.Combine(root, ".litespec", "cast.yaml");
        File.WriteAllText(cast, """
            type: cast
            id: cast/fixture-library
            title: Fixture Library Cast
            summary: A test library with one reader.
            parties:
            - type: party
              id: party/fixture-library
              name: Fixture Library
              uses: product
              description: A test library.
            people:
            - type: person
              id: person/ava
              name: Ava
              actor: actor/reader
              party: party/fixture-library
              email: ava@fixture-library.example
              does: Borrows copies.
            """);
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

    /// <summary>The verify report path of one consumer.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The absolute report path.</returns>
    static string ReportPath(string root) => Path.Combine(root, ".litespec", "verify", "report.json");

    /// <summary>Finds a free local port for the unreachable case.</summary>
    /// <returns>The free port number.</returns>
    static int FreePort()
    {
        using var socket = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        socket.Start();
        var port = ((System.Net.IPEndPoint)socket.LocalEndpoint).Port;
        socket.Stop();
        return port;
    }
}
