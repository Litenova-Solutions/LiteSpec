using System.Text.Json;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> keeps the audit-adoption provisions with the decision a code path names.</summary>
public sealed class ProvisionWhenAuditDecisionTests : IClassFixture<ProvisionWhenAuditDecisionTests.AuditTrailDecisionFixture>, IClassFixture<ProvisionWhenAuditDecisionTests.InvoiceDecisionFixture>
{
    /// <summary>The shared fixture naming the audit trail decision, prepared once for the class.</summary>
    readonly AuditTrailDecisionFixture auditTrailFixture;

    /// <summary>The shared fixture naming the invoice decision, prepared once for the class.</summary>
    readonly InvoiceDecisionFixture invoiceFixture;

    /// <summary>Initializes a new instance of the <see cref="ProvisionWhenAuditDecisionTests"/> class with the shared decision fixtures.</summary>
    /// <param name="auditTrailFixture">The fixture naming the audit trail decision, prepared once for the class.</param>
    /// <param name="invoiceFixture">The fixture naming the invoice decision, prepared once for the class.</param>
    public ProvisionWhenAuditDecisionTests(AuditTrailDecisionFixture auditTrailFixture, InvoiceDecisionFixture invoiceFixture)
    {
        this.auditTrailFixture = auditTrailFixture;
        this.invoiceFixture = invoiceFixture;
    }

    /// <summary>The copied fixture naming the audit trail decision, prepared once for the class.</summary>
    public sealed class AuditTrailDecisionFixture : IDisposable
    {
        /// <summary>Initializes a new instance of the <see cref="AuditTrailDecisionFixture"/> class and copies the fixture naming the audit trail decision.</summary>
        public AuditTrailDecisionFixture() => Folder = ProvisionWhenSupport.CopyDecisionsFixture(ProvisionWhenSupport.AuditBlock("decision/0007-adopt-audit-trail"));

        /// <summary>Gets the folder holding the prepared fixture.</summary>
        internal TempFolder Folder { get; }

        /// <summary>Deletes the prepared fixture.</summary>
        public void Dispose() => Folder.Dispose();
    }

    /// <summary>The copied fixture naming the invoice decision, prepared once for the class.</summary>
    public sealed class InvoiceDecisionFixture : IDisposable
    {
        /// <summary>Initializes a new instance of the <see cref="InvoiceDecisionFixture"/> class and copies the fixture naming the invoice decision.</summary>
        public InvoiceDecisionFixture() => Folder = ProvisionWhenSupport.CopyDecisionsFixture(ProvisionWhenSupport.AuditBlock("decision/0008-render-invoices-as-pdf"));

        /// <summary>Gets the folder holding the prepared fixture.</summary>
        internal TempFolder Folder { get; }

        /// <summary>Deletes the prepared fixture.</summary>
        public void Dispose() => Folder.Dispose();
    }

    /// <summary>A code path marking the named adoption decision keeps the audit-adoption provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesNamedDecisionKeepsAuditAdoption()
    {
        var root = auditTrailFixture.Folder;
        var named = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/Audit/AuditTrailRenderer.cs");
        var other = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/Audit/InvoiceRenderer.cs");

        Assert.Equal(0, named.Status);
        Assert.Equal(0, other.Status);
        Assert.Equal(
            ProvisionWhenSupport.CollapsedCount(other.Output, "decision/0008-render-invoices-as-pdf") + ProvisionWhenSupport.ConditionalIds("audit-adoption").Count,
            ProvisionWhenSupport.CollapsedCount(named.Output, "decision/0007-adopt-audit-trail"));
    }

    /// <summary>The audit-adoption provisions follow the decision the audit selection names.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesAuditAdoptionFollowsTheNamedDecision()
    {
        var named = invoiceFixture.Folder;
        var other = auditTrailFixture.Folder;
        var marked = "apps/api/src/Demo/Billing/Invoicing/Audit/InvoiceRenderer.cs";
        var namedResult = TestCli.Run("record", "rules", "--root", named.Path, marked);
        var otherResult = TestCli.Run("record", "rules", "--root", other.Path, marked);

        Assert.Equal(0, namedResult.Status);
        Assert.Equal(0, otherResult.Status);
        Assert.Equal(
            ProvisionWhenSupport.CollapsedCount(otherResult.Output, "decision/0008-render-invoices-as-pdf") + ProvisionWhenSupport.ConditionalIds("audit-adoption").Count,
            ProvisionWhenSupport.CollapsedCount(namedResult.Output, "decision/0008-render-invoices-as-pdf"));
    }

    /// <summary>A decision record prints the audit-adoption provision with its condition shown, even unnamed.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesDecisionRecordShowsAuditAdoptionCondition()
    {
        var root = auditTrailFixture.Folder;
        var result = TestCli.Run("record", "rules", "--root", root.Path, "decision/0008-render-invoices-as-pdf");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/audit#record-the-audit-adoption-decision:", result.Output);
        Assert.Contains("when audit-adoption", result.Output);
    }
}
