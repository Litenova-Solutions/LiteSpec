using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Serialization;
using LiteSpec.Cli.Sync;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves payload-bearing aggregate states carry stable JSON property names, so stored documents read the same under any serializer naming policy.</summary>
public sealed class AggregateStatesJsonbTests
{
    /// <summary>Every payload field of a state case renders its stable JSON property name and inclusion hook, with the serialization using beside them.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PayloadStateFieldsCarryStableJsonPropertyNames()
    {
        var text = AggregateStatesRenderer.RenderDotnet(
            "loan",
            [
                new AggregateStatesRenderer.State("Active", "The loan is open."),
                new AggregateStatesRenderer.State(
                    "Overdue",
                    "The loan passed its due date.",
                    Fields:
                    [
                        new DomainEventsRenderer.DomainEventField("overdueSince", "DateTimeOffset"),
                        new DomainEventsRenderer.DomainEventField("reason", "string"),
                        new DomainEventsRenderer.DomainEventField("daysOverdue", "int"),
                    ]),
            ],
            "Library.Lending.Domain.Loans.States");

        Assert.Contains("using System.Text.Json.Serialization;", text);
        Assert.Contains("    [property: JsonPropertyName(\"overdueSince\")]", text);
        Assert.Contains("    [property: JsonPropertyName(\"reason\")]", text);
        Assert.Contains("    [property: JsonPropertyName(\"daysOverdue\")]", text);
        Assert.Equal(3, Occurrences(text, "    [property: JsonInclude]"));
        Assert.Contains("    DateTimeOffset OverdueSince,", text);
        Assert.Contains("    string Reason,", text);
        Assert.Contains("    int DaysOverdue) : LoanState", text);

        CompileStates(text);
    }

    /// <summary>A payload state round-trips through JSON written under one naming policy and read under another, and every field reads back by its stable member name.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PayloadStateJsonRoundTripsUnderAnyNamingPolicy()
    {
        var text = AggregateStatesRenderer.RenderDotnet(
            "loan",
            [
                new AggregateStatesRenderer.State("Active", "The loan is open."),
                new AggregateStatesRenderer.State(
                    "Overdue",
                    "The loan passed its due date.",
                    Fields:
                    [
                        new DomainEventsRenderer.DomainEventField("overdueSince", "DateTimeOffset"),
                        new DomainEventsRenderer.DomainEventField("reason", "string"),
                        new DomainEventsRenderer.DomainEventField("daysOverdue", "int"),
                    ]),
            ],
            "Library.Lending.Domain.Loans.States");

        var assembly = CompileStates(text);
        var stateType = assembly.GetType("Library.Lending.Domain.Loans.States.LoanOverdueState")!;
        var expected = CreateInstance(
            stateType,
            new DateTimeOffset(2026, 1, 4, 9, 30, 0, TimeSpan.Zero),
            "The borrower has not responded.",
            12);

        var overdueSince = stateType.GetProperty("OverdueSince")!;
        Assert.Equal("overdueSince", overdueSince.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name);
        Assert.NotNull(overdueSince.GetCustomAttribute<JsonIncludeAttribute>());

        var defaultOptions = new JsonSerializerOptions();
        var webOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var writtenDefault = JsonSerializer.Serialize(expected, stateType, defaultOptions);
        var writtenWeb = JsonSerializer.Serialize(expected, stateType, webOptions);

        foreach (var written in new[] { writtenDefault, writtenWeb })
        {
            using var document = JsonDocument.Parse(written);
            Assert.Equal(
                new DateTimeOffset(2026, 1, 4, 9, 30, 0, TimeSpan.Zero),
                document.RootElement.GetProperty("overdueSince").GetDateTimeOffset());
            Assert.Equal("The borrower has not responded.", document.RootElement.GetProperty("reason").GetString());
            Assert.Equal(12, document.RootElement.GetProperty("daysOverdue").GetInt32());
            Assert.False(document.RootElement.TryGetProperty("OverdueSince", out _));
        }

        Assert.Equal(expected, JsonSerializer.Deserialize(writtenDefault, stateType, webOptions));
        Assert.Equal(expected, JsonSerializer.Deserialize(writtenWeb, stateType, defaultOptions));
        Assert.Equal(expected, JsonSerializer.Deserialize(writtenDefault, stateType, defaultOptions));
        Assert.Equal(expected, JsonSerializer.Deserialize(writtenWeb, stateType, webOptions));
    }

    /// <summary>States without payload fields render no JSON serialization hooks and no serialization using, so their output stays unchanged.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NonPayloadStatesCarryNoJsonSerializationHooks()
    {
        var text = AggregateStatesRenderer.RenderDotnet(
            "loan",
            [new AggregateStatesRenderer.State("Active", "The loan is open.")],
            "Library.Lending.Domain.Loans.States");

        Assert.DoesNotContain("JsonPropertyName", text);
        Assert.DoesNotContain("JsonInclude", text);
        Assert.DoesNotContain("System.Text.Json.Serialization", text);

        CompileStates(text);
    }

    /// <summary>A payload state carrying an object field pins the field's stable JSON name, renders the nested payload as a standalone top-level sealed class in its own file, and round-trips the nested value with it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PayloadStateWithNestedFieldRoundTrips()
    {
        var states = new List<AggregateStatesRenderer.State>
        {
            new("Active", "The loan is open."),
            new(
                "Held",
                "The loan is held for review.",
                Fields:
                [
                    new DomainEventsRenderer.DomainEventField(
                        "hold",
                        "LoanHeldState.HoldDetails",
                        NestedFields:
                        [
                            new DomainEventsRenderer.DomainEventField("expiresAt", "DateTimeOffset"),
                            new DomainEventsRenderer.DomainEventField("note", "string"),
                        ],
                        NestedTypeName: "HoldDetails"),
                ]),
        };

        var files = AggregateStatesRenderer.RenderFiles("loan", states, "Library.Lending.Domain.Loans.States");

        Assert.Equal(4, files.Count);
        var caseFile = Assert.Single(files, file => string.Equals(file.TypeName, "LoanHeldState", StringComparison.Ordinal));
        var nestedFile = Assert.Single(files, file => string.Equals(file.TypeName, "LoanHeldStateHoldDetails", StringComparison.Ordinal));
        Assert.Equal("LoanHeldStateHoldDetails.generated.cs", nestedFile.FileName);
        Assert.Contains("namespace Library.Lending.Domain.Loans.States;", nestedFile.Content);
        Assert.Contains("internal sealed class LoanHeldStateHoldDetails", nestedFile.Content);
        Assert.DoesNotContain("internal sealed record LoanHeldStateHoldDetails", nestedFile.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("[property:", nestedFile.Content, StringComparison.Ordinal);
        Assert.Contains("[JsonPropertyName(\"expiresAt\")]", nestedFile.Content);
        Assert.Contains("[JsonInclude]", nestedFile.Content);
        Assert.Contains("public DateTimeOffset ExpiresAt { get; init; }", nestedFile.Content);
        Assert.Contains("public string Note { get; init; }", nestedFile.Content);
        Assert.DoesNotContain("LoanHeldState.HoldDetails", nestedFile.Content, StringComparison.Ordinal);
        Assert.Contains("    [property: JsonPropertyName(\"hold\")]", caseFile.Content);
        Assert.Contains("    [property: JsonInclude]", caseFile.Content);
        Assert.Contains("    LoanHeldStateHoldDetails Hold) : LoanState", caseFile.Content);
        Assert.DoesNotContain("LoanHeldState.HoldDetails", caseFile.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("internal sealed record HoldDetails", caseFile.Content, StringComparison.Ordinal);

        var assembly = CompileStates([.. files.Select(file => file.Content)]);
        var stateType = assembly.GetType("Library.Lending.Domain.Loans.States.LoanHeldState")!;
        Assert.Null(stateType.GetNestedType("HoldDetails", BindingFlags.Public | BindingFlags.NonPublic));
        var nestedType = assembly.GetType("Library.Lending.Domain.Loans.States.LoanHeldStateHoldDetails")!;
        var nested = CreateInstance(
            nestedType,
            new DateTimeOffset(2026, 2, 1, 8, 0, 0, TimeSpan.Zero),
            "Awaiting the review meeting.");
        var expected = CreateInstance(stateType, nested);

        var expiresAt = nestedType.GetProperty("ExpiresAt")!;
        Assert.Equal("expiresAt", expiresAt.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name);
        Assert.NotNull(expiresAt.GetCustomAttribute<JsonIncludeAttribute>());
        var note = nestedType.GetProperty("Note")!;
        Assert.Equal("note", note.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name);
        Assert.NotNull(note.GetCustomAttribute<JsonIncludeAttribute>());

        var defaultOptions = new JsonSerializerOptions();
        var webOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var writtenDefault = JsonSerializer.Serialize(expected, stateType, defaultOptions);
        var writtenWeb = JsonSerializer.Serialize(expected, stateType, webOptions);

        foreach (var written in new[] { writtenDefault, writtenWeb })
        {
            using var document = JsonDocument.Parse(written);
            Assert.False(document.RootElement.TryGetProperty("Hold", out _));
            var hold = document.RootElement.GetProperty("hold");
            Assert.Equal(
                new DateTimeOffset(2026, 2, 1, 8, 0, 0, TimeSpan.Zero),
                hold.GetProperty("expiresAt").GetDateTimeOffset());
            Assert.Equal("Awaiting the review meeting.", hold.GetProperty("note").GetString());
            Assert.False(hold.TryGetProperty("ExpiresAt", out _));
            Assert.False(hold.TryGetProperty("Note", out _));
        }

        foreach (var (written, readOptions) in new[]
        {
            (writtenDefault, webOptions),
            (writtenWeb, defaultOptions),
            (writtenDefault, defaultOptions),
            (writtenWeb, webOptions),
        })
        {
            var read = JsonSerializer.Deserialize(written, stateType, readOptions);
            var readHold = stateType.GetProperty("Hold")!.GetValue(read)!;
            Assert.Equal(
                new DateTimeOffset(2026, 2, 1, 8, 0, 0, TimeSpan.Zero),
                nestedType.GetProperty("ExpiresAt")!.GetValue(readHold));
            Assert.Equal("Awaiting the review meeting.", nestedType.GetProperty("Note")!.GetValue(readHold));
        }
    }

    /// <summary>Two payload fields written under one name render distinct stable JSON names, so no stored member overwrites the other.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DuplicatePayloadFieldNamesRenderDistinctJsonNames()
    {
        var text = AggregateStatesRenderer.RenderDotnet(
            "loan",
            [
                new AggregateStatesRenderer.State(
                    "Overdue",
                    "The loan passed its due date.",
                    Fields:
                    [
                        new DomainEventsRenderer.DomainEventField("note", "string"),
                        new DomainEventsRenderer.DomainEventField("note", "string"),
                    ]),
            ],
            "Library.Lending.Domain.Loans.States");

        Assert.Contains("    [property: JsonPropertyName(\"note\")]", text);
        Assert.Contains("    [property: JsonPropertyName(\"note2\")]", text);
        Assert.Contains("    string Note,", text);
        Assert.Contains("    string Note2) : LoanState", text);

        var assembly = CompileStates(text);
        var stateType = assembly.GetType("Library.Lending.Domain.Loans.States.LoanOverdueState")!;
        var expected = CreateInstance(stateType, "first note", "second note");
        var written = JsonSerializer.Serialize(expected, stateType, JsonSerializerOptions.Default);

        using var document = JsonDocument.Parse(written);
        Assert.Equal("first note", document.RootElement.GetProperty("note").GetString());
        Assert.Equal("second note", document.RootElement.GetProperty("note2").GetString());
        Assert.Equal(expected, JsonSerializer.Deserialize(written, stateType, JsonSerializerOptions.Default));
    }

    /// <summary>A payload case renders in its own split file with its stable JSON names and serialization using, while the base file carries neither.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PayloadCaseRendersInItsOwnSplitFileWithStableJsonNames()
    {
        var states = new List<AggregateStatesRenderer.State>
        {
            new("Active", "The loan is open."),
            new(
                "Overdue",
                "The loan passed its due date.",
                Fields:
                [
                    new DomainEventsRenderer.DomainEventField("overdueSince", "DateTimeOffset"),
                    new DomainEventsRenderer.DomainEventField("reason", "string"),
                ]),
        };

        var files = AggregateStatesRenderer.RenderFiles("loan", states, "Library.Lending.Domain.Loans.States");

        Assert.Equal(3, files.Count);
        Assert.DoesNotContain("JsonPropertyName", files[0].Content, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Text.Json.Serialization", files[0].Content, StringComparison.Ordinal);
        var caseFile = Assert.Single(files, file => string.Equals(file.TypeName, "LoanOverdueState", StringComparison.Ordinal));
        Assert.Equal("LoanOverdueState.generated.cs", caseFile.FileName);
        Assert.Contains("using System.Text.Json.Serialization;", caseFile.Content);
        Assert.Contains("    [property: JsonPropertyName(\"overdueSince\")]", caseFile.Content);
        Assert.Contains("    [property: JsonPropertyName(\"reason\")]", caseFile.Content);
        Assert.Contains("    DateTimeOffset OverdueSince,", caseFile.Content);
        Assert.Contains("    string Reason) : LoanState", caseFile.Content);

        CompileStates([.. files.Select(file => file.Content)]);
    }

    /// <summary>Creates one compiled record instance through its positional constructor.</summary>
    /// <param name="type">The compiled record type.</param>
    /// <param name="arguments">The constructor argument values, in parameter order.</param>
    /// <returns>The created instance.</returns>
    static object CreateInstance(Type type, params object?[] arguments) =>
        type.GetConstructors().Single().Invoke(arguments);

    /// <summary>Compiles C# sources with warnings treated as errors and loads the resulting assembly.</summary>
    /// <param name="sources">The C# source texts.</param>
    /// <returns>The compiled assembly.</returns>
    static Assembly CompileStates(params string[] sources)
    {
        var (emit, stream, diagnostics) = EmitStates(sources);
        var errors = diagnostics.Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).Select(diagnostic => diagnostic.ToString()).ToList();
        Assert.True(emit.Success && errors.Count == 0, string.Join("\n", errors));

        return new ProbeContext().LoadFromStream(new MemoryStream(stream.ToArray()));
    }

    /// <summary>Builds and emits a Roslyn compilation for one or more C# state sources.</summary>
    /// <param name="sources">The C# source texts.</param>
    /// <returns>The emit result, PE stream, and diagnostics.</returns>
    static (Microsoft.CodeAnalysis.Emit.EmitResult Emit, MemoryStream Stream, IReadOnlyList<Diagnostic> Diagnostics) EmitStates(string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            "AggregateStatesJsonbProbe",
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        return (emit, stream, emit.Diagnostics);
    }

    /// <summary>Counts the non-overlapping occurrences of one text in the rendered file.</summary>
    /// <param name="text">The rendered file text.</param>
    /// <param name="needle">The text to count.</param>
    /// <returns>The occurrence count.</returns>
    static int Occurrences(string text, string needle)
    {
        var count = 0;
        var at = 0;

        while (text.IndexOf(needle, at, StringComparison.Ordinal) is var found && found >= 0)
        {
            count++;
            at = found + needle.Length;
        }

        return count;
    }

    /// <summary>Loads compiled probe assemblies in isolation.</summary>
    sealed class ProbeContext : AssemblyLoadContext
    {
        /// <summary>Initializes a new instance of the <see cref="ProbeContext"/> class.</summary>
        public ProbeContext()
            : base("AggregateStatesJsonbProbe", isCollectible: false)
        {
        }

        /// <inheritdoc />
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (Default.Assemblies.Any(loaded => string.Equals(loaded.GetName().Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            var path = Path.Combine(AppContext.BaseDirectory, assemblyName.Name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }
}
