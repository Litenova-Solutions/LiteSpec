using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Init;

/// <summary>
/// Proves the shipped EF Core starter carries the hardened platform kit: the typed
/// identifier JSON converter reads null in <c>Read</c> and the empty GUID in
/// <c>Create</c> as the default identifier and uses <c>From(Guid)</c> only when its
/// return type is assignable to the typed identifier, the strongly typed identifier
/// schema transformer and its published schema names inline identifiers as uuid
/// strings, the EF Core typed identifier value converters are empty-GUID safe, the
/// acceptance host carries the background pass gate that counts a pass woken by
/// opening the gate even when the gate closes again before the pass resumes, the
/// model bridge file is an additional file under a matching existence condition,
/// and the model cache stays gitignored beside the handover-ready generated code rule.
/// </summary>
public sealed class EfCorePlatformKitTemplateTests
{
    /// <summary>The EF Core typed identifier JSON converter reads a JSON null in Read and the empty GUID in Create as the default identifier.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the EF Core typed identifier JSON converter reads null in Read and the empty GUID in Create as the default identifier")]
    public void TypedIdJsonConverterReadsNullAndEmptyGuidAsDefault()
    {
        var text = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "TypedIdJsonConverterFactory.cs");

        var readStart = text.IndexOf("public override TId Read(", StringComparison.Ordinal);
        var writeStart = text.IndexOf("public override void Write(", StringComparison.Ordinal);
        Assert.True(readStart >= 0 && writeStart > readStart, text);
        var readSection = text[readStart..writeStart];
        Assert.Contains("if (reader.TokenType == JsonTokenType.Null)", readSection, StringComparison.Ordinal);
        Assert.Contains("return default;", readSection, StringComparison.Ordinal);
        Assert.True(
            readSection.IndexOf("JsonTokenType.Null", StringComparison.Ordinal)
            < readSection.IndexOf("return default;", StringComparison.Ordinal),
            readSection);

        var createStart = text.IndexOf("private static TId Create(Guid value)", StringComparison.Ordinal);
        var factoryStart = text.IndexOf("private static Func<Guid, TId> CreateFactory()", StringComparison.Ordinal);
        Assert.True(createStart >= 0 && factoryStart > createStart, text);
        var createSection = text[createStart..factoryStart];
        Assert.Contains("if (value == Guid.Empty)", createSection, StringComparison.Ordinal);
        Assert.Contains("return default;", createSection, StringComparison.Ordinal);
        Assert.Contains("return CreateId(value);", createSection, StringComparison.Ordinal);
        Assert.True(
            createSection.IndexOf("Guid.Empty", StringComparison.Ordinal)
            < createSection.IndexOf("return CreateId(value);", StringComparison.Ordinal),
            createSection);

        Assert.Contains("private static readonly Func<Guid, TId> CreateId = CreateFactory();", text, StringComparison.Ordinal);
        var factorySection = text[factoryStart..];
        Assert.Contains("if (from is not null && typeof(TId).IsAssignableFrom(from.ReturnType))", factorySection, StringComparison.Ordinal);
        Assert.Contains("BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance", factorySection, StringComparison.Ordinal);
        Assert.Contains("?? throw new InvalidOperationException(", factorySection, StringComparison.Ordinal);
        Assert.Contains("has no 'From(Guid)' factory and no constructor taking its GUID value", factorySection, StringComparison.Ordinal);
        Assert.DoesNotContain("holds the empty GUID", text, StringComparison.Ordinal);
        Assert.DoesNotContain("holds no identifier value", text, StringComparison.Ordinal);
    }

    /// <summary>The strongly typed identifier schema transformer inlines identifiers as uuid strings under their published schema names.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the strongly typed identifier schema transformer inlines identifiers as uuid strings")]
    public void StronglyTypedIdSchemaTransformerInlinesIdentifiers()
    {
        var transformer = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "StronglyTypedIdSchemaTransformer.cs");
        Assert.Contains("class StronglyTypedIdSchemaTransformer", transformer, StringComparison.Ordinal);
        Assert.Contains("PublishedSchemaNames", transformer, StringComparison.Ordinal);
        Assert.Contains("\"uuid\"", transformer, StringComparison.Ordinal);

        var names = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "PublishedSchemaNames.cs");
        Assert.Contains("class PublishedSchemaNames", names, StringComparison.Ordinal);
        Assert.Contains("TryGetStronglyTypedId", names, StringComparison.Ordinal);
        Assert.Contains("GetUnderlyingType", names, StringComparison.Ordinal);

        var registered = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "TypedIdSchemaTransformer.cs");
        Assert.Contains("StronglyTypedIdSchemaTransformer", registered, StringComparison.Ordinal);

        var composition = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Modules", "PlatformComposition.cs");
        Assert.Contains("AddSchemaTransformer<TypedIdSchemaTransformer>()", composition, StringComparison.Ordinal);
    }

    /// <summary>The EF Core typed identifier value converters read the empty GUID as the default identifier.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the EF Core typed identifier value converters read the empty GUID as the default identifier")]
    public void EfCoreTypedIdValueConvertersAreEmptyGuidSafe()
    {
        var required = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "TypedIdValueConverter.cs");
        Assert.Contains("ValueConverter<TId, Guid>", required, StringComparison.Ordinal);
        Assert.Contains("internal static TId FromDatabaseValue(Guid stored)", required, StringComparison.Ordinal);
        Assert.Contains("stored == Guid.Empty ? default : CreateId(stored)", required, StringComparison.Ordinal);
        Assert.Contains("if (from is not null && typeof(TId).IsAssignableFrom(from.ReturnType))", required, StringComparison.Ordinal);
        Assert.Contains("BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance", required, StringComparison.Ordinal);
        Assert.Contains("?? throw new InvalidOperationException(", required, StringComparison.Ordinal);
        Assert.Contains("has no 'From(Guid)' factory and no constructor taking its GUID value", required, StringComparison.Ordinal);

        var optional = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "TypedIdNullableValueConverter.cs");
        Assert.Contains("ValueConverter<TId?, Guid?>", optional, StringComparison.Ordinal);
        Assert.Contains("TypedIdValueConverter<TId>.FromDatabaseValue", optional, StringComparison.Ordinal);
        Assert.Contains(
            "stored.HasValue ? TypedIdValueConverter<TId>.FromDatabaseValue(stored.Value) : null",
            optional,
            StringComparison.Ordinal);
        Assert.Contains("id.HasValue ? id.Value.Value : null", optional, StringComparison.Ordinal);
    }

    /// <summary>The acceptance tests carry the background pass gate that suppresses paced recurring job passes and counts a pass woken by opening the gate.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the acceptance tests carry the background pass gate that suppresses passes and counts a pass woken by opening the gate")]
    public void BackgroundPassGateSuppressesPacedPasses()
    {
        var text = TemplateText(
            "apps", "api", "tests", "__NAMESPACE__.AcceptanceTests", "Support", "BackgroundPassGate.cs");

        Assert.Contains("class BackgroundPassGate", text, StringComparison.Ordinal);
        Assert.Contains("public bool TryEnter()", text, StringComparison.Ordinal);
        Assert.Contains("public async Task<bool> WaitAsync(CancellationToken cancellationToken = default)", text, StringComparison.Ordinal);
        Assert.Contains("IsOpen", text, StringComparison.Ordinal);
        Assert.Contains("public static BackgroundPassGate Suppressed() => new(isOpen: false);", text, StringComparison.Ordinal);
        Assert.Contains("_opened.TrySetResult();", text, StringComparison.Ordinal);
        Assert.Contains("_opened = NewSource(isOpen: false);", text, StringComparison.Ordinal);
        Assert.Contains("opened = _opened.Task;", text, StringComparison.Ordinal);

        var tryEnterStart = text.IndexOf("public bool TryEnter()", StringComparison.Ordinal);
        var waitStart = text.IndexOf("public async Task<bool> WaitAsync", StringComparison.Ordinal);
        Assert.True(tryEnterStart >= 0 && waitStart > tryEnterStart, text);
        var tryEnterSection = text[tryEnterStart..waitStart];
        Assert.Contains("if (!_isOpen)", tryEnterSection, StringComparison.Ordinal);
        Assert.Contains("return false;", tryEnterSection, StringComparison.Ordinal);
        Assert.Contains("_admittedPasses++;", tryEnterSection, StringComparison.Ordinal);
        Assert.True(
            tryEnterSection.IndexOf("if (!_isOpen)", StringComparison.Ordinal)
            < tryEnterSection.IndexOf("_admittedPasses++;", StringComparison.Ordinal),
            tryEnterSection);

        var awaitIndex = text.IndexOf("await opened.WaitAsync(cancellationToken).ConfigureAwait(false);", StringComparison.Ordinal);
        Assert.True(awaitIndex >= 0, text);
        var afterAwait = text[awaitIndex..];
        Assert.Contains("_admittedPasses++;", afterAwait, StringComparison.Ordinal);
        Assert.Contains("return true;", afterAwait, StringComparison.Ordinal);
        Assert.DoesNotContain("if (!_isOpen)", afterAwait, StringComparison.Ordinal);
    }

    /// <summary>The starter wires the model bridge file as an additional file when the file exists, with the same path in Include and in the existence condition.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the starter wires the model bridge file as an additional file with a matching existence condition")]
    public void ModelBridgeFileIsAnAdditionalFile()
    {
        var text = TemplateText("apps", "api", "Directory.Build.props");

        Assert.Contains(
            "<AdditionalFiles Include=\"$(MSBuildThisFileDirectory)../../.litespec/generated/litespec-model.json\" Condition=\"Exists('$(MSBuildThisFileDirectory)../../.litespec/generated/litespec-model.json')\" />",
            text,
            StringComparison.Ordinal);
        Assert.Contains(
            "Include=\"$(MSBuildThisFileDirectory)../../.litespec/generated/litespec-model.json\"",
            text,
            StringComparison.Ordinal);
        Assert.Contains(
            "Condition=\"Exists('$(MSBuildThisFileDirectory)../../.litespec/generated/litespec-model.json')\"",
            text,
            StringComparison.Ordinal);
    }

    /// <summary>The starter gitignores the model cache and states the handover-ready enterprise generated code rule.</summary>
    /// <proves>litespec/core/principles#generate-handover-ready-enterprise-source-code</proves>
    [Fact(DisplayName = "the starter gitignores the model cache and states the handover-ready generated code rule")]
    public void CacheIsGitignoredAndHandoverRuleIsPresent()
    {
        var gitignore = TemplateText(".gitignore");
        Assert.Contains(".litespec/.cache/", gitignore, StringComparison.Ordinal);

        var agents = TemplateText("AGENTS.md");
        Assert.Contains("handover-ready enterprise source code", agents, StringComparison.Ordinal);
        Assert.Contains(
            "litespec/core/principles#generate-handover-ready-enterprise-source-code",
            agents,
            StringComparison.Ordinal);
    }

    /// <summary>Every hardened kit file is present and holds content, so no new source file is empty.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "every hardened kit file is present and holds content")]
    public void KitFilesArePresentAndNotEmpty()
    {
        string[][] files =
        [
            ["apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "TypedIdJsonConverterFactory.cs"],
            ["apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "TypedIdValueConverter.cs"],
            ["apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "TypedIdNullableValueConverter.cs"],
            ["apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "PublishedSchemaNames.cs"],
            ["apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "StronglyTypedIdSchemaTransformer.cs"],
            ["apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "TypedIdSchemaTransformer.cs"],
            ["apps", "api", "tests", "__NAMESPACE__.AcceptanceTests", "Support", "BackgroundPassGate.cs"],
        ];

        foreach (var parts in files)
        {
            var path = TemplatePath(parts);
            Assert.True(File.Exists(path), path);
            Assert.True(new FileInfo(path).Length > 0, path);
        }
    }

    /// <summary>Reads one shipped EF Core starter file by its path parts under the template root.</summary>
    /// <param name="parts">The path parts under <c>templates/bootstrap/dotnet-svelte-efcore/</c>.</param>
    /// <returns>The file text.</returns>
    private static string TemplateText(params string[] parts)
    {
        var path = TemplatePath(parts);
        Assert.True(File.Exists(path), path);
        return File.ReadAllText(path);
    }

    /// <summary>Builds the full path of one shipped EF Core starter file from its path parts.</summary>
    /// <param name="parts">The path parts under <c>templates/bootstrap/dotnet-svelte-efcore/</c>.</param>
    /// <returns>The full path of the starter file.</returns>
    private static string TemplatePath(params string[] parts)
    {
        var segments = new List<string> { TestCli.Repository, "templates", "bootstrap", "dotnet-svelte-efcore" };
        segments.AddRange(parts);
        return Path.Combine(segments.ToArray());
    }
}
