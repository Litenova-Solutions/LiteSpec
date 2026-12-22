using LiteSpec.Cli.Scaffold;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Scaffold;

/// <summary>Proves <c>litespec sync --scaffold</c> writes one use case as normal, single-file C# code.</summary>
public sealed class ScaffoldCommandTests
{
    /// <summary>Scaffold writes the ten borrow-copy production files and names the aggregate act it expects.</summary>
    [Fact]
    public void ScaffoldWritesCommandFilesFromTheRecord()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Expects aggregate act Loan.BorrowCopy for use-case/lending.borrow-copy.", result.Stdout);

        var expected = AppFiles("Loans", "BorrowCopy", "BorrowCopyCommand")
            .Concat(WebFiles("Loans", "BorrowCopy", response: false))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
        var actual = expected
            .Select(relative => Path.Combine(temp.Path, relative))
            .ToList();

        Assert.Equal(10, expected.Count);

        foreach (var file in actual)
        {
            Assert.True(File.Exists(file), $"scaffolded file {file}");
            Assert.Contains(ExpectedMark(file, "use-case/lending.borrow-copy"), File.ReadAllText(file));
        }

        var message = Read(temp.Path, expected, "BorrowCopyCommand.cs");
        Assert.Contains("using LiteBus.Commands.Abstractions;", message);
        Assert.Contains("using Library.Lending.Application.UseCases.Loans.BorrowCopy.Outputs;", message);
        Assert.Contains("internal sealed record BorrowCopyCommand(", message);
        Assert.Contains(") : ICommand<BorrowCopyCommandResult>;", message);
        Assert.Contains("CopyId CopyId", message);
        Assert.DoesNotContain("Guid CopyId", message);
        Assert.Contains("ReaderId? ReaderId", message);
        Assert.DoesNotContain("Guid ReaderId", message);

        var handler = Read(temp.Path, expected, "BorrowCopyCommandHandler.cs");
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;", handler);
        AssertCommandHandlerCompanion(handler, "BorrowCopyCommand", "Loan");
        Assert.DoesNotContain("GetByIdAsync", handler);
        Assert.DoesNotContain("loan.BorrowCopy(", handler);
        Assert.DoesNotContain("new BorrowCopyCommandResult(", handler);

        var validator = Read(temp.Path, expected, "BorrowCopyCommandValidator.cs");
        Assert.Contains("internal sealed class BorrowCopyCommandValidator : ICommandValidator<BorrowCopyCommand>", validator);
        Assert.Contains("public Task<Validity> ValidateAsync(BorrowCopyCommand command, CancellationToken cancellationToken = default)", validator);
        Assert.Contains("command.CopyId == default", validator);
        Assert.DoesNotContain("Guid.Empty", validator);
        Assert.DoesNotContain("ValidationFinding", validator);
        Assert.False(
            File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommandValidationFinding.cs")),
            "no validation finding file");

        var authorization = Read(temp.Path, expected, "BorrowCopyCommandAuthorizationDefinition.cs");
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;", authorization);
        Assert.Contains("using Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;", authorization);
        Assert.Contains("using LiteBus.Messaging.Abstractions;", authorization);
        Assert.Contains("AccessPolicies.Permission(\"borrow-copy\")", authorization);

        var audit = Read(temp.Path, expected, "BorrowCopyCommandAuditDefinition.cs");
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;", audit);
        Assert.Contains("using Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;", audit);
        Assert.Contains("AuditDeclaration.Exempt(\"Internal state transition covered by its aggregate lifecycle.\")", audit);

        var tenancy = Read(temp.Path, expected, "BorrowCopyCommandTenancyDefinition.cs");
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;", tenancy);
        Assert.Contains("using Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;", tenancy);
        Assert.Contains("TenancyDeclaration.Required()", tenancy);

        var idempotency = Read(temp.Path, expected, "BorrowCopyCommandIdempotencyDefinition.cs");
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;", idempotency);
        Assert.Contains("using Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;", idempotency);
        Assert.Contains("IdempotencyDeclaration.Exempt(\"Each call lends its own copy", idempotency);

        Assert.Contains("internal sealed record BorrowCopyCommandResult(LoanId LoanId);", Read(temp.Path, expected, "BorrowCopyCommandResult.cs"));

        var endpoint = Read(temp.Path, expected, "BorrowCopyEndpoint.cs");
        Assert.Contains("namespace Library.Lending.WebApi.Loans.BorrowCopy;", endpoint);
        Assert.Contains("internal sealed class BorrowCopyEndpoint : IEndpoint", endpoint);
        Assert.Contains("public void Map(IEndpointRouteBuilder group)", endpoint);
        Assert.DoesNotContain("public static void Map", endpoint);
        Assert.DoesNotContain("static class BorrowCopyEndpoint", endpoint);
        Assert.Contains("group.MapPost(\"/api/lending/borrow-copy/{copyId}\", HandleAsync).WithName(\"BorrowCopy\");", endpoint);
        Assert.DoesNotContain("WebApplication", endpoint);
        Assert.Contains("using Microsoft.AspNetCore.Http.HttpResults;", endpoint);
        Assert.Contains("using Microsoft.AspNetCore.Routing;", endpoint);
        Assert.Contains("HandleAsync(CopyId copyId,", endpoint);
        Assert.DoesNotContain("Guid copyId", endpoint);
        Assert.DoesNotContain("Guid CopyId", endpoint);
        Assert.Contains("TypedResults.NoContent()", endpoint);
        Assert.DoesNotContain("TypedResults.Ok", endpoint);
        Assert.DoesNotContain("TypedResults.Created", endpoint);
        Assert.DoesNotContain("BorrowCopyResponse", endpoint);

        var borrowRequest = Read(temp.Path, expected, "BorrowCopyRequest.cs");
        Assert.Contains("internal sealed record BorrowCopyRequest;", borrowRequest);
        Assert.DoesNotContain("ReaderId", borrowRequest);
        Assert.Contains("VerifiedSession session", endpoint);
        Assert.Contains("session.ReaderId", endpoint);
        Assert.DoesNotContain("CopyId", borrowRequest);
        Assert.False(
            File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "BorrowCopy", "Responses", "BorrowCopyResponse.cs")),
            "no response file for an output-less command");
        Assert.Contains("12 files written, 0 files skipped.", result.Stdout);
    }

    /// <summary>Scaffold writes the fourteen list-loans files with row models and no validator.</summary>
    [Fact]
    public void ScaffoldWritesQueryFilesFromTheRecord()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var result = Run("use-case/lending.list-loans", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var expected = AppFiles("Loans", "ListLoans", "ListLoansQuery", query: true)
            .Concat(AppOutputRows("Loans", "ListLoans", "ListLoansQueryResult", "LoanRow", "HoldRow"))
            .Concat(WebFiles("Loans", "ListLoans", queryString: true))
            .Concat(WebResponseRows("Loans", "ListLoans", "LoanRow", "HoldRow"))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(14, expected.Count);

        foreach (var relative in expected)
        {
            var file = Path.Combine(temp.Path, relative);
            Assert.True(File.Exists(file), $"scaffolded file {file}");
            Assert.Contains(ExpectedMark(file, "use-case/lending.list-loans"), File.ReadAllText(file));
        }

        var query = Read(temp.Path, expected, "ListLoansQuery.cs");
        Assert.Contains("using LiteBus.Queries.Abstractions;", query);
        Assert.Contains("internal sealed record ListLoansQuery(", query);
        Assert.Contains(") : IQuery<ListLoansQueryResult>;", query);

        var handler = Read(temp.Path, expected, "ListLoansQueryHandler.cs");
        AssertQueryHandlerCompanion(handler, "ListLoansQuery", "IMartenQueryable<TSource>");
        Assert.DoesNotContain("Implement query projection.", handler);
        Assert.DoesNotContain("Task.FromResult", handler);
        Assert.DoesNotContain("new ListLoansQueryResult(", handler);

        var queryResult = Read(temp.Path, expected, "ListLoansQueryResult.cs");
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.ListLoans.Outputs;", queryResult);
        Assert.DoesNotContain("record ListLoansQueryResultLoanRow(", queryResult);
        Assert.Contains("IReadOnlyList<Outputs.ListLoansQueryResultLoanRow> Loans", queryResult);
        Assert.Contains("IReadOnlyList<Outputs.ListLoansQueryResultHoldRow> Holds", queryResult);

        var loanRow = Read(temp.Path, expected, Path.Combine("Outputs", "ListLoansQueryResultLoanRow.cs"));
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.ListLoans.Outputs;", loanRow);
        Assert.Contains("internal sealed record ListLoansQueryResultLoanRow(", loanRow);
        Assert.Contains("LoanId Loan", loanRow);
        Assert.Contains("CopyId Copy", loanRow);
        Assert.DoesNotContain("Guid Loan", loanRow);
        Assert.Contains("DateOnly DueDate", loanRow);

        var holdRow = Read(temp.Path, expected, Path.Combine("Outputs", "ListLoansQueryResultHoldRow.cs"));
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.ListLoans.Outputs;", holdRow);
        Assert.Contains("internal sealed record ListLoansQueryResultHoldRow(", holdRow);
        Assert.Contains("HoldId Hold", holdRow);
        Assert.Contains("CopyId Copy", holdRow);
        Assert.DoesNotContain("Guid Hold", holdRow);

        var response = Read(temp.Path, expected, "ListLoansResponse.cs");
        Assert.Contains("namespace Library.Lending.WebApi.Loans.ListLoans.Responses;", response);
        Assert.Contains("IReadOnlyList<ListLoansResponseLoanRow> Loans", response);

        var responseRow = Read(temp.Path, expected, Path.Combine("Responses", "ListLoansResponseLoanRow.cs"));
        Assert.Contains("namespace Library.Lending.WebApi.Loans.ListLoans.Responses;", responseRow);
        Assert.Contains("internal sealed record ListLoansResponseLoanRow(", responseRow);

        var endpoint = Read(temp.Path, expected, "ListLoansEndpoint.cs");
        Assert.Contains("internal sealed class ListLoansEndpoint : IEndpoint", endpoint);
        Assert.Contains("public void Map(IEndpointRouteBuilder group)", endpoint);
        Assert.DoesNotContain("public static void Map", endpoint);
        Assert.Contains("group.MapGet(\"/api/lending/loans\", HandleAsync).WithName(\"ListLoans\");", endpoint);
        Assert.DoesNotContain("WebApplication", endpoint);
        Assert.Contains("Task<Ok<ListLoansResponse>> HandleAsync(", endpoint);
        Assert.Contains("IQueryMediator queries", endpoint);
        Assert.Contains("queries.QueryAsync(new ListLoansQuery(session.ReaderId), cancellationToken)", endpoint);
        Assert.DoesNotContain("SendAsync", endpoint);
        Assert.Contains("TypedResults.Ok(", endpoint);
        Assert.DoesNotContain("TypedResults.Created", endpoint);
    }

    /// <summary>A module-level query scaffolds under Application/UseCases/Module and WebApi/Module with Module namespaces.</summary>
    [Fact]
    public void ScaffoldWritesModuleLevelQueryUnderModuleFolders()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var source = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "list-loans", "list-loans.yaml");
        var recordFolder = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "use-cases", "count-loans");
        Directory.CreateDirectory(recordFolder);
        var text = File.ReadAllText(source)
            .Replace("list-loans", "count-loans", StringComparison.Ordinal)
            .Replace("List loans", "Count loans", StringComparison.Ordinal)
            .Replace("title: Listed", "title: Counted", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(recordFolder, "count-loans.yaml"), text);

        var result = Run("use-case/lending.count-loans", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var moduleRoot = Path.Combine("apps", "api", "src", "Modules", "Library.Lending");
        var appFolder = Path.Combine(moduleRoot, "Application", "UseCases", "Module", "CountLoans");
        var message = File.ReadAllText(Path.Combine(temp.Path, appFolder, "Inputs", "CountLoansQuery.cs"));
        Assert.Contains("namespace Library.Lending.Application.UseCases.Module.CountLoans.Inputs;", message);
        var handler = File.ReadAllText(Path.Combine(temp.Path, appFolder, "CountLoansQueryHandler.cs"));
        Assert.Contains("namespace Library.Lending.Application.UseCases.Module.CountLoans;", handler);
        var queryResult = File.ReadAllText(Path.Combine(temp.Path, appFolder, "Outputs", "CountLoansQueryResult.cs"));
        Assert.Contains("namespace Library.Lending.Application.UseCases.Module.CountLoans.Outputs;", queryResult);
        var authorization = File.ReadAllText(Path.Combine(temp.Path, appFolder, "Definitions", "CountLoansQueryAuthorizationDefinition.cs"));
        Assert.Contains("namespace Library.Lending.Application.UseCases.Module.CountLoans.Definitions;", authorization);
        Assert.False(
            File.Exists(Path.Combine(temp.Path, moduleRoot, "Application", "CountLoans", "Inputs", "CountLoansQuery.cs")),
            "no flat Application folder");

        var webFolder = Path.Combine(moduleRoot, "WebApi", "Module", "CountLoans");
        var endpoint = File.ReadAllText(Path.Combine(temp.Path, webFolder, "CountLoansEndpoint.cs"));
        Assert.Contains("namespace Library.Lending.WebApi.Module.CountLoans;", endpoint);
        var request = File.ReadAllText(Path.Combine(temp.Path, webFolder, "Requests", "CountLoansQueryString.cs"));
        Assert.Contains("namespace Library.Lending.WebApi.Module.CountLoans.Requests;", request);
        var response = File.ReadAllText(Path.Combine(temp.Path, webFolder, "Responses", "CountLoansResponse.cs"));
        Assert.Contains("namespace Library.Lending.WebApi.Module.CountLoans.Responses;", response);
    }

    /// <summary>Scaffold emits the IQueryable query handler companion for queries when stackConfig.dotnet.persistence.orm is efcore.</summary>
    [Fact]
    public void ScaffoldWritesQueryableHandlerCompanionForEfCoreQueries()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace(
                "    modules: apps/api/src/Modules/Library.Lending",
                "    modules: apps/api/src/Modules/Library.Lending\n    persistence:\n      provider: sqlite\n      orm: efcore",
                StringComparison.Ordinal));

        var result = Run("use-case/lending.list-loans", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var expected = AppFiles("Loans", "ListLoans", "ListLoansQuery", query: true);
        var handler = Read(temp.Path, expected, "ListLoansQueryHandler.cs");
        AssertQueryHandlerCompanion(handler, "ListLoansQuery", "IQueryable<TSource>");
        Assert.DoesNotContain("IReadDbContext", handler);
        Assert.DoesNotContain("IQuerySession", handler);
        Assert.DoesNotContain("Implement query projection.", handler);
    }

    /// <summary>A creation command scaffolds the thin handler companion for the generated handler.</summary>
    [Fact]
    public void ScaffoldWritesHandlerCompanionForCreationCommand()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        MakeCreationCommand(BorrowCopyRecordPath(temp.Path));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var handlerFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy");
        var handler = File.ReadAllText(Path.Combine(temp.Path, handlerFolder, "BorrowCopyCommandHandler.cs"));
        AssertCommandHandlerCompanion(handler, "BorrowCopyCommand", "Loan");
        Assert.DoesNotContain("Loan.BorrowCopy(", handler);
        Assert.DoesNotContain("new Loan()", handler);
        Assert.DoesNotContain("_loanRepository.Store(", handler);

        var endpointFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "BorrowCopy");
        var endpoint = File.ReadAllText(Path.Combine(temp.Path, endpointFolder, "BorrowCopyEndpoint.cs"));
        Assert.Contains("internal sealed class BorrowCopyEndpoint : IEndpoint", endpoint);
        Assert.Contains("public void Map(IEndpointRouteBuilder group)", endpoint);
        Assert.Contains("group.MapPost(\"/api/lending/borrow-copy\", HandleAsync).WithName(\"BorrowCopy\");", endpoint);
        Assert.DoesNotContain("WebApplication", endpoint);
        Assert.Contains("TypedResults.NoContent()", endpoint);
        Assert.DoesNotContain("TypedResults.Created", endpoint);
        Assert.DoesNotContain("TypedResults.Ok", endpoint);
    }

    /// <summary>A creation command with a complex list input emits the thin handler companion instead of a factory call.</summary>
    [Fact]
    public void ScaffoldWritesHandlerCompanionForCreationCommandWithComplexInput()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = BorrowCopyRecordPath(temp.Path);
        MakeCreationCommand(record);
        var text = File.ReadAllText(record);
        var scalar = "  type: text\n  required: true\n  origin: caller\n";
        var complex = "  type: list\n  items:\n    fields:\n    - name: copy\n      type: text\n      required: true\n      meaning: The copy in one row.\n  required: true\n  origin: caller\n";

        Assert.Contains(scalar, text);
        File.WriteAllText(record, text.Replace(scalar, complex, StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var handlerFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy");
        var handler = File.ReadAllText(Path.Combine(temp.Path, handlerFolder, "BorrowCopyCommandHandler.cs"));
        AssertCommandHandlerCompanion(handler, "BorrowCopyCommand", "Loan");
        Assert.DoesNotContain("Wire aggregate factory arguments from command.", handler);
        Assert.DoesNotContain("Loan.BorrowCopy(", handler);
        Assert.DoesNotContain("new Loan()", handler);
    }

    /// <summary>Derived inputs stay out of the HTTP request and are minted in the endpoint.</summary>
    [Fact]
    public void ScaffoldMintsDerivedInputsInEndpointAndExcludesThemFromRequest()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = BorrowCopyRecordPath(temp.Path);
        var text = File.ReadAllText(record);
        var derived =
            "- name: loanId\n  meaning: The loan identifier minted by the server for the new loan.\n  type: id\n  identifies: aggregate/lending.loan\n  required: true\n  origin: derived\n  classification: internal\n"
            + "- name: borrowedAt\n  meaning: The moment the loan starts, taken from the server clock.\n  type: date-time\n  required: true\n  origin: derived\n  classification: internal\n";

        Assert.Contains("idempotency:\n", text);
        File.WriteAllText(record, text.Replace("idempotency:\n", derived + "idempotency:\n", StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var appFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy");
        var message = File.ReadAllText(Path.Combine(temp.Path, appFolder, "Inputs", "BorrowCopyCommand.cs"));
        Assert.Contains("LoanId LoanId", message);
        Assert.Contains("DateTimeOffset BorrowedAt", message);

        var handler = File.ReadAllText(Path.Combine(temp.Path, appFolder, "BorrowCopyCommandHandler.cs"));
        AssertCommandHandlerCompanion(handler, "BorrowCopyCommand", "Loan");
        Assert.DoesNotContain("loan.BorrowCopy(", handler);

        var webFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "BorrowCopy");
        var request = File.ReadAllText(Path.Combine(temp.Path, webFolder, "Requests", "BorrowCopyRequest.cs"));
        Assert.Contains("internal sealed record BorrowCopyRequest;", request);
        Assert.DoesNotContain("LoanId", request);
        Assert.DoesNotContain("BorrowedAt", request);

        var endpoint = File.ReadAllText(Path.Combine(temp.Path, webFolder, "BorrowCopyEndpoint.cs"));
        Assert.Contains("public void Map(IEndpointRouteBuilder group)", endpoint);
        Assert.Contains("LoanId.New()", endpoint);
        Assert.Contains("timeProvider.GetUtcNow()", endpoint);
        Assert.Contains("TimeProvider timeProvider", endpoint);
        Assert.Contains("new BorrowCopyCommand(copyId, session.ReaderId, LoanId.New(), timeProvider.GetUtcNow())", endpoint);
        Assert.DoesNotContain("request.LoanId", endpoint);
        Assert.DoesNotContain("request.BorrowedAt", endpoint);
        Assert.DoesNotContain("BorrowCopyRequest request", endpoint);
    }

    /// <summary>A creation command on a non-POST route with no declared outputs answers No Content.</summary>
    [Fact]
    public void ScaffoldKeepsNoContentForNonPostCreationCommand()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = BorrowCopyRecordPath(temp.Path);
        MakeCreationCommand(record);
        var text = File.ReadAllText(record);

        Assert.Contains("http:\n  method: POST\n  route: /api/lending/borrow-copy\n", text);
        File.WriteAllText(record, text.Replace("method: POST", "method: PUT", StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var handlerFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy");
        var handler = File.ReadAllText(Path.Combine(temp.Path, handlerFolder, "BorrowCopyCommandHandler.cs"));
        AssertCommandHandlerCompanion(handler, "BorrowCopyCommand", "Loan");
        Assert.DoesNotContain("Loan.BorrowCopy(", handler);

        var endpointFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "BorrowCopy");
        var endpoint = File.ReadAllText(Path.Combine(temp.Path, endpointFolder, "BorrowCopyEndpoint.cs"));
        Assert.Contains("public void Map(IEndpointRouteBuilder group)", endpoint);
        Assert.Contains("group.MapPut(\"/api/lending/borrow-copy\", HandleAsync).WithName(\"BorrowCopy\");", endpoint);
        Assert.Contains("TypedResults.NoContent()", endpoint);
        Assert.DoesNotContain("TypedResults.Ok", endpoint);
        Assert.DoesNotContain("TypedResults.Created", endpoint);
    }

    /// <summary>A command with no structural input rule keeps no validator file.</summary>
    [Fact]
    public void ScaffoldOmitsValidatorWithoutStructuralRules()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        File.WriteAllText(record, File.ReadAllText(record).Replace("required: true", "required: false", StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("11 files written, 0 files skipped.", result.Stdout);
        Assert.DoesNotContain("Validator", result.Stdout);
    }

    /// <summary>A command with key idempotency keys its definition through the keyed declaration.</summary>
    [Fact]
    public void ScaffoldWritesKeyedIdempotencyFromKeyMode()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var none = "  mode: none\n  reason: Each call lends its own copy, and lending an unavailable copy is refused.\n";
        var key = "  mode: key\n  key: \"{copyId}\"\n  scope: tenant\n  replay: returns-first-result\n";
        var text = File.ReadAllText(record);

        Assert.Contains(none, text);
        File.WriteAllText(record, text.Replace(none, key, StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var folder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Definitions");
        var idempotency = File.ReadAllText(Path.Combine(temp.Path, folder, "BorrowCopyCommandIdempotencyDefinition.cs"));
        Assert.Contains("IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static command => command.CopyId.ToString()) with { ReplayResult = true, Scope = \"tenant\" }", idempotency);
        Assert.DoesNotContain("new Exempt<IdempotencyDeclaration>", idempotency);
        Assert.DoesNotContain("new Keyed<IdempotencyDeclaration>", idempotency);
    }

    /// <summary>Scaffold emits a release-claim keyed idempotency for an acts-again replay, with the facet mark on the definition file.</summary>
    [Fact]
    public void ScaffoldWritesActsAgainIdempotencyWithReleaseClaim()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var none = "  mode: none\n  reason: Each call lends its own copy, and lending an unavailable copy is refused.\n";
        var actsAgain = "  mode: key\n  key: \"{copyId}\"\n  scope: global\n  replay: acts-again\n";
        var text = File.ReadAllText(record);

        Assert.Contains(none, text);
        File.WriteAllText(record, text.Replace(none, actsAgain, StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var folder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Definitions");
        var idempotency = File.ReadAllText(Path.Combine(temp.Path, folder, "BorrowCopyCommandIdempotencyDefinition.cs"));
        Assert.Contains("IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static command => command.CopyId.ToString()).ReleaseClaimWhen<BorrowCopyCommandResult>(static _ => true) with { ReplayResult = true }", idempotency);
        Assert.Contains("/// <implements>use-case/lending.borrow-copy#idempotency</implements>", idempotency);
    }

    /// <summary>A second run skips every file and writes nothing.</summary>
    [Fact]
    public void ScaffoldSecondRunSkipsEveryFile()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        Assert.Equal(0, Run("use-case/lending.borrow-copy", "--root", temp.Path).Status);

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Skipped (exists)", result.Stdout);
        Assert.Contains("0 files written, 12 files skipped.", result.Stdout);
        Assert.DoesNotContain("Created", result.Stdout);
    }

    /// <summary>--diff prints each file it would create with its full content and writes nothing.</summary>
    [Fact]
    public void ScaffoldDiffPrintsFilesWithoutWriting()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path, "--diff");

        Assert.Equal(0, result.Status);
        Assert.Contains("Expects aggregate act Loan.BorrowCopy for use-case/lending.borrow-copy.", result.Stdout);
        Assert.Contains("BorrowCopyCommand.cs", result.Stdout);
        Assert.Contains("internal sealed partial class BorrowCopyCommandHandler", result.Stdout);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.cs")), "no file written");
    }

    /// <summary>A use case reached outside a web entry point gets no endpoint files.</summary>
    [Fact]
    public void ScaffoldWritesNoEndpointWithoutAWebEntryPoint()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        File.WriteAllText(record, File.ReadAllText(record).Replace("- entry-point/library-app", "- module/lending", StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        var web = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "WebApi");
        Assert.False(Directory.Exists(web), "no WebApi folder");
        Assert.Contains("9 files written, 0 files skipped.", result.Stdout);
    }

    /// <summary>--help prints the usage text, and bad input is a usage or scaffold error.</summary>
    [Fact]
    public void ScaffoldHelpAndUsageErrors()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(0, ScaffoldCommand.Run(output, error, ["--help"]));
        Assert.Contains("litespec scaffold", output.ToString());

        Assert.Equal(2, Run("use-case/lending.borrow-copy", "--root", "no-such-root").Status);

        using var temp = ModelFixture.Prepare("small");

        var missing = Run("--root", temp.Path);
        Assert.Equal(2, missing.Status);
        Assert.Contains("Missing use case or screen id.", missing.Stderr);
        Assert.Contains("Usage: litespec scaffold", missing.Stderr);
        Assert.DoesNotContain("Usage: litespec scaffold", missing.Stdout);

        var unknown = Run("use-case/lending.no-such-use-case", "--root", temp.Path);
        Assert.Equal(1, unknown.Status);
        Assert.Contains("not found", unknown.Stderr);

        Assert.Equal(2, Run("use-case/lending.borrow-copy", "--root", temp.Path, "--bogus").Status);
    }

    /// <summary>A message with more than six inputs takes init properties, and the endpoint constructs it by assignment.</summary>
    [Fact]
    public void ScaffoldWritesWideMessageWithInitProperties()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = BorrowCopyRecordPath(temp.Path);
        var text = File.ReadAllText(record);
        var extras = "";

        for (var index = 1; index <= 5; index++)
        {
            extras += $"- name: extra{index}\n  meaning: Extra input {index}.\n  type: text\n  required: true\n  origin: caller\n";
        }

        Assert.Contains("idempotency:\n", text);
        File.WriteAllText(record, text.Replace("idempotency:\n", extras + "idempotency:\n", StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var appFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy");
        var message = File.ReadAllText(Path.Combine(temp.Path, appFolder, "Inputs", "BorrowCopyCommand.cs"));
        Assert.Contains("internal sealed record BorrowCopyCommand : ICommand<BorrowCopyCommandResult>", message);
        Assert.Contains("public required CopyId CopyId { get; init; }", message);
        Assert.Contains("public required string Extra5 { get; init; }", message);
        Assert.DoesNotContain("internal sealed record BorrowCopyCommand(", message);

        var handler = File.ReadAllText(Path.Combine(temp.Path, appFolder, "BorrowCopyCommandHandler.cs"));
        AssertCommandHandlerCompanion(handler, "BorrowCopyCommand", "Loan");
        Assert.DoesNotContain("command.Extra1", handler);

        var webFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "BorrowCopy");
        var endpoint = File.ReadAllText(Path.Combine(temp.Path, webFolder, "BorrowCopyEndpoint.cs"));
        Assert.Contains("new BorrowCopyCommand { CopyId = copyId, ReaderId = session.ReaderId, Extra1 = request.Extra1,", endpoint);
        Assert.Contains("commands.SendAsync(", endpoint);
    }

    /// <summary>An untyped derived identity input is minted with Guid.CreateVersion7 in the endpoint.</summary>
    [Fact]
    public void ScaffoldMintsUntypedDerivedIdWithCreateVersion7()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = BorrowCopyRecordPath(temp.Path);
        var text = File.ReadAllText(record);
        var derived = "- name: trackingId\n  meaning: The tracking identity minted by the server.\n  type: id\n  required: true\n  origin: derived\n  classification: internal\n";

        Assert.Contains("idempotency:\n", text);
        File.WriteAllText(record, text.Replace("idempotency:\n", derived + "idempotency:\n", StringComparison.Ordinal));

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var webFolder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "BorrowCopy");
        var endpoint = File.ReadAllText(Path.Combine(temp.Path, webFolder, "BorrowCopyEndpoint.cs"));
        Assert.Contains("Guid.CreateVersion7()", endpoint);
        Assert.DoesNotContain("Guid.NewGuid()", endpoint);
    }

    /// <summary>A bare screen id without the screen prefix scaffolds the screen.</summary>
    [Fact]
    public void ScaffoldDispatchesBareScreenId()
    {
        using var temp = ModelFixture.Prepare("large");

        foreach (var page in Directory.GetFiles(temp.Path, "+page.svelte", SearchOption.AllDirectories))
        {
            File.Delete(page);
        }

        WriteScreen(temp.Path, "library-app.loan-list", "Loan List", "/loan-list", "list", ["use-case/lending.list-loans"]);

        var result = Run("library-app.loan-list", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Template: ListPage", result.Stdout);
    }

    /// <summary>Scaffold emits LiteBus 8.0.0 compliant authorization, audit target, and tenancy declarations.</summary>
    [Fact]
    public void ScaffoldRendersLiteBus8DefinitionsForTargetsRecentSignInAndTenancy()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        var record = BorrowCopyRecordPath(temp.Path);
        var text = File.ReadAllText(record);
        text = text
            .Replace("grant: permission/borrow-copy", "grant: signed-in", StringComparison.Ordinal)
            .Replace("tenant: own", "tenant: public\n  recentSignInWindow: setting/authentication.recent-sign-in", StringComparison.Ordinal)
            .Replace("exemptBecause: Internal state transition covered by its aggregate lifecycle.", "level: required\n  target: copyId", StringComparison.Ordinal);
        File.WriteAllText(record, text);

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var definitions = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Definitions");
        var authorization = File.ReadAllText(Path.Combine(definitions, "BorrowCopyCommandAuthorizationDefinition.cs"));
        Assert.Contains("public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.SignedIn, AccessPolicies.RecentSignIn(\"setting/authentication.recent-sign-in\"));", authorization);
        Assert.DoesNotContain("WithRecentSignIn", authorization);

        var audit = File.ReadAllText(Path.Combine(definitions, "BorrowCopyCommandAuditDefinition.cs"));
        Assert.Contains("AuditDeclaration.Audited(\"use-case/lending.borrow-copy\").WithTargetFrom<BorrowCopyCommand>(static command => command.CopyId.ToString());", audit);

        var tenancy = File.ReadAllText(Path.Combine(definitions, "BorrowCopyCommandTenancyDefinition.cs"));
        Assert.Contains("public TenancyDeclaration Tenancy => TenancyDeclaration.None(\"public request carries no tenant\");", tenancy);
    }

    /// <summary>The expected Application files of one scaffolded use case.</summary>
    /// <param name="aggregates">The plural aggregate folder.</param>
    /// <param name="stem">The use case stem.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="query">Whether the use case is a query.</param>
    /// <returns>The consumer-relative file paths.</returns>
    private static List<string> AppFiles(string aggregates, string stem, string message, bool query = false)
    {
        var folder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", aggregates, stem);
        var inputs = Path.Combine(folder, "Inputs");
        var outputs = Path.Combine(folder, "Outputs");
        var definitions = Path.Combine(folder, "Definitions");
        var result = stem + (query ? "QueryResult" : "CommandResult");
        var files = new List<string>
        {
            Path.Combine(inputs, message + ".cs"),
            Path.Combine(folder, message + "Handler.cs"),
        };

        if (!query)
        {
            files.Add(Path.Combine(folder, message + "Validator.cs"));
        }

        files.Add(Path.Combine(outputs, result + ".cs"));
        files.Add(Path.Combine(definitions, message + "AuthorizationDefinition.cs"));
        files.Add(Path.Combine(definitions, message + "AuditDefinition.cs"));
        files.Add(Path.Combine(definitions, message + "IdempotencyDefinition.cs"));
        files.Add(Path.Combine(definitions, message + "TenancyDefinition.cs"));

        return files;
    }

    /// <summary>The expected Outputs row files of one scaffolded use case.</summary>
    /// <param name="aggregates">The plural aggregate folder.</param>
    /// <param name="stem">The use case stem.</param>
    /// <param name="result">The result type name.</param>
    /// <param name="rows">The row record names.</param>
    /// <returns>The consumer-relative file paths.</returns>
    private static List<string> AppOutputRows(string aggregates, string stem, string result, params string[] rows)
    {
        var folder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", aggregates, stem, "Outputs");

        return rows.Select(row => Path.Combine(folder, result + row + ".cs")).ToList();
    }

    /// <summary>The expected WebApi files of one scaffolded use case.</summary>
    /// <param name="aggregates">The plural aggregate folder.</param>
    /// <param name="stem">The use case stem.</param>
    /// <param name="queryString">Whether the inbound binding is a GET query string instead of a request body.</param>
    /// <param name="response">Whether the use case declares outputs, so a response model renders.</param>
    /// <returns>The consumer-relative file paths.</returns>
    private static List<string> WebFiles(string aggregates, string stem, bool queryString = false, bool response = true)
    {
        var folder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi", aggregates, stem);
        var files = new List<string>
        {
            Path.Combine(folder, stem + "Endpoint.cs"),
            Path.Combine(folder, "Requests", stem + (queryString ? "QueryString.cs" : "Request.cs")),
        };

        if (response)
        {
            files.Add(Path.Combine(folder, "Responses", stem + "Response.cs"));
        }

        return files;
    }

    /// <summary>The expected WebApi Responses row files of one scaffolded use case.</summary>
    /// <param name="aggregates">The plural aggregate folder.</param>
    /// <param name="stem">The use case stem.</param>
    /// <param name="rows">The row record names.</param>
    /// <returns>The consumer-relative file paths.</returns>
    private static List<string> WebResponseRows(string aggregates, string stem, params string[] rows)
    {
        var folder = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi", aggregates, stem, "Responses");

        return rows.Select(row => Path.Combine(folder, stem + "Response" + row + ".cs")).ToList();
    }

    /// <summary>Writes one screen record into the prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The screen name part.</param>
    /// <param name="title">The screen title.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="offers">The use cases the screen offers.</param>
    private static void WriteScreen(string root, string name, string title, string route, string archetype, string[] offers)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        var yaml = "type: screen\n"
            + $"id: screen/{name}\n"
            + $"title: {title}\n"
            + $"summary: {title} screen written by the test.\n"
            + $"route: {route}\n"
            + "offers:\n"
            + string.Concat(offers.Select(offer => $"- {offer}\n"))
            + $"job: The reader assumes the {title} screen.\n"
            + $"archetype: {archetype}\n"
            + "states:\n"
            + "- name: loading\n"
            + "  shows: The facts show as placeholders while they load.\n"
            + "- name: error\n"
            + "  shows: The page says the facts are unavailable and offers to try again.\n";
        File.WriteAllText(Path.Combine(folder, $"{name}.yaml"), yaml);
    }

    /// <summary>The path of the borrow-copy record in a prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The record file path.</returns>
    private static string BorrowCopyRecordPath(string root) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");

    /// <summary>Turns the borrow-copy record into a creation command by removing every identity input type.</summary>
    /// <param name="record">The record file path.</param>
    private static void MakeCreationCommand(string record)
    {
        var text = File.ReadAllText(record);
        var copy = "  type: id\n  identifies: aggregate/lending.copy\n";
        var reader = "  type: id\n  identifies: actor/reader\n";

        Assert.Contains(copy, text);
        Assert.Contains(reader, text);
        File.WriteAllText(record, text.Replace(copy, "  type: text\n", StringComparison.Ordinal).Replace(reader, "  type: text\n", StringComparison.Ordinal));
    }

    /// <summary>Reads one scaffolded file by its file name.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="expected">The expected relative paths.</param>
    /// <param name="file">The file name to read.</param>
    /// <returns>The file text.</returns>
    private static string Read(string root, List<string> expected, string file) =>
        File.ReadAllText(Path.Combine(root, expected.Single(path => path.EndsWith(file, StringComparison.Ordinal))));

    /// <summary>The implements mark line one scaffolded file carries: bare on the handler and endpoint, faceted on every supporting file.</summary>
    /// <param name="file">The scaffolded file path.</param>
    /// <param name="useCaseId">The use case identifier the file serves.</param>
    /// <returns>The expected mark line.</returns>
    private static string ExpectedMark(string file, string useCaseId)
    {
        var name = Path.GetFileName(file);
        var segments = file.Split(Path.DirectorySeparatorChar);

        if (segments.Contains("Definitions"))
        {
            var facet = name.Contains("AuthorizationDefinition", StringComparison.Ordinal) ? "authorization"
                : name.Contains("AuditDefinition", StringComparison.Ordinal) ? "audit"
                : name.Contains("TenancyDefinition", StringComparison.Ordinal) ? "tenancy"
                : "idempotency";

            return $"/// <implements>{useCaseId}#{facet}</implements>";
        }

        if (segments.Contains("Inputs"))
        {
            return $"/// <implements>{useCaseId}#inputs</implements>";
        }

        if (segments.Contains("Outputs"))
        {
            return $"/// <implements>{useCaseId}#outputs</implements>";
        }

        if (segments.Contains("Requests"))
        {
            return name.Contains("QueryString", StringComparison.Ordinal)
                ? $"/// <implements>{useCaseId}#query-string</implements>"
                : $"/// <implements>{useCaseId}#request</implements>";
        }

        if (segments.Contains("Responses"))
        {
            return $"/// <implements>{useCaseId}#response</implements>";
        }

        if (name.EndsWith("Validator.cs", StringComparison.Ordinal))
        {
            return $"/// <implements>{useCaseId}#validation</implements>";
        }

        return $"/// <implements>{useCaseId}</implements>";
    }

    /// <summary>Asserts one scaffolded command handler is the thin partial companion the generated handler complements.</summary>
    /// <param name="handler">The handler file text.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="aggregate">The aggregate type name.</param>
    private static void AssertCommandHandlerCompanion(string handler, string message, string aggregate)
    {
        var variable = char.ToLowerInvariant(aggregate[0]) + aggregate[1..];
        Assert.Contains($"internal sealed partial class {message}Handler", handler);
        Assert.Contains($"// partial void OnAfterAct({message} command, {aggregate} aggregate);", handler);
        Assert.Contains($"// partial void ConfigureAudit({message} command, {aggregate} aggregate, IAuditScope auditScope);", handler);
        Assert.DoesNotContain(": ICommandHandler<", handler);
        Assert.DoesNotContain("HandleAsync", handler);
        Assert.DoesNotContain($"_{variable}Repository", handler);
    }

    /// <summary>Asserts one scaffolded query handler is the thin partial companion the generated handler complements.</summary>
    /// <param name="handler">The handler file text.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="sourceType">The queryable source type the companion hook filters.</param>
    private static void AssertQueryHandlerCompanion(string handler, string message, string sourceType)
    {
        Assert.Contains($"internal sealed partial class {message}Handler", handler);
        Assert.Contains($"// partial void ApplyCustomFilter({message} query, ref {sourceType} source);", handler);
        Assert.DoesNotContain(": IQueryHandler<", handler);
        Assert.DoesNotContain("HandleAsync", handler);
    }

    /// <summary>Removes the pre-scaffold consumer code the fixture ships, so each case scaffolds into a clean tree.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void RemoveStaleScaffoldOutputs(string root)
    {
        foreach (var relative in new[]
        {
            Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application"),
            Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi"),
        })
        {
            var folder = Path.Combine(root, relative);

            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>Runs the scaffold command in process with captured output.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    private static (int Status, string Stdout, string Stderr) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var status = ScaffoldCommand.Run(output, error, args);

        return (status, output.ToString(), error.ToString());
    }
}
