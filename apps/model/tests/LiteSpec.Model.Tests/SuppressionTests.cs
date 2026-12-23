using System;
using System.Collections.Generic;
using LiteSpec.Model;

namespace LiteSpec.Model.Tests;

/// <summary>Proves an waiver holds its covered findings on its subjects and paths while it is live.</summary>
public sealed class SuppressionTests
{
    /// <summary>A disciplined gap waiver on a lasting-banned family moves its covered finding to known.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void OpenWaiverCoversItsFinding()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "use-case-unimplemented",
            "Use case 'use-case/lending.list-loans' has no handler.",
            Path.Combine(root, "docs", "list-loans.md"),
            3,
            "use-case/lending.list-loans");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-unimplemented",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["created"] = "2026-10-28",
                    ["expiresOn"] = "2026-11-11",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["use-case-unimplemented"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Empty(partition.Findings);
        Assert.Single(partition.Covered);
    }

    /// <summary>An expired waiver keeps its finding reported.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void ExpiredWaiverKeepsItsFinding()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "use-case-unimplemented",
            "Use case 'use-case/lending.list-loans' has no handler.",
            Path.Combine(root, "docs", "list-loans.md"),
            3,
            "use-case/lending.list-loans");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-unimplemented",
                fields: new Dictionary<string, string>
                {
                    ["expiresOn"] = "2020-01-01",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["use-case-unimplemented"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>An waiver holds only the codes it covers, not every finding on its subject.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void WaiverCoversOnlyItsCodes()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "mark-missing",
            "Handler 'ListLoansHandler' has no mark.",
            Path.Combine(root, "src", "ListLoansHandler.cs"),
            3,
            "use-case/lending.list-loans");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-unimplemented",
                fields: new Dictionary<string, string>
                {
                    ["expiresOn"] = "2035-06-01",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["use-case-unimplemented"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>An exact paths entry holds a subjectless finding, and a glob or folder path holds nothing.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void ExactPathCoversASubjectlessFinding()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "behavior-unrecorded",
            "Handler 'LegacyHandler' has no record.",
            Path.Combine(root, "src", "Shop", "LegacyHandler.cs"),
            3,
            null);
        var today = new DateTime(2026, 10, 28);

        IReadOnlyList<IRecordFields> exact =
        [
            new FakeRecord(
                "waiver",
                "waiver/legacy-shop",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["expiresOn"] = "2026-11-10",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["behavior-unrecorded"],
                    ["paths"] = ["src/Shop/LegacyHandler.cs"],
                }),
        ];

        var exactPartition = Suppression.Partition(
            [finding], exact, root, today, _ => null);

        Assert.Empty(exactPartition.Findings);
        Assert.Single(exactPartition.Covered);

        IReadOnlyList<IRecordFields> glob =
        [
            new FakeRecord(
                "waiver",
                "waiver/legacy-shop",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["expiresOn"] = "2026-11-10",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["behavior-unrecorded"],
                    ["paths"] = ["src/**"],
                }),
        ];

        var globPartition = Suppression.Partition(
            [finding], glob, root, today, _ => null);

        Assert.Single(globPartition.Findings);
        Assert.Empty(globPartition.Covered);

        IReadOnlyList<IRecordFields> folder =
        [
            new FakeRecord(
                "waiver",
                "waiver/legacy-shop",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["expiresOn"] = "2026-11-10",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["behavior-unrecorded"],
                    ["paths"] = ["src/Shop/"],
                }),
        ];

        var folderPartition = Suppression.Partition(
            [finding], folder, root, today, _ => null);

        Assert.Single(folderPartition.Findings);
        Assert.Empty(folderPartition.Covered);
    }

    /// <summary>An exact paths entry naming another file keeps the finding reported.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void ExactPathMissesAnotherFile()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "behavior-unrecorded",
            "Handler 'LegacyHandler' has no record.",
            Path.Combine(root, "src", "Shop", "LegacyHandler.cs"),
            3,
            null);
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/legacy-docs",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["expiresOn"] = "2026-11-10",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["behavior-unrecorded"],
                    ["paths"] = ["src/Shop/OtherHandler.cs"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>A waiver holds only its one exact finding code, and a provision, page, or multi-code waiver holds nothing.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void WaiverCoversOnlyItsOneExactCode()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "use-case-unimplemented",
            "Use case 'use-case/lending.list-loans' has no handler.",
            Path.Combine(root, "docs", "list-loans.md"),
            3,
            "use-case/lending.list-loans");
        var today = new DateTime(2026, 10, 28);

        IReadOnlyList<IRecordFields> exact =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-waiver",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["expiresOn"] = "2026-11-10",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["use-case-unimplemented"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var exactPartition = Suppression.Partition(
            [finding], exact, root, today, _ => null);

        Assert.Empty(exactPartition.Findings);
        Assert.Single(exactPartition.Covered);

        IReadOnlyList<IRecordFields> provision =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-waiver",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["expiresOn"] = "2026-11-10",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var provisionPartition = Suppression.Partition(
            [finding],
            provision,
            root,
            today,
            _ => null,
            item => item == "litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark"
                ? ["use-case-unimplemented"]
                : Array.Empty<string>());

        Assert.Single(provisionPartition.Findings);
        Assert.Empty(provisionPartition.Covered);

        IReadOnlyList<IRecordFields> page =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-waiver",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["expiresOn"] = "2026-11-10",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["litespec/core/model"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var pagePartition = Suppression.Partition(
            [finding], page, root, today, _ => null);

        Assert.Single(pagePartition.Findings);
        Assert.Empty(pagePartition.Covered);

        IReadOnlyList<IRecordFields> several =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-waiver",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["expiresOn"] = "2026-11-10",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["use-case-unimplemented", "mark-missing"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var severalPartition = Suppression.Partition(
            [finding], several, root, today, _ => null);

        Assert.Single(severalPartition.Findings);
        Assert.Empty(severalPartition.Covered);
    }

    /// <summary>A waiver holds nothing when no provision lookup is given.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void WaiverCoversNothingWithoutALookup()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "use-case-unimplemented",
            "Use case 'use-case/lending.list-loans' has no handler.",
            Path.Combine(root, "docs", "list-loans.md"),
            3,
            "use-case/lending.list-loans");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-waiver",
                fields: new Dictionary<string, string>
                {
                    ["expiresOn"] = "2035-06-01",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>An expiry finding is never held, even on the waiver's own subject.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void ExpiryFindingIsNeverHeld()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "waiver-expired",
            "Waiver 'waiver/list-loans-unimplemented' stands past its end 2020-01-01.",
            Path.Combine(root, "docs", "governance", "waivers", "list-loans-unimplemented.md"),
            3,
            "waiver/list-loans-unimplemented");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-unimplemented",
                fields: new Dictionary<string, string>
                {
                    ["expiresOn"] = "2035-06-01",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["waiver-expired"],
                    ["appliesTo"] = ["waiver/list-loans-unimplemented"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>An waiver naming a use case also holds findings about its scenarios.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void UseCaseSubjectCoversItsScenario()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "proves-unreached",
            "Scenario 'scenario/list-loans.listing' is proved by no test.",
            Path.Combine(root, "docs", "list-loans.md"),
            3,
            "scenario/list-loans.listing");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-unproved",
                fields: new Dictionary<string, string>
                {
                    ["expiresOn"] = "2035-06-01",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["proves-unreached"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding],
            records,
            root,
            new DateTime(2026, 10, 28),
            home => home == "list-loans" ? "use-case/lending.list-loans" : null);

        Assert.Empty(partition.Findings);
        Assert.Single(partition.Covered);
    }

    /// <summary>The lasting ban names the sync and parity families, the whole unimplemented family, and no other code.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <param name="banned">Whether lasting waivers cannot hold the code.</param>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Theory]
    [InlineData("sync-suppressed", true)]
    [InlineData("sync-drift", true)]
    [InlineData("semantic-read-degraded", true)]
    [InlineData("hooks-not-activated", true)]
    [InlineData("analyzer-lowering-unrecorded", true)]
    [InlineData("use-case-unimplemented", true)]
    [InlineData("handler-unimplemented", true)]
    [InlineData("mark-missing", false)]
    [InlineData("proves-unreached", false)]
    [InlineData("", false)]
    public void LastingBanNamesTheBannedFamilies(string code, bool banned)
    {
        Assert.Equal(banned, Suppression.IsLastingBanned(code));
        Assert.False(Suppression.IsLastingBanned(null));
    }

    /// <summary>The banned-family caps are fourteen days and five targets.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void BannedFamilyCapsAreFourteenDaysAndFiveTargets()
    {
        Assert.Equal(14, Suppression.MaximumBannedFamilyGapDays);
        Assert.Equal(5, Suppression.MaximumBannedFamilyTargets);
    }

    /// <summary>A gap waiver on a banned family expiring fifteen days after its created date holds nothing.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void BannedFamilyGapBeyondFourteenDaysHoldsNothing()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "sync-suppressed",
            "File 'src/Old.cs' suppresses a generated output.",
            Path.Combine(root, "src", "Old.cs"),
            3,
            "use-case/lending.list-loans");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-sync",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["created"] = "2026-10-28",
                    ["expiresOn"] = "2026-11-12",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["sync-suppressed"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>A gap waiver on a banned family with six combined targets holds nothing.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void BannedFamilyGapWithMoreThanFiveTargetsHoldsNothing()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "sync-suppressed",
            "File 'src/Old.cs' suppresses a generated output.",
            Path.Combine(root, "src", "Old.cs"),
            3,
            "use-case/lending.list-loans");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-sync",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["created"] = "2026-10-28",
                    ["expiresOn"] = "2026-11-11",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["sync-suppressed"],
                    ["appliesTo"] = ["use-case/lending.list-loans", "use-case/lending.read-loans", "use-case/lending.make-loan", "use-case/lending.close-loan"],
                    ["paths"] = ["src/Old.cs", "src/Other.cs"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>A lasting waiver on a banned family holds nothing.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void LastingWaiverOnBannedFamilyHoldsNothing()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "sync-drift",
            "Generated file 'src/Old.cs' has drifted.",
            Path.Combine(root, "src", "Old.cs"),
            3,
            "use-case/lending.list-loans");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-sync",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "lasting",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["sync-drift"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>A waiver on a banned family naming a use case does not expand to the scenarios that use case holds.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void BannedFamilyWaiverDoesNotExpandToScenarios()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "use-case-unimplemented",
            "Scenario 'scenario/list-loans.listing' has no handler.",
            Path.Combine(root, "docs", "list-loans.md"),
            3,
            "scenario/list-loans.listing");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-unimplemented",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["created"] = "2026-10-28",
                    ["expiresOn"] = "2026-11-11",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["use-case-unimplemented"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding],
            records,
            root,
            new DateTime(2026, 10, 28),
            home => home == "list-loans" ? "use-case/lending.list-loans" : null);

        Assert.Single(partition.Findings);
        Assert.Empty(partition.Covered);
    }

    /// <summary>A gap waiver outside a banned family may run past fourteen days inside the thirty-day span.</summary>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void NonBannedGapBeyondFourteenDaysWithinThirtyCovers()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-suppression-test");
        var finding = new Finding(
            "mark-missing",
            "Handler 'ListLoansHandler' has no mark.",
            Path.Combine(root, "src", "ListLoansHandler.cs"),
            3,
            "use-case/lending.list-loans");
        IReadOnlyList<IRecordFields> records =
        [
            new FakeRecord(
                "waiver",
                "waiver/list-loans-mark",
                fields: new Dictionary<string, string>
                {
                    ["kind"] = "gap",
                    ["created"] = "2026-10-28",
                    ["expiresOn"] = "2026-11-20",
                },
                lists: new Dictionary<string, IReadOnlyList<string>>
                {
                    ["waives"] = ["mark-missing"],
                    ["appliesTo"] = ["use-case/lending.list-loans"],
                }),
        ];

        var partition = Suppression.Partition(
            [finding], records, root, new DateTime(2026, 10, 28), _ => null);

        Assert.Empty(partition.Findings);
        Assert.Single(partition.Covered);
    }
}
