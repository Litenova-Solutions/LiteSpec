using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the generated projector of every read model the records declare: one
///     sealed non-partial <c>IEventHandler&lt;TEvent&gt;</c> class per source event,
///     also an <c>IEnrichedProjection</c>, one generated file per handler under
///     <c>ReadModels/{Plural}/Projections/{HandlerName}.generated.cs</c>, applying each
///     field's <c>from</c> mapping with its <c>accumulate</c> rule (<c>latest</c>,
///     <c>sum</c> or <c>count</c>), clearing fields the event erases through
///     <c>erasedBy</c>, and deleting the row when the event is named in
///     <c>removedBy</c>. Marten targets project through the document session; EF
///     Core targets project through the single product <c>DbContext</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ReadModelProjectorsRenderer
{
    /// <summary>The closed persistence dialects for read-model-projector targets.</summary>
    private static readonly HashSet<string> SupportedDialects = new(StringComparer.Ordinal)
    {
        "efcore",
        "marten",
    };

    /// <summary>Supported <c>accumulate</c> values of a read-model field.</summary>
    private static readonly HashSet<string> SupportedAccumulate = new(StringComparer.Ordinal)
    {
        "latest",
        "sum",
        "count",
    };

    /// <summary>The field types a <c>sum</c> accumulation adds, before any nullable marker.</summary>
    private static readonly HashSet<string> SummableTypes = new(StringComparer.Ordinal)
    {
        "int",
        "long",
        "decimal",
        "double",
        "float",
        "Money",
    };

    /// <summary>One field the projector copies, accumulates or erases.</summary>
    /// <param name="FieldName">The field name as the read-model record writes it.</param>
    /// <param name="PropertyName">The document property the field renders as.</param>
    /// <param name="CSharpType">The document field type.</param>
    /// <param name="FromEventId">The source event identifier of the <c>from</c> mapping, or null when the field names none.</param>
    /// <param name="SourceFieldName">The published field the value is copied from, or null.</param>
    /// <param name="Accumulate">How arrivals accumulate: latest, sum or count.</param>
    /// <param name="ErasedByEventId">The event whose arrival erases the field, or null.</param>
    public sealed record FieldProjection(
        string FieldName,
        string PropertyName,
        string CSharpType,
        string? FromEventId,
        string? SourceFieldName,
        string Accumulate,
        string? ErasedByEventId);

    /// <summary>One resolved source event of a projector, with the handler class that answers it.</summary>
    /// <param name="EventId">The source event identifier.</param>
    /// <param name="EventType">The contract event type name.</param>
    /// <param name="EventNamespace">The namespace the event type lives in.</param>
    /// <param name="HandlerName">The sealed handler class name answering the event.</param>
    /// <param name="KeyValueExpression">The C# expression over the event yielding the document identity.</param>
    /// <param name="IdentityExpression">The C# expression over the event yielding its unique event identity, or null when the event carries none.</param>
    /// <param name="SourceVersionExpression">The C# expression over the event yielding its numeric source version, or null when the event carries none.</param>
    public sealed record EventHandlerSpec(
        string EventId,
        string EventType,
        string EventNamespace,
        string HandlerName,
        string KeyValueExpression,
        string? IdentityExpression = null,
        string? SourceVersionExpression = null);

    /// <summary>One constructor parameter of the read-model document, in document order.</summary>
    /// <param name="Type">The parameter type.</param>
    /// <param name="Name">The parameter name in PascalCase.</param>
    public sealed record ProjectorParameter(string Type, string Name);

    /// <summary>The resolved projector specification for one read-model record.</summary>
    /// <param name="RecordId">The read-model identifier the projector implements.</param>
    /// <param name="Name">The read-model name in kebab-case.</param>
    /// <param name="Module">The owning module name in kebab-case.</param>
    /// <param name="Summary">The meaning the read-model record states.</param>
    /// <param name="Parameters">The document parameters in declaration order.</param>
    /// <param name="HasSyntheticId">Whether the first parameter is a synthetic identity the document does not declare as a field.</param>
    /// <param name="HasSyntheticVersion">Whether the last parameter is the synthetic Version concurrency property.</param>
    /// <param name="Fields">The field projections in record order.</param>
    /// <param name="RemovedByEventIds">The event identifiers whose arrival removes the row.</param>
    /// <param name="Events">The resolved source events in declaration order.</param>
    /// <param name="UseEfCore">Whether the projector writes through EF Core instead of the Marten session.</param>
    /// <param name="UseClassStyle">Whether the document renders as a class, so updates call <c>ApplyUpdate</c> on the tracked instance.</param>
    /// <param name="DbContextType">The EF Core DbContext type name when <paramref name="UseEfCore" /> is true.</param>
    /// <param name="DbContextNamespace">The namespace holding <paramref name="DbContextType" />, or null when none is needed.</param>
    /// <param name="KeyCreationExpressions">The creation expressions over <c>id</c> for declared key-carrying fields when an event does not feed them directly, keyed by property name.</param>
    /// <param name="ReadModelNamespace">Optional namespace holding the read-model document when it differs from the projector's namespace (for separate Contracts projects).</param>
    /// <param name="KeyNamespace">Optional namespace holding the read-model's keyed aggregate typed identifier.</param>
    /// <param name="TypedFields">Optional typed fields preserving <c>Identifies</c> metadata for resolving typed identifier usings.</param>
    /// <param name="Persistence">The resolved closed persistence binding, when known. A PostgreSQL EF Core binding renders the idempotent unique-insert race handling.</param>
    public sealed record ReadModelProjector(
        string RecordId,
        string Name,
        string Module,
        string Summary,
        IReadOnlyList<ProjectorParameter> Parameters,
        bool HasSyntheticId,
        bool HasSyntheticVersion,
        IReadOnlyList<FieldProjection> Fields,
        IReadOnlyList<string> RemovedByEventIds,
        IReadOnlyList<EventHandlerSpec> Events,
        bool UseEfCore,
        bool UseClassStyle,
        string? DbContextType = null,
        string? DbContextNamespace = null,
        IReadOnlyDictionary<string, string>? KeyCreationExpressions = null,
        string? ReadModelNamespace = null,
        string? KeyNamespace = null,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? TypedFields = null,
        PersistenceResolution? Persistence = null);

    /// <summary>One resolved source event: its type, its namespace and its typed fields.</summary>
    /// <param name="TypeName">The contract event type name.</param>
    /// <param name="Namespace">The namespace the event type lives in.</param>
    /// <param name="Fields">The typed fields the event carries.</param>
    private sealed record ResolvedEvent(
        string TypeName,
        string Namespace,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> Fields);

    /// <summary>
    ///     Renders one read-model event handler as C#: one sealed non-partial
    ///     <c>IEventHandler&lt;TEvent&gt;</c> enricher for the one source event the
    ///     handler answers, loading the document by the key the event carries,
    ///     creating it from the fields the event feeds, applying the latest, sum
    ///     and count updates and the erasures the event names, deleting the row on
    ///     a removal event, and storing through the Marten session or the EF Core
    ///     context. Each handler renders into its own generated file, so a
    ///     hand-written projection suppresses only the handler it replaces.
    /// </summary>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event and its handler class name.</param>
    /// <param name="namespace">The C# namespace of the projector file.</param>
    /// <param name="projectModel">Optional project model resolving typed identifier placement.</param>
    /// <param name="target">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderHandlerDotnet(ReadModelProjector projector, EventHandlerSpec handler, string @namespace, ProjectModel? projectModel = null, SyncTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(projector);
        ArgumentNullException.ThrowIfNull(handler);
        var lines = new List<string>();
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Events.Abstractions",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            projector.UseEfCore ? "Microsoft.EntityFrameworkCore" : "Marten",
        };
        var typeFields = projector.TypedFields is { Count: > 0 }
            ? projector.TypedFields
            : projector.Parameters
                .Select(parameter => new DomainEventsRenderer.DomainEventField(parameter.Name, parameter.Type))
                .ToList();
        usings.UnionWith(projectModel is not null
            ? SyncPlan.FieldUsingsOf(typeFields, @namespace, projectModel, target)
            : SyncPlan.FieldUsingsOf(typeFields, @namespace));

        if (projector.KeyNamespace is { Length: > 0 }
            && !string.Equals(projector.KeyNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(projector.KeyNamespace);
        }

        if (projector.ReadModelNamespace is { Length: > 0 }
            && !string.Equals(projector.ReadModelNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(projector.ReadModelNamespace);
        }

        if (!string.Equals(handler.EventNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(handler.EventNamespace);
        }

        var dbContextType = projector.DbContextType;
        var dbContextNamespace = projector.DbContextNamespace;

        if (projector.UseEfCore && string.IsNullOrEmpty(dbContextType) && projectModel is not null)
        {
            (dbContextType, dbContextNamespace) = PlatformTypeLocator.ResolveProductDbContext(projectModel, @namespace.Split('.')[0]);
        }

        var handlePostgreSqlUniqueInsertRace = HandlesPostgreSqlUniqueInsertRace(projector, projectModel, target);

        if (handlePostgreSqlUniqueInsertRace)
        {
            usings.Add("Npgsql");
        }

        if (projector.UseEfCore
            && dbContextNamespace is { Length: > 0 } contextNamespace
            && !string.Equals(contextNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(contextNamespace);
        }

        var includeEnrichedProjection = true;

        if (projectModel is not null)
        {
            const string missingSentinel = "__missing__";
            var enrichedNamespace = ResolveEnrichedProjectionNamespace(projectModel, @namespace, dbContextNamespace, missingSentinel);

            if (!string.Equals(enrichedNamespace, missingSentinel, StringComparison.Ordinal))
            {
                if (!string.Equals(enrichedNamespace, @namespace, StringComparison.Ordinal))
                {
                    usings.Add(enrichedNamespace);
                }
            }
            else if (PersistenceRegistryRenderer.HasPlatformProject(projectModel, @namespace))
            {
                includeEnrichedProjection = false;
            }
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        AddHandler(lines, projector, handler, includeEnrichedProjection, dbContextType, handlePostgreSqlUniqueInsertRace);

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), @namespace);

        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (trimmedUsings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.AddRange(lines);
        return string.Join('\n', fileLines) + "\n";
    }

    /// <summary>Whether the projector writes through EF Core on PostgreSQL, so a concurrent unique-insert race on the read-model key must be handled idempotently. The projector's resolved persistence binding wins when stated; otherwise the binding resolves from the project model and sync target.</summary>
    /// <param name="projector">The projector specification.</param>
    /// <param name="projectModel">Optional project model resolving the persistence binding.</param>
    /// <param name="target">Optional sync target whose declared dialect must agree with the project ORM.</param>
    /// <returns>True when PostgreSQL EF Core persistence is selected; otherwise false.</returns>
    private static bool HandlesPostgreSqlUniqueInsertRace(ReadModelProjector projector, ProjectModel? projectModel, SyncTarget? target)
    {
        if (projector.Persistence is not null)
        {
            return projector.Persistence is { IsPostgreSql: true, IsEfCore: true };
        }

        if (projectModel is null)
        {
            return false;
        }

        var persistence = PersistenceResolution.Resolve(projectModel, target);

        return persistence.IsPostgreSql && persistence.IsEfCore;
    }

    /// <summary>Adds one sealed event handler class of the projector.</summary>
    /// <param name="lines">The output lines to append the handler to.</param>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event and its handler class name.</param>
    /// <param name="includeEnrichedProjection">Whether to include the <c>IEnrichedProjection</c> marker interface on the generated handler.</param>
    /// <param name="dbContextType">The resolved EF Core DbContext type name, or null to fall back to the module DbContext name.</param>
    /// <param name="handlePostgreSqlUniqueInsertRace">Whether a PostgreSQL unique-insert race on creation is handled idempotently.</param>
    private static void AddHandler(List<string> lines, ReadModelProjector projector, EventHandlerSpec handler, bool includeEnrichedProjection, string? dbContextType, bool handlePostgreSqlUniqueInsertRace)
    {
        var pascal = SyncNaming.ModulePascal(projector.Name);
        var variable = CamelOf(pascal);
        var kebab = Naming.Kebab(projector.Name);
        var fromFields = projector.Fields
            .Where(field => string.Equals(field.FromEventId, handler.EventId, StringComparison.Ordinal))
            .ToList();
        var isRemoval = projector.RemovedByEventIds.Contains(handler.EventId, StringComparer.Ordinal);
        var hasLatestUpdate = !isRemoval && HasLatestUpdate(projector, handler);
        var hasLastAppliedEventId = HasParameter(projector, "LastAppliedEventId");
        var hasLastSourceVersion = HasParameter(projector, "LastSourceVersion");

        lines.AddRange(SyncNaming.XmlDocLines(
            $"Projects the {kebab} read model from the {handler.EventType} event ({handler.EventId}).",
            ""));
        lines.Add(SyncNaming.ImplementsLine(projector.RecordId, "projection"));
        var interfaces = includeEnrichedProjection
            ? $"IEventHandler<{handler.EventType}>, IEnrichedProjection"
            : $"IEventHandler<{handler.EventType}>";
        lines.Add($"internal sealed class {handler.HandlerName} : {interfaces}");
        lines.Add("{");
        AddConstructorOf(lines, projector, handler, dbContextType);

        lines.Add("");
        lines.Add($"    /// <summary>Handles the {SyncNaming.EscapeXml(handler.EventType)}: projects the {SyncNaming.EscapeXml(kebab)} read model from the event.</summary>");
        lines.Add("    /// <param name=\"event\">The event the projector answers.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>A task.</returns>");
        lines.Add($"    public async Task HandleAsync({handler.EventType} @event, CancellationToken cancellationToken)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(@event);");
        lines.Add("");
        lines.Add($"        var id = {handler.KeyValueExpression};");
        lines.Add(projector.UseEfCore
            ? $"        var {variable} = await _dbContext.Set<{pascal}>().FindAsync(new object[] {{ id }}, cancellationToken).ConfigureAwait(false);"
            : $"        var {variable} = await _session.LoadAsync<{pascal}>(id, cancellationToken).ConfigureAwait(false);");
        lines.Add("        var eventIdentity = ResolveEventIdentity(@event);");
        lines.Add("        var sourceVersion = ResolveSourceVersion(@event);");
        lines.Add("        var shouldSkip = false;");

        if (hasLastAppliedEventId)
        {
            lines.Add($"        if ({variable} is not null && eventIdentity is not null && string.Equals({variable}.LastAppliedEventId, eventIdentity, StringComparison.Ordinal))");
            lines.Add("        {");
            lines.Add("            shouldSkip = true;");
            lines.Add("        }");
        }

        lines.Add("");
        lines.Add("        if (shouldSkip)");
        lines.Add("        {");
        lines.Add("            return;");
        lines.Add("        }");
        lines.Add("");

        if (isRemoval)
        {
            AddReturnWhenNull(lines, variable);
            lines.Add("");
            AddPersistRemovalOf(lines, projector, pascal, variable, "        ");
            lines.Add("        return;");
            lines.Add("    }");
            AddIdempotencyHooks(lines, handler, pascal, hasLatestUpdate, hasLastSourceVersion);
            lines.Add("}");
            return;
        }

        if (fromFields.Count == 0)
        {
            AddReturnWhenNull(lines, variable);
            lines.Add("");
        }
        else
        {
            AddCreationOf(lines, projector, handler, pascal, variable, handlePostgreSqlUniqueInsertRace);
        }

        AddUpdateOf(lines, projector, handler, pascal, variable, hasLatestUpdate);
        lines.Add("    }");
        AddIdempotencyHooks(lines, handler, pascal, hasLatestUpdate, hasLastSourceVersion);
        lines.Add("}");
    }

    /// <summary>Adds the session or context field and constructor of one handler class.</summary>
    /// <param name="lines">The output lines to append the members to.</param>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event and its handler class name.</param>
    /// <param name="dbContextType">The resolved EF Core DbContext type name, or null to fall back to the module DbContext name.</param>
    private static void AddConstructorOf(List<string> lines, ReadModelProjector projector, EventHandlerSpec handler, string? dbContextType)
    {
        if (projector.UseEfCore)
        {
            var contextType = dbContextType
                ?? SyncNaming.ModulePascal(projector.Module) + "DbContext";
            lines.Add("    /// <summary>The EF Core database context the projector reads and writes through.</summary>");
            lines.Add($"    private readonly {contextType} _dbContext;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{handler.HandlerName}\"/> class.</summary>");
            lines.Add("    /// <param name=\"dbContext\">The EF Core database context.</param>");
            lines.Add($"    public {handler.HandlerName}({contextType} dbContext)");
            lines.Add("    {");
            lines.Add("        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));");
            lines.Add("    }");
        }
        else
        {
            lines.Add("    /// <summary>The Marten document session the projector loads and stores through.</summary>");
            lines.Add("    private readonly IDocumentSession _session;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{handler.HandlerName}\"/> class.</summary>");
            lines.Add("    /// <param name=\"session\">The Marten document session.</param>");
            lines.Add($"    public {handler.HandlerName}(IDocumentSession session)");
            lines.Add("    {");
            lines.Add("        _session = session ?? throw new ArgumentNullException(nameof(session));");
            lines.Add("    }");
        }
    }

    /// <summary>Adds the guard that returns from the handler when no document carries the key.</summary>
    /// <param name="lines">The output lines to append the guard to.</param>
    /// <param name="variable">The document variable name.</param>
    private static void AddReturnWhenNull(List<string> lines, string variable)
    {
        lines.Add($"        if ({variable} is null)");
        lines.Add("        {");
        lines.Add("            return;");
        lines.Add("        }");
    }

    /// <summary>Adds the creation path of one handler: when no document carries the key, a new document built from the event is stored and the handler returns.</summary>
    /// <param name="lines">The output lines to append the creation path to.</param>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="variable">The document variable name.</param>
    /// <param name="handlePostgreSqlUniqueInsertRace">Whether a PostgreSQL unique-insert race on creation is handled idempotently.</param>
    private static void AddCreationOf(
        List<string> lines,
        ReadModelProjector projector,
        EventHandlerSpec handler,
        string pascal,
        string variable,
        bool handlePostgreSqlUniqueInsertRace)
    {
        lines.Add($"        if ({variable} is null)");
        lines.Add("        {");
        lines.Add($"            {variable} = new {pascal}({string.Join(", ", CreationArgumentsOf(projector, handler))});");
        AddPersistNewOf(lines, projector, handler, pascal, variable, "            ", handlePostgreSqlUniqueInsertRace);
        lines.Add("            return;");
        lines.Add("        }");
        lines.Add("");
    }

    /// <summary>Adds the update path of one handler: the fields the event feeds take their new values respecting source version order for <c>latest</c> fields, and the synthetic Version steps up.</summary>
    /// <param name="lines">The output lines to append the update path to.</param>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="variable">The document variable name.</param>
    /// <param name="hasLatestUpdate">Whether this handler updates at least one <c>latest</c> field.</param>
    private static void AddUpdateOf(
        List<string> lines,
        ReadModelProjector projector,
        EventHandlerSpec handler,
        string pascal,
        string variable,
        bool hasLatestUpdate)
    {
        var assignments = AssignmentsOf(projector, handler, variable);

        if (assignments.Count == 0)
        {
            lines.Add("        return;");
            return;
        }

        if (hasLatestUpdate)
        {
            lines.Add($"        var applyLatest = ShouldApplyLatest(@event, {variable}, sourceVersion);");
        }

        AddApplyUpdateOf(lines, projector, handler, pascal, variable, "        ");
    }

    /// <summary>Applies the update of one handler once to the loaded document and stores it: <c>ApplyUpdate</c> on the tracked instance for a class-style document, or a replacement attached as modified for an EF Core record replacement.</summary>
    /// <param name="lines">The output lines to append the update to.</param>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="variable">The loaded document variable name.</param>
    /// <param name="indent">The indentation of the update call.</param>
    /// <param name="applyLatestVariable">The name of the latest-order flag the update arguments read; the creation-race fallback passes a distinct name so its declaration never collides with the outer update scope.</param>
    private static void AddApplyUpdateOf(
        List<string> lines,
        ReadModelProjector projector,
        EventHandlerSpec handler,
        string pascal,
        string variable,
        string indent,
        string applyLatestVariable = "applyLatest")
    {
        if (projector.UseClassStyle)
        {
            var updateArguments = ConstructionArgumentsOf(projector, handler, variable, applyLatestVariable);

            if (projector.HasSyntheticId && updateArguments.Count > 0)
            {
                updateArguments.RemoveAt(0);
            }

            lines.Add($"{indent}{variable}.ApplyUpdate({string.Join(", ", updateArguments)});");
            AddPersistUpdatedOf(lines, projector, pascal, variable, indent);
            return;
        }

        var target = projector.UseEfCore ? "updated" : variable;
        var replacementArguments = ConstructionArgumentsOf(projector, handler, variable, applyLatestVariable);
        lines.Add(projector.UseEfCore
            ? $"{indent}var updated = new {pascal}({string.Join(", ", replacementArguments)});"
            : $"{indent}{variable} = new {pascal}({string.Join(", ", replacementArguments)});");
        AddPersistUpdatedOf(lines, projector, pascal, target, indent);
    }

    /// <summary>Stores a newly created document: through the Marten session and saved, or added to the EF Core context and saved. On PostgreSQL EF Core the insert is guarded: a concurrent writer that inserted the same key first surfaces as unique-violation <c>23505</c>, so the conflicting entry is detached, the existing row is reloaded, and the update path is applied once idempotently instead of failing the handler.</summary>
    /// <param name="lines">The output lines to append the store call to.</param>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event creating the document.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="variable">The document variable name.</param>
    /// <param name="indent">The indentation of the store call.</param>
    /// <param name="handlePostgreSqlUniqueInsertRace">Whether a PostgreSQL unique-insert race on creation is handled idempotently.</param>
    private static void AddPersistNewOf(
        List<string> lines,
        ReadModelProjector projector,
        EventHandlerSpec handler,
        string pascal,
        string variable,
        string indent,
        bool handlePostgreSqlUniqueInsertRace)
    {
        if (projector.UseEfCore)
        {
            lines.Add($"{indent}_dbContext.Set<{pascal}>().Add({variable});");

            if (!handlePostgreSqlUniqueInsertRace)
            {
                lines.Add($"{indent}await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);");
                return;
            }

            lines.Add($"{indent}try");
            lines.Add($"{indent}{{");
            lines.Add($"{indent}    await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);");
            lines.Add($"{indent}}}");
            lines.Add($"{indent}catch (DbUpdateException ex) when (ex.InnerException is PostgresException {{ SqlState: \"23505\" }})");
            lines.Add($"{indent}{{");
            lines.Add($"{indent}    _dbContext.Entry({variable}).State = EntityState.Detached;");
            lines.Add($"{indent}    {variable} = await _dbContext.Set<{pascal}>().FindAsync(new object[] {{ id }}, cancellationToken).ConfigureAwait(false);");

            if (AssignmentsOf(projector, handler, variable).Count > 0)
            {
                lines.Add($"{indent}    if ({variable} is not null)");
                lines.Add($"{indent}    {{");

                if (HasLatestUpdate(projector, handler))
                {
                    lines.Add($"{indent}        var applyLatestOnConflict = ShouldApplyLatest(@event, {variable}, sourceVersion);");
                }

                AddApplyUpdateOf(lines, projector, handler, pascal, variable, $"{indent}        ", "applyLatestOnConflict");
                lines.Add($"{indent}    }}");
            }

            lines.Add($"{indent}}}");
            return;
        }
        else
        {
            lines.Add($"{indent}_session.Store({variable});");
            lines.Add($"{indent}await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);");
        }
    }

    /// <summary>Stores an updated document: through the Marten session and saved, saved in place when EF Core tracks a class instance, or attached as modified when EF Core receives a record replacement.</summary>
    /// <param name="lines">The output lines to append the store call to.</param>
    /// <param name="projector">The projector specification.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="variable">The updated document variable name.</param>
    /// <param name="indent">The indentation of the store call.</param>
    private static void AddPersistUpdatedOf(
        List<string> lines,
        ReadModelProjector projector,
        string pascal,
        string variable,
        string indent)
    {
        if (projector.UseEfCore)
        {
            if (!projector.UseClassStyle)
            {
                lines.Add($"{indent}_dbContext.Set<{pascal}>().Attach({variable});");
                lines.Add($"{indent}_dbContext.Entry({variable}).State = EntityState.Modified;");
            }

            lines.Add($"{indent}await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);");
        }
        else
        {
            lines.Add($"{indent}_session.Store({variable});");
            lines.Add($"{indent}await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);");
        }
    }

    /// <summary>Commits the removal of one document: deleted through the Marten session and saved, or removed from the EF Core context and saved.</summary>
    /// <param name="lines">The output lines to append the removal call to.</param>
    /// <param name="projector">The projector specification.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="variable">The document variable name.</param>
    /// <param name="indent">The indentation of the removal call.</param>
    private static void AddPersistRemovalOf(
        List<string> lines,
        ReadModelProjector projector,
        string pascal,
        string variable,
        string indent)
    {
        if (projector.UseEfCore)
        {
            lines.Add($"{indent}_dbContext.Set<{pascal}>().Remove({variable});");
            lines.Add($"{indent}await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);");
        }
        else
        {
            lines.Add($"{indent}_session.Delete({variable});");
            lines.Add($"{indent}await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);");
        }
    }

    /// <summary>The constructor arguments of a newly created document: the identity from the event, the fields this event feeds, and Version 1.</summary>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <returns>The creation arguments in parameter order.</returns>
    private static List<string> CreationArgumentsOf(ReadModelProjector projector, EventHandlerSpec handler)
    {
        var arguments = new List<string>();
        var fieldIndex = 0;

        for (var index = 0; index < projector.Parameters.Count; index++)
        {
            if (projector.HasSyntheticId && index == 0)
            {
                arguments.Add("id");
                continue;
            }

            if (projector.HasSyntheticVersion && index == projector.Parameters.Count - 1)
            {
                arguments.Add("1");
                continue;
            }

            var field = projector.Fields[fieldIndex++];
            arguments.Add(CreationValueOf(projector, field, handler));
        }

        return arguments;
    }

    /// <summary>The creation value of one field on its first sighting event: the event value, one for a count, the resolved identity for a key-carrying field not fed by this event, or default.</summary>
    /// <param name="projector">The projector specification.</param>
    /// <param name="field">The field projection.</param>
    /// <param name="handler">The resolved source event creating the document.</param>
    /// <returns>The creation value expression.</returns>
    private static string CreationValueOf(ReadModelProjector projector, FieldProjection field, EventHandlerSpec handler)
    {
        if (string.Equals(field.FromEventId, handler.EventId, StringComparison.Ordinal)
            && !string.Equals(field.ErasedByEventId, handler.EventId, StringComparison.Ordinal))
        {
            return string.Equals(field.Accumulate, "count", StringComparison.Ordinal)
                ? "1"
                : $"@event.{SourcePropertyOf(field)}";
        }

        if (projector.KeyCreationExpressions is not null
            && projector.KeyCreationExpressions.TryGetValue(field.PropertyName, out var keyExpression))
        {
            return keyExpression;
        }

        if (!projector.HasSyntheticId && string.Equals(field.PropertyName, "Id", StringComparison.Ordinal))
        {
            return "id";
        }

        return IsNonNullableReferenceType(field.CSharpType) ? "default!" : "default";
    }

    /// <summary>Whether a rendered C# field type is a non-nullable reference type that needs <c>default!</c> on out-of-order creation.</summary>
    /// <param name="csharpType">The rendered C# type name.</param>
    /// <returns>True for non-nullable reference types such as string and read-only collections.</returns>
    private static bool IsNonNullableReferenceType(string csharpType) =>
        !string.IsNullOrEmpty(csharpType)
        && !csharpType.EndsWith('?')
        && (csharpType == "string"
            || csharpType.StartsWith("IReadOnlyList<", StringComparison.Ordinal)
            || csharpType.StartsWith("IReadOnlyDictionary<", StringComparison.Ordinal)
            || csharpType.StartsWith("IReadOnlySet<", StringComparison.Ordinal));

    /// <summary>The constructor arguments of a replacement document built from the loaded one: current values except the updates this event makes.</summary>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <param name="variable">The loaded document variable name.</param>
    /// <param name="applyLatestVariable">The name of the latest-order flag the updated values read.</param>
    /// <returns>The construction arguments in parameter order.</returns>
    private static List<string> ConstructionArgumentsOf(
        ReadModelProjector projector,
        EventHandlerSpec handler,
        string variable,
        string applyLatestVariable = "applyLatest")
    {
        var arguments = new List<string>();
        var fieldIndex = 0;

        for (var index = 0; index < projector.Parameters.Count; index++)
        {
            var parameter = projector.Parameters[index];

            if (projector.HasSyntheticId && index == 0)
            {
                arguments.Add($"{variable}.{parameter.Name}");
                continue;
            }

            if (projector.HasSyntheticVersion && index == projector.Parameters.Count - 1)
            {
                arguments.Add($"{variable}.{parameter.Name} + 1");
                continue;
            }

            var field = projector.Fields[fieldIndex++];
            arguments.Add(UpdateValueOf(field, handler, variable, applyLatestVariable) ?? $"{variable}.{field.PropertyName}");
        }

        return arguments;
    }

    /// <summary>The record update assignments of one event: erased fields to default, fed fields to their accumulated value, then the Version step.</summary>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <param name="variable">The loaded document variable name.</param>
    /// <returns>The assignments in field order, with the Version step last.</returns>
    private static List<string> AssignmentsOf(ReadModelProjector projector, EventHandlerSpec handler, string variable)
    {
        var assignments = new List<string>();

        foreach (var field in projector.Fields)
        {
            var value = UpdateValueOf(field, handler, variable);

            if (value is not null)
            {
                assignments.Add($"{field.PropertyName} = {value}");
            }
        }

        if (projector.HasSyntheticVersion)
        {
            assignments.Add($"Version = {variable}.Version + 1");
        }

        return assignments;
    }

    /// <summary>The updated value of one field under one event, or null when the event leaves the field unchanged. Erasure wins over a feed from the same event.</summary>
    /// <param name="field">The field projection.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <param name="variable">The loaded document variable name.</param>
    /// <param name="applyLatestVariable">The name of the latest-order flag the updated value reads.</param>
    /// <returns>The update expression, or null.</returns>
    private static string? UpdateValueOf(FieldProjection field, EventHandlerSpec handler, string variable, string applyLatestVariable = "applyLatest")
    {
        if (string.Equals(field.ErasedByEventId, handler.EventId, StringComparison.Ordinal))
        {
            return "default";
        }

        if (!string.Equals(field.FromEventId, handler.EventId, StringComparison.Ordinal))
        {
            return null;
        }

        var source = SourcePropertyOf(field);

        return field.Accumulate switch
        {
            "count" => $"{variable}.{field.PropertyName} + 1",
            "sum" when IsMoney(field.CSharpType) =>
                $"new Money({variable}.{field.PropertyName}.Amount + @event.{source}.Amount, {variable}.{field.PropertyName}.Currency)",
            "sum" => $"{variable}.{field.PropertyName} + @event.{source}",
            _ => $"{applyLatestVariable} ? @event.{source} : {variable}.{field.PropertyName}",
        };
    }

    /// <summary>Whether the handler updates at least one <c>latest</c> field not erased by the same event.</summary>
    /// <param name="projector">The projector specification.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <returns>True when a <c>latest</c> assignment is emitted; otherwise false.</returns>
    private static bool HasLatestUpdate(ReadModelProjector projector, EventHandlerSpec handler) =>
        projector.Fields.Any(field =>
            string.Equals(field.FromEventId, handler.EventId, StringComparison.Ordinal)
            && !string.Equals(field.ErasedByEventId, handler.EventId, StringComparison.Ordinal)
            && string.Equals(field.Accumulate, "latest", StringComparison.Ordinal));

    /// <summary>Whether the read model declares a parameter with the given PascalCase property name.</summary>
    /// <param name="projector">The projector specification.</param>
    /// <param name="name">The PascalCase property name.</param>
    /// <returns>True when the parameter exists; otherwise false.</returns>
    private static bool HasParameter(ReadModelProjector projector, string name) =>
        projector.Parameters.Any(parameter => string.Equals(parameter.Name, name, StringComparison.Ordinal));

    /// <summary>Adds the event-identity, source-version and latest-order helper methods to one handler class.</summary>
    /// <param name="lines">The output lines to append the members to.</param>
    /// <param name="handler">The resolved source event.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="hasLatestUpdate">Whether this handler updates at least one <c>latest</c> field.</param>
    /// <param name="hasLastSourceVersion">Whether the read model carries a <c>LastSourceVersion</c> property.</param>
    private static void AddIdempotencyHooks(
        List<string> lines,
        EventHandlerSpec handler,
        string pascal,
        bool hasLatestUpdate,
        bool hasLastSourceVersion)
    {
        lines.Add("");
        lines.Add($"    private string? ResolveEventIdentity({handler.EventType} @event) =>");
        lines.Add($"        {handler.IdentityExpression ?? "null"};");
        lines.Add("");
        lines.Add($"    private long? ResolveSourceVersion({handler.EventType} @event) =>");
        lines.Add($"        {handler.SourceVersionExpression ?? "null"};");

        if (hasLatestUpdate)
        {
            lines.Add("");
            lines.Add($"    private bool ShouldApplyLatest({handler.EventType} @event, {pascal} current, long? sourceVersion)");
            lines.Add("    {");
            lines.Add(hasLastSourceVersion
                ? "        var apply = sourceVersion is null || current.LastSourceVersion is null || sourceVersion.Value > current.LastSourceVersion.Value;"
                : "        var apply = true;");
            lines.Add("        return apply;");
            lines.Add("    }");
        }

    }

    /// <summary>Whether a field type is Money, before any nullable marker.</summary>
    /// <param name="csharpType">The field type.</param>
    /// <returns>True when the type is Money.</returns>
    private static bool IsMoney(string csharpType) =>
        string.Equals(csharpType.TrimEnd('?'), "Money", StringComparison.Ordinal);

    /// <summary>The PascalCase property name of the published field a projection copies from.</summary>
    /// <param name="field">The field projection.</param>
    /// <returns>The source property name.</returns>
    private static string SourcePropertyOf(FieldProjection field) =>
        SyncNaming.SanitizeConstName(field.SourceFieldName ?? string.Empty);

    /// <summary>The camelCase variable name of one PascalCase document type name.</summary>
    /// <param name="name">The PascalCase type name.</param>
    /// <returns>The camelCase form of the name.</returns>
    private static string CamelOf(string name) =>
        name.Length > 0 && char.IsLetter(name[0])
            ? char.ToLowerInvariant(name[0]) + name[1..]
            : name;

    /// <summary>
    ///     Collects one generated projector file per source-event handler of every
    ///     read-model record that names a source event, one file per handler under
    ///     <c>ReadModels/{Plural}/Projections/{HandlerName}.generated.cs</c> in the
    ///     read model's namespace. Suppression is per handler.
    ///     An unresolvable source event, an unknown <c>accumulate</c> value, a sum over
    ///     a field that cannot be added, or a key the event does not carry raises a
    ///     sync error and writes no projector for that read model.
    /// </summary>
    /// <param name="model">The built project model holding the read-model and event records.</param>
    /// <param name="target">The validated <c>read-model-projectors</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        if (target.PersistenceDialect is { Length: > 0 } dialect && !SupportedDialects.Contains(dialect))
        {
            errors.Add($"Sync target 'read-model-projectors' does not support persistence dialect '{dialect}'; use efcore or marten.");
            return;
        }

        PersistenceResolution persistence;

        try
        {
            persistence = PersistenceResolution.Resolve(model, target);
        }
        catch (InvalidOperationException exception)
        {
            errors.Add(exception.Message);
            return;
        }

        var useEfCore = persistence.IsEfCore;

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.ReadModel && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module
                ?? RecordPlacement.ModuleOf(record.File, model.Config)
                ?? home
                ?? name;

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var rootNamespace = moduleNamespace.Split('.')[0];
            var plural = Naming.PluralPascal(name);
            var pascal = SyncNaming.ModulePascal(name);
            var fields = DomainEventsRenderer.FieldsOf(record.Objects(RecordFields.Fields), pascal);
            var (keyType, keyNamespace, keyFields) = ReadModelsRenderer.KeyOf(record, module, moduleNamespace, fields, model, target);
            var readModel = new ReadModelsRenderer.ReadModel(
                record.Id,
                name,
                record.Field(RecordFields.Summary) ?? record.Title,
                fields,
                keyType,
                keyNamespace,
                keyFields,
                RequiresVersion: useEfCore,
                UseClassStyle: useEfCore);
            var parameters = ReadModelsRenderer.ParametersOf(readModel)
                .Select(parameter => new ProjectorParameter(parameter.Type, parameter.Name))
                .ToList();
            var hasSyntheticId = keyFields.Count > 0
                || (keyType is not null && !ReadModelsRenderer.CarriesKey(readModel));
            var hasSyntheticVersion = ReadModelsRenderer.HasSyntheticVersion(readModel);

            if (!TryBuildProjections(record, fields, parameters, hasSyntheticVersion, errors, out var projections))
            {
                continue;
            }

            var (keyFieldName, nameMatchedAggregateName, declaredKeyFromEventId, declaredKeyFromField) = NameMatchedKeyOf(record);
            InferNameMatchedProjections(model, module, projections, keyFieldName, nameMatchedAggregateName, declaredKeyFromEventId, declaredKeyFromField);

            var removedBy = record.Ids(RecordFields.RemovedBy)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            var eventIds = new List<string>();

            foreach (var projection in projections)
            {
                AddEventId(eventIds, projection.FromEventId);
                AddEventId(eventIds, projection.ErasedByEventId);
            }

            foreach (var removedId in removedBy)
            {
                AddEventId(eventIds, removedId);
            }

            if (eventIds.Count == 0)
            {
                continue;
            }

            var keyedBy = record.Field(RecordFields.KeyedBy);
            string? keyAggregateName = nameMatchedAggregateName;

            if (keyAggregateName is null
                && keyedBy is not null
                && Identifiers.TrySplit(keyedBy, out _, out _, out var keyName)
                && keyName.Length > 0)
            {
                keyAggregateName = keyName;
            }

            var handlers = new List<EventHandlerSpec>();
            var resolvedByEventId = new Dictionary<string, ResolvedEvent>(StringComparer.Ordinal);
            var seenTypes = new HashSet<string>(StringComparer.Ordinal);
            var resolvedAll = true;

            foreach (var eventId in eventIds)
            {
                var (resolved, resolveError) = ResolveEvent(model, target, rootNamespace, module, eventId, record.Id);

                if (resolveError is not null)
                {
                    errors.Add(resolveError);
                    resolvedAll = false;
                    break;
                }

                resolvedByEventId[eventId] = resolved!;

                var (keyExpression, keyError) = KeyExpressionOf(
                    resolved!,
                    keyType,
                    keyFields,
                    projections,
                    eventId,
                    pascal,
                    keyAggregateName,
                    record.Id,
                    keyFieldName,
                    declaredKeyFromEventId,
                    declaredKeyFromField);

                if (keyError is not null)
                {
                    errors.Add(keyError);
                    resolvedAll = false;
                    break;
                }

                if (seenTypes.Add(resolved!.TypeName))
                {
                    var handlerName = HandlerNameOf(pascal, resolved.TypeName);
                    if (handlers.Any(existing => string.Equals(existing.HandlerName, handlerName, StringComparison.Ordinal)))
                    {
                        handlerName = $"Project{pascal}On{resolved.TypeName}EventHandler";
                    }

                    handlers.Add(new EventHandlerSpec(
                        eventId,
                        resolved.TypeName,
                        resolved.Namespace,
                        handlerName,
                        keyExpression!,
                        IdentityExpressionOf(eventId, resolved),
                        SourceVersionExpressionOf(resolved)));
                }
            }

            if (resolvedAll)
            {
                foreach (var projection in projections)
                {
                    if (projection.FromEventId is not { Length: > 0 } fromEventId)
                    {
                        continue;
                    }

                    var resolved = resolvedByEventId[fromEventId];

                    if (!resolved.Fields.Any(field => SameField(field.Name, projection.SourceFieldName ?? string.Empty)))
                    {
                        errors.Add($"Read model '{record.Id}' field '{projection.FieldName}' takes from '{fromEventId}#{projection.SourceFieldName}', which names a field '{projection.SourceFieldName}' the event '{fromEventId}' does not publish.");
                        resolvedAll = false;
                        break;
                    }
                }
            }

            if (!resolvedAll)
            {
                continue;
            }

            var keyCreationExpressions = KeyCreationExpressionsOf(keyType, keyFields, hasSyntheticId, projections);
            var (dbContextType, dbContextNamespace) = useEfCore
                ? PlatformTypeLocator.ResolveProductDbContext(model, rootNamespace)
                : (null, null);
            var (_, readModelNamespace, _, _) = SyncPlan.ReadModelHomeOf(model, target, module, name);
            var projector = new ReadModelProjector(
                record.Id,
                name,
                module,
                record.Field(RecordFields.Summary) ?? record.Title,
                parameters,
                hasSyntheticId,
                hasSyntheticVersion,
                projections,
                removedBy,
                handlers,
                useEfCore,
                useEfCore,
                dbContextType,
                dbContextNamespace,
                keyCreationExpressions,
                readModelNamespace,
                keyNamespace,
                fields,
                Persistence: persistence);
            var folder = Path.Combine(
                SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module),
                "ReadModels",
                plural);
            var projectorNamespace = moduleNamespace + ".ReadModels." + plural;
            var bypass = SyncPlan.CurrentOptions.BypassSuppression;
            var candidates = bypass ? [] : HandWrittenCandidatesOf(folder);

            foreach (var handler in handlers)
            {
                var handlerTargetPath = Path.Combine(folder, "Projections", $"{handler.HandlerName}.generated.cs");

                if (!bypass && HandlerSuppressorOf(handler, candidates, folder, pascal) is { } suppressor)
                {
                    SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                        target.Kind,
                        module,
                        record.Id,
                        PathText.Relative(model.Config.Root, handlerTargetPath),
                        "suppressed",
                        PathText.Relative(model.Config.Root, suppressor.Path),
                        suppressor.Trigger,
                        $"Hand-written projection handling '{handler.EventType}' suppresses the generated handler '{handler.HandlerName}'."));
                    continue;
                }

                files.Add(new SyncPlan.SyncedFile(
                    handlerTargetPath,
                    RenderHandlerDotnet(projector, handler, projectorNamespace, model, target)));
            }
        }
    }

    /// <summary>The hand-written C# files of one read-model folder, parsed once, in path order: every non-generated file under the folder, honouring deleted paths.</summary>
    /// <param name="readModelFolder">The resolved <c>ReadModels/{Plural}</c> folder.</param>
    /// <returns>The parsed candidate files, or an empty list when the folder holds none or cannot be read.</returns>
    private static List<(string File, SyntaxNode Root)> HandWrittenCandidatesOf(string readModelFolder)
    {
        var candidates = new List<(string File, SyntaxNode Root)>();

        if (!Directory.Exists(readModelFolder))
        {
            return candidates;
        }

        List<string> paths;

        try
        {
            paths = Directory.EnumerateFiles(readModelFolder, "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    && !SyncPlan.IsDeletedPath(file))
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return candidates;
        }

        foreach (var path in paths)
        {
            var relative = Path.GetRelativePath(readModelFolder, path);
            var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

            if (segments.Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            try
            {
                candidates.Add((path, CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetRoot()));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // An unreadable candidate suppresses nothing.
            }
        }

        return candidates;
    }

    /// <summary>The hand-written suppressor replacing one generated handler, if one stands: a hand-written file declares the handler class name, the hand-written <c>{Pascal}Projector.cs</c> handles the handler's event, or a hand-written file under <c>Projections/</c> already handles the same event type for this read model.</summary>
    /// <param name="handler">The resolved source event and its handler class name.</param>
    /// <param name="candidates">The parsed hand-written files of the read-model folder.</param>
    /// <param name="readModelFolder">The resolved <c>ReadModels/{Plural}</c> folder.</param>
    /// <param name="pascal">The PascalCase read model type stem.</param>
    /// <returns>The suppressing file path and trigger, or null when no hand-written file replaces this handler.</returns>
    private static (string Path, string Trigger)? HandlerSuppressorOf(
        EventHandlerSpec handler,
        List<(string File, SyntaxNode Root)> candidates,
        string readModelFolder,
        string pascal)
    {
        var projectorFile = Path.GetFullPath(Path.Combine(readModelFolder, $"{pascal}Projector.cs"));
        var projectionsDir = Path.GetFullPath(Path.Combine(readModelFolder, "Projections"));

        foreach (var (file, root) in candidates)
        {
            if (DeclaresHandlerType(root, handler.HandlerName))
            {
                var stem = Path.GetFileNameWithoutExtension(file);
                var trigger = string.Equals(stem, handler.HandlerName, StringComparison.OrdinalIgnoreCase) ? "file-name" : "non-partial-type";
                return (file, trigger);
            }

            var full = Path.GetFullPath(file);
            var isProjectorFile = string.Equals(full, projectorFile, StringComparison.OrdinalIgnoreCase);
            var isProjectionFile = full.StartsWith(projectionsDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

            if ((isProjectorFile || isProjectionFile) && HandlesEvent(root, handler.EventType))
            {
                return (file, "interface-impl");
            }
        }

        return null;
    }

    /// <summary>Whether the syntax root declares a top-level type with the given name.</summary>
    /// <param name="root">The parsed file root.</param>
    /// <param name="handlerName">The handler class name to find.</param>
    /// <returns>True when a top-level type carries the name; otherwise false.</returns>
    private static bool DeclaresHandlerType(SyntaxNode root, string handlerName) =>
        root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Any(declaration => declaration.Parent is not TypeDeclarationSyntax
                && string.Equals(declaration.Identifier.ValueText, handlerName, StringComparison.Ordinal));

    /// <summary>Whether any top-level type of the syntax root implements <c>IEventHandler&lt;TEvent&gt;</c>, <c>IProjection&lt;TModel, TEvent&gt;</c>, or <c>IStatefulProjection&lt;TModel, TKey, TEvent&gt;</c> for the given event type (matching either the exact type name or its event stem across Domain/Module/Integration event suffixes).</summary>
    /// <param name="root">The parsed file root.</param>
    /// <param name="eventType">The contract event type name.</param>
    /// <returns>True when a top-level type handles the event; otherwise false.</returns>
    private static bool HandlesEvent(SyntaxNode root, string eventType)
    {
        var expectedCore = CoreEventStem(eventType);

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax || declaration.BaseList is null)
            {
                continue;
            }

            foreach (var entry in declaration.BaseList.Types)
            {
                var generic = entry.Type switch
                {
                    GenericNameSyntax direct => direct,
                    QualifiedNameSyntax qualified when qualified.Right is GenericNameSyntax right => right,
                    _ => null,
                };

                if (generic is null)
                {
                    continue;
                }

                var interfaceName = generic.Identifier.ValueText;
                TypeSyntax? eventArg = (interfaceName, generic.TypeArgumentList.Arguments.Count) switch
                {
                    ("IEventHandler", 1) => generic.TypeArgumentList.Arguments[0],
                    ("IProjection", 2) => generic.TypeArgumentList.Arguments[1],
                    ("IProjection", 3) => generic.TypeArgumentList.Arguments[2],
                    ("IStatefulProjection", 3) => generic.TypeArgumentList.Arguments[2],
                    _ => null,
                };

                if (eventArg is null)
                {
                    continue;
                }

                var handledType = SimpleTypeNameOf(eventArg);

                if (string.Equals(handledType, eventType, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(CoreEventStem(handledType), expectedCore, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Strips the DomainEvent, ModuleEvent, or IntegrationEvent suffix from an event type name for cross-kind handler matching.</summary>
    /// <param name="eventType">The event type name.</param>
    /// <returns>The event stem without its kind suffix.</returns>
    private static string CoreEventStem(string eventType)
    {
        foreach (var suffix in new[] { "DomainEvent", "IntegrationEvent", "ModuleEvent" })
        {
            if (eventType.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && eventType.Length > suffix.Length)
            {
                return eventType[..^suffix.Length];
            }
        }

        return eventType;
    }

    /// <summary>Extracts the simple identifier from a type syntax node.</summary>
    /// <param name="type">The type syntax node.</param>
    /// <returns>The simple type name, or an empty string.</returns>
    private static string SimpleTypeNameOf(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleTypeNameOf(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleTypeNameOf(alias.Name),
        _ => "",
    };

    /// <summary>Adds one event identifier to the ordered distinct source list when it is present and new.</summary>
    /// <param name="eventIds">The ordered distinct source list.</param>
    /// <param name="eventId">The event identifier to add, or null.</param>
    private static void AddEventId(List<string> eventIds, string? eventId)
    {
        if (eventId is { Length: > 0 } && !eventIds.Contains(eventId, StringComparer.Ordinal))
        {
            eventIds.Add(eventId);
        }
    }

    /// <summary>The name-matched key declaration of one read-model record: the key field name a plain <c>keyedBy</c> field, a single-entry <c>keyedBy</c> object or array names, the keyed aggregate name an aggregate <c>keyedBy</c> names, and the declared key source of a <c>keyedBy</c> object <c>from</c> mapping. An aggregate or tuple <c>keyedBy</c> the document key resolution already handles yields no key field name.</summary>
    /// <param name="record">The read-model record to read.</param>
    /// <returns>The key field name, the keyed aggregate name, and the declared key source event and field, each null when the record states none.</returns>
    private static (string? KeyFieldName, string? KeyAggregateName, string? DeclaredFromEventId, string? DeclaredFromField) NameMatchedKeyOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.KeyedBy, out var keyedBy))
        {
            return (null, null, null, null);
        }

        if (keyedBy.ValueKind == JsonValueKind.String)
        {
            var text = (keyedBy.GetString() ?? "").Trim();

            if (text.Length == 0 || text.StartsWith('('))
            {
                return (null, null, null, null);
            }

            if (Identifiers.TrySplit(text, out _, out _, out var keyName) && keyName.Length > 0
                && string.Equals(text.Split('/')[0], "aggregate", StringComparison.Ordinal))
            {
                return (null, keyName, null, null);
            }

            return (text, null, null, null);
        }

        if (keyedBy.ValueKind == JsonValueKind.Array)
        {
            var entries = keyedBy.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => (entry.GetString() ?? "").Trim())
                .Where(text => text.Length > 0)
                .ToList();

            return entries.Count == 1 ? (entries[0], null, null, null) : (null, null, null, null);
        }

        if (keyedBy.ValueKind == JsonValueKind.Object)
        {
            var fieldName = SyncPlan.EntryText(keyedBy, RecordFields.Field);

            if (fieldName.Length == 0
                && keyedBy.TryGetProperty(RecordFields.Fields, out var fieldsNode)
                && fieldsNode.ValueKind == JsonValueKind.Array)
            {
                var entries = fieldsNode.EnumerateArray()
                    .Where(entry => entry.ValueKind == JsonValueKind.String)
                    .Select(entry => (entry.GetString() ?? "").Trim())
                    .Where(text => text.Length > 0)
                    .ToList();

                if (entries.Count == 1)
                {
                    fieldName = entries[0];
                }
            }

            string? aggregateName = null;
            var aggregate = SyncPlan.EntryText(keyedBy, RecordFields.Aggregate);

            if (aggregate.Length > 0
                && Identifiers.TrySplit(aggregate, out _, out _, out var aggregateKeyName)
                && aggregateKeyName.Length > 0
                && string.Equals(aggregate.Split('/')[0], "aggregate", StringComparison.Ordinal))
            {
                aggregateName = aggregateKeyName;
            }
            else if (aggregate.Length > 0)
            {
                aggregateName = aggregate;
            }

            string? fromEventId = null;
            string? fromField = null;
            var from = SyncPlan.EntryText(keyedBy, RecordFields.From);
            var hash = from.IndexOf('#');

            if (hash > 0 && hash < from.Length - 1)
            {
                fromEventId = from[..hash];
                fromField = from[(hash + 1)..];
            }

            return (
                fieldName.Length > 0 ? fieldName : null,
                aggregateName,
                fromEventId,
                fromField);
        }

        return (null, null, null, null);
    }

    /// <summary>Infers the <c>from</c> mapping of every field that states none by name match against the domain events of the keyed aggregate in the read model's own module: the first such event, in identifier order, carrying a field of the same name feeds the field. A key field with a declared <c>keyedBy</c> object source takes that source. Fields no candidate event carries stay unmapped and keep their current default creation behavior.</summary>
    /// <param name="model">The built project model holding the domain-event records.</param>
    /// <param name="module">The kebab-case module of the read model.</param>
    /// <param name="projections">The field projections to infer mappings for, updated in place.</param>
    /// <param name="keyFieldName">The name-matched key field name, or null.</param>
    /// <param name="keyAggregateName">The keyed aggregate name, or null.</param>
    /// <param name="declaredFromEventId">The declared key source event identifier, or null.</param>
    /// <param name="declaredFromField">The declared key source field name, or null.</param>
    private static void InferNameMatchedProjections(
        ProjectModel model,
        string module,
        List<FieldProjection> projections,
        string? keyFieldName,
        string? keyAggregateName,
        string? declaredFromEventId,
        string? declaredFromField)
    {
        if (keyFieldName is null && keyAggregateName is null)
        {
            return;
        }

        var candidates = model.Records
            .Where(candidate => candidate.Type == RecordTypes.DomainEvent && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
            .ToList();

        Dictionary<string, List<DomainEventsRenderer.DomainEventField>>? fieldsByEventId = null;

        List<DomainEventsRenderer.DomainEventField> FieldsOfEvent(Record eventRecord)
        {
            fieldsByEventId ??= new Dictionary<string, List<DomainEventsRenderer.DomainEventField>>(StringComparer.Ordinal);

            if (!fieldsByEventId.TryGetValue(eventRecord.Id, out var eventFields))
            {
                eventFields = DomainEventsRenderer.FieldsOf(eventRecord.Objects(RecordFields.Fields), SyncNaming.ModulePascal(eventRecord.Id)).ToList();
                fieldsByEventId[eventRecord.Id] = eventFields;
            }

            return eventFields;
        }

        for (var index = 0; index < projections.Count; index++)
        {
            var projection = projections[index];

            if (projection.FromEventId is { Length: > 0 })
            {
                continue;
            }

            string? inferredEventId = null;
            string? inferredSourceField = null;

            if (keyFieldName is not null
                && SameField(projection.FieldName, keyFieldName)
                && declaredFromEventId is { Length: > 0 }
                && declaredFromField is { Length: > 0 }
                && model.ById.TryGetValue(declaredFromEventId, out var declaredEvent)
                && FieldsOfEvent(declaredEvent).FirstOrDefault(field => SameField(field.Name, declaredFromField)) is { } declaredField)
            {
                inferredEventId = declaredFromEventId;
                inferredSourceField = declaredField.Name;
            }

            if (inferredEventId is null)
            {
                foreach (var candidate in candidates)
                {
                    var candidateModule = candidate.Module ?? RecordPlacement.ModuleOf(candidate.File, model.Config);

                    if (!string.Equals(candidateModule, module, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (keyAggregateName is { Length: > 0 }
                        && Identifiers.TrySplit(candidate.Id, out _, out var home, out var eventName)
                        && !string.Equals(home, keyAggregateName, StringComparison.Ordinal)
                        && !string.Equals(eventName, keyAggregateName, StringComparison.Ordinal)
                        && !eventName.StartsWith(keyAggregateName + "-", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var eventFields = FieldsOfEvent(candidate);

                    if (keyAggregateName is null
                        && keyFieldName is { Length: > 0 }
                        && !eventFields.Any(field => SameField(field.Name, keyFieldName)))
                    {
                        continue;
                    }

                    var matched = eventFields.FirstOrDefault(field => SameField(field.Name, projection.FieldName));

                    if (matched is not null)
                    {
                        inferredEventId = candidate.Id;
                        inferredSourceField = matched.Name;
                        break;
                    }
                }
            }

            if (inferredEventId is not null)
            {
                projections[index] = projection with
                {
                    FromEventId = inferredEventId,
                    SourceFieldName = inferredSourceField,
                };
            }
        }
    }

    /// <summary>Builds the field projections of one read model from its field entries, validating each <c>from</c>, <c>accumulate</c> and sum.</summary>
    /// <param name="record">The read-model record.</param>
    /// <param name="fields">The typed fields the record declares, in record order.</param>
    /// <param name="parameters">The document parameters in declaration order.</param>
    /// <param name="hasSyntheticVersion">Whether the last parameter is the synthetic Version.</param>
    /// <param name="errors">The error list receiving validation errors.</param>
    /// <param name="projections">The validated projections in record order.</param>
    /// <returns>True when every entry validated; otherwise false.</returns>
    private static bool TryBuildProjections(
        Record record,
        List<DomainEventsRenderer.DomainEventField> fields,
        List<ProjectorParameter> parameters,
        bool hasSyntheticVersion,
        List<string> errors,
        out List<FieldProjection> projections)
    {
        projections = [];
        var entries = record.Objects(RecordFields.Fields)
            .Where(entry => SyncPlan.EntryText(entry, RecordFields.Name).Length > 0)
            .ToList();
        var offset = parameters.Count - fields.Count - (hasSyntheticVersion ? 1 : 0);

        if (entries.Count != fields.Count || offset < 0)
        {
            errors.Add($"Read model '{record.Id}' declares fields the projector cannot align with its document parameters.");
            return false;
        }

        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var field = fields[index];
            var from = SyncPlan.EntryText(entry, RecordFields.From);
            string? fromEventId = null;
            string? sourceField = null;

            if (from.Length > 0)
            {
                var hash = from.IndexOf('#');

                if (hash <= 0 || hash == from.Length - 1)
                {
                    errors.Add($"Read model '{record.Id}' field '{field.Name}' takes from '{from}', which names no published field after '#' separator.");
                    return false;
                }

                fromEventId = from[..hash];
                sourceField = from[(hash + 1)..];
            }

            var accumulate = SyncPlan.EntryText(entry, RecordFields.Accumulate);

            if (accumulate.Length == 0)
            {
                accumulate = "latest";
            }

            if (!SupportedAccumulate.Contains(accumulate))
            {
                errors.Add($"Read model '{record.Id}' field '{field.Name}' accumulates by '{accumulate}'; use latest, sum or count.");
                return false;
            }

            if (string.Equals(accumulate, "sum", StringComparison.Ordinal)
                && !SummableTypes.Contains(field.CSharpType.TrimEnd('?')))
            {
                errors.Add($"Read model '{record.Id}' field '{field.Name}' sums values of type '{field.CSharpType}', which cannot be added.");
                return false;
            }

            var erasedBy = SyncPlan.EntryText(entry, RecordFields.ErasedBy);
            projections.Add(new FieldProjection(
                field.Name,
                parameters[offset + index].Name,
                field.CSharpType,
                fromEventId,
                sourceField,
                accumulate,
                erasedBy.Length > 0 ? erasedBy : null));
        }

        return true;
    }

    /// <summary>Resolves one source event identifier to its contract type, namespace and typed fields.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="rootNamespace">The root namespace segment of the sync target.</param>
    /// <param name="readModelModule">The kebab-case module of the read model.</param>
    /// <param name="eventId">The source event identifier.</param>
    /// <param name="readModelId">The read-model identifier, for the error message.</param>
    /// <returns>The resolved event, or the error naming why it cannot be resolved.</returns>
    private static (ResolvedEvent? Resolved, string? Error) ResolveEvent(
        ProjectModel model,
        SyncTarget target,
        string rootNamespace,
        string readModelModule,
        string eventId,
        string readModelId)
    {
        if (!model.ById.TryGetValue(eventId, out var eventRecord))
        {
            return (null, $"Read model '{readModelId}' takes from '{eventId}', which names no module event, domain event or integration event in the model.");
        }

        if (!Identifiers.TrySplit(eventId, out var prefix, out var home, out var name) || name.Length == 0)
        {
            return (null, $"Read model '{readModelId}' takes from '{eventId}', which is not a well-formed event identifier.");
        }

        if (prefix == RecordTypes.DomainEvent)
        {
            var resolvedModule = eventRecord.Module ?? RecordPlacement.ModuleOf(eventRecord.File, model.Config);

            if (resolvedModule is not { Length: > 0 } eventModule
                || !string.Equals(eventModule, readModelModule, StringComparison.Ordinal))
            {
                return (null, $"Read model '{readModelId}' takes from '{eventId}', which belongs to module '{resolvedModule ?? "(none)"}', not '{readModelModule}'; cross-module projections must use a module event or outbound integration event.");
            }

            var aggregate = home ?? name;
            var domainTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "domain-events" && item.Stack == "dotnet") ?? target;
            var domainModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, domainTarget, eventModule);
            var fallbackNamespace = rootNamespace + "." + SyncNaming.ModulePascal(eventModule)
                + ".Domain." + Naming.PluralPascal(aggregate) + ".Events";
            var (typeName, eventNamespace) = SyncPlan.ResolveDomainEventType(
                model,
                domainModuleFolder,
                eventId,
                aggregate,
                name,
                fallbackNamespace);

            return (new ResolvedEvent(
                typeName,
                eventNamespace,
                DomainEventsRenderer.FieldsOf(eventRecord.Objects(RecordFields.Fields), typeName)), null);
        }

        if (prefix == RecordTypes.IntegrationEvent)
        {
            var direction = eventRecord.Field(RecordFields.Direction);

            if (!string.Equals(direction, "send", StringComparison.Ordinal))
            {
                return (null, $"Read model '{readModelId}' takes from '{eventId}', which has direction '{direction ?? "(none)"}'; only outbound integration events (direction: send) can feed a read model.");
            }

            var typeName = SyncNaming.ModulePascal(name) + "IntegrationEvent";
            var aggregate = TranslatedAggregateOf(model, eventRecord) ?? name;
            var eventModule = eventRecord.Module
                ?? RecordPlacement.ModuleOf(eventRecord.File, model.Config)
                ?? TranslatedModuleOf(model, eventRecord)
                ?? readModelModule;

            return (new ResolvedEvent(
                typeName,
                rootNamespace + "." + SyncNaming.ModulePascal(eventModule)
                    + ".Contracts." + Naming.PluralPascal(aggregate) + ".Events",
                DomainEventsRenderer.FieldsOf(eventRecord.Objects(RecordFields.Fields), typeName)), null);
        }

        if (prefix == RecordTypes.ModuleEvent)
        {
            var module = home ?? readModelModule;
            string? aggregate = null;
            var translates = eventRecord.Field(RecordFields.Translates);
            DomainEventsRenderer.DomainEventField[] domainFields = [];
            string typeName;

            if (translates is not null
                && model.ById.TryGetValue(translates, out var domainEvent)
                && Identifiers.TrySplit(translates, out _, out var eventHome, out var eventName)
                && eventHome is { Length: > 0 }
                && eventName.Length > 0)
            {
                aggregate = eventHome;
                var domainType = DomainEventsRenderer.TypeNameOf(eventHome, eventName);
                domainFields = [.. DomainEventsRenderer.FieldsOf(domainEvent.Objects(RecordFields.Fields), domainType)];
                var tail = domainType[SyncNaming.ModulePascal(eventHome).Length..];

                if (tail.EndsWith("DomainEvent", StringComparison.Ordinal))
                {
                    tail = tail[..^"DomainEvent".Length];
                }

                typeName = SyncNaming.ModulePascal(eventHome) + SyncNaming.ModulePascal(tail) + "ModuleEvent";
            }
            else
            {
                typeName = SyncNaming.ModulePascal(name) + "ModuleEvent";
            }

            return (new ResolvedEvent(
                typeName,
                rootNamespace + "." + SyncNaming.ModulePascal(module)
                    + ".Contracts." + Naming.PluralPascal(aggregate ?? name) + ".Events",
                ModuleFieldsOf(eventRecord, domainFields, typeName)), null);
        }

        return (null, $"Read model '{readModelId}' takes from '{eventId}', which is no module event, domain event or integration event.");
    }

    /// <summary>The aggregate name segment of the domain event an event record translates, or null when it translates none.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="eventRecord">The module or integration event record.</param>
    /// <returns>The aggregate name in kebab-case, or null.</returns>
    private static string? TranslatedAggregateOf(ProjectModel model, Record eventRecord)
    {
        var translates = eventRecord.Field(RecordFields.Translates);

        if (translates is null
            || !model.ById.ContainsKey(translates)
            || !Identifiers.TrySplit(translates, out _, out var home, out var name)
            || name.Length == 0)
        {
            return null;
        }

        return home is { Length: > 0 } ? home : name;
    }

    /// <summary>The module name of the domain event an event record translates, or null when it translates none.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="eventRecord">The module or integration event record.</param>
    /// <returns>The module name in kebab-case, or null.</returns>
    private static string? TranslatedModuleOf(ProjectModel model, Record eventRecord)
    {
        var translates = eventRecord.Field(RecordFields.Translates);

        return translates is not null && model.ById.TryGetValue(translates, out var domainEvent)
            ? domainEvent.Module ?? RecordPlacement.ModuleOf(domainEvent.File, model.Config)
            : null;
    }

    /// <summary>The creation expressions over <c>id</c> for declared key-carrying fields when an event creates a row without feeding those fields directly.</summary>
    /// <param name="keyType">The typed identifier type of an aggregate key, or null.</param>
    /// <param name="keyFields">The tuple key parts; empty for an aggregate key.</param>
    /// <param name="hasSyntheticId">Whether the first parameter is a synthetic Id not declared in fields.</param>
    /// <param name="projections">The field projections of the read model.</param>
    /// <returns>Creation expressions keyed by document property name.</returns>
    private static Dictionary<string, string> KeyCreationExpressionsOf(
        string? keyType,
        List<DomainEventsRenderer.DomainEventField> keyFields,
        bool hasSyntheticId,
        IReadOnlyList<FieldProjection> projections)
    {
        var expressions = new Dictionary<string, string>(StringComparer.Ordinal);

        if (keyFields.Count > 0)
        {
            foreach (var keyField in keyFields)
            {
                var matched = projections.FirstOrDefault(projection => SameField(projection.FieldName, keyField.Name));

                if (matched is not null)
                {
                    expressions[matched.PropertyName] = $"id.{SyncNaming.SanitizeConstName(keyField.Name)}";
                }
            }

            return expressions;
        }

        if (keyType is not null && !hasSyntheticId)
        {
            var keyProjection = projections.FirstOrDefault(projection =>
                string.Equals(projection.CSharpType.TrimEnd('?'), keyType, StringComparison.Ordinal)
                || string.Equals(projection.PropertyName, "Id", StringComparison.Ordinal));

            if (keyProjection is not null)
            {
                expressions[keyProjection.PropertyName] = "id";
            }
        }

        return expressions;
    }

    /// <summary>The C# expression extracting the unique event identity from a resolved event, or null when the event carries none.</summary>
    /// <param name="eventId">The source event identifier.</param>
    /// <param name="resolved">The resolved event.</param>
    /// <returns>The event identity expression, or null.</returns>
    private static string? IdentityExpressionOf(string eventId, ResolvedEvent resolved)
    {
        var identityField = resolved.Fields.FirstOrDefault(field =>
            SameField(field.Name, "eventId") || SameField(field.Name, "messageId"));

        if (identityField is not null)
        {
            var property = SyncNaming.SanitizeConstName(identityField.Name);
            var baseType = identityField.CSharpType.TrimEnd('?');
            var nullable = identityField.CSharpType.EndsWith('?');

            if (string.Equals(baseType, "string", StringComparison.Ordinal))
            {
                return $"@event.{property}";
            }

            if (string.Equals(baseType, "Guid", StringComparison.Ordinal))
            {
                return nullable ? $"@event.{property}?.ToString(\"D\")" : $"@event.{property}.ToString(\"D\")";
            }

            return nullable ? $"@event.{property}?.ToString()" : $"@event.{property}.ToString()";
        }

        return eventId.StartsWith("integration-event/", StringComparison.Ordinal)
            ? "@event.MessageId.ToString(\"D\")"
            : null;
    }

    /// <summary>The C# expression extracting the numeric source version from a resolved event, or null when the event carries none.</summary>
    /// <param name="resolved">The resolved event.</param>
    /// <returns>The source version expression, or null.</returns>
    private static string? SourceVersionExpressionOf(ResolvedEvent resolved)
    {
        var versionField = resolved.Fields.FirstOrDefault(field =>
            (SameField(field.Name, "sourceVersion") || SameField(field.Name, "version"))
            && field.CSharpType.TrimEnd('?') is "int" or "long");

        if (versionField is null)
        {
            return null;
        }

        var property = SyncNaming.SanitizeConstName(versionField.Name);
        return versionField.CSharpType.EndsWith('?') ? $"(long?)@event.{property}" : $"@event.{property}";
    }

    /// <summary>The carried fields of one module event record: a name entry takes the typed field of the domain event it translates, or a string field when none matches.</summary>
    /// <param name="record">The module event record.</param>
    /// <param name="domainFields">The typed fields of the translated domain event.</param>
    /// <param name="typeName">The module event type name, qualifying nested field records.</param>
    /// <returns>The typed fields in declaration order.</returns>
    private static List<DomainEventsRenderer.DomainEventField> ModuleFieldsOf(
        Record record,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> domainFields,
        string typeName)
    {
        var fields = new List<DomainEventsRenderer.DomainEventField>();

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Fields, out var entries)
            || entries.ValueKind != JsonValueKind.Array)
        {
            return fields;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } fieldName)
            {
                fields.Add(domainFields.FirstOrDefault(field => SameField(field.Name, fieldName))
                    ?? new DomainEventsRenderer.DomainEventField(fieldName, "string"));
            }
            else if (entry.ValueKind == JsonValueKind.Object)
            {
                fields.AddRange(DomainEventsRenderer.FieldsOf([entry], typeName));
            }
        }

        return fields;
    }

    /// <summary>Whether two field names name the same field, by exact text or by PascalCase form.</summary>
    /// <param name="left">The first field name.</param>
    /// <param name="right">The second field name.</param>
    /// <returns>True when the names match.</returns>
    private static bool SameField(string left, string right) =>
        string.Equals(left, right, StringComparison.Ordinal)
        || string.Equals(
            SyncNaming.SanitizeConstName(left),
            SyncNaming.SanitizeConstName(right),
            StringComparison.Ordinal);

    /// <summary>The C# expression over the event yielding the document identity: the keyed aggregate's identifier field, or a composite key built from the key fields the event carries.</summary>
    /// <param name="resolved">The resolved source event.</param>
    /// <param name="keyType">The typed identifier type of an aggregate key, or null.</param>
    /// <param name="keyFields">The tuple key parts; empty for an aggregate key.</param>
    /// <param name="projections">The field projections of the read model.</param>
    /// <param name="eventId">The source event identifier, for the error message.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="keyAggregateName">The kebab-case aggregate the model is keyed by, or null.</param>
    /// <param name="readModelId">The read-model identifier, for the error message.</param>
    /// <param name="keyFieldName">The name-matched key field name a plain or object <c>keyedBy</c> states, or null.</param>
    /// <param name="declaredFromEventId">The declared key source event identifier of a <c>keyedBy</c> object <c>from</c> mapping, or null.</param>
    /// <param name="declaredFromField">The declared key source field name, or null.</param>
    /// <returns>The key expression, or the error naming the missing key field.</returns>
    private static (string? Expression, string? Error) KeyExpressionOf(
        ResolvedEvent resolved,
        string? keyType,
        List<DomainEventsRenderer.DomainEventField> keyFields,
        IReadOnlyList<FieldProjection> projections,
        string eventId,
        string pascal,
        string? keyAggregateName,
        string readModelId,
        string? keyFieldName = null,
        string? declaredFromEventId = null,
        string? declaredFromField = null)
    {
        if (keyFields.Count > 0)
        {
            var parts = new List<string>();

            foreach (var keyField in keyFields)
            {
                var matched = resolved.Fields.FirstOrDefault(field => SameField(field.Name, keyField.Name));

                if (matched is null)
                {
                    return (null, $"Read model '{readModelId}' is keyed by '{keyField.Name}', which the event '{eventId}' does not carry.");
                }

                parts.Add($"@event.{SyncNaming.SanitizeConstName(matched.Name)}");
            }

            return ($"new {pascal}Key({string.Join(", ", parts)})", null);
        }

        if (string.Equals(eventId, declaredFromEventId, StringComparison.Ordinal)
            && declaredFromField is { Length: > 0 })
        {
            var declared = resolved.Fields.FirstOrDefault(field => SameField(field.Name, declaredFromField));

            if (declared is not null)
            {
                return ($"@event.{SyncNaming.SanitizeConstName(declared.Name)}", null);
            }
        }

        if (keyFieldName is { Length: > 0 })
        {
            foreach (var projection in projections)
            {
                if (SameField(projection.FieldName, keyFieldName)
                    && string.Equals(projection.FromEventId, eventId, StringComparison.Ordinal)
                    && projection.SourceFieldName is { Length: > 0 } sourceName)
                {
                    var matched = resolved.Fields.FirstOrDefault(field => SameField(field.Name, sourceName));

                    if (matched is not null)
                    {
                        return ($"@event.{SyncNaming.SanitizeConstName(matched.Name)}", null);
                    }
                }
            }

            var byName = resolved.Fields.FirstOrDefault(field => SameField(field.Name, keyFieldName));

            if (byName is not null)
            {
                return ($"@event.{SyncNaming.SanitizeConstName(byName.Name)}", null);
            }
        }

        if (keyType is null)
        {
            return (null, $"Read model '{readModelId}' names no aggregate or tuple key, so the projector cannot load its document from '{eventId}'.");
        }

        var byType = resolved.Fields.FirstOrDefault(field =>
            string.Equals(field.CSharpType.TrimEnd('?'), keyType, StringComparison.Ordinal));

        if (byType is not null)
        {
            return ($"@event.{SyncNaming.SanitizeConstName(byType.Name)}", null);
        }

        foreach (var projection in projections)
        {
            if (string.Equals(projection.FromEventId, eventId, StringComparison.Ordinal)
                && string.Equals(projection.CSharpType.TrimEnd('?'), keyType, StringComparison.Ordinal)
                && projection.SourceFieldName is not null)
            {
                var matched = resolved.Fields.FirstOrDefault(field => SameField(field.Name, projection.SourceFieldName));

                if (matched is not null)
                {
                    return ($"@event.{SyncNaming.SanitizeConstName(matched.Name)}", null);
                }
            }
        }

        var wanted = new List<string>();

        if (keyFieldName is { Length: > 0 })
        {
            wanted.Add(keyFieldName);
        }

        wanted.Add("Id");

        if (keyAggregateName is { Length: > 0 })
        {
            wanted.Add(keyAggregateName + "Id");
        }

        foreach (var candidate in wanted)
        {
            var matched = resolved.Fields.FirstOrDefault(field => SameField(field.Name, candidate));

            if (matched is not null)
            {
                return ($"@event.{SyncNaming.SanitizeConstName(matched.Name)}", null);
            }
        }

        return (null, $"Read model '{readModelId}' is keyed by '{keyType}', which no field of the event '{eventId}' carries.");
    }

    /// <summary>The handler class name answering one event for one read model: Project{Model}On{Event}EventHandler.</summary>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="eventType">The contract event type name.</param>
    /// <returns>The handler class name.</returns>
    private static string HandlerNameOf(string pascal, string eventType)
    {
        var core = eventType;

        foreach (var suffix in new[] { "DomainEvent", "IntegrationEvent", "ModuleEvent" })
        {
            if (core.EndsWith(suffix, StringComparison.Ordinal) && core.Length > suffix.Length)
            {
                core = core[..^suffix.Length];
                break;
            }
        }

        return $"Project{pascal}On{core}EventHandler";
    }

    /// <summary>
    ///     Resolves the namespace declaring <c>IEnrichedProjection</c> without leaking an internal
    ///     namespace from a different module that the current module does not reference.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="projectorNamespace">The namespace of the generated projector handler.</param>
    /// <param name="dbContextNamespace">The module's EF Core DbContext namespace, when known.</param>
    /// <param name="missingSentinel">The sentinel returned when no visible declaration exists.</param>
    /// <returns>The visible namespace declaring <c>IEnrichedProjection</c>, or <paramref name="missingSentinel"/>.</returns>
    private static string ResolveEnrichedProjectionNamespace(
        ProjectModel model, string projectorNamespace, string? dbContextNamespace, string missingSentinel)
    {
        var moduleRoot = ModuleRootOf(projectorNamespace);

        if (dbContextNamespace is { Length: > 0 } && DeclaresTypeInNamespace(model, "IEnrichedProjection", dbContextNamespace))
        {
            return dbContextNamespace;
        }

        if (moduleRoot.Length > 0 && FindDeclarationInPrefix(model, "IEnrichedProjection", moduleRoot) is { } ownNamespace)
        {
            return ownNamespace;
        }

        var resolved = PlatformTypeLocator.ResolveNamespace(model, "IEnrichedProjection", missingSentinel);

        if (string.Equals(resolved, missingSentinel, StringComparison.Ordinal))
        {
            return missingSentinel;
        }

        if (IsVisibleToModule(resolved, moduleRoot))
        {
            return resolved;
        }

        return missingSentinel;
    }

    /// <summary>Extracts the two-segment module root namespace (for example <c>Product.Billing</c>) from a projector namespace.</summary>
    /// <param name="namespaceName">The full projector namespace.</param>
    /// <returns>The module root namespace, or empty when the namespace has fewer than two segments.</returns>
    private static string ModuleRootOf(string namespaceName)
    {
        var parts = namespaceName.Split('.');
        return parts.Length >= 2 ? parts[0] + "." + parts[1] : string.Empty;
    }

    /// <summary>Returns true when a parsed source file in the model declares the named type inside the exact namespace.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple type name to look for.</param>
    /// <param name="namespaceName">The exact namespace to match.</param>
    /// <returns>True when the declaration exists in the namespace; otherwise false.</returns>
    private static bool DeclaresTypeInNamespace(ProjectModel model, string typeName, string namespaceName) =>
        FindDeclarationInPrefix(model, typeName, namespaceName, exact: true) is not null;

    /// <summary>Finds a namespace matching the prefix (or exact name) that declares the requested interface or type.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple type name to look for.</param>
    /// <param name="prefix">The namespace prefix to search.</param>
    /// <param name="exact">True to require an exact namespace match.</param>
    /// <returns>The first matching namespace in ordinal order, or null when none exists.</returns>
    private static string? FindDeclarationInPrefix(ProjectModel model, string typeName, string prefix, bool exact = false)
    {
        var candidates = SyncPlan.Memoize(
            "read-model-projectors-namespace-candidates\0" + typeName,
            () => NamespacesDeclaringInTrees(model, typeName));
        var matches = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var ns in candidates)
        {
            if (exact
                ? string.Equals(ns, prefix, StringComparison.Ordinal)
                : string.Equals(ns, prefix, StringComparison.Ordinal) || ns.StartsWith(prefix + ".", StringComparison.Ordinal))
            {
                matches.Add(ns);
            }
        }

        return matches.Count > 0 ? matches.Min : null;
    }

    /// <summary>The namespaces the source trees declaring one type name stand in, read from each tree's first namespace line, computed once per type name per build pass instead of once per lookup.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple type name to look for.</param>
    /// <returns>The declaring namespaces.</returns>
    private static HashSet<string> NamespacesDeclaringInTrees(ProjectModel model, string typeName)
    {
        var namespaces = new HashSet<string>(StringComparer.Ordinal);

        foreach (var tree in model.SourceTrees.Values)
        {
            var text = tree.GetText().ToString();

            if (!text.Contains(typeName, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var line in text.Split('\n'))
            {
                var trimmed = line.Trim();

                if (!trimmed.StartsWith("namespace ", StringComparison.Ordinal))
                {
                    continue;
                }

                namespaces.Add(trimmed["namespace ".Length..].TrimEnd(';', ' ', '\r', '{'));
                break;
            }
        }

        return namespaces;
    }

    /// <summary>Returns true when a resolved namespace belongs to the same module, Platform, Kernel, or a Contracts assembly.</summary>
    /// <param name="resolvedNamespace">The namespace returned by the platform type locator.</param>
    /// <param name="moduleRoot">The current module's root namespace.</param>
    /// <returns>True when the current module may reference the namespace; otherwise false.</returns>
    private static bool IsVisibleToModule(string resolvedNamespace, string moduleRoot)
    {
        if (moduleRoot.Length > 0
            && (string.Equals(resolvedNamespace, moduleRoot, StringComparison.Ordinal)
                || resolvedNamespace.StartsWith(moduleRoot + ".", StringComparison.Ordinal)))
        {
            return true;
        }

        var segments = resolvedNamespace.Split('.');
        return segments.Any(segment =>
            string.Equals(segment, "Platform", StringComparison.Ordinal)
            || string.Equals(segment, "Kernel", StringComparison.Ordinal)
            || string.Equals(segment, "Contracts", StringComparison.Ordinal));
    }
}

/// <summary>The read-model-projectors part of the sync plan: collects one generated projector file per read-model record.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated read-model projector files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectReadModelProjectors(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ReadModelProjectorsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
