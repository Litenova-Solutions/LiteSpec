using LiteSpec.Cli.Model.Refusals;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the generated wiring the module roots call: per module a refusal map
///     pointing at the generated refusal constants and the message contracts the
///     records declare, with the registration helpers the module root calls instead
///     of hand-writing DI and options wiring.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ModuleWiringRenderer
{
    /// <summary>One message contract the records declare for a module: its use case and its kind.</summary>
    /// <param name="UseCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="Kind">The use case kind as written: command or query.</param>
    public sealed record WiredUseCase(string UseCaseId, string Kind);

    /// <summary>One message contract the module publishes, for the generated registration helper.</summary>
    /// <param name="UseCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="Kind">The use case kind: command or query.</param>
    public sealed record MessageContract(string UseCaseId, string Kind);

    /// <summary>One service registration the generated wiring writes: the interface and implementation type names as written, and the DI lifetime.</summary>
    /// <param name="InterfaceName">The service interface type name, fully qualified when it sits outside the module namespace.</param>
    /// <param name="ImplementationName">The implementation type name, fully qualified when it sits outside the module namespace.</param>
    /// <param name="Lifetime">The DI lifetime as written: Scoped, Singleton or Transient.</param>
    public sealed record ServiceRegistration(string InterfaceName, string ImplementationName, string Lifetime);

    /// <summary>One marked options registration the generated wiring writes, validated on start.</summary>
    /// <param name="OptionsName">The options type name, fully qualified when it sits outside the module namespace.</param>
    /// <param name="SectionName">The configuration section name, or null to take it from the options type name.</param>
    public sealed record OptionsRegistration(string OptionsName, string? SectionName);

    /// <summary>One outbox event harvest entry the generated wiring publishes: the aggregate whose domain events the outbox harvests.</summary>
    /// <param name="AggregateName">The harvested aggregate type name.</param>
    public sealed record OutboxHarvestEntry(string AggregateName);

    /// <summary>One refusal problem catalog entry the generated wiring publishes: a refusal code, its HTTP status, its meaning and its owning module.</summary>
    /// <param name="Code">The refusal code, <c>&lt;module&gt;.&lt;name&gt;</c>.</param>
    /// <param name="Status">The HTTP status the refusal answers with.</param>
    /// <param name="Meaning">What the refusal says to the caller.</param>
    /// <param name="Owner">The module name that declares the refusal.</param>
    public sealed record RefusalProblemEntry(string Code, int Status, string Meaning, string Owner);

    /// <summary>Every generated service registration of one module: its services, its marked options, its outbox harvest entries and its refusal problem catalog entries.</summary>
    /// <param name="Services">The service registrations, repositories, port adapters, read-model readers and domain services alike.</param>
    /// <param name="Options">The marked options registrations.</param>
    /// <param name="OutboxHarvest">The outbox event harvest entries.</param>
    /// <param name="RefusalProblems">The refusal problem catalog entries.</param>
    /// <param name="Usings">Optional additional namespaces required by the registered service and options types.</param>
    public sealed record GeneratedServices(
        IReadOnlyList<ServiceRegistration> Services,
        IReadOnlyList<OptionsRegistration> Options,
        IReadOnlyList<OutboxHarvestEntry> OutboxHarvest,
        IReadOnlyList<RefusalProblemEntry> RefusalProblems,
        IReadOnlyList<string>? Usings = null);

    /// <summary>
    ///     Renders one module's wiring as C#: a public static class with its refusal map
    ///     pointing at the generated refusal constants, its message contracts in
    ///     identifier order, its outbox harvest and refusal problem catalog entries, and
    ///     the registration helpers the module root calls, including the generated
    ///     services registration. The
    ///     generated services hold only the refusal problem entries the refusal records
    ///     state a status for; callers that scanned the module code pass every service,
    ///     options, harvest and catalog entry through the overload that takes them.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <param name="useCases">The module's declared use cases with their kinds.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string module, IReadOnlyList<RefusalEntry> refusals, IReadOnlyList<WiredUseCase> useCases, string @namespace) =>
        RenderDotnet(module, refusals, useCases, @namespace, new GeneratedServices([], [], [], RefusalProblemsOf(refusals)));

    /// <summary>The refusal problem entries the refusal records state a status for, in code order.</summary>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <returns>The refusal problem entries with a stated status.</returns>
    private static List<RefusalProblemEntry> RefusalProblemsOf(IReadOnlyList<RefusalEntry> refusals) =>
        [.. refusals
            .Where(entry => entry.Status is not null)
            .OrderBy(entry => entry.Code, StringComparer.Ordinal)
            .Select(entry => new RefusalProblemEntry(entry.Code, entry.Status!.Value, entry.Meaning, entry.Module))];

    /// <summary>
    ///     Renders one module's wiring as C#: a public static class with its refusal map
    ///     pointing at the generated refusal constants, its message contracts in
    ///     identifier order, its outbox harvest and refusal problem catalog entries, and
    ///     the registration helpers the module root calls, including the generated
    ///     services registration.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <param name="useCases">The module's declared use cases with their kinds.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="services">Every generated service registration of the module.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string module, IReadOnlyList<RefusalEntry> refusals, IReadOnlyList<WiredUseCase> useCases, string @namespace, GeneratedServices services)
    {
        var name = SyncNaming.ModulePascal(module);
        var orderedRefusals = refusals.OrderBy(entry => entry.Code, StringComparer.Ordinal).ToList();
        var orderedContracts = useCases.OrderBy(entry => entry.UseCaseId, StringComparer.Ordinal).ToList();
        var orderedServices = services.Services
            .OrderBy(entry => entry.InterfaceName, StringComparer.Ordinal)
            .ThenBy(entry => entry.ImplementationName, StringComparer.Ordinal)
            .ToList();
        var orderedOptions = services.Options.OrderBy(entry => entry.OptionsName, StringComparer.Ordinal).ToList();
        var orderedHarvest = services.OutboxHarvest.OrderBy(entry => entry.AggregateName, StringComparer.Ordinal).ToList();
        var orderedProblems = services.RefusalProblems.OrderBy(entry => entry.Code, StringComparer.Ordinal).ToList();
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "",
            "using System;",
            "using Microsoft.Extensions.DependencyInjection;",
        };

        if (services.Usings is { Count: > 0 })
        {
            foreach (var extra in services.Usings
                .Where(ns => !string.IsNullOrWhiteSpace(ns)
                    && !string.Equals(ns, "System", StringComparison.Ordinal)
                    && !string.Equals(ns, "Microsoft.Extensions.DependencyInjection", StringComparison.Ordinal)
                    && !string.Equals(ns, @namespace, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(ns => ns, StringComparer.Ordinal))
            {
                lines.Add($"using {extra};");
            }
        }

        lines.AddRange([
            "",
            $"namespace {@namespace};",
            "",
            $"/// <summary>The generated wiring the {module} module root calls: its refusal map and its message contracts.</summary>",
            $"public static class {name}ModuleWiring",
            "{",
            "    /// <summary>One message contract the module publishes, for the generated registration helper.</summary>",
            "    /// <param name=\"UseCaseId\">The use case identifier.</param>",
            "    /// <param name=\"Kind\">The use case kind: command or query.</param>",
            "    public sealed record MessageContract(string UseCaseId, string Kind);",
            "",
            "    /// <summary>One outbox harvest entry the module publishes: the aggregate whose domain events the outbox harvests.</summary>",
            "    /// <param name=\"AggregateName\">The harvested aggregate type name.</param>",
            "    public sealed record OutboxHarvestEntry(string AggregateName);",
            "",
            "    /// <summary>One refusal problem catalog entry the module publishes: a refusal code, its HTTP status, its meaning and its owning module.</summary>",
            "    /// <param name=\"Code\">The refusal code.</param>",
            "    /// <param name=\"Status\">The HTTP status the refusal answers with.</param>",
            "    /// <param name=\"Meaning\">What the refusal says to the caller.</param>",
            "    /// <param name=\"Owner\">The module name that declares the refusal.</param>",
            "    public sealed record RefusalProblemEntry(string Code, int Status, string Meaning, string Owner);",
            "",
            "    /// <summary>Every refusal the module declares, by refusal code, pointing at the generated refusal constants.</summary>",
            "    public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> RefusalMap = new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal)",
            "    {",
        ]);

        foreach (var entry in orderedRefusals)
        {
            lines.Add($"        [\"{SyncNaming.EscapeLiteral(entry.Code)}\"] = {name}RefusalCodes.{RefusalConstant(entry.Code)},");
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Every message contract the module publishes, in identifier order.</summary>");
        lines.Add("    public static readonly System.Collections.Generic.IReadOnlyList<MessageContract> MessageContracts = new System.Collections.Generic.List<MessageContract>");
        lines.Add("    {");

        foreach (var useCase in orderedContracts)
        {
            lines.Add($"        new MessageContract(\"{SyncNaming.EscapeLiteral(useCase.UseCaseId)}\", \"{SyncNaming.EscapeLiteral(useCase.Kind)}\"),");
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Every outbox harvest entry of the module, in aggregate name order.</summary>");
        lines.Add("    public static readonly System.Collections.Generic.IReadOnlyList<OutboxHarvestEntry> OutboxHarvestEntries = new System.Collections.Generic.List<OutboxHarvestEntry>");
        lines.Add("    {");

        foreach (var harvest in orderedHarvest)
        {
            lines.Add($"        new OutboxHarvestEntry(\"{SyncNaming.EscapeLiteral(harvest.AggregateName)}\"),");
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Every refusal problem catalog entry of the module, in refusal code order.</summary>");
        lines.Add("    public static readonly System.Collections.Generic.IReadOnlyList<RefusalProblemEntry> RefusalProblemCatalog = new System.Collections.Generic.List<RefusalProblemEntry>");
        lines.Add("    {");

        foreach (var problem in orderedProblems)
        {
            lines.Add($"        new RefusalProblemEntry(\"{SyncNaming.EscapeLiteral(problem.Code)}\", {problem.Status}, \"{SyncNaming.EscapeLiteral(problem.Meaning)}\", \"{SyncNaming.EscapeLiteral(problem.Owner)}\"),");
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Copies the module refusal map into the registry, so the module root registers refusals without hand-writing the map.</summary>");
        lines.Add("    /// <param name=\"registry\">The refusal registry the host builds.</param>");
        lines.Add($"    public static void Add{name}RefusalMap(System.Collections.Generic.IDictionary<string, string> registry)");
        lines.Add("    {");
        lines.Add("        foreach (var entry in RefusalMap)");
        lines.Add("        {");
        lines.Add("            registry[entry.Key] = entry.Value;");
        lines.Add("        }");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Registers the module message contracts, so the module root keeps only DI and options wiring.</summary>");
        lines.Add("    /// <param name=\"services\">The service collection.</param>");
        lines.Add("    /// <returns>The service collection.</returns>");
        lines.Add($"    public static IServiceCollection Add{name}MessageContracts(this IServiceCollection services)");
        lines.Add("    {");
        lines.Add("        foreach (var contract in MessageContracts)");
        lines.Add("        {");
        lines.Add("            services.AddSingleton(contract);");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return services;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Registers every generated service of the module: its repositories, port adapters, read-model readers and domain services, its marked options validated on start, and its outbox harvest and refusal problem catalog entries.</summary>");
        lines.Add("    /// <param name=\"services\">The service collection.</param>");
        lines.Add("    /// <returns>The service collection.</returns>");
        lines.Add($"    public static IServiceCollection Add{name}GeneratedServices(this IServiceCollection services)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(services);");

        foreach (var service in orderedServices)
        {
            lines.Add($"        services.Add{LifetimeOf(service.Lifetime)}<{service.InterfaceName}, {service.ImplementationName}>();");
        }

        foreach (var options in orderedOptions)
        {
            lines.Add($"        services.AddOptions<{options.OptionsName}>().BindConfiguration(\"{SyncNaming.EscapeLiteral(SectionOf(options))}\").ValidateOnStart();");
        }

        if (orderedHarvest.Count > 0)
        {
            lines.Add("        foreach (var entry in OutboxHarvestEntries)");
            lines.Add("        {");
            lines.Add("            services.AddSingleton(entry);");
            lines.Add("        }");
        }

        if (orderedProblems.Count > 0)
        {
            lines.Add("        foreach (var entry in RefusalProblemCatalog)");
            lines.Add("        {");
            lines.Add("            services.AddSingleton(entry);");
            lines.Add("        }");
        }

        lines.Add($"        Add{name}MessageContracts(services);");
        lines.Add("");
        lines.Add("        return services;");
        lines.Add("    }");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The DI registration method name of one lifetime as written: Scoped, Singleton or Transient; any other value registers scoped.</summary>
    /// <param name="lifetime">The lifetime as written.</param>
    /// <returns>The registration method suffix.</returns>
    private static string LifetimeOf(string lifetime) => lifetime switch
    {
        "Singleton" => "Singleton",
        "Transient" => "Transient",
        _ => "Scoped",
    };

    /// <summary>The configuration section of one options registration: its stated section, else the kebab-case options type name without its Options suffix.</summary>
    /// <param name="options">The options registration.</param>
    /// <returns>The configuration section name.</returns>
    private static string SectionOf(OptionsRegistration options)
    {
        if (options.SectionName is { Length: > 0 } section)
        {
            return section;
        }

        var simple = SimpleNameOf(options.OptionsName);
        var stem = simple.EndsWith("Options", StringComparison.Ordinal) ? simple[..^"Options".Length] : simple;

        return SyncNaming.Kebab(stem);
    }

    /// <summary>The simple name of a type name as written: the last segment after any dot.</summary>
    /// <param name="typeName">The type name as written.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleNameOf(string typeName)
    {
        var dot = typeName.LastIndexOf('.');

        return dot >= 0 ? typeName[(dot + 1)..] : typeName;
    }

    /// <summary>The constant in the generated refusal codes class that carries the refusal code.</summary>
    /// <param name="code">The refusal code, <c>&lt;module&gt;.&lt;name&gt;</c>.</param>
    /// <returns>The constant name the refusal codes renderer writes for the code.</returns>
    private static string RefusalConstant(string code)
    {
        var key = code.Contains('.', StringComparison.Ordinal)
            ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
            : code;

        return SyncNaming.ConstName(key);
    }
}
