using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Init;

/// <summary>
/// Proves the shipped Marten starter carries the hardened platform kit: the typed
/// identifier JSON converter reads null and the empty GUID as the default
/// identifier, the strongly typed identifier schema transformer and its published
/// schema names inline identifiers as uuid strings, the single value converter is
/// empty-GUID safe for Marten documents and outbox envelopes, the acceptance host
/// carries the background pass gate, the model bridge file is an additional file,
/// and the model cache stays gitignored beside the handover-ready generated code rule.
/// </summary>
public sealed class MartenPlatformKitTemplateTests
{
    /// <summary>The Marten typed identifier JSON converter reads a JSON null and the empty GUID as the default identifier.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the Marten typed identifier JSON converter reads null and the empty GUID as the default identifier")]
    public void TypedIdJsonConverterReadsNullAndEmptyGuidAsDefault()
    {
        var text = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "TypedIdJsonConverterFactory.cs");

        var read = ExtractSection(
            text,
            "public override TId Read(ref Utf8JsonReader reader",
            "public override void Write(Utf8JsonWriter writer");
        Assert.Contains("if (reader.TokenType == JsonTokenType.Null)", read, StringComparison.Ordinal);
        Assert.True(
            read.Contains("if (reader.TokenType == JsonTokenType.Null)", StringComparison.Ordinal)
                && read.IndexOf("return default;", StringComparison.Ordinal)
                    > read.IndexOf("if (reader.TokenType == JsonTokenType.Null)", StringComparison.Ordinal),
            "Read returns the default identifier for a JSON null.");

        var create = ExtractSection(
            text,
            "private static TId Create(Guid value)",
            "private static Func<Guid, TId> CreateFactory()");
        Assert.Contains("if (value == Guid.Empty)", create, StringComparison.Ordinal);
        Assert.True(
            create.Contains("if (value == Guid.Empty)", StringComparison.Ordinal)
                && create.IndexOf("return default;", StringComparison.Ordinal)
                    > create.IndexOf("if (value == Guid.Empty)", StringComparison.Ordinal)
                && create.IndexOf("return CreateId(value);", StringComparison.Ordinal)
                    > create.IndexOf("return default;", StringComparison.Ordinal),
            "Create returns the default identifier for the empty GUID before building an identifier.");
        Assert.DoesNotContain("JsonException", create, StringComparison.Ordinal);
        Assert.DoesNotContain("throw", create, StringComparison.Ordinal);
        Assert.DoesNotContain("holds the empty GUID", text, StringComparison.Ordinal);
    }

    /// <summary>The strongly typed identifier schema transformer inlines identifiers as uuid strings under their published schema names.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the strongly typed identifier schema transformer inlines identifiers as uuid strings")]
    public void StronglyTypedIdSchemaTransformerInlinesIdentifiers()
    {
        var transformer = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "StronglyTypedIdSchemaTransformer.cs");
        Assert.Contains(
            "private const string IdExtensionName = \"x-litespec-id\";",
            transformer,
            StringComparison.Ordinal);

        var transform = ExtractSectionToEnd(
            transformer,
            "public Task TransformAsync(OpenApiSchema schema");
        Assert.Contains(
            "if (!PublishedSchemaNames.TryGetStronglyTypedId(context.JsonTypeInfo?.Type, out var idType) || idType is null)",
            transform,
            StringComparison.Ordinal);
        Assert.Contains("schema.Type = JsonSchemaType.String;", transform, StringComparison.Ordinal);
        Assert.Contains("schema.Format = \"uuid\";", transform, StringComparison.Ordinal);
        Assert.Contains("schema.Extensions[IdExtensionName]", transform, StringComparison.Ordinal);
        Assert.Contains("PublishedSchemaNames.SchemaNameFor(idType)", transform, StringComparison.Ordinal);
        Assert.True(
            transform.Contains("TryGetStronglyTypedId(context.JsonTypeInfo?.Type", StringComparison.Ordinal)
                && transform.IndexOf("return Task.CompletedTask;", StringComparison.Ordinal)
                    > transform.IndexOf("TryGetStronglyTypedId(context.JsonTypeInfo?.Type", StringComparison.Ordinal)
                && transform.IndexOf("schema.Type = JsonSchemaType.String;", StringComparison.Ordinal)
                    > transform.IndexOf("return Task.CompletedTask;", StringComparison.Ordinal)
                && transform.IndexOf("schema.Format = \"uuid\";", StringComparison.Ordinal)
                    > transform.IndexOf("schema.Type = JsonSchemaType.String;", StringComparison.Ordinal),
            "TransformAsync returns early for a type that is not a strongly typed identifier, then sets the uuid string shape.");

        var names = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "PublishedSchemaNames.cs");
        Assert.Contains("class PublishedSchemaNames", names, StringComparison.Ordinal);

        var tryGet = ExtractSection(
            names,
            "public static bool TryGetStronglyTypedId(Type? type, out Type? idType)",
            "public static string SchemaNameFor(Type type)");
        Assert.Contains("typeof(ITypedId).IsAssignableFrom(underlying)", tryGet, StringComparison.Ordinal);
        Assert.Contains("idType = underlying;", tryGet, StringComparison.Ordinal);
        Assert.Contains("idType = null;", tryGet, StringComparison.Ordinal);
        Assert.Contains("return false;", tryGet, StringComparison.Ordinal);
        Assert.True(
            tryGet.Contains("typeof(ITypedId).IsAssignableFrom(underlying)", StringComparison.Ordinal)
                && tryGet.IndexOf("idType = underlying;", StringComparison.Ordinal)
                    > tryGet.IndexOf("typeof(ITypedId).IsAssignableFrom(underlying)", StringComparison.Ordinal)
                && tryGet.IndexOf("idType = null;", StringComparison.Ordinal)
                    > tryGet.IndexOf("idType = underlying;", StringComparison.Ordinal),
            "TryGetStronglyTypedId accepts only a type assignable to ITypedId.");

        var schemaNameFor = ExtractSection(
            names,
            "public static string SchemaNameFor(Type type)",
            "public static bool IsPublishedSchemaName");
        Assert.Contains(
            "return (Nullable.GetUnderlyingType(type) ?? type).Name;",
            schemaNameFor,
            StringComparison.Ordinal);

        var isPublished = ExtractSectionToEnd(
            names,
            "public static bool IsPublishedSchemaName(string? schemaName, Type type)");
        Assert.Contains(
            "return string.Equals(schemaName, SchemaNameFor(type), StringComparison.Ordinal);",
            isPublished,
            StringComparison.Ordinal);

        var registered = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Http", "OpenApi", "TypedIdSchemaTransformer.cs");
        Assert.Contains("StronglyTypedIdSchemaTransformer", registered, StringComparison.Ordinal);

        var composition = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Modules", "PlatformComposition.cs");
        Assert.Contains("AddSchemaTransformer<TypedIdSchemaTransformer>()", composition, StringComparison.Ordinal);
    }

    /// <summary>The single value converter reads the empty GUID as the default identifier for Marten documents and outbox envelopes.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the single value converter reads the empty GUID as the default identifier")]
    public void SingleValueConverterIsEmptyGuidSafe()
    {
        var text = TemplateText(
            "apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "SingleValueConverter.cs");

        Assert.Contains("class SingleValueConverter<TId, TDbValue>", text, StringComparison.Ordinal);
        Assert.Contains("SingleValueConverter<TId, Guid>", text, StringComparison.Ordinal);

        var convertFromDatabase = ExtractSection(
            text,
            "public TId ConvertFromDatabase(TDbValue value)",
            "internal static TId FromDatabaseValue(Guid stored)");
        Assert.Contains("typeof(TDbValue) == typeof(Guid)", convertFromDatabase, StringComparison.Ordinal);
        Assert.Contains(
            "EqualityComparer<TDbValue>.Default.Equals(value, default)",
            convertFromDatabase,
            StringComparison.Ordinal);
        Assert.Contains("return default;", convertFromDatabase, StringComparison.Ordinal);
        Assert.Contains("return _fromDatabase(value);", convertFromDatabase, StringComparison.Ordinal);
        Assert.True(
            convertFromDatabase.Contains("EqualityComparer<TDbValue>.Default.Equals(value, default)", StringComparison.Ordinal)
                && convertFromDatabase.IndexOf("return default;", StringComparison.Ordinal)
                    > convertFromDatabase.IndexOf("EqualityComparer<TDbValue>.Default.Equals(value, default)", StringComparison.Ordinal)
                && convertFromDatabase.IndexOf("return _fromDatabase(value);", StringComparison.Ordinal)
                    > convertFromDatabase.IndexOf("return default;", StringComparison.Ordinal),
            "ConvertFromDatabase returns the default identifier for the empty GUID before converting the stored value.");

        var fromDatabaseValue = ExtractSection(
            text,
            "internal static TId FromDatabaseValue(Guid stored)",
            "private static Func<Guid, TId> CreateFactory()");
        Assert.Contains(
            "stored == Guid.Empty ? default : CreateId(stored);",
            fromDatabaseValue,
            StringComparison.Ordinal);
    }

    /// <summary>The acceptance tests carry the background pass gate that suppresses paced recurring job passes.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the acceptance tests carry the background pass gate")]
    public void BackgroundPassGateSuppressesPacedPasses()
    {
        var text = TemplateText(
            "apps", "api", "tests", "__NAMESPACE__.AcceptanceTests", "Support", "BackgroundPassGate.cs");

        Assert.Contains("class BackgroundPassGate", text, StringComparison.Ordinal);

        var constructor = ExtractSection(
            text,
            "public BackgroundPassGate(bool isOpen = true)",
            "public static BackgroundPassGate Suppressed()");
        Assert.Contains("_isOpen = isOpen;", constructor, StringComparison.Ordinal);
        Assert.Contains("_opened = NewSource(isOpen);", constructor, StringComparison.Ordinal);

        var suppressed = ExtractSection(
            text,
            "public static BackgroundPassGate Suppressed()",
            "public bool IsOpen");
        Assert.Contains("new(isOpen: false)", suppressed, StringComparison.Ordinal);

        var isOpen = ExtractSection(
            text,
            "public bool IsOpen",
            "public int AdmittedPasses");
        Assert.Contains("lock (_sync)", isOpen, StringComparison.Ordinal);
        Assert.Contains("return _isOpen;", isOpen, StringComparison.Ordinal);

        var admittedPasses = ExtractSection(
            text,
            "public int AdmittedPasses",
            "public void Open()");
        Assert.Contains("lock (_sync)", admittedPasses, StringComparison.Ordinal);
        Assert.Contains("return _admittedPasses;", admittedPasses, StringComparison.Ordinal);

        var tryEnter = ExtractSection(
            text,
            "public bool TryEnter()",
            "public async Task<bool> WaitAsync");
        Assert.Contains("lock (_sync)", tryEnter, StringComparison.Ordinal);
        Assert.Contains("if (!_isOpen)", tryEnter, StringComparison.Ordinal);
        Assert.Contains("return false;", tryEnter, StringComparison.Ordinal);
        Assert.Contains("_admittedPasses++;", tryEnter, StringComparison.Ordinal);
        Assert.Contains("return true;", tryEnter, StringComparison.Ordinal);
        Assert.True(
            tryEnter.Contains("if (!_isOpen)", StringComparison.Ordinal)
                && tryEnter.IndexOf("return false;", StringComparison.Ordinal)
                    > tryEnter.IndexOf("if (!_isOpen)", StringComparison.Ordinal)
                && tryEnter.IndexOf("_admittedPasses++;", StringComparison.Ordinal)
                    > tryEnter.IndexOf("return false;", StringComparison.Ordinal)
                && tryEnter.IndexOf("return true;", StringComparison.Ordinal)
                    > tryEnter.IndexOf("_admittedPasses++;", StringComparison.Ordinal),
            "TryEnter returns false while the gate is closed and counts the pass while the gate is open.");

        var open = ExtractSection(
            text,
            "public void Open()",
            "public void Close()");
        Assert.Contains("_opened.TrySetResult();", open, StringComparison.Ordinal);
        Assert.True(
            open.Contains("_isOpen = true;", StringComparison.Ordinal)
                && open.IndexOf("_opened.TrySetResult();", StringComparison.Ordinal)
                    > open.IndexOf("_isOpen = true;", StringComparison.Ordinal),
            "Open marks the gate open and releases the passes waiting at the gate.");

        var wait = ExtractSection(
            text,
            "public async Task<bool> WaitAsync",
            "private static TaskCompletionSource NewSource");
        Assert.Contains(
            "await opened.WaitAsync(cancellationToken).ConfigureAwait(false);",
            wait,
            StringComparison.Ordinal);
        Assert.Contains("catch (OperationCanceledException)", wait, StringComparison.Ordinal);

        var afterAwait = wait[wait.IndexOf("await opened.WaitAsync", StringComparison.Ordinal)..];
        Assert.DoesNotContain("if (!_isOpen)", afterAwait, StringComparison.Ordinal);
        Assert.Contains("lock (_sync)", afterAwait, StringComparison.Ordinal);
        Assert.Contains("_admittedPasses++;", afterAwait, StringComparison.Ordinal);
        Assert.Contains("return true;", afterAwait, StringComparison.Ordinal);
        Assert.True(
            afterAwait.Contains("catch (OperationCanceledException)", StringComparison.Ordinal)
                && afterAwait.IndexOf("_admittedPasses++;", StringComparison.Ordinal)
                    > afterAwait.IndexOf("catch (OperationCanceledException)", StringComparison.Ordinal),
            "WaitAsync counts a pass woken by Open even when Close runs before the pass resumes.");
    }

    /// <summary>The starter wires the model bridge file as an additional file when the file exists.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "the starter wires the model bridge file as an additional file")]
    public void ModelBridgeFileIsAnAdditionalFile()
    {
        var text = TemplateText("apps", "api", "Directory.Build.props");

        const string includeMarker = "<AdditionalFiles Include=\"";
        var includeStart = text.IndexOf(includeMarker, StringComparison.Ordinal);
        Assert.True(includeStart >= 0, "Directory.Build.props declares an AdditionalFiles item.");
        includeStart += includeMarker.Length;
        var includeEnd = text.IndexOf('"', includeStart);
        Assert.True(includeEnd > includeStart, "The AdditionalFiles Include value is terminated.");
        var includePath = text[includeStart..includeEnd];

        const string existsMarker = "Condition=\"Exists('";
        var existsStart = text.IndexOf(existsMarker, StringComparison.Ordinal);
        Assert.True(existsStart >= 0, "The AdditionalFiles item is conditioned on Exists.");
        existsStart += existsMarker.Length;
        var existsEnd = text.IndexOf('\'', existsStart);
        Assert.True(existsEnd > existsStart, "The Exists value is terminated.");
        var existsPath = text[existsStart..existsEnd];

        Assert.Equal(
            "$(MSBuildThisFileDirectory)../../.litespec/generated/litespec-model.json",
            includePath);
        Assert.Equal(includePath, existsPath);
        Assert.Contains("')\" />", text[existsEnd..], StringComparison.Ordinal);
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
            ["apps", "api", "src", "__NAMESPACE__.Platform", "Persistence", "SingleValueConverter.cs"],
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

    /// <summary>Extracts the section of a template file between two markers.</summary>
    /// <param name="text">The template file text.</param>
    /// <param name="startMarker">The marker where the section starts.</param>
    /// <param name="endMarker">The marker where the section ends.</param>
    /// <returns>The section text, from the start marker to the end marker.</returns>
    private static string ExtractSection(string text, string startMarker, string endMarker)
    {
        var start = text.IndexOf(startMarker, StringComparison.Ordinal);
        Assert.True(start >= 0, $"The template file contains the section start marker '{startMarker}'.");
        var end = text.IndexOf(endMarker, start, StringComparison.Ordinal);
        Assert.True(end > start, $"The template file contains the section end marker '{endMarker}' after its start marker.");
        return text[start..end];
    }

    /// <summary>Extracts the section of a template file from a marker to the end of the file.</summary>
    /// <param name="text">The template file text.</param>
    /// <param name="startMarker">The marker where the section starts.</param>
    /// <returns>The section text, from the start marker to the end of the file.</returns>
    private static string ExtractSectionToEnd(string text, string startMarker)
    {
        var start = text.IndexOf(startMarker, StringComparison.Ordinal);
        Assert.True(start >= 0, $"The template file contains the section start marker '{startMarker}'.");
        return text[start..];
    }

    /// <summary>Reads one shipped Marten starter file by its path parts under the template root.</summary>
    /// <param name="parts">The path parts under <c>templates/bootstrap/dotnet-svelte/</c>.</param>
    /// <returns>The file text.</returns>
    private static string TemplateText(params string[] parts)
    {
        var path = TemplatePath(parts);
        Assert.True(File.Exists(path), path);
        return File.ReadAllText(path);
    }

    /// <summary>Builds the full path of one shipped Marten starter file from its path parts.</summary>
    /// <param name="parts">The path parts under <c>templates/bootstrap/dotnet-svelte/</c>.</param>
    /// <returns>The full path of the starter file.</returns>
    private static string TemplatePath(params string[] parts)
    {
        var segments = new List<string> { TestCli.Repository, "templates", "bootstrap", "dotnet-svelte" };
        segments.AddRange(parts);
        return Path.Combine(segments.ToArray());
    }
}
