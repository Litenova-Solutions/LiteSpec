using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Upgrade;

namespace LiteSpec.Cli.Tests.Upgrade;

/// <summary>Proves the upgrade mark retagging: facet rewrites, populated marks, module marks, and idempotency.</summary>
public sealed class RetagMarksTests
{
    /// <summary>Bare marks on every pipeline definition and validator kind gain their facet.</summary>
    [Fact]
    public void BarePipelineDefinitionMarksGainFacets()
    {
        using var temp = TestCli.Temp("retag");
        var handler = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/DoThingCommandHandler.cs", """
            namespace App.Alpha;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        var definitions = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Definitions.cs", """
            namespace App.Alpha.Definitions;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A1 : IAuthorizationDefinition<DoThingCommand>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A2 : IMessageDefinition<DoThingCommand, RequiredAuthorization>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A3 : IMessageDefinition<DoThingCommand, RequiredSelf>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A4 : IAuditDefinition<DoThingCommand>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A5 : IAuditTargetDefinition<DoThingCommand>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A6 : ITenancyDefinition<DoThingCommand>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A7 : IIdempotencyDefinition<DoThingCommand>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A8 : IHoldDefinition<DoThingCommand>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A9 : IValidator<DoThingCommand>
            {
            }

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class A10 : IMessageValidator<DoThingCommand>
            {
            }
            """);
        var handlerBefore = File.ReadAllText(handler);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(10, result.RetaggedCount);
        Assert.Equal(0, result.PopulatedCount);
        Assert.Equal(handlerBefore, File.ReadAllText(handler));

        var text = File.ReadAllText(definitions);
        Assert.Contains("use-case/app.do-thing#authorization", text);
        Assert.Equal(3, CountOccurrences(text, "use-case/app.do-thing#authorization"));
        Assert.Equal(2, CountOccurrences(text, "use-case/app.do-thing#audit"));
        Assert.Contains("use-case/app.do-thing#tenancy", text);
        Assert.Contains("use-case/app.do-thing#idempotency", text);
        Assert.Contains("use-case/app.do-thing#hold", text);
        Assert.Equal(2, CountOccurrences(text, "use-case/app.do-thing#validation"));
        Assert.DoesNotContain("<implements>use-case/app.do-thing</implements>", text);
    }

    /// <summary>Bare marks on message parts gain the facet their folder and name state.</summary>
    [Fact]
    public void BareMessagePartMarksGainFacets()
    {
        using var temp = TestCli.Temp("retag");
        var inputs = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/UseCases/DoThing/Inputs/DoThingCommand.cs", """
            namespace App.Alpha.DoThing.Inputs;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class DoThingCommand
            {
            }
            """);
        var inputPart = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/UseCases/DoThing/Inputs/DoThingInput.cs", """
            namespace App.Alpha.DoThing.Inputs;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed record DoThingInput;
            """);
        var outputs = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/UseCases/DoThing/Outputs/DoThingCommandResult.cs", """
            namespace App.Alpha.DoThing.Outputs;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed record DoThingCommandResult;
            """);
        var requests = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/WebApi/DoThing/Requests/DoThingRequest.cs", """
            namespace App.Alpha.DoThing.Requests;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed record DoThingRequest;
            """);
        var responses = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/WebApi/DoThing/Responses/DoThingResponse.cs", """
            namespace App.Alpha.DoThing.Responses;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed record DoThingResponse;
            """);
        var plain = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Other/PlainCommand.cs", """
            namespace App.Alpha.Other;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class PlainCommand
            {
            }
            """);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(5, result.RetaggedCount);
        Assert.Contains("use-case/app.do-thing#inputs", File.ReadAllText(inputs));
        Assert.Contains("use-case/app.do-thing#inputs", File.ReadAllText(inputPart));
        Assert.Contains("use-case/app.do-thing#outputs", File.ReadAllText(outputs));
        Assert.Contains("use-case/app.do-thing#request", File.ReadAllText(requests));
        Assert.Contains("use-case/app.do-thing#response", File.ReadAllText(responses));
        Assert.Contains("<implements>use-case/app.do-thing</implements>", File.ReadAllText(plain));
    }

    /// <summary>Bare marks on a process state and on job parts gain their facets.</summary>
    [Fact]
    public void ProcessStateAndJobPartMarksGainFacets()
    {
        using var temp = TestCli.Temp("retag");
        var state = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Processes/DoThingProcessState.cs", """
            namespace App.Alpha.Processes;

            /// <implements>process/app.do-thing</implements>
            internal sealed class DoThingProcessState
            {
            }
            """);
        var selection = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Jobs/DoThingSelection.cs", """
            namespace App.Alpha.Jobs;

            /// <implements>job/app.do-thing</implements>
            internal sealed class DoThingSelection
            {
            }
            """);
        var selectionPort = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Jobs/IDoThingSelection.cs", """
            namespace App.Alpha.Jobs;

            /// <implements>job/app.do-thing</implements>
            internal interface IDoThingSelection
            {
            }
            """);
        var schedule = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Jobs/DoThingSchedule.cs", """
            namespace App.Alpha.Jobs;

            /// <implements>job/app.do-thing</implements>
            internal sealed class DoThingSchedule
            {
            }
            """);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(4, result.RetaggedCount);
        Assert.Contains("process/app.do-thing#state", File.ReadAllText(state));
        Assert.Contains("job/app.do-thing#selection", File.ReadAllText(selection));
        Assert.Contains("job/app.do-thing#selection", File.ReadAllText(selectionPort));
        Assert.Contains("job/app.do-thing#schedule", File.ReadAllText(schedule));
    }

    /// <summary>Unmarked definitions gain the mark of the use case their message handler names.</summary>
    [Fact]
    public void UnmarkedDefinitionsArePopulatedFromHandler()
    {
        using var temp = TestCli.Temp("retag");
        WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/DoThingCommandHandler.cs", """
            namespace App.Alpha;

            /// <summary>Does the thing.</summary>
            /// <implements>use-case/app.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        var withSummary = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Definitions/AuthDefinition.cs", """
            namespace App.Alpha.Definitions;

            /// <summary>
            /// Declares who may do the thing.
            /// </summary>
            internal sealed class DoThingCommandAuthorizationDefinition : IAuthorizationDefinition<DoThingCommand>
            {
            }
            """);
        var withoutSummary = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Definitions/TenancyDefinition.cs", """
            namespace App.Alpha.Definitions;

            internal sealed class DoThingCommandTenancyDefinition : ITenancyDefinition<DoThingCommand>
            {
            }
            """);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(2, result.PopulatedCount);
        Assert.Equal(0, result.AmbiguousCount);
        Assert.Contains(
            "</summary>\n/// <implements>use-case/app.do-thing#authorization</implements>",
            File.ReadAllText(withSummary));
        Assert.Contains(
            "/// <implements>use-case/app.do-thing#tenancy</implements>\ninternal sealed class DoThingCommandTenancyDefinition",
            File.ReadAllText(withoutSummary));
    }

    /// <summary>Two modules with one message name each resolve their own definitions to their own use cases.</summary>
    [Fact]
    public void UnmarkedDefinitionsResolveWithinTheirModule()
    {
        using var temp = TestCli.Temp("retag");
        WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/DoThingCommandHandler.cs", """
            namespace App.Alpha;

            /// <implements>use-case/alpha.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        WriteCs(temp.Path, "apps/api/src/Modules/App.Beta/DoThingCommandHandler.cs", """
            namespace App.Beta;

            /// <implements>use-case/beta.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        var alpha = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/AuthDefinition.cs", """
            namespace App.Alpha;

            internal sealed class DoThingCommandAuthorizationDefinition : IAuthorizationDefinition<DoThingCommand>
            {
            }
            """);
        var beta = WriteCs(temp.Path, "apps/api/src/Modules/App.Beta/AuthDefinition.cs", """
            namespace App.Beta;

            internal sealed class DoThingCommandAuthorizationDefinition : IAuthorizationDefinition<DoThingCommand>
            {
            }
            """);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(2, result.PopulatedCount);
        Assert.Equal(0, result.AmbiguousCount);
        Assert.Contains("use-case/alpha.do-thing#authorization", File.ReadAllText(alpha));
        Assert.Contains("use-case/beta.do-thing#authorization", File.ReadAllText(beta));
    }

    /// <summary>An unmarked module entry gains its module mark while host and platform entries stay untouched.</summary>
    [Fact]
    public void UnmarkedModuleEntryIsMarkedAndHostsStayUntouched()
    {
        using var temp = TestCli.Temp("retag");
        WriteRecord(temp.Path, ".litespec/behavior/modules/alpha/module.yaml", "module", "module/alpha");
        WriteRecord(temp.Path, ".litespec/behavior/modules/beta/module.yaml", "module", "module/beta");
        var module = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/AlphaModule.cs", """
            namespace App.Alpha;

            /// <summary>The alpha module entry.</summary>
            public sealed class AlphaModule : IModule
            {
            }
            """);
        var host = WriteCs(temp.Path, "apps/api/src/Hosts/App.WebApi/WebHostModule.cs", """
            namespace App.WebApi;

            public sealed class WebHostModule : IModule
            {
            }
            """);
        var platform = WriteCs(temp.Path, "apps/api/src/App.Platform/PlatformModule.cs", """
            namespace App.Platform;

            public sealed class PlatformModule : IModule
            {
            }
            """);
        var hostBefore = File.ReadAllText(host);
        var platformBefore = File.ReadAllText(platform);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(1, result.ModuleMarkedCount);
        Assert.Equal(0, result.AmbiguousCount);
        Assert.Contains(
            "</summary>\n/// <implements>module/alpha</implements>",
            File.ReadAllText(module));
        Assert.Equal(hostBefore, File.ReadAllText(host));
        Assert.Equal(platformBefore, File.ReadAllText(platform));
    }

    /// <summary>Legacy event and refusal prefixes become domain-event and rule when the records match.</summary>
    [Fact]
    public void LegacyPrefixesAreRewrittenWhenRecordsMatch()
    {
        using var temp = TestCli.Temp("retag");
        WriteRecord(temp.Path, ".litespec/behavior/modules/lending/module.yaml", "module", "module/lending");
        WriteRecord(
            temp.Path,
            ".litespec/behavior/modules/lending/borrowed.yaml",
            "domain-event",
            "domain-event/loan.loan-borrowed");
        WriteRecord(
            temp.Path,
            ".litespec/behavior/modules/lending/borrower-rule.yaml",
            "rule",
            "rule/loan.has-one-borrower");
        var domainEvent = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/LoanBorrowedDomainEvent.cs", """
            namespace App.Alpha;

            /// <implements>event/loan.loan-borrowed</implements>
            internal sealed class LoanBorrowedDomainEvent
            {
            }
            """);
        var refusal = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/HasOneBorrowerException.cs", """
            namespace App.Alpha;

            [Implements("refusal/loan.has-one-borrower")]
            internal sealed class HasOneBorrowerException
            {
            }
            """);
        var unmatched = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/UnrecordedException.cs", """
            namespace App.Alpha;

            /// <implements>refusal/loan.unrecorded</implements>
            internal sealed class UnrecordedException
            {
            }
            """);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(2, result.LegacyPrefixCount);
        Assert.Contains("<implements>domain-event/loan.loan-borrowed</implements>", File.ReadAllText(domainEvent));
        Assert.Contains("[Implements(\"rule/loan.has-one-borrower\")]", File.ReadAllText(refusal));
        Assert.Contains("<implements>refusal/loan.unrecorded</implements>", File.ReadAllText(unmatched));
    }

    /// <summary>Attribute-style marks keep their style when retagged and when populated.</summary>
    [Fact]
    public void AttributeMarksKeepTheirStyle()
    {
        using var temp = TestCli.Temp("retag");
        WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/DoThingCommandHandler.cs", """
            namespace App.Alpha;

            [Implements("use-case/app.do-thing")]
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        var definitions = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Definitions.cs", """
            namespace App.Alpha;

            [Implements("use-case/app.do-thing")]
            internal sealed class DoThingCommandAuthorizationDefinition : IAuthorizationDefinition<DoThingCommand>
            {
            }

            internal sealed class DoThingCommandTenancyDefinition : ITenancyDefinition<DoThingCommand>
            {
            }
            """);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(1, result.RetaggedCount);
        Assert.Equal(1, result.PopulatedCount);

        var text = File.ReadAllText(definitions);
        Assert.Contains("[Implements(\"use-case/app.do-thing#authorization\")]", text);
        Assert.Contains("[Implements(\"use-case/app.do-thing#tenancy\")]\ninternal sealed class DoThingCommandTenancyDefinition", text);
        Assert.DoesNotContain("/// <implements>", text);
    }

    /// <summary>A definition whose message no handler resolves stays untouched and counts as ambiguous.</summary>
    [Fact]
    public void AmbiguousDefinitionsAreLeftAndCounted()
    {
        using var temp = TestCli.Temp("retag");
        WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/OtherCommandHandler.cs", """
            namespace App.Alpha;

            /// <implements>use-case/app.other</implements>
            internal sealed class OtherCommandHandler : ICommandHandler<OtherCommand>
            {
            }
            """);
        WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/DoThingCommandHandler.cs", """
            namespace App.Alpha;

            /// <implements>use-case/alpha.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        WriteCs(temp.Path, "apps/api/src/Modules/App.Beta/DoThingCommandHandler.cs", """
            namespace App.Beta;

            /// <implements>use-case/beta.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        var missing = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/MissingDefinition.cs", """
            namespace App.Alpha;

            internal sealed class MissingCommandAuthorizationDefinition : IAuthorizationDefinition<MissingCommand>
            {
            }
            """);
        var shared = WriteCs(temp.Path, "shared/SharedDefinition.cs", """
            namespace App.Shared;

            internal sealed class DoThingCommandAuthorizationDefinition : IAuthorizationDefinition<DoThingCommand>
            {
            }
            """);
        var missingBefore = File.ReadAllText(missing);
        var sharedBefore = File.ReadAllText(shared);

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(2, result.AmbiguousCount);
        Assert.Equal(0, result.PopulatedCount);
        Assert.Equal(missingBefore, File.ReadAllText(missing));
        Assert.Equal(sharedBefore, File.ReadAllText(shared));
        Assert.Contains(result.AmbiguousItems, item => item.Contains("MissingCommandAuthorizationDefinition", StringComparison.Ordinal));
        Assert.Contains(result.AmbiguousItems, item => item.Contains("DoThingCommandAuthorizationDefinition", StringComparison.Ordinal));
    }

    /// <summary>A second run makes no edits and leaves every file byte-identical.</summary>
    [Fact]
    public void RetaggingIsIdempotent()
    {
        using var temp = TestCli.Temp("retag");
        WriteRecord(temp.Path, ".litespec/behavior/modules/alpha/module.yaml", "module", "module/alpha");
        WriteRecord(
            temp.Path,
            ".litespec/behavior/modules/alpha/borrowed.yaml",
            "domain-event",
            "domain-event/loan.loan-borrowed");
        var handler = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/DoThingCommandHandler.cs", """
            namespace App.Alpha;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand, DoThingCommandResult>
            {
            }
            """);
        var bare = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/BareDefinition.cs", """
            namespace App.Alpha;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class DoThingCommandAuditDefinition : IAuditDefinition<DoThingCommand>
            {
            }
            """);
        var unmarked = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/UnmarkedDefinition.cs", """
            namespace App.Alpha;

            internal sealed class DoThingCommandTenancyDefinition : ITenancyDefinition<DoThingCommand>
            {
            }
            """);
        var module = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/AlphaModule.cs", """
            namespace App.Alpha;

            public sealed class AlphaModule : IModule
            {
            }
            """);
        var domainEvent = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/LoanBorrowedDomainEvent.cs", """
            namespace App.Alpha;

            /// <implements>event/loan.loan-borrowed</implements>
            internal sealed class LoanBorrowedDomainEvent
            {
            }
            """);
        var files = new[] { handler, bare, unmarked, module, domainEvent };

        var first = RetagMarks.Run(temp.Path, write: true);

        Assert.True(first.TotalChanges > 0, "the first run changes the legacy marks");
        var afterFirst = files.Select(File.ReadAllBytes).ToList();

        var second = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(0, second.TotalChanges);
        Assert.Equal(0, second.AmbiguousCount);

        for (var index = 0; index < files.Length; index++)
        {
            Assert.Equal(afterFirst[index], File.ReadAllBytes(files[index]));
        }
    }

    /// <summary>A dry run reports the pending edits and writes nothing.</summary>
    [Fact]
    public void DryRunLeavesFilesUntouched()
    {
        using var temp = TestCli.Temp("retag");
        WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/DoThingCommandHandler.cs", """
            namespace App.Alpha;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        var definition = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/UnmarkedDefinition.cs", """
            namespace App.Alpha;

            internal sealed class DoThingCommandAuthorizationDefinition : IAuthorizationDefinition<DoThingCommand>
            {
            }
            """);
        var before = File.ReadAllBytes(definition);

        var result = RetagMarks.Run(temp.Path, write: false);

        Assert.Equal(1, result.PopulatedCount);
        Assert.Contains(
            "apps/api/src/Modules/App.Alpha/UnmarkedDefinition.cs",
            result.ChangedFiles);
        Assert.Equal(before, File.ReadAllBytes(definition));
    }

    /// <summary>Marks that already carry the right facet, and bare handler marks, stay untouched.</summary>
    [Fact]
    public void FacetedMarksStayUntouched()
    {
        using var temp = TestCli.Temp("retag");
        var handler = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/DoThingCommandHandler.cs", """
            namespace App.Alpha;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class DoThingCommandHandler : ICommandHandler<DoThingCommand>
            {
            }
            """);
        var definition = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/FacetedDefinition.cs", """
            namespace App.Alpha;

            /// <implements>use-case/app.do-thing#authorization</implements>
            internal sealed class DoThingCommandAuthorizationDefinition : IAuthorizationDefinition<DoThingCommand>
            {
            }
            """);
        var before = new[] { File.ReadAllBytes(handler), File.ReadAllBytes(definition) };

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(0, result.TotalChanges);
        Assert.Equal(before[0], File.ReadAllBytes(handler));
        Assert.Equal(before[1], File.ReadAllBytes(definition));
    }

    /// <summary>Generated files and migration files are never retagged.</summary>
    [Fact]
    public void GeneratedAndMigrationFilesAreSkipped()
    {
        using var temp = TestCli.Temp("retag");
        var generated = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/GeneratedDefinition.generated.cs", """
            namespace App.Alpha;

            /// <implements>use-case/app.do-thing</implements>
            internal sealed class DoThingCommandAuthorizationDefinition : IAuthorizationDefinition<DoThingCommand>
            {
            }
            """);
        var migration = WriteCs(temp.Path, "apps/api/src/Modules/App.Alpha/Migrations/OldEvent.cs", """
            namespace App.Alpha;

            /// <implements>event/loan.loan-borrowed</implements>
            internal sealed class LoanBorrowedDomainEvent
            {
            }
            """);
        var before = new[] { File.ReadAllBytes(generated), File.ReadAllBytes(migration) };

        var result = RetagMarks.Run(temp.Path, write: true);

        Assert.Equal(0, result.TotalChanges);
        Assert.Equal(before[0], File.ReadAllBytes(generated));
        Assert.Equal(before[1], File.ReadAllBytes(migration));
    }

    /// <summary>Upgrade check on an older project reports pending retags and writes nothing.</summary>
    [Fact]
    public void UpgradeCheckReportsPendingRetagsWithoutWriting()
    {
        using var temp = ModelFixture.Prepare("small");
        StripMark(temp.Path, "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Definitions/BorrowCopyCommandAuthorizationDefinition.cs");
        PinVersion(temp.Path, "6.0.0");
        var definition = WriteCs(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/RetagProbe/Definitions/RetagProbeCommandAuthorizationDefinition.cs",
            """
            namespace Library.Lending.RetagProbe;

            internal sealed class RetagProbeCommandAuthorizationDefinition : IAuthorizationDefinition<RetagProbeCommand>
            {
            }
            """);
        WriteCs(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/RetagProbe/RetagProbeCommandHandler.cs",
            """
            namespace Library.Lending.RetagProbe;

            /// <implements>use-case/lending.retag-probe</implements>
            internal sealed class RetagProbeCommandHandler : ICommandHandler<RetagProbeCommand>
            {
            }
            """);
        var before = File.ReadAllBytes(definition);

        var result = TestCli.Run("upgrade", "--check", "--root", temp.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("Mark retagging pending:", result.Stdout);
        Assert.Contains("populated missing marks:", result.Stdout);
        Assert.Equal(before, File.ReadAllBytes(definition));
    }

    /// <summary>Upgrade check JSON on an older project carries the pending retag counts.</summary>
    [Fact]
    public void UpgradeCheckJsonReportsRetagCounts()
    {
        using var temp = ModelFixture.Prepare("small");
        StripMark(temp.Path, "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Definitions/BorrowCopyCommandAuthorizationDefinition.cs");
        PinVersion(temp.Path, "6.0.0");

        var result = TestCli.Run("upgrade", "--check", "--root", temp.Path, "--format", "json");

        Assert.Equal(1, result.Status);
        var report = JsonNode.Parse(result.Stdout) as JsonObject;
        Assert.NotNull(report);
        var retag = report["retag"] as JsonObject;
        Assert.NotNull(retag);
        Assert.True(retag["populatedMarks"]!.GetValue<int>() >= 1, "the fixture holds unmarked definitions");
    }

    /// <summary>The mechanical apply retags the fixture definitions through the handler index.</summary>
    [Fact]
    public void UpgradeApplyRetagsFixtureDefinitions()
    {
        using var temp = ModelFixture.Prepare("small");
        StripMark(temp.Path, "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Definitions/BorrowCopyCommandAuthorizationDefinition.cs");
        PinVersion(temp.Path, "6.0.0");
        var carried = CarriedVersion();
        var config = ConsumerConfig.Load(temp.Path);
        var applies = UpgradeManifest.Load().Migrations
            .Where(migration => UpgradeManifest.TryBase(migration.Version, out var version)
                && new Version(6, 0, 0).CompareTo(version) < 0
                && UpgradeManifest.TryBase(carried, out var carriedBase)
                && version.CompareTo(carriedBase) <= 0)
            .ToList();

        var result = UpgradeApply.Apply(config, applies, carried);

        Assert.True(result.PopulatedCount >= 1, "the fixture holds unmarked definitions");

        var definition = Path.Combine(
            temp.Path,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Definitions/BorrowCopyCommandAuthorizationDefinition.cs");
        Assert.Contains("use-case/lending.borrow-copy#authorization", File.ReadAllText(definition));
        Assert.Contains(
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Definitions/BorrowCopyCommandAuthorizationDefinition.cs",
            result.ChangedFiles);
    }

    /// <summary>Writes one C# file under the root and returns its full path.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="relative">The file path under the root, with forward slashes.</param>
    /// <param name="text">The file text.</param>
    /// <returns>The file's full path.</returns>
    static string WriteCs(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>Writes one record file holding one identifier under the root.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="relative">The record file path under the root, with forward slashes.</param>
    /// <param name="type">The record type line.</param>
    /// <param name="id">The record identifier line.</param>
    static void WriteRecord(string root, string relative, string type, string id)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $"type: {type}\nid: {id}\n");
    }

    /// <summary>Counts the non-overlapping occurrences of one text in another.</summary>
    /// <param name="text">The text to search.</param>
    /// <param name="needle">The text to count.</param>
    /// <returns>The occurrence count.</returns>
    static int CountOccurrences(string text, string needle)
    {
        var count = 0;
        var at = 0;

        while (true)
        {
            var found = text.IndexOf(needle, at, StringComparison.Ordinal);

            if (found < 0)
            {
                return count;
            }

            count++;
            at = found + needle.Length;
        }
    }

    /// <summary>Rewrites the reviewed LiteSpec version the fixture project records.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="version">The version to record as reviewed.</param>
    static void PinVersion(string root, string version)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        var text = File.ReadAllText(project);
        File.WriteAllText(
            project,
            Regex.Replace(text, @"reviewedLiteSpecVersion:\s*\S+", $"reviewedLiteSpecVersion: {version}"));
    }

    /// <summary>Removes any implements doc tag line from one fixture file so upgrade retagging can populate it.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="relative">The forward-slash file path under the root.</param>
    static void StripMark(string root, string relative)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        var lines = File.ReadAllLines(path)
            .Where(line => !line.Contains("<implements>", StringComparison.Ordinal))
            .ToArray();
        File.WriteAllText(path, string.Join("\n", lines) + "\n");
    }

    /// <summary>The carried LiteSpec release version from the repository manifest.</summary>
    /// <returns>The carried release version.</returns>
    static string CarriedVersion()
    {
        var text = File.ReadAllText(Path.Combine(TestCli.Repository, "litespec.manifest.yaml"));
        var match = Regex.Match(text, @"^version:\s*(\S+)", RegexOptions.Multiline);
        return match.Success ? match.Groups[1].Value : "7.0.0";
    }
}
