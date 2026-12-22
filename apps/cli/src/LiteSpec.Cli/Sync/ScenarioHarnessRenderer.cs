namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the synced scenario harness: one fixed Given / When / Then grammar
///     with phase-scoped world, act, and assertion views, the outbox test seam
///     with its staged and dead-letter envelopes, a concrete deterministic
///     outbox test harness that drains hop by hop through the store API the
///     consumer wires in Support plumbing, and the pooled-slot lifecycle hooks
///     a scenario run acquires and releases. The shape is fixed on purpose:
///     every consumer test drives the same harness, so the phase analyzers read
///     one uniform, fast, zero-polling form. The sync plan writes these files into
///     the <c>{Product}.IntegrationTests</c> Support folder.
/// </summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScenarioHarnessRenderer
{
    /// <summary>One generated scenario harness file: its file name in the Support folder and its full text.</summary>
    /// <param name="FileName">The generated file name, such as <c>ScenarioContext.generated.cs</c>.</param>
    /// <param name="Content">The full generated file text with LF line endings.</param>
    public sealed record HarnessFile(string FileName, string Content);

    /// <summary>
    ///     Renders the scenario harness as one generated file per top-level type in the target namespace: the staged
    ///     and dead-letter envelope classes, the outbox test contract, the outbox store delegates, the concrete deterministic outbox test harness,
    ///     the pooled resource slot hook, the Given, When, and Then phase scopes over one world, the scenario context
    ///     that sequences the phases, the runner that acquires the slot and disposes the context for a whole scenario,
    ///     and the outbox test harness self-check. Every file carries the sync header, the auto-generated mark,
    ///     nullable enable, only the usings its type needs, and the target namespace, so the split changes no type
    ///     name, namespace, or member a consumer test uses. The Then phase wraps its assertions in an
    ///     AwesomeAssertions assertion scope when the assertion scope is requested, so every failed assertion in the
    ///     phase reports together instead of stopping at the first failure. When the web application factory is
    ///     requested, the render adds the per-class template-clone factory base a test class derives from for its
    ///     own cloned database file.
    /// </summary>
    /// <param name="namespace">The C# namespace of the synced harness.</param>
    /// <param name="assertionScope">Whether the Then phase wraps its assertions in an AwesomeAssertions assertion scope; the sync plan always passes true.</param>
    /// <param name="useWebApplicationFactory">Whether the render adds the template-clone WebApplicationFactory helper base file.</param>
    /// <returns>The generated harness files, one per top-level type in declaration order, followed by the web application factory file when requested.</returns>
    public static IReadOnlyList<HarnessFile> RenderDotnetFiles(string @namespace, bool assertionScope = true, bool useWebApplicationFactory = true)
    {
        var files = new List<HarnessFile>
        {
            HarnessFileOf("StagedEnvelope.generated.cs", StagedEnvelopeTemplate, @namespace, "System"),
            HarnessFileOf("DeadLetterEnvelope.generated.cs", DeadLetterEnvelopeTemplate, @namespace, "System"),
            HarnessFileOf("IOutboxTestHarness.generated.cs", IOutboxTestHarnessTemplate, @namespace, "System", "System.Collections.Generic", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("StagedRead.generated.cs", StagedReadTemplate, @namespace, "System.Collections.Generic", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("DeadLetterRead.generated.cs", DeadLetterReadTemplate, @namespace, "System.Collections.Generic", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("StagedTypeRead.generated.cs", StagedTypeReadTemplate, @namespace, "System", "System.Collections.Generic", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("HopDelivery.generated.cs", HopDeliveryTemplate, @namespace, "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("EnvelopeRedelivery.generated.cs", EnvelopeRedeliveryTemplate, @namespace, "System", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("DeterministicOutboxTestHarness.generated.cs", DeterministicOutboxTestHarnessTemplate, @namespace, "System", "System.Collections.Generic", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("IScenarioResourceSlot.generated.cs", IScenarioResourceSlotTemplate, @namespace, "System", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("IGivenScope.generated.cs", IGivenScopeTemplate, @namespace),
            HarnessFileOf("IWhenScope.generated.cs", IWhenScopeTemplate, @namespace, "System", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("IThenScope.generated.cs", IThenScopeTemplate, @namespace, "System", "System.Collections.Generic", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("GivenScope.generated.cs", GivenScopeTemplate, @namespace),
            HarnessFileOf("WhenScope.generated.cs", WhenScopeTemplate, @namespace, "System", "System.Threading", "System.Threading.Tasks"),
            HarnessFileOf("ThenScope.generated.cs", ThenScopeTemplate, @namespace, "System", "System.Collections.Generic", "System.Threading", "System.Threading.Tasks"),
        };
        var context = HarnessFileOf("ScenarioContext.generated.cs", ScenarioContextTemplate, @namespace, "System", "System.Threading", "System.Threading.Tasks");

        if (assertionScope)
        {
            context = new HarnessFile(
                context.FileName,
                context.Content
                    .Replace(
                        "using System.Threading.Tasks;\n",
                        "using System.Threading.Tasks;\nusing AwesomeAssertions.Execution;\n",
                        StringComparison.Ordinal)
                    .Replace(
                        "        await assert(new ThenScope<TWorld>(World, _outbox, _result, _hasResult)).ConfigureAwait(false);",
                        "        using var scope = new AssertionScope();\n        await assert(new ThenScope<TWorld>(World, _outbox, _result, _hasResult)).ConfigureAwait(false);",
                        StringComparison.Ordinal));
        }

        files.Add(context);
        files.Add(HarnessFileOf("ScenarioRunner.generated.cs", ScenarioRunnerTemplate, @namespace, "System", "System.Threading", "System.Threading.Tasks"));
        files.Add(HarnessFileOf("OutboxTestHarnessSelfCheck.generated.cs", OutboxTestHarnessSelfCheckTemplate, @namespace, "System", "System.Collections.Generic", "System.Threading", "System.Threading.Tasks"));

        if (useWebApplicationFactory)
        {
            files.Add(HarnessFileOf(
                "TemplateCloneWebApplicationFactory.generated.cs",
                TemplateCloneWebApplicationFactoryTemplate,
                @namespace,
                "System",
                "System.Collections.Generic",
                "System.IO",
                "System.Threading",
                "System.Threading.Tasks",
                "Microsoft.AspNetCore.Hosting",
                "Microsoft.AspNetCore.Mvc.Testing",
                "Microsoft.Extensions.Configuration"));
        }

        return files;
    }

    /// <summary>Assembles one generated harness file: the sync header, the auto-generated mark, nullable enable, the usings its type needs, the target namespace, and the one type text.</summary>
    /// <param name="fileName">The generated file name in the Support folder.</param>
    /// <param name="typeTemplate">The fixed text of the one top-level type the file declares.</param>
    /// <param name="namespace">The C# namespace of the synced harness.</param>
    /// <param name="usings">The using namespaces the type needs, in file order.</param>
    /// <returns>The generated harness file with LF line endings and exactly one trailing newline.</returns>
    private static HarnessFile HarnessFileOf(string fileName, string typeTemplate, string @namespace, params string[] usings)
    {
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Length > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(typeTemplate.TrimEnd('\n').Split('\n'));

        return new HarnessFile(fileName, SyncNaming.JoinLines(lines));
    }

    /// <summary>
    ///     Determines whether <c>TemplateCloneWebApplicationFactory</c> should be emitted for a
    ///     <c>scenario-harness</c> target: reads the nearest <c>.csproj</c> walking up from
    ///     <paramref name="targetFolder"/> to <paramref name="rootFolder"/> for a
    ///     <c>Microsoft.AspNetCore.Mvc.Testing</c> reference, or falls back to WebApi/HTTP
    ///     path/namespace indicators when no project file exists on disk.
    /// </summary>
    /// <param name="rootFolder">The consumer repository root.</param>
    /// <param name="targetFolder">The resolved target folder for the generated harness.</param>
    /// <param name="harnessNamespace">The resolved target C# namespace.</param>
    /// <returns>True when <c>TemplateCloneWebApplicationFactory</c> should be emitted; otherwise false.</returns>
    public static bool ShouldEmitWebApplicationFactory(string rootFolder, string targetFolder, string harnessNamespace)
    {
        var root = Path.GetFullPath(rootFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var current = Path.GetFullPath(targetFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        while (!string.IsNullOrEmpty(current))
        {
            if (Directory.Exists(current))
            {
                try
                {
                    var projects = Directory.GetFiles(current, "*.csproj");

                    if (projects.Length > 0)
                    {
                        return projects.Any(project =>
                        {
                            try
                            {
                                return File.ReadAllText(project).Contains("Microsoft.AspNetCore.Mvc.Testing", StringComparison.OrdinalIgnoreCase);
                            }
                            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                            {
                                return false;
                            }
                        });
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Continue walking up if a folder cannot be enumerated.
                }
            }

            if (string.Equals(current, root, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            var parent = Directory.GetParent(current)?.FullName;

            if (parent is null || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            current = parent;
        }

        var relative = Path.GetRelativePath(root, Path.GetFullPath(targetFolder)).Replace('\\', '/');
        return HasWebApiToken(relative) || HasWebApiToken(harnessNamespace);
    }

    /// <summary>Whether a relative path or namespace contains a WebApi or HTTP test project token.</summary>
    /// <param name="value">The path or namespace string.</param>
    /// <returns>True when a segment token matches <c>WebApi</c> or <c>Http</c>.</returns>
    private static bool HasWebApiToken(string value)
    {
        foreach (var token in value.Split(['/', '\\', '.', '-', '_'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(token, "WebApi", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "Http", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The fixed staged envelope class text.</summary>
    private const string StagedEnvelopeTemplate = """
        /// <summary>One integration event a use case staged in the outbox and no delivery step has consumed yet.</summary>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public sealed class StagedEnvelope<TEvent>
        {
            /// <summary>Creates a new <see cref="StagedEnvelope{TEvent}"/>.</summary>
            /// <param name="messageId">The outbox message identifier.</param>
            /// <param name="contractName">The staged event contract name.</param>
            /// <param name="tenantId">The tenant the staged event belongs to, or null for a single-tenant run.</param>
            /// <param name="payload">The staged event payload.</param>
            /// <param name="rawPayloadJson">The staged event payload as written, verbatim JSON text.</param>
            public StagedEnvelope(
                Guid messageId,
                string contractName,
                string? tenantId,
                TEvent payload,
                string rawPayloadJson)
            {
                MessageId = messageId;
                ContractName = contractName;
                TenantId = tenantId;
                Payload = payload;
                RawPayloadJson = rawPayloadJson;
            }

            /// <summary>The outbox message identifier.</summary>
            public Guid MessageId { get; init; }

            /// <summary>The staged event contract name.</summary>
            public string ContractName { get; init; }

            /// <summary>The tenant the staged event belongs to, or null for a single-tenant run.</summary>
            public string? TenantId { get; init; }

            /// <summary>The staged event payload.</summary>
            public TEvent Payload { get; init; }

            /// <summary>The staged event payload as written, verbatim JSON text.</summary>
            public string RawPayloadJson { get; init; }
        }
        """;

    /// <summary>The fixed dead-letter envelope class text.</summary>
    private const string DeadLetterEnvelopeTemplate = """
        /// <summary>One integration event the outbox set aside after its delivery attempts ran out.</summary>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public sealed class DeadLetterEnvelope<TEvent>
        {
            /// <summary>Creates a new <see cref="DeadLetterEnvelope{TEvent}"/>.</summary>
            /// <param name="messageId">The outbox message identifier.</param>
            /// <param name="contractName">The dead-lettered event contract name.</param>
            /// <param name="tenantId">The tenant the event belongs to, or null for a single-tenant run.</param>
            /// <param name="attemptCount">How many delivery attempts the dead letter has used.</param>
            /// <param name="lastError">The last delivery error text, or null when none was recorded.</param>
            /// <param name="payload">The dead-lettered event payload, or null when it no longer reads.</param>
            public DeadLetterEnvelope(
                Guid messageId,
                string contractName,
                string? tenantId,
                int attemptCount,
                string? lastError,
                TEvent? payload)
            {
                MessageId = messageId;
                ContractName = contractName;
                TenantId = tenantId;
                AttemptCount = attemptCount;
                LastError = lastError;
                Payload = payload;
            }

            /// <summary>The outbox message identifier.</summary>
            public Guid MessageId { get; init; }

            /// <summary>The dead-lettered event contract name.</summary>
            public string ContractName { get; init; }

            /// <summary>The tenant the event belongs to, or null for a single-tenant run.</summary>
            public string? TenantId { get; init; }

            /// <summary>How many delivery attempts the dead letter has used.</summary>
            public int AttemptCount { get; init; }

            /// <summary>The last delivery error text, or null when none was recorded.</summary>
            public string? LastError { get; init; }

            /// <summary>The dead-lettered event payload, or null when it no longer reads.</summary>
            public TEvent? Payload { get; init; }
        }
        """;

    /// <summary>The fixed outbox test contract text.</summary>
    private const string IOutboxTestHarnessTemplate = """
        /// <summary>
        ///     The outbox seam a scenario test reads and drives: the staged rows one
        ///     act left behind, the deterministic delivery of those rows hop by hop,
        ///     one redelivery of a single envelope, and the dead letters a failing
        ///     delivery leaves behind.
        /// </summary>
        /// <remarks>
        ///     Implementations live in test Support plumbing, the one place allowed to
        ///     touch the persistence store directly. Tests reach the outbox only
        ///     through this contract, and they settle it deterministically: read the
        ///     staged rows, deliver one hop, or drain to settled. Never poll for
        ///     progress and never sleep between checks; a run that waits instead of
        ///     draining is slow and proves nothing about the delivery order.
        /// </remarks>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public interface IOutboxTestHarness
        {
            /// <summary>Reads every staged envelope of one event type that no delivery step has consumed.</summary>
            /// <typeparam name="TEvent">The staged event type.</typeparam>
            /// <param name="tenantId">The tenant to read for, or null to read every tenant.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The staged envelopes in staged order.</returns>
            Task<IReadOnlyList<StagedEnvelope<TEvent>>> ReadStagedAsync<TEvent>(string? tenantId = null, CancellationToken cancellationToken = default);

            /// <summary>Asserts that no staged envelope beyond the expected event types remains.</summary>
            /// <param name="expectedEventTypes">Every event type the scenario expects to remain staged.</param>
            /// <returns>A task that completes when nothing else is staged.</returns>
            Task AssertNothingElseStagedAsync(params Type[] expectedEventTypes);

            /// <summary>Delivers one hop of staged envelopes through the reactions that answer them.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the hop delivered.</returns>
            Task<int> DeliverOneHopAsync(CancellationToken cancellationToken = default);

            /// <summary>Delivers hops until nothing remains staged or every remaining envelope has dead-lettered.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the drain delivered before the outbox settled.</returns>
            Task<int> DrainToSettledAsync(CancellationToken cancellationToken = default);

            /// <summary>Redelivers one staged or dead-lettered envelope by its message identifier.</summary>
            /// <param name="messageId">The outbox message identifier to redeliver.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>A task that completes when the envelope has been redelivered once.</returns>
            Task RedeliverAsync(Guid messageId, CancellationToken cancellationToken = default);

            /// <summary>Reads every dead letter of one event type.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The dead letters in the order they dead-lettered.</returns>
            Task<IReadOnlyList<DeadLetterEnvelope<TEvent>>> ReadDeadLettersAsync<TEvent>(CancellationToken cancellationToken = default);

            /// <summary>Asserts that one dead letter of an event type exists and returns it.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="expectedAttempts">The attempt count the dead letter must show, or null for any count.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The matching dead letter.</returns>
            Task<DeadLetterEnvelope<TEvent>> AssertDeadLetteredAsync<TEvent>(int? expectedAttempts = null, CancellationToken cancellationToken = default);
        }
        """;

    /// <summary>The fixed staged read delegate text.</summary>
    private const string StagedReadTemplate = """
        /// <summary>Reads every staged envelope of the store as stored objects, in staged order.</summary>
        /// <param name="tenantId">The tenant to read for, or null to read every tenant.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The staged envelopes as stored objects.</returns>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public delegate Task<IReadOnlyList<StagedEnvelope<object>>> StagedRead(string? tenantId, CancellationToken cancellationToken);
        """;

    /// <summary>The fixed dead-letter read delegate text.</summary>
    private const string DeadLetterReadTemplate = """
        /// <summary>Reads every dead-lettered envelope of the store as stored objects, in dead-letter order.</summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The dead-lettered envelopes as stored objects.</returns>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public delegate Task<IReadOnlyList<DeadLetterEnvelope<object>>> DeadLetterRead(CancellationToken cancellationToken);
        """;

    /// <summary>The fixed staged type read delegate text.</summary>
    private const string StagedTypeReadTemplate = """
        /// <summary>Reads the event types of every staged envelope remaining in the store.</summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The staged event types, one per staged envelope.</returns>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public delegate Task<IReadOnlyList<Type>> StagedTypeRead(CancellationToken cancellationToken);
        """;

    /// <summary>The fixed hop delivery delegate text.</summary>
    private const string HopDeliveryTemplate = """
        /// <summary>Delivers one hop of staged envelopes through the store delivery API.</summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The number of envelopes the hop delivered.</returns>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public delegate Task<int> HopDelivery(CancellationToken cancellationToken);
        """;

    /// <summary>The fixed envelope redelivery delegate text.</summary>
    private const string EnvelopeRedeliveryTemplate = """
        /// <summary>Redelivers one envelope by its message identifier through the store delivery API.</summary>
        /// <param name="messageId">The outbox message identifier to redeliver.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task that completes when the envelope has been redelivered once.</returns>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public delegate Task EnvelopeRedelivery(Guid messageId, CancellationToken cancellationToken);
        """;

    /// <summary>The fixed concrete deterministic outbox test harness text.</summary>
    private const string DeterministicOutboxTestHarnessTemplate = """
        /// <summary>
        ///     The concrete deterministic <see cref="IOutboxTestHarness"/> implementation: it reads and
        ///     delivers envelopes only through the store operations the consumer wires in Support plumbing,
        ///     and it drains by delivery hops, never by waiting. One hop delivers the envelopes staged at
        ///     that moment through the LiteBus, EF Core, or Marten store API the delegate wraps; a drain
        ///     repeats hops until one hop delivers nothing, bounded by a hop count so a runaway outbox
        ///     fails instead of looping forever.
        /// </summary>
        /// <remarks>
        ///     No wall-clock polling and no sleep appear anywhere in this harness: progress is a hop that
        ///     delivered envelopes, and settled means a hop delivered none. The read delegates return the
        ///     persisted rows as staged and dead-lettered objects; this harness only converts each payload
        ///     to the event type a test asks for and refuses a payload of another type. Support plumbing
        ///     wires each delegate to the one store API of the product; tests never touch the store.
        /// </remarks>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public sealed class DeterministicOutboxTestHarness : IOutboxTestHarness
        {
            /// <summary>The most delivery hops one drain may take before it reports the outbox unsettled.</summary>
            private const int MaximumHops = 1000;

            private readonly StagedRead _readStaged;
            private readonly DeadLetterRead _readDeadLetters;
            private readonly StagedTypeRead _readStagedTypes;
            private readonly HopDelivery _deliverOneHop;
            private readonly EnvelopeRedelivery _redeliver;

            /// <summary>Initializes a new instance of the <see cref="DeterministicOutboxTestHarness"/> class.</summary>
            /// <param name="readStaged">Reads staged envelopes as stored objects through the store API.</param>
            /// <param name="readDeadLetters">Reads dead-lettered envelopes as stored objects through the store API.</param>
            /// <param name="readStagedTypes">Reads the event types of the staged envelopes through the store API.</param>
            /// <param name="deliverOneHop">Delivers one hop of staged envelopes through the store delivery API.</param>
            /// <param name="redeliver">Redelivers one envelope through the store delivery API.</param>
            /// <exception cref="ArgumentNullException">Any store operation is null.</exception>
            public DeterministicOutboxTestHarness(StagedRead readStaged, DeadLetterRead readDeadLetters, StagedTypeRead readStagedTypes, HopDelivery deliverOneHop, EnvelopeRedelivery redeliver)
            {
                _readStaged = readStaged ?? throw new ArgumentNullException(nameof(readStaged));
                _readDeadLetters = readDeadLetters ?? throw new ArgumentNullException(nameof(readDeadLetters));
                _readStagedTypes = readStagedTypes ?? throw new ArgumentNullException(nameof(readStagedTypes));
                _deliverOneHop = deliverOneHop ?? throw new ArgumentNullException(nameof(deliverOneHop));
                _redeliver = redeliver ?? throw new ArgumentNullException(nameof(redeliver));
            }

            /// <summary>Reads every staged envelope of one event type that no delivery step has consumed.</summary>
            /// <typeparam name="TEvent">The staged event type.</typeparam>
            /// <param name="tenantId">The tenant to read for, or null to read every tenant.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The staged envelopes in staged order.</returns>
            /// <exception cref="InvalidOperationException">A staged payload is not of the requested event type.</exception>
            public async Task<IReadOnlyList<StagedEnvelope<TEvent>>> ReadStagedAsync<TEvent>(string? tenantId = null, CancellationToken cancellationToken = default)
            {
                var stored = await _readStaged(tenantId, cancellationToken).ConfigureAwait(false);
                var envelopes = new List<StagedEnvelope<TEvent>>(stored.Count);

                foreach (var envelope in stored)
                {
                    envelopes.Add(ConvertStaged<TEvent>(envelope));
                }

                return envelopes;
            }

            /// <summary>Asserts that no staged envelope beyond the expected event types remains.</summary>
            /// <param name="expectedEventTypes">Every event type the scenario expects to remain staged.</param>
            /// <returns>A task that completes when nothing else is staged.</returns>
            /// <exception cref="InvalidOperationException">An unexpected event type remains staged.</exception>
            public async Task AssertNothingElseStagedAsync(params Type[] expectedEventTypes)
            {
                var stagedTypes = await _readStagedTypes(default).ConfigureAwait(false);
                var expected = new HashSet<Type>(expectedEventTypes);
                var unexpected = new List<string>();

                foreach (var stagedType in stagedTypes)
                {
                    if (!expected.Contains(stagedType))
                    {
                        unexpected.Add(stagedType.Name);
                    }
                }

                if (unexpected.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Unexpected staged envelope(s) remain: " + string.Join(", ", unexpected) + ".");
                }
            }

            /// <summary>Delivers one hop of staged envelopes through the reactions that answer them.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the hop delivered.</returns>
            /// <exception cref="InvalidOperationException">The hop reports a negative delivered count.</exception>
            public async Task<int> DeliverOneHopAsync(CancellationToken cancellationToken = default)
            {
                var delivered = await _deliverOneHop(cancellationToken).ConfigureAwait(false);

                if (delivered < 0)
                {
                    throw new InvalidOperationException("The outbox delivery hop reported a negative delivered count.");
                }

                return delivered;
            }

            /// <summary>Delivers hops until nothing remains staged or every remaining envelope has dead-lettered.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the drain delivered before the outbox settled.</returns>
            /// <exception cref="InvalidOperationException">The outbox did not settle within the hop bound.</exception>
            public async Task<int> DrainToSettledAsync(CancellationToken cancellationToken = default)
            {
                var delivered = 0;

                for (var hop = 0; hop < MaximumHops; hop++)
                {
                    var count = await DeliverOneHopAsync(cancellationToken).ConfigureAwait(false);
                    delivered += count;

                    if (count == 0)
                    {
                        return delivered;
                    }
                }

                throw new InvalidOperationException(
                    $"The outbox did not settle within {MaximumHops} delivery hops; every hop delivered envelopes, so the drain stopped instead of waiting forever.");
            }

            /// <summary>Redelivers one staged or dead-lettered envelope by its message identifier.</summary>
            /// <param name="messageId">The outbox message identifier to redeliver.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>A task that completes when the envelope has been redelivered once.</returns>
            public Task RedeliverAsync(Guid messageId, CancellationToken cancellationToken = default) =>
                _redeliver(messageId, cancellationToken);

            /// <summary>Reads every dead letter of one event type.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The dead letters in the order they dead-lettered.</returns>
            /// <exception cref="InvalidOperationException">A dead-lettered payload is not of the requested event type.</exception>
            public async Task<IReadOnlyList<DeadLetterEnvelope<TEvent>>> ReadDeadLettersAsync<TEvent>(CancellationToken cancellationToken = default)
            {
                var stored = await _readDeadLetters(cancellationToken).ConfigureAwait(false);
                var envelopes = new List<DeadLetterEnvelope<TEvent>>(stored.Count);

                foreach (var envelope in stored)
                {
                    envelopes.Add(ConvertDeadLetter<TEvent>(envelope));
                }

                return envelopes;
            }

            /// <summary>Asserts that one dead letter of an event type exists and returns it.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="expectedAttempts">The attempt count the dead letter must show, or null for any count.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The matching dead letter.</returns>
            /// <exception cref="InvalidOperationException">No dead letter of the event type matches.</exception>
            public async Task<DeadLetterEnvelope<TEvent>> AssertDeadLetteredAsync<TEvent>(int? expectedAttempts = null, CancellationToken cancellationToken = default)
            {
                var deadLetters = await ReadDeadLettersAsync<TEvent>(cancellationToken).ConfigureAwait(false);

                foreach (var deadLetter in deadLetters)
                {
                    if (expectedAttempts is null || deadLetter.AttemptCount == expectedAttempts.Value)
                    {
                        return deadLetter;
                    }
                }

                throw new InvalidOperationException(
                    $"No dead letter of {typeof(TEvent).Name} was found"
                    + (expectedAttempts is { } attempts ? $" with {attempts} attempt(s)." : "."));
            }

            /// <summary>Converts one stored staged envelope to the requested event type.</summary>
            /// <typeparam name="TEvent">The staged event type.</typeparam>
            /// <param name="envelope">The stored staged envelope.</param>
            /// <returns>The typed staged envelope.</returns>
            /// <exception cref="InvalidOperationException">The stored payload is not of the requested event type.</exception>
            private static StagedEnvelope<TEvent> ConvertStaged<TEvent>(StagedEnvelope<object> envelope)
            {
                if (envelope.Payload is TEvent typed)
                {
                    return new StagedEnvelope<TEvent>(envelope.MessageId, envelope.ContractName, envelope.TenantId, typed, envelope.RawPayloadJson);
                }

                throw new InvalidOperationException(
                    $"The staged envelope '{envelope.ContractName}' carries a payload of {envelope.Payload.GetType().Name}, not {typeof(TEvent).Name}.");
            }

            /// <summary>Converts one stored dead letter to the requested event type.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="envelope">The stored dead letter.</param>
            /// <returns>The typed dead letter.</returns>
            /// <exception cref="InvalidOperationException">The stored payload is not of the requested event type.</exception>
            private static DeadLetterEnvelope<TEvent> ConvertDeadLetter<TEvent>(DeadLetterEnvelope<object> envelope)
            {
                TEvent? payload = envelope.Payload switch
                {
                    null => default,
                    TEvent typed => typed,
                    var other => throw new InvalidOperationException(
                        $"The dead letter '{envelope.ContractName}' carries a payload of {other.GetType().Name}, not {typeof(TEvent).Name}."),
                };

                return new DeadLetterEnvelope<TEvent>(envelope.MessageId, envelope.ContractName, envelope.TenantId, envelope.AttemptCount, envelope.LastError, payload);
            }
        }
        """;

    /// <summary>The fixed pooled resource slot hook text.</summary>
    private const string IScenarioResourceSlotTemplate = """
        /// <summary>
        ///     One pooled lane a scenario run borrows for its whole lifetime: the
        ///     cloned database and connection lane the scenario works against,
        ///     returned to the pool when the run ends.
        /// </summary>
        /// <remarks>
        ///     A slot implementation bounds how many scenarios run at once to what
        ///     the host CPU and memory hold, clones its database from the template
        ///     on acquire (a template clone, or a fresh file with Pooling=False), and
        ///     drops the clone on dispose. Background processors stay disabled
        ///     during a deterministic run, so delivery moves only when the scenario
        ///     drains the outbox. Acquire once per scenario; never hold a slot
        ///     across a polling wait, because there is no polling wait to hold it
        ///     for.
        /// </remarks>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public interface IScenarioResourceSlot : IAsyncDisposable
        {
            /// <summary>Acquires the lane and prepares its cloned database for one scenario.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>A task that completes when the lane is ready to use.</returns>
            Task AcquireAsync(CancellationToken cancellationToken = default);
        }
        """;

    /// <summary>The fixed Given phase contract text.</summary>
    private const string IGivenScopeTemplate = """
        /// <summary>
        ///     The Given phase view of a scenario: the world under arrangement and
        ///     nothing else. It deliberately exposes no send, query, or assertion
        ///     member, so arrangement code can only build the world it then acts on.
        /// </summary>
        /// <typeparam name="TWorld">The scenario world type.</typeparam>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public interface IGivenScope<TWorld>
        {
            /// <summary>The world under arrangement: its builders, seeds, and fixtures.</summary>
            TWorld World { get; }
        }
        """;

    /// <summary>The fixed When phase contract text.</summary>
    private const string IWhenScopeTemplate = """
        /// <summary>
        ///     The When phase view of a scenario: the world to act on and the outbox
        ///     seam for the one delivery act. A When performs a single proved act, a
        ///     command, a query, or one outbox delivery step, and returns its result
        ///     to the Then phase.
        /// </summary>
        /// <typeparam name="TWorld">The scenario world type.</typeparam>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public interface IWhenScope<TWorld>
        {
            /// <summary>The world the act runs against.</summary>
            TWorld World { get; }

            /// <summary>The outbox seam for the one outbox act a When may take.</summary>
            IOutboxTestHarness Outbox { get; }

            /// <summary>Delivers one hop of staged envelopes as the single outbox act.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the hop delivered.</returns>
            Task<int> DeliverOneHopAsync(CancellationToken cancellationToken = default);

            /// <summary>Drains the outbox to settled as the single outbox act.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the drain delivered before the outbox settled.</returns>
            Task<int> DrainToSettledAsync(CancellationToken cancellationToken = default);

            /// <summary>Redelivers one envelope as the single outbox act.</summary>
            /// <param name="messageId">The outbox message identifier to redeliver.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>A task that completes when the envelope has been redelivered once.</returns>
            Task RedeliverAsync(Guid messageId, CancellationToken cancellationToken = default);
        }
        """;

    /// <summary>The fixed Then phase contract text.</summary>
    private const string IThenScopeTemplate = """
        /// <summary>
        ///     The Then phase view of a scenario: the world as the act left it, the
        ///     result the act returned, and the outbox seam for result, query, and
        ///     staged-event assertions. Assertions live here and only here; a Then
        ///     never dispatches another act.
        /// </summary>
        /// <typeparam name="TWorld">The scenario world type.</typeparam>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public interface IThenScope<TWorld>
        {
            /// <summary>The world as the When act left it.</summary>
            TWorld World { get; }

            /// <summary>The outbox seam assertions read staged and dead-lettered envelopes through.</summary>
            IOutboxTestHarness Outbox { get; }

            /// <summary>The result the When act returned, or null when the act returned none.</summary>
            object? Result { get; }

            /// <summary>Gets a value indicating whether the When act returned a result.</summary>
            bool HasResult { get; }

            /// <summary>Reads the result the When act returned as one typed value.</summary>
            /// <typeparam name="TResult">The result type the When act returned.</typeparam>
            /// <returns>The When result as <typeparamref name="TResult"/>.</returns>
            /// <exception cref="InvalidOperationException">The When act returned no result, or a result of another type.</exception>
            TResult ResultAs<TResult>();

            /// <summary>Reads every staged envelope of one event type for assertion.</summary>
            /// <typeparam name="TEvent">The staged event type.</typeparam>
            /// <param name="tenantId">The tenant to read for, or null to read every tenant.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The staged envelopes in staged order.</returns>
            Task<IReadOnlyList<StagedEnvelope<TEvent>>> ReadStagedAsync<TEvent>(string? tenantId = null, CancellationToken cancellationToken = default);

            /// <summary>Asserts that no staged envelope beyond the expected event types remains.</summary>
            /// <param name="expectedEventTypes">Every event type the scenario expects to remain staged.</param>
            /// <returns>A task that completes when nothing else is staged.</returns>
            Task AssertNothingElseStagedAsync(params Type[] expectedEventTypes);

            /// <summary>Reads every dead letter of one event type for assertion.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The dead letters in the order they dead-lettered.</returns>
            Task<IReadOnlyList<DeadLetterEnvelope<TEvent>>> ReadDeadLettersAsync<TEvent>(CancellationToken cancellationToken = default);

            /// <summary>Asserts that one dead letter of an event type exists and returns it.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="expectedAttempts">The attempt count the dead letter must show, or null for any count.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The matching dead letter.</returns>
            Task<DeadLetterEnvelope<TEvent>> AssertDeadLetteredAsync<TEvent>(int? expectedAttempts = null, CancellationToken cancellationToken = default);
        }
        """;

    /// <summary>The fixed Given phase scope text.</summary>
    private const string GivenScopeTemplate = """
        /// <summary>The Given phase scope over one world: arrangement builders only.</summary>
        /// <typeparam name="TWorld">The scenario world type.</typeparam>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public sealed class GivenScope<TWorld> : IGivenScope<TWorld>
        {
            /// <summary>Initializes a new instance of the <see cref="GivenScope{TWorld}"/> class.</summary>
            /// <param name="world">The world under arrangement.</param>
            internal GivenScope(TWorld world)
            {
                World = world;
            }

            /// <summary>The world under arrangement: its builders, seeds, and fixtures.</summary>
            public TWorld World { get; }
        }
        """;

    /// <summary>The fixed When phase scope text.</summary>
    private const string WhenScopeTemplate = """
        /// <summary>The When phase scope over one world and its outbox seam: one proved act.</summary>
        /// <typeparam name="TWorld">The scenario world type.</typeparam>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public sealed class WhenScope<TWorld> : IWhenScope<TWorld>
        {
            private readonly IOutboxTestHarness? _outbox;

            /// <summary>Initializes a new instance of the <see cref="WhenScope{TWorld}"/> class.</summary>
            /// <param name="world">The world the act runs against.</param>
            /// <param name="outbox">The outbox seam, or null when the scenario stages nothing.</param>
            internal WhenScope(TWorld world, IOutboxTestHarness? outbox)
            {
                World = world;
                _outbox = outbox;
            }

            /// <summary>The world the act runs against.</summary>
            public TWorld World { get; }

            /// <summary>The outbox seam for the one outbox act a When may take.</summary>
            /// <exception cref="InvalidOperationException">The scenario was built without an outbox harness.</exception>
            public IOutboxTestHarness Outbox =>
                _outbox ?? throw new InvalidOperationException("This scenario was built without an outbox harness; pass one to the scenario context to use the outbox seam.");

            /// <summary>Delivers one hop of staged envelopes as the single outbox act.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the hop delivered.</returns>
            public Task<int> DeliverOneHopAsync(CancellationToken cancellationToken = default) =>
                Outbox.DeliverOneHopAsync(cancellationToken);

            /// <summary>Drains the outbox to settled as the single outbox act.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the drain delivered before the outbox settled.</returns>
            public Task<int> DrainToSettledAsync(CancellationToken cancellationToken = default) =>
                Outbox.DrainToSettledAsync(cancellationToken);

            /// <summary>Redelivers one envelope as the single outbox act.</summary>
            /// <param name="messageId">The outbox message identifier to redeliver.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>A task that completes when the envelope has been redelivered once.</returns>
            public Task RedeliverAsync(Guid messageId, CancellationToken cancellationToken = default) =>
                Outbox.RedeliverAsync(messageId, cancellationToken);
        }
        """;

    /// <summary>The fixed Then phase scope text.</summary>
    private const string ThenScopeTemplate = """
        /// <summary>The Then phase scope over one world, its When result, and its outbox seam: assertions only.</summary>
        /// <typeparam name="TWorld">The scenario world type.</typeparam>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public sealed class ThenScope<TWorld> : IThenScope<TWorld>
        {
            private readonly IOutboxTestHarness? _outbox;

            /// <summary>Initializes a new instance of the <see cref="ThenScope{TWorld}"/> class.</summary>
            /// <param name="world">The world as the When act left it.</param>
            /// <param name="outbox">The outbox seam, or null when the scenario stages nothing.</param>
            /// <param name="result">The result the When act returned, or null when it returned none.</param>
            /// <param name="hasResult">Whether the When act returned a result.</param>
            internal ThenScope(TWorld world, IOutboxTestHarness? outbox, object? result, bool hasResult)
            {
                World = world;
                _outbox = outbox;
                Result = result;
                HasResult = hasResult;
            }

            /// <summary>The world as the When act left it.</summary>
            public TWorld World { get; }

            /// <summary>The outbox seam assertions read staged and dead-lettered envelopes through.</summary>
            /// <exception cref="InvalidOperationException">The scenario was built without an outbox harness.</exception>
            public IOutboxTestHarness Outbox =>
                _outbox ?? throw new InvalidOperationException("This scenario was built without an outbox harness; pass one to the scenario context to use the outbox seam.");

            /// <summary>The result the When act returned, or null when the act returned none.</summary>
            public object? Result { get; }

            /// <summary>Gets a value indicating whether the When act returned a result.</summary>
            public bool HasResult { get; }

            /// <summary>Reads the result the When act returned as one typed value.</summary>
            /// <typeparam name="TResult">The result type the When act returned.</typeparam>
            /// <returns>The When result as <typeparamref name="TResult"/>.</returns>
            /// <exception cref="InvalidOperationException">The When act returned no result, or a result of another type.</exception>
            public TResult ResultAs<TResult>()
            {
                if (HasResult && Result is TResult typed)
                {
                    return typed;
                }

                throw new InvalidOperationException("The When act returned no result of the requested type.");
            }

            /// <summary>Reads every staged envelope of one event type for assertion.</summary>
            /// <typeparam name="TEvent">The staged event type.</typeparam>
            /// <param name="tenantId">The tenant to read for, or null to read every tenant.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The staged envelopes in staged order.</returns>
            public Task<IReadOnlyList<StagedEnvelope<TEvent>>> ReadStagedAsync<TEvent>(string? tenantId = null, CancellationToken cancellationToken = default) =>
                Outbox.ReadStagedAsync<TEvent>(tenantId, cancellationToken);

            /// <summary>Asserts that no staged envelope beyond the expected event types remains.</summary>
            /// <param name="expectedEventTypes">Every event type the scenario expects to remain staged.</param>
            /// <returns>A task that completes when nothing else is staged.</returns>
            public Task AssertNothingElseStagedAsync(params Type[] expectedEventTypes) =>
                Outbox.AssertNothingElseStagedAsync(expectedEventTypes);

            /// <summary>Reads every dead letter of one event type for assertion.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The dead letters in the order they dead-lettered.</returns>
            public Task<IReadOnlyList<DeadLetterEnvelope<TEvent>>> ReadDeadLettersAsync<TEvent>(CancellationToken cancellationToken = default) =>
                Outbox.ReadDeadLettersAsync<TEvent>(cancellationToken);

            /// <summary>Asserts that one dead letter of an event type exists and returns it.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="expectedAttempts">The attempt count the dead letter must show, or null for any count.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The matching dead letter.</returns>
            public Task<DeadLetterEnvelope<TEvent>> AssertDeadLetteredAsync<TEvent>(int? expectedAttempts = null, CancellationToken cancellationToken = default) =>
                Outbox.AssertDeadLetteredAsync<TEvent>(expectedAttempts, cancellationToken);
        }
        """;

    /// <summary>The fixed scenario context text that sequences the phases.</summary>
    private const string ScenarioContextTemplate = """
        /// <summary>
        ///     One scenario run over one world: Given arranges the world, When takes
        ///     the single proved act and keeps its result, and Then asserts on that
        ///     result, on queried world state, and on staged outbox events. Every
        ///     phase takes an asynchronous delegate and is awaited in order, so a
        ///     synchronous assertion still completes inline inside its phase.
        /// </summary>
        /// <remarks>
        ///     The phase scopes are the discipline. Given exposes world builders
        ///     only, When exposes one command, query, or outbox act, and Then
        ///     exposes result and outbox assertions and dispatches nothing. The
        ///     context owns the borrowed slot and the world: acquire the slot once,
        ///     then dispose the context to return the slot lane and dispose a world
        ///     that is itself disposable. A scenario that needs no outbox passes
        ///     none and never touches the seam.
        /// </remarks>
        /// <typeparam name="TWorld">The scenario world type.</typeparam>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public sealed class ScenarioContext<TWorld> : IAsyncDisposable
        {
            private readonly IOutboxTestHarness? _outbox;
            private readonly IScenarioResourceSlot? _slot;
            private object? _result;
            private bool _hasResult;
            private bool _acquired;
            private bool _disposed;

            /// <summary>Initializes a new instance of the <see cref="ScenarioContext{TWorld}"/> class.</summary>
            /// <param name="world">The world this scenario arranges, acts on, and asserts about.</param>
            /// <param name="outbox">The outbox seam, or null when the scenario stages nothing.</param>
            /// <param name="slot">The pooled resource slot, or null when the scenario borrows no lane.</param>
            public ScenarioContext(TWorld world, IOutboxTestHarness? outbox = null, IScenarioResourceSlot? slot = null)
            {
                World = world;
                _outbox = outbox;
                _slot = slot;
            }

            /// <summary>The world this scenario arranges, acts on, and asserts about.</summary>
            public TWorld World { get; }

            /// <summary>Acquires the pooled resource slot so the scenario runs against its cloned database.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>A task that completes when the slot lane is ready.</returns>
            /// <exception cref="ObjectDisposedException">The context has already been disposed.</exception>
            public async Task AcquireAsync(CancellationToken cancellationToken = default)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                if (_slot is null || _acquired)
                {
                    return;
                }

                await _slot.AcquireAsync(cancellationToken).ConfigureAwait(false);
                _acquired = true;
            }

            /// <summary>Arranges the world through its builders, seeds, and fixtures.</summary>
            /// <param name="arrange">The arrangement, written against the Given scope.</param>
            /// <returns>A task that completes when the world is arranged.</returns>
            /// <exception cref="ArgumentNullException">The arrangement is null.</exception>
            /// <exception cref="ObjectDisposedException">The context has already been disposed.</exception>
            public async Task Given(Func<IGivenScope<TWorld>, Task> arrange)
            {
                ArgumentNullException.ThrowIfNull(arrange);
                ObjectDisposedException.ThrowIf(_disposed, this);

                await arrange(new GivenScope<TWorld>(World)).ConfigureAwait(false);
            }

            /// <summary>Takes the single proved act and keeps the result it returns for the Then phase.</summary>
            /// <typeparam name="TResult">The result type the act returns.</typeparam>
            /// <param name="act">The one command, query, or outbox act, written against the When scope.</param>
            /// <returns>The result the act returned.</returns>
            /// <exception cref="ArgumentNullException">The act is null.</exception>
            /// <exception cref="ObjectDisposedException">The context has already been disposed.</exception>
            public async Task<TResult> When<TResult>(Func<IWhenScope<TWorld>, Task<TResult>> act)
            {
                ArgumentNullException.ThrowIfNull(act);
                ObjectDisposedException.ThrowIf(_disposed, this);

                var result = await act(new WhenScope<TWorld>(World, _outbox)).ConfigureAwait(false);
                _result = result;
                _hasResult = true;
                return result;
            }

            /// <summary>Takes the single proved act when the act returns no result to assert on.</summary>
            /// <param name="act">The one command, query, or outbox act, written against the When scope.</param>
            /// <returns>A task that completes when the act has run.</returns>
            /// <exception cref="ArgumentNullException">The act is null.</exception>
            /// <exception cref="ObjectDisposedException">The context has already been disposed.</exception>
            public async Task When(Func<IWhenScope<TWorld>, Task> act)
            {
                ArgumentNullException.ThrowIfNull(act);
                ObjectDisposedException.ThrowIf(_disposed, this);

                await act(new WhenScope<TWorld>(World, _outbox)).ConfigureAwait(false);
                _result = null;
                _hasResult = false;
            }

            /// <summary>Asserts on the When result, on queried world state, and on staged outbox events.</summary>
            /// <param name="assert">The assertions, written against the Then scope.</param>
            /// <returns>A task that completes when every assertion has passed.</returns>
            /// <exception cref="ArgumentNullException">The assertions are null.</exception>
            /// <exception cref="ObjectDisposedException">The context has already been disposed.</exception>
            public async Task Then(Func<IThenScope<TWorld>, Task> assert)
            {
                ArgumentNullException.ThrowIfNull(assert);
                ObjectDisposedException.ThrowIf(_disposed, this);

                await assert(new ThenScope<TWorld>(World, _outbox, _result, _hasResult)).ConfigureAwait(false);
            }

            /// <summary>Returns the borrowed slot lane and disposes a disposable world, once only.</summary>
            /// <returns>A task that completes when the slot and the world are released.</returns>
            public async ValueTask DisposeAsync()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;

                if (_slot is not null && _acquired)
                {
                    _acquired = false;
                    await _slot.DisposeAsync().ConfigureAwait(false);
                }

                if (World is IAsyncDisposable asyncDisposable)
                {
                    await asyncDisposable.DisposeAsync().ConfigureAwait(false);
                }
                else if (World is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        }
        """;

    /// <summary>The fixed scenario runner text.</summary>
    private const string ScenarioRunnerTemplate = """
        /// <summary>
        ///     Runs one scenario through its Given, When, and Then phases inside one
        ///     pooled slot, disposing the context when the scenario body ends,
        ///     whether it passed or threw.
        /// </summary>
        /// <remarks>
        ///     Resource discipline: each run borrows one slot lane, so parallelism
        ///     stays bounded to what the host CPU and memory hold, and the lane
        ///     works against a database cloned from the template (a template clone,
        ///     or a fresh file with pooling off) that the dispose drops. Background
        ///     processors stay disabled during the run, so the outbox moves only
        ///     when the scenario delivers it. Delivery is deterministic, never
        ///     polled and never slept through: read the staged rows, deliver one
        ///     hop, drain to settled, redeliver one envelope, or read the dead
        ///     letters. The fixed shape is what the phase analyzers recognize:
        ///     assertions only in Then and no dispatch in Then (LS4002), one proved
        ///     act in When (LS4003), no handler or repository reached directly
        ///     outside Support plumbing (LS4004), no persistence context reached
        ///     directly outside Support (LS4005), no polling or sleep wait
        ///     (LS4006), no tautological or negated refusal assertion (LS4007), no
        ///     test method inside a Support folder (LS4008), closed test and support
        ///     naming (LS4009), and marked Arrange, Act, and Assert phases holding
        ///     an act and an assertion (LS4010). Assertion-scope reporting of Then
        ///     failures stays the runner's own discipline, not a phase rule.
        /// </remarks>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public static class ScenarioRunner
        {
            /// <summary>Runs one scenario body against one world inside one acquired slot.</summary>
            /// <typeparam name="TWorld">The scenario world type.</typeparam>
            /// <param name="world">The world the scenario arranges, acts on, and asserts about.</param>
            /// <param name="outbox">The outbox seam, or null when the scenario stages nothing.</param>
            /// <param name="scenario">The scenario body, written against the context phases.</param>
            /// <param name="slot">The pooled resource slot, or null when the scenario borrows no lane.</param>
            /// <param name="cancellationToken">The cancellation token for acquiring the slot.</param>
            /// <returns>A task that completes when the scenario and the disposal have run.</returns>
            /// <exception cref="ArgumentNullException">The scenario body is null.</exception>
            public static async Task RunAsync<TWorld>(
                TWorld world,
                IOutboxTestHarness? outbox,
                Func<ScenarioContext<TWorld>, Task> scenario,
                IScenarioResourceSlot? slot = null,
                CancellationToken cancellationToken = default)
            {
                ArgumentNullException.ThrowIfNull(scenario);

                await using var context = new ScenarioContext<TWorld>(world, outbox, slot);
                await context.AcquireAsync(cancellationToken).ConfigureAwait(false);
                await scenario(context).ConfigureAwait(false);
            }
        }
        """;

    /// <summary>The fixed outbox test harness self-check text.</summary>
    private const string OutboxTestHarnessSelfCheckTemplate = """
        /// <summary>
        ///     The built-in runtime self-check for an outbox test harness: it proves the
        ///     harness reads real persisted envelopes instead of a no-op stub, by reading
        ///     the staged envelopes twice, draining, and folding the counts together.
        /// </summary>
        /// <remarks>
        ///     A stub that returns empty reads, zero counts, and no dead letters passes on
        ///     an empty store exactly like a real harness, so the check also requires every
        ///     read to stay stable across calls, every envelope to carry a real message
        ///     identifier, contract name, and payload text, and the drained count to
        ///     account for every envelope that left the staged set. A harness that invents
        ///     fresh envelopes per call, drops staged rows silently, or reports a drain
        ///     count matching nothing it read fails here.
        /// </remarks>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public static class OutboxTestHarnessSelfCheck
        {
            /// <summary>Verifies the harness reads persisted envelopes consistently and drains them honestly.</summary>
            /// <typeparam name="TEvent">The staged event type.</typeparam>
            /// <param name="harness">The outbox test harness under check.</param>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The number of envelopes the drain delivered.</returns>
            /// <exception cref="ArgumentNullException">The harness is null.</exception>
            /// <exception cref="InvalidOperationException">The harness reads inconsistently, or its drain count does not account for the envelopes it read.</exception>
            public static async Task<int> VerifyReadsPersistedEnvelopesAsync<TEvent>(
                IOutboxTestHarness harness,
                CancellationToken cancellationToken = default)
            {
                ArgumentNullException.ThrowIfNull(harness);

                var first = await harness.ReadStagedAsync<TEvent>(null, cancellationToken).ConfigureAwait(false);
                var second = await harness.ReadStagedAsync<TEvent>(null, cancellationToken).ConfigureAwait(false);
                var deadBefore = await harness.ReadDeadLettersAsync<TEvent>(cancellationToken).ConfigureAwait(false);

                RequireStable(first, second);
                RequireRealStaged(first);
                RequireRealDeadLetters(deadBefore);

                var drained = await harness.DrainToSettledAsync(cancellationToken).ConfigureAwait(false);
                var remaining = await harness.ReadStagedAsync<TEvent>(null, cancellationToken).ConfigureAwait(false);
                var deadAfter = await harness.ReadDeadLettersAsync<TEvent>(cancellationToken).ConfigureAwait(false);

                RequireRealStaged(remaining);
                RequireRealDeadLetters(deadAfter);

                var removed = first.Count - remaining.Count;
                var deadDelta = deadAfter.Count - deadBefore.Count;

                if (drained < 0 || (removed != drained && removed != drained + deadDelta))
                {
                    throw new InvalidOperationException(
                        $"The outbox harness drain reported {drained} delivered envelope(s), but {removed} staged envelope(s) left the staged set "
                        + $"and {deadDelta} dead letter(s) arrived; the harness does not read real persisted envelopes, or its drain count is a no-op stub.");
                }

                return drained;
            }

            /// <summary>Requires two staged reads to hold the same envelopes in the same order.</summary>
            /// <typeparam name="TEvent">The staged event type.</typeparam>
            /// <param name="first">The first staged read.</param>
            /// <param name="second">The second staged read.</param>
            /// <exception cref="InvalidOperationException">The two reads disagree.</exception>
            private static void RequireStable<TEvent>(
                IReadOnlyList<StagedEnvelope<TEvent>> first,
                IReadOnlyList<StagedEnvelope<TEvent>> second)
            {
                if (first.Count != second.Count)
                {
                    throw new InvalidOperationException(
                        $"The outbox harness read {first.Count} staged envelope(s) and then {second.Count} without a delivery between the reads; a harness reading persisted rows reads the same rows twice.");
                }

                for (var index = 0; index < first.Count; index++)
                {
                    if (first[index].MessageId != second[index].MessageId
                        || !string.Equals(first[index].ContractName, second[index].ContractName, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            "The outbox harness returned different staged envelopes on two reads with no delivery between them; a harness reading persisted rows returns the same envelopes twice.");
                    }
                }
            }

            /// <summary>Requires every staged envelope to carry a real identifier, contract name, and payload text.</summary>
            /// <typeparam name="TEvent">The staged event type.</typeparam>
            /// <param name="envelopes">The staged envelopes under check.</param>
            /// <exception cref="InvalidOperationException">An envelope carries no real persisted identity.</exception>
            private static void RequireRealStaged<TEvent>(IReadOnlyList<StagedEnvelope<TEvent>> envelopes)
            {
                foreach (var envelope in envelopes)
                {
                    if (envelope.MessageId == Guid.Empty
                        || string.IsNullOrWhiteSpace(envelope.ContractName)
                        || string.IsNullOrWhiteSpace(envelope.RawPayloadJson))
                    {
                        throw new InvalidOperationException(
                            "The outbox harness returned a staged envelope with no message identifier, contract name, or payload text; a harness reading persisted rows returns the row as staged.");
                    }
                }
            }

            /// <summary>Requires every dead letter to carry a real identifier and contract name.</summary>
            /// <typeparam name="TEvent">The dead-lettered event type.</typeparam>
            /// <param name="envelopes">The dead letters under check.</param>
            /// <exception cref="InvalidOperationException">A dead letter carries no real persisted identity.</exception>
            private static void RequireRealDeadLetters<TEvent>(IReadOnlyList<DeadLetterEnvelope<TEvent>> envelopes)
            {
                foreach (var envelope in envelopes)
                {
                    if (envelope.MessageId == Guid.Empty
                        || string.IsNullOrWhiteSpace(envelope.ContractName))
                    {
                        throw new InvalidOperationException(
                            "The outbox harness returned a dead letter with no message identifier or contract name; a harness reading persisted rows returns the row as dead-lettered.");
                    }
                }
            }
        }
        """;

    /// <summary>The fixed template-clone web application factory text.</summary>
    private const string TemplateCloneWebApplicationFactoryTemplate = """
        /// <summary>
        ///     A per-class <see cref="WebApplicationFactory{TEntryPoint}"/> base that clones the migrated
        ///     template database into one unique file per factory instance, so parallel test classes never
        ///     share one SQLite file. One test class creates one factory, acquires it once as its scenario
        ///     resource slot, and disposes it with the class; the clone file is dropped on dispose.
        /// </summary>
        /// <remarks>
        ///     The clone connection string carries Pooling=False, so no pooled connection keeps the clone
        ///     file locked across classes. Acquire performs one file copy of the template; it never polls
        ///     and never sleeps. A derived factory names its template database path and may override the
        ///     connection string key, the clone connection string, and the factory configuration.
        /// </remarks>
        /// <typeparam name="TEntryPoint">The web application entry point type of the product under test.</typeparam>
        /// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
        public abstract class TemplateCloneWebApplicationFactory<TEntryPoint> : WebApplicationFactory<TEntryPoint>, IScenarioResourceSlot
            where TEntryPoint : class
        {
            private string? _clonePath;
            private bool _acquired;

            /// <summary>The path of the migrated template database every factory instance clones.</summary>
            protected abstract string TemplateDatabasePath { get; }

            /// <summary>The configuration key that carries the clone connection string to the application.</summary>
            protected virtual string ConnectionStringKey => "ConnectionStrings:Default";

            /// <summary>The path of this instance clone database file, or null before the factory is acquired.</summary>
            public string? ClonePath => _clonePath;

            /// <summary>Clones the template database into this instance unique file, once only.</summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>A task that completes when the clone file is ready.</returns>
            public async Task AcquireAsync(CancellationToken cancellationToken = default)
            {
                if (_acquired)
                {
                    return;
                }

                _clonePath = Path.Combine(Path.GetTempPath(), "litespec-scenario-" + Guid.NewGuid().ToString("N") + ".db");

                await using (var source = new FileStream(TemplateDatabasePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
                await using (var target = new FileStream(_clonePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                {
                    await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
                }

                _acquired = true;
            }

            /// <summary>The connection string of one clone file, with pooling off so the file never stays locked by a pooled connection.</summary>
            /// <param name="clonePath">The clone database file path.</param>
            /// <returns>The clone connection string.</returns>
            protected virtual string CloneConnectionString(string clonePath) =>
                "Data Source=" + clonePath + ";Pooling=False";

            /// <summary>Points the application at this instance clone database under the Testing environment.</summary>
            /// <param name="builder">The web host builder.</param>
            protected override void ConfigureWebApplication(IWebHostBuilder builder)
            {
                builder.UseEnvironment("Testing");

                if (_clonePath is not null)
                {
                    var connectionString = CloneConnectionString(_clonePath);
                    builder.ConfigureAppConfiguration((context, configuration) => configuration.AddInMemoryCollection(
                        new Dictionary<string, string?> { [ConnectionStringKey] = connectionString }));
                }

                ConfigureFactory(builder);
            }

            /// <summary>Applies factory configuration beyond the clone database; the base implementation adds nothing.</summary>
            /// <param name="builder">The web host builder.</param>
            protected virtual void ConfigureFactory(IWebHostBuilder builder)
            {
            }

            /// <summary>Disposes the factory and drops the clone database file.</summary>
            /// <returns>A completed task.</returns>
            public ValueTask DisposeAsync()
            {
                Dispose();
                return default;
            }

            /// <summary>Drops the clone database file when the factory is disposed.</summary>
            /// <param name="disposing">Whether managed disposal runs.</param>
            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);

                if (disposing && _clonePath is not null && File.Exists(_clonePath))
                {
                    File.Delete(_clonePath);
                    _clonePath = null;
                }
            }
        }
        """;

}
