using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the setting checks: keys, options classes, and section spelling.</summary>
public sealed class SettingsCheckTests
{
    /// <summary>Operator Setting Without Key Reports.</summary>
    /// <proves>litespec/core/use-cases#name-the-configuration-key-of-every-operator-setting</proves>
    [Fact]
    public void OperatorSettingWithoutKeyReports()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", null));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "setting-key-missing", "setting/lending.max-renewals");

        Assert.Equal(1, check.Status);
        Assert.Contains("[G]", line, StringComparison.Ordinal);
    }

    /// <summary>Operator Setting With Key Passes.</summary>
    /// <proves>litespec/core/use-cases#name-the-configuration-key-of-every-operator-setting</proves>
    [Fact]
    public void OperatorSettingWithKeyPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", "Lending:MaxRenewals"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[setting-key-missing]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Product Setting Without Key Passes.</summary>
    /// <proves>litespec/core/use-cases#name-the-configuration-key-of-every-operator-setting</proves>
    [Fact]
    public void ProductSettingWithoutKeyPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "product", null));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[setting-key-missing]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Keyed Setting Without Options Class Reports.</summary>
    /// <proves>litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element</proves>
    [Fact]
    public void KeyedSettingWithoutOptionsClassReports()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", "Lending:MaxRenewals"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "setting-unimplemented", "setting/lending.max-renewals");

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", line, StringComparison.Ordinal);
    }

    /// <summary>Keyed Setting With Marked Options Class Passes.</summary>
    /// <proves>litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element</proves>
    [Fact]
    public void KeyedSettingWithMarkedOptionsClassPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", "Lending:MaxRenewals"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/LendingOptions.cs", SettingsCheckSupport.OptionsClass(
            "setting/lending.max-renewals", "Lending", "MaxRenewals"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[setting-unimplemented]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[setting-key-drift]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Options Class With Wrong Section Reports.</summary>
    /// <proves>litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element</proves>
    [Fact]
    public void OptionsClassWithWrongSectionReports()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", "Lending:MaxRenewals"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/LendingOptions.cs", SettingsCheckSupport.OptionsClass(
            "setting/lending.max-renewals", "Loans", "MaxRenewals"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "setting-key-drift", "LendingOptions.cs");

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", line, StringComparison.Ordinal);
    }

    /// <summary>Options Class With Missing Property Reports.</summary>
    /// <proves>litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element</proves>
    [Fact]
    public void OptionsClassWithMissingPropertyReports()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", "Lending:MaxRenewals"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/LendingOptions.cs", SettingsCheckSupport.OptionsClass(
            "setting/lending.max-renewals", "Lending", "MaxLoans"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "setting-key-drift", "setting/lending.max-renewals");

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", line, StringComparison.Ordinal);
    }

    /// <summary>Options Class Spelling Key Passes.</summary>
    /// <proves>litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element</proves>
    [Fact]
    public void OptionsClassSpellingKeyPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", "Lending:MaxRenewals"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/LendingOptions.cs", SettingsCheckSupport.OptionsClass(
            "setting/lending.max-renewals", "Lending", "MaxRenewals"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[setting-key-drift]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Nested Section Spelling Key Passes.</summary>
    /// <proves>litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element</proves>
    [Fact]
    public void NestedSectionSpellingKeyPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", "Lending:Loans:MaxRenewals"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/LendingOptions.cs", SettingsCheckSupport.OptionsClass(
            "setting/lending.max-renewals", "Lending:Loans", "MaxRenewals"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[setting-key-drift]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[setting-unimplemented]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Methodless Options Class With Setting Mark Is Accepted.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void MethodlessOptionsClassWithSettingMarkIsAccepted()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/settings/max-renewals/max-renewals.yaml", SettingsCheckSupport.SettingJson(
            "setting/lending.max-renewals", "Max renewals", "operator", "Lending:MaxRenewals"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/LendingOptions.cs", SettingsCheckSupport.OptionsClass(
            "setting/lending.max-renewals", "Lending", "MaxRenewals"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[setting-unimplemented]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[setting-key-drift]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(check.Output.Split('\n'), line =>
            line.Contains("[mark-unknown]", StringComparison.Ordinal)
            && line.Contains("LendingOptions", StringComparison.Ordinal));
    }

    /// <summary>Methodless Class With Use Case Mark Reports.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void MethodlessClassWithUseCaseMarkReports()
    {
        using var temp = ModelFixture.Prepare("small");
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/BorrowCopyHelper.cs", SettingsCheckSupport.MethodlessHelper(
            "use-case/lending.borrow-copy", "BorrowCopyHelper"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "mark-unknown", "BorrowCopyHelper");

        Assert.Equal(1, check.Status);
        Assert.Contains("takes no mark", line, StringComparison.Ordinal);
    }

}
