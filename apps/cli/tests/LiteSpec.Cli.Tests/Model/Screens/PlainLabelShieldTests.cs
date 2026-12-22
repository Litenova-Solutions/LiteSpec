using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Screens;

/// <summary>
///     The word check over declared plain labels: audience wording passes, an unlisted synonym
///     still reports an alias, and an empty plain label shields nothing.
/// </summary>
/// <proves>litespec/core/domain-model#mark-each-term-with-its-layer</proves>
public sealed class PlainLabelShieldTests
{
    /// <summary>A declared plain label in a result sentence reports no wording-alias.</summary>
    /// <proves>litespec/core/domain-model#mark-each-term-with-its-layer</proves>
    [Fact]
    public void DeclaredPlainLabelInASentenceReportsNothing()
    {
        using var temp = TestCli.Temp("plain-labels");
        var model = BaseModel(temp.Path);
        model.Records.Add(Term(
            "term/reimbursement-voucher", "Reimbursement Voucher",
            """{"meaning":"A claim for costs.","aliases":["expense note"],"plainLabels":{"en":"Travel claim"}}""",
            temp.Path));
        SetSentence(model, temp.Path, "The travel claim is refused.");

        Assert.Empty(WithCode(model, "wording-alias"));
    }

    /// <summary>A synonym the term does not declare still reports wording-alias beside a plain label.</summary>
    /// <proves>litespec/core/domain-model#mark-each-term-with-its-layer</proves>
    [Fact]
    public void UnlistedSynonymBesideAPlainLabelReportsWordingAlias()
    {
        using var temp = TestCli.Temp("plain-labels");
        var model = BaseModel(temp.Path);
        model.Records.Add(Term(
            "term/reimbursement-voucher", "Reimbursement Voucher",
            """{"meaning":"A claim for costs.","aliases":["expense note"],"plainLabels":{"en":"Travel claim"}}""",
            temp.Path));
        SetSentence(model, temp.Path, "The expense note is refused.");

        var finding = Assert.Single(WithCode(model, "wording-alias"));

        Assert.Contains("expense note", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Reimbursement Voucher", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An empty plain label shields nothing and leaves the unlisted synonym reported.</summary>
    /// <proves>litespec/core/domain-model#mark-each-term-with-its-layer</proves>
    [Fact]
    public void EmptyPlainLabelShieldsNothing()
    {
        using var temp = TestCli.Temp("plain-labels");
        var model = BaseModel(temp.Path);
        model.Records.Add(Term(
            "term/reimbursement-voucher", "Reimbursement Voucher",
            """{"meaning":"A claim for costs.","aliases":["expense note"],"plainLabels":{"en":""}}""",
            temp.Path));
        SetSentence(model, temp.Path, "The expense note is refused.");

        Assert.Single(WithCode(model, "wording-alias"));
    }

    /// <summary>A declared plain label in another term's glossary label reports no wording-alias.</summary>
    /// <proves>litespec/core/domain-model#mark-each-term-with-its-layer</proves>
    [Fact]
    public void DeclaredPlainLabelInAGlossaryLabelReportsNothing()
    {
        using var temp = TestCli.Temp("plain-labels");
        var model = BaseModel(temp.Path);
        model.Records.Add(Term(
            "term/reimbursement-voucher", "Reimbursement Voucher",
            """{"meaning":"A claim for costs.","aliases":["expense note"],"plainLabels":{"en":"Travel claim"}}""",
            temp.Path));
        model.Records.Add(Term(
            "term/claim", "Claim", """{"meaning":"What a person asks for.","labels":{"en":"Travel claim"}}""",
            temp.Path));

        Assert.Empty(WithCode(model, "wording-alias"));
    }

    static List<Finding> WithCode(ProjectModel model, string code) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == code).ToList();

    static void SetSentence(ProjectModel model, string root, string sentence)
    {
        model.Records.RemoveAll(record => record.Id == "result/list-loans.refused");
        model.Records.Add(Rec(
            "result", "result/list-loans.refused",
            "{\"outcome\":\"refusal\",\"meaning\":\"The listing is refused.\",\"refusal\":\"refusal/lending.refused\",\"message\":"
            + JsonSerializer.Serialize(sentence) + "}",
            root));
    }

    static ProjectModel BaseModel(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            {
              "owners": ["lending-team"],
              "frontends": [
                  { "name": "web", "path": "apps/web", "platform": "svelte" }
                ], "paths": {
              }
            }
            """);

        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec(
            "entry-point", "entry-point/app",
            """{"kind":"browser","navigation":[{"name":"Work","items":[{"label":"Loan list","screen":"screen/app.loans"}]}]}""",
            root));
        model.Records.Add(Rec("use-case", "use-case/lending.list-loans", """{"kind":"query","via":["entry-point/app"]}""", root));
        model.Records.Add(Rec("result", "result/list-loans.listed", """{"outcome":"success","meaning":"The loans are listed."}""", root));
        model.Records.Add(Rec(
            "result", "result/list-loans.refused", """{"outcome":"refusal","meaning":"The listing is refused.","refusal":"refusal/lending.refused"}""",
            root));

        return model;
    }

    static Record Term(string id, string title, string fields, string root)
    {
        using var document = JsonDocument.Parse(fields);

        return new Record
        {
            Type = "term",
            Id = id,
            Title = title,
            File = Path.Combine(root, $"{id.Replace('/', '-')}.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }

    static Record Rec(string type, string id, string fields, string root)
    {
        using var document = JsonDocument.Parse(fields);

        return new Record
        {
            Type = type,
            Id = id,
            Title = id,
            File = Path.Combine(root, $"{type}.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }
}
