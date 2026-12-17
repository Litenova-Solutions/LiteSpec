using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Model.Readers.Frontend;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Frontend;

/// <summary>Proves the Node frontend reader: the protocol round trip, its failures, and the call mapping.</summary>
public sealed class NodeFrontendReaderTests
{
    /// <summary>Reader Returns The Facts Its Response Names.</summary>
    /// <proves>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</proves>
    [Fact]
    public void ReaderReturnsTheFactsItsResponseNames()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var bundle = WriteFakeReader(temp.Path, CannedResponse);

        if (NodeFrontendReader.FindNode() is not { } node)
        {
            return;
        }

        var facts = NodeFrontendReader.Read(ConsumerConfig.Load(temp.Path), bundle, node);
        var web = Assert.Single(facts);

        Assert.True(web.Qualified);
        Assert.Null(web.Failure);
        var route = Assert.Single(web.Routes);
        Assert.Equal("/expenses", route.Address);
        Assert.Equal(["screen/app.expense-list"], route.Marks);
        Assert.Equal("ListExpenses", Assert.Single(route.Calls).Operation);
        Assert.Equal(["use-case/spending.list-expenses"], Assert.Single(web.Modules).Marks);
        var test = Assert.Single(web.Tests);
        Assert.Equal(["scenario/list-expenses.listing-succeeds"], test.Proves);
        Assert.Equal(["/expenses"], test.Gotos);
    }

    /// <summary>Reader With No Bundle Leaves Empty Facts With The Cause.</summary>
    /// <proves>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</proves>
    [Fact]
    public void ReaderWithNoBundleLeavesEmptyFactsWithTheCause()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);

        var facts = NodeFrontendReader.Read(ConsumerConfig.Load(temp.Path), null, "node");
        var web = Assert.Single(facts);

        Assert.False(web.Qualified);
        Assert.Contains("litespec-fe-reader.mjs", web.Failure);
        Assert.Empty(web.Routes);
        Assert.Empty(web.Modules);
    }

    /// <summary>Reader Exiting Non Zero Names The Exit Code.</summary>
    /// <proves>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</proves>
    [Fact]
    public void ReaderExitingNonZeroNamesTheExitCode()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var bundle = WriteFakeReader(
            temp.Path,
            "process.stderr.write('boom: parse failed\\n'); process.exit(3);");

        if (NodeFrontendReader.FindNode() is not { } node)
        {
            return;
        }

        var facts = NodeFrontendReader.Read(ConsumerConfig.Load(temp.Path), bundle, node);
        var web = Assert.Single(facts);

        Assert.Contains("code 3", web.Failure);
        Assert.Contains("boom", web.Failure);
        Assert.Empty(web.Routes);
    }

    /// <summary>Reader With A Mismatched Protocol Fails Every Frontend.</summary>
    /// <proves>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</proves>
    [Fact]
    public void ReaderWithAMismatchedProtocolFailsEveryFrontend()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);

        var facts = NodeFrontendReader.ParseResponse(
            ConsumerConfig.Load(temp.Path).Frontends,
            """{"protocol": 2, "reader": "9.9.9", "typescript": "5.9.3", "frontends": []}""");
        var web = Assert.Single(facts);

        Assert.False(web.Qualified);
        Assert.Contains("protocol 2", web.Failure);
    }

    /// <summary>Reader With Unparseable Output Fails Every Frontend.</summary>
    /// <proves>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</proves>
    [Fact]
    public void ReaderWithUnparseableOutputFailsEveryFrontend()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);

        var facts = NodeFrontendReader.ParseResponse(
            ConsumerConfig.Load(temp.Path).Frontends, "not json");
        var web = Assert.Single(facts);

        Assert.Contains("not a JSON response", web.Failure);
        Assert.Empty(web.Tests);
    }

    /// <summary>Calls Map A Client Export Through A PascalCase WithName.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void CallsMapAClientExportThroughAPascalCaseWithName()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var code = CodeWithEndpoints(("ListExpenses", "use-case/spending.list-expenses"));
        var read = FrontendReadBuilder.Build(
            ConsumerConfig.Load(temp.Path), Frontend(temp.Path), FactsWithCall("listExpenses"), code);
        var screen = Assert.Single(read.Screens);

        Assert.Equal(["use-case/spending.list-expenses"], screen.UseCases);
        Assert.Empty(read.Findings);
    }

    /// <summary>Calls Map Through The Endpoints WithName Operation.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void CallsMapThroughTheEndpointsWithNameOperation()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var code = CodeWithEndpoints(("ListExpenses", "use-case/spending.list-expenses"));
        var read = FrontendReadBuilder.Build(
            ConsumerConfig.Load(temp.Path), Frontend(temp.Path), FactsWithCall("ListExpenses"), code);
        var screen = Assert.Single(read.Screens);

        Assert.Equal(["use-case/spending.list-expenses"], screen.UseCases);
        Assert.Empty(read.Findings);
    }

    /// <summary>Call Two Endpoints Map To Different Use Cases Is A Diagnostic.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void CallTwoEndpointsMapToDifferentUseCasesIsADiagnostic()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var code = CodeWithEndpoints(
            ("ListExpenses", "use-case/spending.list-expenses"),
            ("ListExpenses", "use-case/spending.list-other"));
        var read = FrontendReadBuilder.Build(
            ConsumerConfig.Load(temp.Path), Frontend(temp.Path), FactsWithCall("ListExpenses"), code);
        var screen = Assert.Single(read.Screens);

        Assert.Empty(screen.UseCases);
        var finding = Assert.Single(read.Findings);
        Assert.Equal("behavior-unrecorded", finding.Code);
        Assert.Contains("different use cases", finding.Message);
    }

    /// <summary>A Layout Call And Navigation Count As Reached Outside The Route's Own Use Cases.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void LayoutCallAndNavigationCountAsReachedOutsideTheRoutesOwnUseCases()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var code = CodeWithEndpoints(
            ("ListLoans", "use-case/lending.list-loans"),
            ("BorrowCopy", "use-case/lending.borrow-copy"));
        code.Endpoints.Add(new EndpointOperation("", "use-case/lending.start-sign-in", "GET", "/auth/login", "Endpoint.cs", 1));
        var facts = FactsWithLayoutCallAndNavigation(temp.Path);
        var parsed = Assert.Single(facts.Routes);

        Assert.Equal([false, true], parsed.Calls.Select(call => call.FromLayout));
        Assert.Equal([true], (parsed.Navigations ?? []).Select(navigation => navigation.FromLayout));

        var read = FrontendReadBuilder.Build(
            ConsumerConfig.Load(temp.Path), Frontend(temp.Path), facts, code);
        var screen = Assert.Single(read.Screens);

        Assert.Equal(["use-case/lending.borrow-copy", "use-case/lending.list-loans", "use-case/lending.start-sign-in"], screen.UseCases);
        Assert.Equal(["use-case/lending.borrow-copy", "use-case/lending.start-sign-in"], screen.LayoutOnlyUseCases);
        Assert.Equal(["use-case/lending.list-loans"], screen.OwnUseCases());
        Assert.Empty(read.Findings);
    }

    /// <summary>An Operation Reached By The Route And The Layout Counts Once As The Route's Own.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void OperationReachedByRouteAndLayoutCountsOnceAsOwn()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var config = ConsumerConfig.Load(temp.Path);
        var code = CodeWithEndpoints(
            ("BorrowCopy", "use-case/lending.borrow-copy"),
            ("ListLoans", "use-case/lending.list-loans"));
        code.Endpoints.Add(new EndpointOperation("", "use-case/lending.start-sign-in", "GET", "/auth/login", "Endpoint.cs", 1));

        var layoutFirst = ScreenWithCalls(config, Frontend(temp.Path), code,
            [
                new CallFact("BorrowCopy", "src/routes/+layout.ts", 5, FromLayout: true),
                new CallFact("BorrowCopy", "src/routes/loans/+page.svelte", 9),
                new CallFact("ListLoans", "src/routes/loans/+page.svelte", 10),
                new CallFact("RenewLoan", "src/routes/+layout.ts", 6, FromLayout: true),
            ]);
        var ownFirst = ScreenWithCalls(config, Frontend(temp.Path), code,
            [
                new CallFact("BorrowCopy", "src/routes/loans/+page.svelte", 9),
                new CallFact("ListLoans", "src/routes/loans/+page.svelte", 10),
                new CallFact("BorrowCopy", "src/routes/+layout.ts", 5, FromLayout: true),
                new CallFact("RenewLoan", "src/routes/+layout.ts", 6, FromLayout: true),
            ]);

        foreach (var screen in new[] { layoutFirst, ownFirst })
        {
            Assert.Equal(
                ["use-case/lending.borrow-copy", "use-case/lending.list-loans", "use-case/lending.start-sign-in"],
                screen.UseCases);
            Assert.Equal(
                ["use-case/lending.borrow-copy", "use-case/lending.list-loans"],
                screen.OwnUseCases());
            Assert.Equal(["use-case/lending.start-sign-in"], screen.LayoutOnlyUseCases);
            Assert.Equal(
                [
                    new ScreenCall("", "use-case/lending.start-sign-in"),
                    new ScreenCall("BorrowCopy", "use-case/lending.borrow-copy"),
                    new ScreenCall("ListLoans", "use-case/lending.list-loans"),
                ],
                screen.Calls);
            Assert.Equal(
                ["", "BorrowCopy", "ListLoans", "RenewLoan"],
                screen.Operations.Select(operation => operation.Name));
        }
    }

    /// <summary>A Layout Call Naming An Unknown Operation Reaches No Use Case.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void LayoutCallNamingAnUnknownOperationReachesNoUseCase()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var code = CodeWithEndpoints(("ListLoans", "use-case/lending.list-loans"));
        var facts = new FrontendFacts(
            "web", Finding.TypeScriptReader, Qualified: true, Failure: null,
            Modules: [],
            Routes:
            [
                new RouteFact(
                    "src/routes/loans/+page.svelte", 4, "/loans",
                    ["screen/app.loans"],
                    [new CallFact("RenewLoan", "src/routes/+layout.ts", 6, FromLayout: true)]),
            ],
            Tests: [],
            Diagnostics: []);
        var read = FrontendReadBuilder.Build(
            ConsumerConfig.Load(temp.Path), Frontend(temp.Path), facts, code);
        var screen = Assert.Single(read.Screens);

        Assert.Empty(screen.UseCases);
        Assert.Empty(screen.OwnUseCases());
        Assert.Empty(screen.LayoutOnlyUseCases);
        Assert.Empty(screen.Calls);
        Assert.Equal(["RenewLoan"], screen.Operations.Select(operation => operation.Name));
        Assert.Empty(read.Findings);
    }

    static CodeScreen ScreenWithCalls(
        ConsumerConfig config, FrontendConfig frontend, CodeFacts code, IReadOnlyList<CallFact> calls)
    {
        var facts = new FrontendFacts(
            "web", Finding.TypeScriptReader, Qualified: true, Failure: null,
            Modules: [],
            Routes:
            [
                new RouteFact(
                    "src/routes/loans/+page.svelte", 4, "/loans",
                    ["screen/app.loans"], calls,
                    Navigations:
                    [
                        new NavigationFact("/auth/login", "src/routes/+layout.ts", 7, FromLayout: true),
                    ]),
            ],
            Tests: [],
            Diagnostics: []);
        var read = FrontendReadBuilder.Build(config, frontend, facts, code);
        Assert.Empty(read.Findings);

        return Assert.Single(read.Screens);
    }

    /// <summary>Failed Facts Become One Reader Unavailable Finding.</summary>
    /// <proves>litespec/core/edges#give-every-page-its-screen-record</proves>
    [Fact]
    public void FailedFactsBecomeOneReaderUnavailableFinding()
    {
        using var temp = TestCli.Temp("node-reader");
        WriteProject(temp.Path);
        var read = FrontendReadBuilder.Build(
            ConsumerConfig.Load(temp.Path),
            Frontend(temp.Path),
            FrontendFacts.Failed("web", Finding.TypeScriptReader, "Node is absent from PATH."),
            new CodeFacts());

        var finding = Assert.Single(read.Findings);
        Assert.Equal("reader-missing", finding.Code);
        Assert.Equal(Finding.TypeScriptReader, finding.Reader);
        Assert.False(finding.ReaderIsQualified);
        Assert.Empty(read.Screens);
    }

    /// <summary>Reader Writes Outputs Larger Than Kernel Pipe Buffer Without Failing Stdout.</summary>
    /// <proves>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</proves>
    [Fact]
    public void ReaderWritesOutputsLargerThanKernelPipeBuffer()
    {
        if (NodeFrontendReader.FindNode() is not { } node || NodeFrontendReader.LocateBundle() is not { } bundle)
        {
            return;
        }

        using var temp = TestCli.Temp("node-reader-large");
        WriteProject(temp.Path);
        for (var i = 0; i < 650; i++)
        {
            var routeDir = Path.Combine(temp.Path, "apps", "web", "src", "routes", $"route-{i:D3}-long-segment-name");
            Directory.CreateDirectory(routeDir);
            File.WriteAllText(
                Path.Combine(routeDir, "+page.svelte"),
                $"<script module>export const screen = 'screen/app.route-{i:D3}-long-segment-name';</script>\n");
        }

        var facts = NodeFrontendReader.Read(ConsumerConfig.Load(temp.Path), bundle, node);
        var web = Assert.Single(facts);

        Assert.True(web.Qualified, web.Failure);
        Assert.Null(web.Failure);
        Assert.Equal(650, web.Routes.Count);
    }

    const string CannedResponse = """
        let input = '';
        process.stdin.on('data', chunk => { input += chunk; });
        process.stdin.on('end', () => {
          const request = JSON.parse(input);
          if (request.protocol !== 1 || request.frontends[0].name !== 'web') {
            process.stderr.write('bad request\n');
            process.exit(2);
          }
          process.stdout.write(JSON.stringify({
            protocol: 1, reader: '1.0.0', typescript: '5.9.3', svelte: '5.38.2',
            frontends: [{
              name: 'web',
              modules: [{ folder: 'src/lib/modules/spending/list-expenses', file: 'src/lib/modules/spending/list-expenses/litespec.ts', line: 3, marks: ['use-case/spending.list-expenses'] }],
              routes: [{ file: 'src/routes/expenses/+page.svelte', line: 4, address: '/expenses', marks: ['screen/app.expense-list'], calls: [{ operation: 'ListExpenses', file: 'src/routes/expenses/+page.svelte', line: 9 }] }],
              tests: [{ file: 'tests/e2e/expenses.spec.ts', line: 7, title: 'lists the expenses', proves: ['scenario/list-expenses.listing-succeeds'], flow: null, gotos: ['/expenses'], codes: [], texts: ['Expenses'] }],
              diagnostics: []
            }]
          }));
        });
        """;

    static FrontendConfig Frontend(string root) =>
        ConsumerConfig.Load(root).Frontends.Single();

    static CodeFacts CodeWithEndpoints(params (string Operation, string UseCase)[] endpoints)
    {
        var code = new CodeFacts();

        foreach (var (operation, useCase) in endpoints)
        {
            code.Endpoints.Add(new EndpointOperation(operation, useCase, "", "", "Endpoint.cs", 1));
        }

        return code;
    }

    static FrontendFacts FactsWithCall(string operation) =>
        new(
            "web", Finding.TypeScriptReader, Qualified: true, Failure: null,
            Modules: [],
            Routes:
            [
                new RouteFact(
                    "src/routes/expenses/+page.svelte", 4, "/expenses",
                    ["screen/app.expense-list"],
                    [new CallFact(operation, "src/routes/expenses/+page.svelte", 9)]),
            ],
            Tests: [],
            Diagnostics: []);

    static FrontendFacts FactsWithLayoutCallAndNavigation(string root) =>
        NodeFrontendReader.ParseResponse(
            ConsumerConfig.Load(root).Frontends,
            """
            {"protocol": 1, "reader": "1.1.0", "typescript": "5.9.3", "svelte": "5.38.2", "frontends": [{
              "name": "web",
              "modules": [],
              "routes": [{ "file": "src/routes/loans/+page.svelte", "line": 4, "address": "/loans", "marks": ["screen/app.loans"],
                "calls": [
                  { "operation": "ListLoans", "file": "src/routes/loans/+page.svelte", "line": 9, "fromLayout": false },
                  { "operation": "BorrowCopy", "file": "src/routes/+layout.ts", "line": 5, "fromLayout": true }],
                "navigations": [{ "path": "/auth/login", "file": "src/routes/+layout.ts", "line": 7, "fromLayout": true }] }],
              "tests": [],
              "diagnostics": []
            }]}
            """).Single(found => found.Name == "web");

    static string WriteFakeReader(string root, string script)
    {
        var path = Path.Combine(root, "fake-reader.mjs");
        File.WriteAllText(path, script);

        return path;
    }

    static void WriteProject(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, "apps", "web"));
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            """
            {
              "owners": ["team"],
              "frontends": [
                  { "name": "web", "path": "apps/web", "platform": "svelte" }
                ], "paths": {
              }
            }
            """);
    }
}
