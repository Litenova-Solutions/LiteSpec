using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Verify.Probes;

namespace LiteSpec.Cli.Tests.Verify.Adversarial;

/// <summary>Proves parallel adversarial probes keep deterministic report order and reuse one cached sign-in.</summary>
public sealed class AdversarialParallelTests
{
    /// <summary>Two read probes replayed in parallel report access findings in probe order.</summary>
    [Fact]
    public void ParallelReadProbesKeepFindingOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AdversarialFixture.AddProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.parallel-order-one", "person/ava", "GET", "/api/loans", null, 200);
        AdversarialFixture.AddProbe(temp.Path, "extend-loan", "scenario/extend-loan.parallel-order-two", "person/ava", "GET", "/api/loans", null, 200);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        var report = JsonNode.Parse(File.ReadAllText(AdversarialFixture.ReportPath(temp.Path)))!.AsObject();
        var expected = report["probes"]!.AsArray().Select(probe => probe!["scenario"]!.GetValue<string>()).ToList();
        var actual = report["findings"]!.AsArray().Select(finding => finding!["subject"]!.GetValue<string>()).Distinct().ToList();
        Assert.Equal(expected, actual);
        Assert.All(report["findings"]!.AsArray(), finding => Assert.Equal("access-limit-failed", finding!["code"]!.GetValue<string>()));
    }

    /// <summary>Input variants of signed-in probes reuse one cached sign-in and never share a cookie container.</summary>
    [Fact]
    public void InputVariantsReuseSignInWithoutSharingCookies()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AddSignIn(temp.Path);
        AdversarialFixture.AddProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.parallel-input-one", "person/ava", "POST", "/api/loans", "amount: 42.5", 200);
        AdversarialFixture.AddProbe(temp.Path, "extend-loan", "scenario/extend-loan.parallel-input-two", "person/ava", "POST", "/api/loans", "amount: 42.5", 200);

        var signedVariantNumber = 0;
        using var server = TestProbeServer.Start((request, body) =>
        {
            if (request.Url!.AbsolutePath.StartsWith("/auth/", StringComparison.Ordinal))
            {
                return (200, """{"signedIn":true}""");
            }

            if (string.IsNullOrEmpty(request.Headers["Cookie"]))
            {
                return (401, """{"code":"authentication.required"}""");
            }

            return body is not null && (body.Contains("\"amount\":\"x\"", StringComparison.Ordinal) || body.Contains("unexpectedAdversarialProperty", StringComparison.Ordinal) || body.Length > 5000)
                ? (422, """{"code":"request.validation-failed"}""")
                : (200, """{"state":"lent"}""");
        });
        server.ResponseCookie = request =>
        {
            if (request.Url!.AbsolutePath.StartsWith("/auth/", StringComparison.Ordinal))
            {
                return "session=cached; path=/";
            }

            return request.Headers["Cookie"]?.Contains("session=cached", StringComparison.Ordinal) == true
                && Interlocked.Increment(ref signedVariantNumber) == 1
                    ? "workspace=closed; path=/"
                    : null;
        };
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(0, result.Status);
        Assert.Empty(AdversarialFixture.ReportCodes(temp.Path));
        Assert.Equal(1, server.Paths.Count(path => path.StartsWith("/auth/", StringComparison.Ordinal)));

        var signedHeaders = server.Headers
            .Where(headers => (headers["Cookie"] ?? string.Empty).Contains("session=cached", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(6, signedHeaders.Count);
        Assert.All(signedHeaders.Skip(1), headers => Assert.DoesNotContain("workspace=closed", headers["Cookie"] ?? string.Empty, StringComparison.Ordinal));
    }

    /// <summary>Adds the verify sign-in block to the project file.</summary>
    /// <param name="root">The fixture root.</param>
    static void AddSignIn(string root)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}  signIn:{Environment.NewLine}  - method: GET{Environment.NewLine}    path: /auth/development/{{person}}{Environment.NewLine}");
    }
}
