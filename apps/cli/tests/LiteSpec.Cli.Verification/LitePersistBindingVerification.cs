using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Verification;

/// <summary>Verifies first-class PostgreSQL + LitePersist closed persistence resolution.</summary>
public sealed class LitePersistBindingVerification
{
    /// <summary>Verifies that postgresql with litepersist resolves cleanly as a closed binding.</summary>
    [Test]
    public static void PersistenceResolutionAcceptsPostgreSqlWithLitePersist()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"litespec-lp-{Guid.NewGuid():N}");
        var specDir = Path.Combine(tempRoot, ".litespec");
        Directory.CreateDirectory(specDir);

        try
        {
            File.WriteAllText(
                Path.Combine(specDir, "project.yaml"),
                """
                schemaVersion: 2
                project:
                  name: Sample
                size: large
                shape: server
                stacks:
                - dotnet
                stackConfig:
                  dotnet:
                    persistence:
                      provider: postgresql
                      orm: litepersist
                """);

            var config = ConsumerConfig.Load(tempRoot);
            var resolved = PersistenceResolution.Resolve(config);

            Expect.That(resolved.IsPostgreSql).IsTrue();
            Expect.That(resolved.IsLitePersist).IsTrue();
            Expect.That(resolved.Dialect).IsEqualTo("litepersist");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}
