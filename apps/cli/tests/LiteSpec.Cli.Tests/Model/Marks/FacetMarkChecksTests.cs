using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Marks;

/// <summary>Proves the facet rules of the mark checks: bare primary marks prove, faceted marks support.</summary>
public sealed class FacetMarkChecksTests
{
    /// <summary>CodeMark RawId And ProvesImplementation Read The Facet.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void CodeMarkRawIdAndProvesImplementationReadTheFacet()
    {
        var bare = new CodeMark("use-case/booking.hold-room", MarkStyle.Xml, MarkVerb.Implements, "HoldRoom.cs", 1);
        var faceted = new CodeMark("use-case/booking.hold-room", MarkStyle.Xml, MarkVerb.Implements, "HoldRoom.cs", 1, Facet: "inputs");
        var malformed = new CodeMark("use-case/booking.hold-room#Bad", MarkStyle.Xml, MarkVerb.Implements, "HoldRoom.cs", 1, HasMalformedFacet: true);
        var follows = new CodeMark("decision/0001-x", MarkStyle.Xml, MarkVerb.Follows, "HoldRoom.cs", 1);

        Assert.Equal("use-case/booking.hold-room", bare.RawId);
        Assert.True(bare.ProvesImplementation);
        Assert.Equal("use-case/booking.hold-room#inputs", faceted.RawId);
        Assert.False(faceted.ProvesImplementation);
        Assert.Equal("use-case/booking.hold-room#Bad", malformed.RawId);
        Assert.False(malformed.ProvesImplementation);
        Assert.False(follows.ProvesImplementation);
    }

    /// <summary>Use Case With Only Faceted Supporting Marks Is Not Implemented.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void UseCaseWithOnlyFacetedSupportingMarksIsNotImplemented()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Code.Elements.Add(Element(CodeKind.PipelineDefinition, "HoldRoomTenancyDefinition", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Definitions", "HoldRoomTenancyDefinition.cs"), "use-case/booking.hold-room", "tenancy"));
        model.Code.Elements.Add(Element(CodeKind.Validator, "HoldRoomValidator", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "HoldRoomValidator.cs"), "use-case/booking.hold-room", "validation"));
        model.Code.Elements.Add(Element(CodeKind.InputPart, "HoldRoomCommand", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Inputs", "HoldRoomCommand.cs"), "use-case/booking.hold-room", "inputs"));

        ModelLinks.ComputeImplements(model);
        var lookups = new CompletionLookups(model);
        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain("use-case/booking.hold-room", lookups.Implemented);
        Assert.Equal(3, model.Implements.Count(link => link.To == "use-case/booking.hold-room"));
        Assert.Equal(
            new[] { "inputs", "tenancy", "validation" },
            model.Implements.Where(link => link.To == "use-case/booking.hold-room").Select(link => link.Facet).OrderBy(facet => facet, StringComparer.Ordinal).ToList());
        Assert.DoesNotContain(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "use-case/booking.hold-room");
        Assert.DoesNotContain(findings, finding => finding.Code == "mark-missing");
    }

    /// <summary>Bare Handler Mark Implements Its Use Case.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void BareHandlerMarkImplementsUseCase()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Code.Elements.Add(Element(CodeKind.Handler, "HoldRoomCommandHandler", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "HoldRoomCommandHandler.cs"), "use-case/booking.hold-room"));

        ModelLinks.ComputeImplements(model);

        Assert.Contains("use-case/booking.hold-room", new CompletionLookups(model).Implemented);
    }

    /// <summary>Pipeline Definition Valid Facet Passes, Wrong Facet And Bare Mark Fail, Unmarked Reports Missing.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void PipelineDefinitionFacetsAreRequiredAndChecked()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Code.Elements.Add(Element(CodeKind.PipelineDefinition, "TenancyDefinition", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Definitions", "TenancyDefinition.cs"), "use-case/booking.hold-room", "tenancy"));
        model.Code.Elements.Add(Element(CodeKind.PipelineDefinition, "ValidationDefinition", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Definitions", "ValidationDefinition.cs"), "use-case/booking.hold-room", "validation"));
        model.Code.Elements.Add(Element(CodeKind.PipelineDefinition, "BareDefinition", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Definitions", "BareDefinition.cs"), "use-case/booking.hold-room"));
        model.Code.Elements.Add(Element(CodeKind.PipelineDefinition, "UnmarkedDefinition", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Definitions", "UnmarkedDefinition.cs"), null));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Message.Contains("TenancyDefinition", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "use-case/booking.hold-room" && finding.Message.Contains("ValidationDefinition", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "use-case/booking.hold-room" && finding.Message.Contains("BareDefinition", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-missing" && finding.Message.Contains("UnmarkedDefinition", StringComparison.Ordinal));
    }

    /// <summary>Validator Validation Facet Passes, Wrong Facet Fails, Unmarked Reports Missing.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ValidatorFacetsAreRequiredAndChecked()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Code.Elements.Add(Element(CodeKind.Validator, "GoodValidator", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "GoodValidator.cs"), "use-case/booking.hold-room", "validation"));
        model.Code.Elements.Add(Element(CodeKind.Validator, "TenancyValidator", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "TenancyValidator.cs"), "use-case/booking.hold-room", "tenancy"));
        model.Code.Elements.Add(Element(CodeKind.Validator, "UnmarkedValidator", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "UnmarkedValidator.cs"), null));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Message.Contains("GoodValidator", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "use-case/booking.hold-room" && finding.Message.Contains("TenancyValidator", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-missing" && finding.Message.Contains("UnmarkedValidator", StringComparison.Ordinal));
    }

    /// <summary>Module Entry Carrying Its Module Passes, A Bare Module Part Reports Unknown, And A Wiring Module Part Passes.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ModuleEntryPassesAndOtherKindsFailOnModuleMark()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Code.Elements.Add(Element(CodeKind.ModuleEntry, "BookingModule", ProductFile(temp.Path, "Booking", "BookingModule.cs"), "module/booking"));
        model.Code.Elements.Add(Element(CodeKind.ModulePart, "BookingModuleLookalike", ProductFile(temp.Path, "Booking", "BookingModuleLookalike.cs"), "module/booking"));
        model.Code.Elements.Add(Element(CodeKind.ModulePart, "BookingWiringPart", ProductFile(temp.Path, "Booking", "BookingWiringPart.cs"), "module/booking", "wiring"));
        model.Code.Elements.Add(Element(CodeKind.ModuleEntry, "UnmarkedModule", ProductFile(temp.Path, "Booking", "UnmarkedModule.cs"), null));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => (finding.Code is "mark-missing" or "mark-unknown") && finding.Message.Contains("BookingModule'", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "module/booking" && finding.Message.Contains("BookingModuleLookalike", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Code == "mark-unknown" && finding.Message.Contains("BookingWiringPart", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-missing" && finding.Message.Contains("UnmarkedModule", StringComparison.Ordinal));
    }

    /// <summary>Process Part State Facet And Job Part Selection Facet Pass, Wrong Facets Fail.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ProcessAndJobPartFacetsAreChecked()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Code.Elements.Add(Element(CodeKind.ProcessPart, "FulfilOrderState", ProductFile(temp.Path, "Lending", "Application", "FulfilOrderState.cs"), "process/lending.fulfil-order", "state"));
        model.Code.Elements.Add(Element(CodeKind.ProcessPart, "FulfilOrderSchedule", ProductFile(temp.Path, "Lending", "Application", "FulfilOrderSchedule.cs"), "process/lending.fulfil-order", "schedule"));
        model.Code.Elements.Add(Element(CodeKind.JobPart, "SendRemindersSelection", ProductFile(temp.Path, "Billing", "Application", "SendRemindersSelection.cs"), "job/billing.send-reminders", "selection"));
        model.Code.Elements.Add(Element(CodeKind.JobPart, "SendRemindersState", ProductFile(temp.Path, "Billing", "Application", "SendRemindersState.cs"), "job/billing.send-reminders", "state"));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Message.Contains("FulfilOrderState", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "process/lending.fulfil-order");
        Assert.DoesNotContain(findings, finding => finding.Message.Contains("SendRemindersSelection", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "job/billing.send-reminders");
    }

    /// <summary>Method-Level External Operation Anchor On A Port Passes Only For Declared Operations.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ExternalOperationAnchorOnPortMethodPassesForDeclaredOperation()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        var portFile = ProductFile(temp.Path, "Booking", "Ports", "PaymentProcessor", "IPaymentProcessor.cs");
        model.Code.Elements.Add(Element(CodeKind.Port, "IPaymentProcessor", portFile, "external-system/payment-processor"));
        model.Code.StrayMarks.Add(new StrayMark("IPaymentProcessor", "Charge", portFile, 5,
            [new CodeMark("external-system/payment-processor", MarkStyle.Xml, MarkVerb.Implements, portFile, 4, Facet: "charge")]));
        model.Code.StrayMarks.Add(new StrayMark("IPaymentProcessor", "Refund", portFile, 8,
            [new CodeMark("external-system/payment-processor", MarkStyle.Xml, MarkVerb.Implements, portFile, 7, Facet: "refund")]));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Code == "mark-unknown" && finding.Message.Contains("Charge", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "external-system/payment-processor" && finding.Message.Contains("Refund", StringComparison.Ordinal));
    }

    /// <summary>Test Support Types Report No Mark Missing.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void TestSupportTypesReportNoMarkMissing()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        var stepsFile = ProductFile(temp.Path, "Booking", "Support", "BorrowCopySteps.cs");
        var fixtureFile = ProductFile(temp.Path, "Booking", "Support", "HoldRoomFixture.cs");
        model.Code.Elements.Add(new MarkedElement(CodeKind.Technical, "BorrowCopySteps", null, stepsFile, 3, [], InTests: true));
        model.Code.Elements.Add(new MarkedElement(CodeKind.Handler, "HoldRoomFixture", null, fixtureFile, 3, [], InTests: true));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Code == "mark-missing" && finding.Path == stepsFile);
        Assert.DoesNotContain(findings, finding => finding.Code == "mark-missing" && finding.Path == fixtureFile);
    }

    /// <summary>Optional Supporting Kind Unmarked Reports Nothing, Bare Marked Reports Unknown.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void OptionalSupportingKindNeedsNoMarkButAMarkedOneNeedsItsFacet()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Code.Elements.Add(Element(CodeKind.InputPart, "UnmarkedCommand", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Inputs", "UnmarkedCommand.cs"), null));
        model.Code.Elements.Add(Element(CodeKind.InputPart, "BareCommand", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Inputs", "BareCommand.cs"), "use-case/booking.hold-room"));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Code == "mark-missing" && finding.Message.Contains("UnmarkedCommand", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Code == "mark-unknown" && finding.Subject == "use-case/booking.hold-room" && finding.Message.Contains("BareCommand", StringComparison.Ordinal));
    }

    /// <summary>Aggregate Root With Only A Faceted Mark Stays Unimplemented, A Generated Bare Mark Implements.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void FacetedAggregateMarkDoesNotImplementButGeneratedBareMarkDoes()
    {
        using var temp = TestCli.Temp("marks");
        var facetedModel = FacetModel(temp.Path);
        facetedModel.Code.Elements.Add(Element(CodeKind.AggregateRoot, "Loan", ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "aggregate/lending.loan", "state"));

        var faceted = Checker.Check(facetedModel).Findings;

        Assert.Contains(faceted, finding => finding.Code == "aggregate-unimplemented" && finding.Subject == "aggregate/lending.loan");
        Assert.Contains(faceted, finding => finding.Code == "mark-unknown" && finding.Subject == "aggregate/lending.loan");

        var generatedModel = FacetModel(temp.Path);
        generatedModel.Code.Elements.Add(new MarkedElement(
            CodeKind.AggregateRoot, "Loan", null, ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.g.cs"), 3,
            [new CodeMark("aggregate/lending.loan", MarkStyle.Xml, MarkVerb.Implements, ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.g.cs"), 1, IsGenerated: true)],
            InTests: false));

        var generated = Checker.Check(generatedModel).Findings;

        Assert.DoesNotContain(generated, finding => finding.Code == "aggregate-unimplemented" && finding.Subject == "aggregate/lending.loan");
    }

    /// <summary>Inputs Facet In The Outputs Folder Reports Drift, In Inputs Or The Use Case Folder It Does Not.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void FacetInWrongSiblingFolderReportsDrift()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Code.Elements.Add(Element(CodeKind.InputPart, "WrongCommand", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Outputs", "WrongCommand.cs"), "use-case/booking.hold-room", "inputs"));
        model.Code.Elements.Add(Element(CodeKind.InputPart, "RightCommand", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "Inputs", "RightCommand.cs"), "use-case/booking.hold-room", "inputs"));
        model.Code.Elements.Add(Element(CodeKind.InputPart, "RootCommand", ProductFile(temp.Path, "Booking", "Application", "HoldRoom", "RootCommand.cs"), "use-case/booking.hold-room", "inputs"));

        var drifts = MarksFixture.WithCode(Checker.Check(model).Findings, "mark-folder-drift");

        var finding = Assert.Single(drifts);
        Assert.Contains("WrongCommand", finding.Message);
        Assert.Contains("use-case/booking.hold-room#inputs", finding.Message);
        Assert.Equal("use-case/booking.hold-room", finding.Subject);
    }

    /// <summary>Technical Partials With One Simple Name In Two Modules Never Merge.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void TechnicalPartialsDoNotConflateAcrossModules()
    {
        using var temp = TestCli.Temp("marks");
        var config = FacetModel(temp.Path).Config;
        var billingFile = ProductFile(temp.Path, "Billing", "Application", "Money.cs");
        var billingPart = ProductFile(temp.Path, "Billing", "Application", "Money.Part.cs");
        var bookingFile = ProductFile(temp.Path, "Booking", "Application", "Money.cs");
        var elements = new List<MarkedElement>
        {
            Technical("Money", billingFile, "Library.Billing.Money", "aggregate/billing.invoice"),
            Technical("Money", billingPart, "Library.Billing.Money", "aggregate/billing.invoice"),
            Technical("Money", bookingFile, "Library.Booking.Money", "use-case/booking.hold-room"),
        };

        var merged = ElementKindCorrection.MergeTechnicalPartials(elements, config);

        Assert.Equal(2, merged.Count);
        Assert.Equal(2, merged.Single(element => element.QualifiedName == "Library.Billing.Money").Marks.Count);
        Assert.Single(merged.Single(element => element.QualifiedName == "Library.Booking.Money").Marks);
    }

    /// <summary>A generated setting accessor carrying a setting mark is classified as technical and reports no mark-unknown.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void GeneratedSettingAccessorWithSettingMarkReportsNoMarkUnknown()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Records.Add(Rec("setting", "setting/lending.max-renewals", temp.Path, """{"status": "reviewed", "setBy": "operator", "value": {"type": "integer"}}"""));
        var accessorPath = ProductFile(temp.Path, "Lending", "Application", "Settings", "MaxRenewalsSettingAccessor.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(accessorPath)!);
        File.WriteAllText(accessorPath, """
            // <auto-generated/>
            namespace Library.Lending.Application.Settings;

            /// <summary>Max renewals.</summary>
            /// <implements>setting/lending.max-renewals</implements>
            internal sealed partial class MaxRenewalsSettingAccessor
            {
                public static int Resolve() => 3;
            }
            """);

        var code = new DotnetBackendReader().Read(model.Config);
        model.Code.Elements.AddRange(code.Elements);
        model.Code.StrayMarks.AddRange(code.StrayMarks);

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Code is "mark-unknown" or "mark-missing" && finding.Path == accessorPath);
    }

    /// <summary>A persistence part carrying a read-model persistence facet reports no mark-unknown.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void PersistencePartAcceptsReadModelPersistenceFacet()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Records.Add(Rec("read-model", "read-model/lending.loan-summary", temp.Path, """{"status": "reviewed"}"""));
        var configFile = ProductFile(temp.Path, "Lending", "Infrastructure", "Persistence", "LoanSummaries", "LoanSummaryConfiguration.generated.cs");
        model.Code.Elements.Add(Element(CodeKind.PersistencePart, "LoanSummaryConfiguration", configFile, "read-model/lending.loan-summary", "persistence"));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Code == "mark-unknown" && finding.Path == configFile);
    }

    /// <summary>An unmarked partial companion does not report mark-missing when another partial declaration of the same class and namespace carries a mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void UnmarkedPartialCompanionSkipsMarkMissingWhenSiblingPartialIsMarked()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.list-loans", temp.Path, """{"status": "reviewed", "kind": "query"}"""));
        var folder = ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "ListLoans");
        Directory.CreateDirectory(folder);
        var generatedFile = Path.Combine(folder, "ListLoansQueryValidator.generated.cs");
        var handFile = Path.Combine(folder, "ListLoansQueryValidator.cs");
        var generatedSource = """
            // <auto-generated/>
            namespace Library.Lending.Application.UseCases.Loans.ListLoans;

            /// <summary>Validates ListLoansQuery.</summary>
            /// <implements>use-case/lending.list-loans#validation</implements>
            internal sealed partial class ListLoansQueryValidator : IQueryValidator<ListLoansQuery>
            {
                partial void ValidateAdditional();
            }
            """;
        var handSource = """
            namespace Library.Lending.Application.UseCases.Loans.ListLoans;

            internal sealed partial class ListLoansQueryValidator
            {
                partial void ValidateAdditional() { }
            }
            """;
        File.WriteAllText(generatedFile, generatedSource);
        File.WriteAllText(handFile, handSource);

        var generatedTree = CSharpSyntaxTree.ParseText(generatedSource, path: generatedFile, cancellationToken: TestContext.Current.CancellationToken);
        var handTree = CSharpSyntaxTree.ParseText(handSource, path: handFile, cancellationToken: TestContext.Current.CancellationToken);
        model.SourceTrees = new Dictionary<string, SyntaxTree>(StringComparer.Ordinal)
        {
            [generatedFile] = generatedTree,
            [handFile] = handTree,
        };
        const string qualifiedName = "Library.Lending.Application.UseCases.Loans.ListLoans.ListLoansQueryValidator";
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.Validator,
            "ListLoansQueryValidator",
            null,
            generatedFile,
            6,
            [new CodeMark("use-case/lending.list-loans", MarkStyle.Xml, MarkVerb.Implements, generatedFile, 5, "validation", IsGenerated: true)],
            InTests: false,
            QualifiedName: qualifiedName));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.Validator,
            "ListLoansQueryValidator",
            null,
            handFile,
            3,
            [],
            InTests: false,
            QualifiedName: qualifiedName));

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Code == "mark-missing" && finding.Path == handFile);
    }

    /// <summary>An unmarked partial companion classified as Technical (omitting the validator base interface) skips mark-missing when its partial sibling is a marked Validator.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void UnmarkedTechnicalPartialCompanionSkipsMarkMissingWhenValidatorPartialIsMarked()
    {
        using var temp = TestCli.Temp("marks");
        var model = FacetModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.list-loans", temp.Path, """{"status": "reviewed", "kind": "query"}"""));
        var folder = ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "ListLoans");
        Directory.CreateDirectory(folder);
        var generatedFile = Path.Combine(folder, "ListLoansQueryValidator.generated.cs");
        var handFile = Path.Combine(folder, "ListLoansQueryValidator.cs");
        var generatedSource = """
            // <auto-generated/>
            namespace Library.Lending.Application.UseCases.Loans.ListLoans;

            /// <summary>Validates ListLoansQuery.</summary>
            /// <implements>use-case/lending.list-loans#validation</implements>
            internal sealed partial class ListLoansQueryValidator : IQueryValidator<ListLoansQuery>
            {
                partial void ValidateAdditional();
            }
            """;
        var handSource = """
            namespace Library.Lending.Application.UseCases.Loans.ListLoans;

            internal sealed partial class ListLoansQueryValidator
            {
                partial void ValidateAdditional() { }
            }
            """;
        File.WriteAllText(generatedFile, generatedSource);
        File.WriteAllText(handFile, handSource);

        var code = new DotnetBackendReader().Read(model.Config);
        model.Code.Elements.AddRange(code.Elements);
        model.Code.StrayMarks.AddRange(code.StrayMarks);

        var findings = Checker.Check(model).Findings;

        Assert.DoesNotContain(findings, finding => finding.Code == "mark-missing" && finding.Path == handFile);
    }

    /// <summary>A technical element with one mark.</summary>
    /// <param name="class">The class name.</param>
    /// <param name="file">The file the element sits in.</param>
    /// <param name="qualifiedName">The qualified type name.</param>
    /// <param name="recordId">The record id the mark names.</param>
    /// <returns>The marked element.</returns>
    static MarkedElement Technical(string @class, string file, string qualifiedName, string recordId) =>
        new(CodeKind.Technical, @class, null, file, 3,
            [new CodeMark(recordId, MarkStyle.Xml, MarkVerb.Implements, file, 1)], false, null, qualifiedName);

    /// <summary>A model with the records the facet cases mark.</summary>
    /// <param name="root">The fixture root folder the record files sit under.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel FacetModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"lending-team\"], \"marks\": \"xml\", \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec("use-case", "use-case/booking.hold-room", root, """{"status": "reviewed", "kind": "command"}"""));
        model.Records.Add(Rec("aggregate", "aggregate/lending.loan", root, """{"status": "reviewed"}"""));
        model.Records.Add(Rec("aggregate", "aggregate/billing.invoice", root, """{"status": "reviewed"}"""));
        model.Records.Add(Rec("job", "job/billing.send-reminders", root, """{"status": "reviewed"}"""));
        model.Records.Add(Rec("process", "process/lending.fulfil-order", root, """{"status": "reviewed"}"""));
        model.Records.Add(Rec("module", "module/booking", root, """{"status": "reviewed"}"""));
        model.Records.Add(Rec("external-system", "external-system/payment-processor", root, """{"status": "reviewed", "operations": [{"name": "charge"}]}"""));

        return model;
    }

    /// <summary>One file under the modules root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the modules root.</param>
    /// <returns>The full path to the file.</returns>
    static string ProductFile(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>One element carrying one mark, or none when the record id is null.</summary>
    /// <param name="kind">The code element kind.</param>
    /// <param name="class">The class name carrying the mark.</param>
    /// <param name="file">The file the element sits in.</param>
    /// <param name="recordId">The bare record id the mark names, or null for no mark.</param>
    /// <param name="facet">The facet the mark carries, or null for a bare mark.</param>
    /// <returns>The marked code element.</returns>
    static MarkedElement Element(CodeKind kind, string @class, string file, string? recordId, string? facet = null) =>
        new(kind, @class, null, file, 3,
            recordId is null ? [] : [new CodeMark(recordId, MarkStyle.Xml, MarkVerb.Implements, file, 1, facet)],
            InTests: false);

    /// <summary>One record with the given JSON fields.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The record.</returns>
    static Record Rec(string type, string id, string root, string json)
    {
        using var document = JsonDocument.Parse(json);

        return new Record
        {
            Type = type,
            Id = id,
            Title = id,
            File = Path.Combine(root, ".litespec", "record.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }
}
