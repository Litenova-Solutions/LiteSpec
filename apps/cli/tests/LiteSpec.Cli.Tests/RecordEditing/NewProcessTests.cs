using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.RecordEditing;

/// <summary>Proves <c>litespec new --help</c> names the read-model and process homes and <c>litespec new process</c> scaffolds a process record.</summary>
public sealed class NewProcessTests
{
    /// <summary>New help says read-model under read-models and process under processes, with no view home.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Fact(DisplayName = "new help names the read-model and process homes")]
    public void HelpNamesReadModelAndProcessHomes()
    {
        var result = TestCli.Run("record", "new", "--help");

        Assert.Equal(0, result.Status);
        Assert.Contains("a read-model under modules/<module>/read-models/", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("a process under modules/<module>/processes/", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("a view under modules/<module>/views/", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("modules/<module>/views/", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>New process writes the process record under the module processes folder with its identifier and title from the process template.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Fact(DisplayName = "new process writes a process record at its home")]
    public void NewProcessWritesRecordAtProcessesHome()
    {
        using var consumer = Consumer();

        var result = TestCli.Run("record", "new", "process", "spending.account-closure", "--root", consumer.Path);

        Assert.Equal(0, result.Status);

        var record = Path.Combine(consumer.Path, ".litespec", "behavior/modules/spending/processes/account-closure/account-closure.yaml");
        Assert.True(File.Exists(record), $"Expected the process record at '{record}': {result.Output}");

        var text = File.ReadAllText(record);
        Assert.StartsWith("# Scaffolded by litespec new from templates/consumer/process.yaml;", text, StringComparison.Ordinal);
        Assert.Contains("id: process/spending.account-closure", text, StringComparison.Ordinal);
        Assert.Contains("title: Account Closure", text, StringComparison.Ordinal);
    }

    /// <summary>A consumer holding an empty project file.</summary>
    /// <returns>The temporary consumer folder holding the project file.</returns>
    static TempFolder Consumer()
    {
        var consumer = TestCli.Temp("new-process");
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"), "{}");
        return consumer;
    }
}
