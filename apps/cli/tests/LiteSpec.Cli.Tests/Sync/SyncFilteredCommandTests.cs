using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync --module</c> and <c>--kind</c> write and delete only inside the filtered scope.</summary>
public sealed class SyncFilteredCommandTests
{
    /// <summary>Sync with <c>--module</c> writes only the named module's files, deletes only its stale generated files, and leaves another module's orphan generated file standing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncModuleFilterWritesOnlyNamedModuleAndKeepsOtherModuleOrphan()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: permissions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var refusals = Path.Combine(moduleFolder, "Application", "Refusals", "LendingRefusalCodes.generated.cs");
        var permissions = Path.Combine(moduleFolder, "Application", "Security", "LendingPermissions.generated.cs");

        if (File.Exists(refusals))
        {
            File.Delete(refusals);
        }

        if (File.Exists(permissions))
        {
            File.Delete(permissions);
        }

        var staleInScope = Path.Combine(moduleFolder, "Application", "Refusals", "StaleThing.generated.cs");
        File.WriteAllText(staleInScope, "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n// stale generated file\n");

        var otherModuleOrphan = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Billing", "Application", "Refusals", "BillingRefusalCodes.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(otherModuleOrphan)!);
        File.WriteAllText(otherModuleOrphan, "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n// stale generated file\n");

        var result = TestCli.Run("sync", "--root", temp.Path, "--module", "lending");

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(refusals), "named module refusal codes file");
        Assert.True(File.Exists(permissions), "named module permissions file");
        Assert.False(File.Exists(staleInScope), "stale generated file inside the filtered module is deleted");
        Assert.True(File.Exists(otherModuleOrphan), "orphan generated file of another module stays standing");
        Assert.Contains("Application/Refusals/LendingRefusalCodes.generated.cs", result.Stdout);
        Assert.DoesNotContain("Billing", result.Stdout);
    }

    /// <summary>Sync with <c>--kind</c> writes only the named kind's files and does not recreate another kind's missing file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncKindFilterWritesOnlyNamedKind()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: permissions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var refusals = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Refusals", "LendingRefusalCodes.generated.cs");
        var permissions = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Security", "LendingPermissions.generated.cs");

        if (File.Exists(refusals))
        {
            File.Delete(refusals);
        }

        if (File.Exists(permissions))
        {
            File.Delete(permissions);
        }

        var result = TestCli.Run("sync", "--root", temp.Path, "--kind", "permissions");

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(permissions), "named kind permissions file");
        Assert.False(File.Exists(refusals), "refusal codes file stays missing under a permissions-only sync");
        Assert.Contains("Application/Security/LendingPermissions.generated.cs", result.Stdout);
        Assert.DoesNotContain("LendingRefusalCodes.generated.cs", result.Stdout);
    }

    /// <summary>Sync with both filters writes only the named module's named kind, and sync with an empty <c>--module</c> value is a usage error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncModuleAndKindFiltersCombineAndEmptyModuleValueIsUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: permissions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var refusals = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Refusals", "LendingRefusalCodes.generated.cs");
        var permissions = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Security", "LendingPermissions.generated.cs");

        if (File.Exists(refusals))
        {
            File.Delete(refusals);
        }

        if (File.Exists(permissions))
        {
            File.Delete(permissions);
        }

        var result = TestCli.Run("sync", "--root", temp.Path, "--module", "lending", "--kind", "refusal-codes");

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(refusals), "refusal codes file inside both filters");
        Assert.False(File.Exists(permissions), "permissions file stays missing outside the kind filter");

        var empty = TestCli.Run("sync", "--root", temp.Path, "--module", "");
        Assert.Equal(2, empty.Status);
    }
}
