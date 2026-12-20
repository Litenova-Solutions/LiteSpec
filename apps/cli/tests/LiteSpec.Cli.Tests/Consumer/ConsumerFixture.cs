using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>
/// Builds the throwaway small consumer every consumer case validates: a library-style shop with
/// one module, one aggregate, one use case with its results, one rule and
/// one domain event, actors, roles, permissions, entry points, one requirement, one
/// decision, and one page per document style. Records live in record files with
/// explanations beside them; guides and tools are documents. Every test owns its own folder.
/// </summary>
static class ConsumerFixture
{
    /// <summary>Two-space indent with relaxed escaping for fixture JSON.</summary>
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    static readonly Lazy<ManifestInfo> Manifest = new(ReadManifest);

    /// <summary>Gets the pinned release the fixture project reviews, from the tracked manifest.</summary>
    public static string ManifestVersion => Manifest.Value.Version;

    /// <summary>Gets the first extension id in the tracked manifest, or <c>outbox</c>.</summary>
    public static string KnownExtension => Manifest.Value.KnownExtension;

    /// <summary>One fixture record: repository-relative record path, fields JSON, explanation Markdown or null.</summary>
    sealed record RecordSpec(string Relative, string Fields, string? Explanation);

    /// <summary>One fixture document: repository-relative path, frontmatter JSON, body.</summary>
    sealed record DocumentSpec(string Relative, string Meta, string Body);

    // Every prose sentence stays inside the prose measures and every record
    // carries its required fields, so the baseline case proves the checks
    // rather than the fixture.
    static readonly RecordSpec[] Records =
    [
        new(".litespec/intent/goals/faster-delivery/faster-delivery.yaml",
            """
            {"type":"goal","id":"goal/faster-delivery","title":"Faster Delivery","summary":"Orders reach customers within two days.","statement":"Every order reaches its customer within two days.","measure":"Median days from order to delivery.","target":"Under two days."}
            """,
            null),
        new(".litespec/intent/flows/submit-and-reimburse/submit-and-reimburse.yaml",
            """
            {"type":"flow","id":"flow/submit-and-reimburse","title":"Submit and Reimburse","actor":"actor/customer","serves":["goal/faster-delivery"],"summary":"A customer submits a claim and is reimbursed.","finishedWhen":"The customer holds the reimbursement.","startedWhen":"The customer has a claim to submit.","steps":[{"id":"step/submit-and-reimburse.submit-claim","title":"Submit Claim","statement":"The customer submits the order.","actor":"actor/customer","carries":["requirement/pricing.flat-fee"],"branches":[{"when":"The shop refuses the claim.","ends":"The claim is refused and nothing is reimbursed."}]}]}
            """,
            """
            # Submit and Reimburse

            ## Example

            Alex submits a claim on Monday and is reimbursed by Friday.

            """),
        new(".litespec/intent/problems/slow-delivery/slow-delivery.yaml",
            """
            {"type":"problem","id":"problem/slow-delivery","title":"Slow Delivery","summary":"Orders take weeks to arrive.","statement":"Orders take weeks to arrive.","evidence":[{"claim":"Orders take weeks to arrive while customers wait for delivery.","source":"Support log from the last sale week.","readOn":"2026-01-01","kind":"observed"}],"affects":["actor/customer"],"failureCases":["An order waits weeks for delivery while the customer asks the shop where it is.","The customer cancels the order after waiting past the promised date."],"workaround":"Customers call the shop to ask where the order is. The shop answers from memory with no record of the wait.","cost":"Each waiting order costs the shop one support call and risks one canceled order.","resolutionCriteria":["Every order reaches its customer within two days.","The customer sees the delivery date without asking the shop."]}
            """,
            null),
        new(".litespec/product.yaml",
            """
            {"type":"product","id":"product/fixture","title":"Fixture Shop","summary":"The shop sells printed books to readers in one city.","boundary":"The shop sells printed books to readers.","users":["actor/customer"]}
            """,
            null),
        new(".litespec/intent/problems/slow-delivery/features/pricing/pricing.yaml",
            """
            {"type":"feature","id":"feature/pricing","title":"Pricing","summary":"The shop charges one flat fee on every order.","offering":"Every order carries a flat fee of one euro.","advances":["goal/faster-delivery"],"successCriteria":["Every order carries a flat fee of one euro.","Every receipt shows the same fee line."],"excludes":["The shop offers no discount outside the flat fee.","Delivery speed stays outside this feature."]}
            """,
            """
            # Pricing

            The shop charges one flat fee on every order.

            ## Example

            Alex orders two books on Monday and pays one fee at checkout.

            """),
        new(".litespec/intent/problems/slow-delivery/features/pricing/requirements/flat-fee/flat-fee.yaml",
            """
            {"type":"requirement","id":"requirement/pricing.flat-fee","title":"Flat fee","kind":"policy","statement":"Every order carries a flat fee of one euro.","rationale":"One fee keeps every receipt readable.","values":[{"value":"EUR 1.00","effectiveFrom":"2026-01-01"}],"basedOn":["decision/0001-launch"]}
            """,
            null),
        new(".litespec/intent/decisions/0001-launch/0001-launch.yaml",
            """
            {"type":"decision","id":"decision/0001-launch","title":"Launch with a flat fee","options":[{"name":"Flat fee","pros":"Every receipt shows the same fee line.","cons":"Large orders pay too little for delivery."},{"name":"Percentage","pros":"Large orders carry their delivery cost.","cons":"Every receipt needs its own math."}],"choice":"Flat fee","consequences":"Every receipt shows the same fee line.","reopenedWhen":"The fee changes when delivery costs move.","basedOn":[],"context":"The shop opens with one fee it can state on every page."}
            """,
            """
            # Launch with a Flat Fee

            The shop opens with one flat fee that it can state on every page.

            ## Context

            The shop opens with one fee it can state on every page.

            ## Options

            A flat fee is simple, and a percentage fee follows the cost of delivery.

            ## Decision

            The shop charges a flat fee on every order.

            ## Consequences

            Every receipt shows the same fee line.

            ## Evidence

            The launch plan states the fee on its first page.

            ## Revisit Conditions

            The fee changes when delivery costs move.

            """),
        new(".litespec/intent/actors/customer/customer.yaml",
            """
            {"type":"actor","id":"actor/customer","title":"Customer","kind":"person","belongsToTeam":false,"summary":"A customer buys books from the shop.","holds":["role/customer"],"responsibilities":["Buys books from the shop.","Cancels orders before shipment."],"knowledge":["The product assumes the customer knows the order they placed.","The product assumes the customer knows their own delivery address."]}
            """,
            """
            # Customer

            A customer buys books from the shop.

            """),
        new(".litespec/intent/roles/customer/customer.yaml",
            """
            {"type":"role","id":"role/customer","title":"Customer","summary":"A customer holds this role on their own orders.","scope":"self","excludes":["The customer acts only on their own orders.","The customer holds no other permission."]}
            """,
            null),
        new(".litespec/behavior/modules/orders/permissions.yaml",
            """
            {"type":"permission-set","id":"permissions","title":"Permissions","permissions":[{"id":"permission/cancel-order","title":"Cancel order","meaning":"The holder cancels an order they placed.","grantedTo":["role/customer"]}]}
            """,
            null),
        new(".litespec/behavior/entry-points/web/entry-point.yaml",
            """
            {"type":"entry-point-set","title":"Entry points","entryPoints":[{"id":"entry-point/web","title":"Web shop","kind":"browser","authentication":["session"],"audience":["actor/customer"]}]}
            """,
            null),
        new(".litespec/behavior/modules/orders/module.yaml",
            """
            {"type":"module","id":"module/orders","title":"Orders","summary":"Orders keeps every order claim and cancels it before shipment.","dependsOn":[],"covers":["Orders keeps every order claim.","Orders cancels an order claim before shipment."],"excludes":["Orders depends on no other module.","Orders calls no other module."]}
            """,
            """
            # Orders

            The orders module keeps every order claim.

            """),
        new(".litespec/behavior/modules/orders/refusals.yaml",
            """
            {"type":"refusal-set","summary":"The refusals the orders module returns.","refusals":[{"id":"refusal/orders.cancel-refused","title":"Cancel Refused","meaning":"The shipment already left, so the cancel is refused.","category":"precondition"}]}
            """,
            null),
        new(".litespec/behavior/modules/orders/aggregates/order-claims/rules/cancel-before-shipment-only/cancel-before-shipment-only.yaml",
            """
            {"type":"rule","id":"rule/order-claim.cancel-before-shipment-only","title":"Cancel before shipment only","kind":"precondition","statement":"A customer cancels an order claim only before its shipment leaves.","governs":["use-case/orders.cancel-order","aggregate/orders.order-claim"],"refusal":"refusal/orders.cancel-refused","basedOn":[],"fulfills":["requirement/pricing.flat-fee"]}
            """,
            null),
        new(".litespec/behavior/modules/orders/aggregates/order-claims/domain-events/order-canceled/order-canceled.yaml",
            """
            {"type":"domain-event","id":"domain-event/order-claim.order-canceled","title":"Order canceled","meaning":"An order claim was canceled.","fields":[{"name":"orderId","type":"text"}],"ignored":true}
            """,
            null),
        new(".litespec/behavior/modules/orders/aggregates/order-claims/aggregate.yaml",
            """
            {"type":"aggregate","id":"aggregate/orders.order-claim","title":"Order claim","states":[{"name":"Draft","meaning":"The claim is open for changes."},{"name":"Canceled","meaning":"The customer canceled the claim."}],"transitions":[{"from":"-","to":"Draft"},{"from":"Draft","to":"Canceled","movedBy":"use-case/orders.cancel-order"}],"data":[{"name":"orderId","meaning":"The order this claim states.","classification":"internal"}]}
            """,
            """
            # Order Claim

            ## Transitions

            <!-- generated:transitions -->
            | From | To | Triggered By |
            |:---|:---|:---|
            | Draft | Canceled | use-case/orders.cancel-order |
            <!-- /generated:transitions -->

            ## Data

            <!-- generated:data -->
            | Name | Meaning | Data Class | Classification |
            |:---|:---|:---|:---|
            | orderId | The order this claim states. |  | internal |
            <!-- /generated:data -->

            """),
        new(".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml",
            """
            {"type":"use-case","id":"use-case/orders.cancel-order","title":"Cancel order","kind":"command","summary":"A customer cancels an order claim before shipment.","access":{"grant":"permission/cancel-order","tenant":"own"},"via":["entry-point/web"],"http":{"method":"POST","route":"/orders/{orderId}/cancel"},"inputs":[{"name":"orderId","meaning":"The order the customer cancels.","type":"id","identifies":"aggregate/orders.order-claim","required":true,"origin":"caller","classification":"internal"}],"writes":["aggregate/orders.order-claim"],"idempotency":{"mode":"key","key":"{orderId}","scope":"tenant","replay":"returns-first-result"},"audit":{"level":"required","category":"monetary-action","targetKind":"aggregate/orders.order-claim","target":"orderId"},"raises":["domain-event/order-claim.order-canceled"],"fulfills":["requirement/pricing.flat-fee"],"steps":[{"statement":"The customer sends the order identifier.","cites":["aggregate/orders.order-claim"]},{"statement":"Orders checks the cancel rule against the shipment.","cites":["rule/order-claim.cancel-before-shipment-only"]},{"statement":"Orders refuses the cancel with `orders.cancel-refused` when the shipment already left.","cites":["result/cancel-order.cancel-refused","rule/order-claim.cancel-before-shipment-only"]},{"statement":"Orders cancels the claim and raises the canceled event.","cites":["result/cancel-order.order-canceled","domain-event/order-claim.order-canceled","aggregate/orders.order-claim"]}],"results":[{"id":"result/cancel-order.order-canceled","title":"Order canceled","outcome":"success","meaning":"The order claim was canceled."},{"id":"result/cancel-order.cancel-refused","title":"Cancel refused","outcome":"refusal","refusal":"refusal/orders.cancel-refused","message":"The shipment already left, so the cancel is refused."}]}
            """,
            null),
    ];

    static readonly DocumentSpec[] Documents =
    [
        new(".litespec/implementation/first-run.md",
            """
            {"type":"tutorial","id":"first-run","title":"Run It For The First Time"}
            """,
            """
            # Run It for the First Time

            ## Purpose

            This lesson starts the shop on a reader machine.

            ## Prerequisites

            - The reader installed the runtime the README names.

            ## Lesson

            Run the start command and open the shop page.

            ## What You Built

            The shop answers on the reader machine now.

            """),
        new(".litespec/implementation/add-a-pack.md",
            """
            {"type":"how-to","id":"add-a-pack","title":"Add A Seed Pack"}
            """,
            """
            # Add a Seed Pack

            ## Purpose

            This page adds one seed pack to the shop.

            ## Procedure

            1. Copy the pack file into the packs folder.
            2. Run the seed command the README names.

            ## Check

            The shop lists the pack on its packs page.

            """),
        new(".litespec/implementation/fixture-up.md",
            """
            {"type":"command","id":"fixture-up","title":"Fixture Up"}
            """,
            """
            # Fixture Up

            ## Name

            `fixture up` starts the shop.

            ## Synopsis

            ```bash
            fixture up [--detach]
            ```

            ## Description

            The command starts the shop and its database.

            ## Arguments

            | Argument | Required | Effect |
            |:---|:---|:---|
            | `target` | no | Selects the shop to start. |

            ## Options

            | Option | Default | Effect |
            |:---|:---|:---|
            | `--detach` | off | Starts the shop behind the terminal. |

            ## Exit Codes

            | Code | Meaning |
            |:---|:---|
            | `0` | The shop started. |
            | `1` | The shop failed to start. |

            ## Examples

            Start the shop from its root:

            ```bash
            fixture up
            ```

            ## Underneath

            The command runs the database and then the shop.

            """),
        new(".litespec/implementation/ports.md",
            """
            {"type":"reference","id":"ports","title":"Allocated Ports"}
            """,
            """
            # Allocated Ports

            ## Intent

            This page lists the ports the shop uses.

            ## Reference

            | Name | Value |
            |:---|:---|
            | `shop` | `5080` |

            """),
        new(".litespec/implementation/configuration.md",
            """
            {"type":"configuration","id":"configuration","title":"Fixture Settings"}
            """,
            """
            # Fixture Settings

            ## Intent

            This page lists the settings the shop reads.

            ## Settings

            | Setting | Meaning |
            |:---|:---|
            | `seedPack` | The pack the shop seeds. |

            ## Precedence

            The file sets the base and flags win.

            """),
    ];

    const string GlossaryJsonText = """
        {"schemaVersion":2,"terms":[{"id":"term/order-claim","term":"order claim","meaning":"A claim stating what a customer ordered from the shop.","layer":"intent","labels":{"nl":"orderclaim","de":"Bestellanspruch"},"rejected":[{"word":"orderclaim","reason":"the words stay separate."}]},{"id":"term/self-scope","term":"self scope","meaning":"The reach of a grant over the customer's own orders only.","layer":"intent"}],"mannered":[{"term":"load-bearing","instead":"required"}]}
        """;

    sealed record ManifestInfo(string Version, string KnownExtension);

    static ManifestInfo ReadManifest()
    {
        var manifest = (JsonObject)RecordText.Read(Path.Combine(TestCli.Repository, "litespec.manifest.yaml"))!;
        var version = (string?)manifest["version"] ?? throw new InvalidOperationException("The manifest names no version.");
        var known = manifest["extensions"] is JsonObject extensions && extensions.Count > 0
            ? extensions.Select(pair => pair.Key).First()
            : "outbox";
        return new ManifestInfo(version, known);
    }

    /// <summary>Serializes a JSON value with two-space indent and relaxed escaping.</summary>
    /// <param name="node">The JSON value to serialize.</param>
    /// <returns>The indented JSON text.</returns>
    public static string Stringify(JsonNode? node) => node!.ToJsonString(Json);

    /// <summary>Parses inline JSON into a JSON value.</summary>
    /// <param name="json">The inline JSON text to parse.</param>
    /// <returns>The parsed JSON value.</returns>
    public static JsonNode Meta(string json) => JsonNode.Parse(json)!;

    /// <summary>Combines frontmatter JSON and a body into one document.</summary>
    /// <param name="meta">The frontmatter JSON value.</param>
    /// <param name="body">The document body text after the frontmatter.</param>
    /// <returns>The complete document text.</returns>
    public static string Page(JsonNode meta, string body) =>
        $"---\n{YamlWriter.Write(RecordText.TextOf(meta))}---\n{body}";

    /// <summary>The layers object a project file claims: Intent, Behavior when asked, and each claimed Implementation or Proof practice.</summary>
    /// <param name="implementation">The Implementation practice, litespec or own, or null when the layer is not claimed.</param>
    /// <param name="proof">The Proof practice, litespec or own, or null when the layer is not claimed.</param>
    /// <param name="behavior">Whether the Behavior layer is claimed.</param>
    /// <returns>The layers object of a project file.</returns>
    public static JsonObject Layers(string? implementation = "litespec", string? proof = "litespec", bool behavior = true)
    {
        var layers = new JsonObject { ["intent"] = "litespec" };

        if (behavior)
        {
            layers["behavior"] = "litespec";
        }

        if (implementation is not null)
        {
            layers["implementation"] = implementation;
        }

        if (proof is not null)
        {
            layers["proof"] = proof;
        }

        return layers;
    }

    /// <summary>The layers object a named claim declares, for the tests that claim one shape of the layers.</summary>
    /// <param name="name">The claim name: intent-only, intent-and-behavior, own-code-without-proof, proof-without-code, own-code-and-proof, litespec-code-own-proof or litespec-code-and-proof.</param>
    /// <returns>The layers object of a project file.</returns>
    public static JsonObject Claim(string name) => name switch
    {
        "intent-only" => Layers(null, null, behavior: false),
        "intent-and-behavior" => Layers(null, null),
        "own-code-without-proof" => Layers("own", null),
        "proof-without-code" => Layers(null, "own"),
        "own-code-and-proof" => Layers("own", "own"),
        "litespec-code-own-proof" => Layers("litespec", "own"),
        _ => Layers("litespec", "litespec"),
    };

    /// <summary>Builds a fresh fixture consumer in its own temporary folder.</summary>
    /// <returns>The temporary folder holding the fixture consumer.</returns>
    public static TempFolder Create()
    {
        var folder = TestCli.Temp("consumer");
        // The project file drives path resolution. The fixture declares no frontend,
        // so the controlled UI validator stays out of these cases.
        var project = new JsonObject
        {
            ["schemaVersion"] = 2,
            ["project"] = new JsonObject { ["name"] = "fixture" },
            ["size"] = "small",
            ["stacks"] = new JsonArray("dotnet"),
            ["layers"] = new JsonObject
            {
                ["intent"] = "litespec",
                ["behavior"] = "litespec",
                ["implementation"] = "litespec",
                ["proof"] = "litespec",
            },
            ["reviewedLiteSpecVersion"] = ManifestVersion,
            ["paths"] = new JsonObject
            {
                ["docs"] = ".litespec",
                ["behaviorDocs"] = ".litespec/behavior",
            },
            ["frontends"] = new JsonArray(),
            ["selectedExtensions"] = new JsonArray(),
        };
        WriteFile(folder.Path, ".litespec/project.yaml", $"{Stringify(project)}\n");
        foreach (var record in Records)
        {
            TestRecords.Write(folder.Path, record.Relative, record.Fields);

            if (record.Explanation is not null)
            {
                TestRecords.Explain(folder.Path, Path.ChangeExtension(record.Relative, ".md"), record.Explanation);
            }
        }

        foreach (var document in Documents)
        {
            WriteFile(folder.Path, document.Relative, Page(Meta(document.Meta), document.Body));
        }

        TestRecords.Write(folder.Path, ".litespec/glossary.yaml", GlossaryJsonText);
        return folder;
    }

    /// <summary>
    ///     Builds a throwaway LiteSpec release a test points the tool at with
    ///     <c>LITESPEC_HOME</c>: the tracked manifest with its schemas, mutated in place.
    /// </summary>
    /// <param name="mutateManifest">The change to apply to the copied manifest, or null to keep it as tracked.</param>
    /// <returns>The temporary folder holding the throwaway LiteSpec release.</returns>
    public static TempFolder CreateHome(Action<JsonObject>? mutateManifest = null)
    {
        var home = TestCli.Temp("consumer-home");
        File.Copy(
            Path.Combine(TestCli.Repository, "litespec.manifest.yaml"),
            Path.Combine(home.Path, "litespec.manifest.yaml"));
        var schemas = Path.Combine(home.Path, "schemas");
        Directory.CreateDirectory(schemas);
        foreach (var schema in Directory.GetFiles(Path.Combine(TestCli.Repository, "schemas")))
        {
            File.Copy(schema, Path.Combine(schemas, Path.GetFileName(schema)));
        }

        if (mutateManifest is not null)
        {
            var manifest = (JsonObject)RecordText.Read(Path.Combine(home.Path, "litespec.manifest.yaml"))!;
            mutateManifest(manifest);
            File.WriteAllText(Path.Combine(home.Path, "litespec.manifest.yaml"), $"{Stringify(manifest)}\n");
        }

        return home;
    }

    /// <summary>Writes a file under the fixture root, creating its directory.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="relative">The file path under the root.</param>
    /// <param name="contents">The file contents to write.</param>
    public static void WriteFile(string root, string relative, string contents)
    {
        var file = Resolve(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, contents);
    }

    /// <summary>Reads a file under the fixture root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="relative">The file path under the root.</param>
    /// <returns>The file text.</returns>
    public static string ReadFile(string root, string relative) => File.ReadAllText(Resolve(root, relative));

    /// <summary>Mutates one record file's fields, leaving its explanation alone.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="relative">The record file path under the root.</param>
    /// <param name="mutate">The change to apply to the fields object.</param>
    public static void MutateMeta(string root, string relative, Action<JsonObject> mutate)
    {
        var node = (JsonObject)JsonNode.Parse(YamlText.Parse(ReadFile(root, relative)).ToJson())!;
        mutate(node);
        WriteFile(root, relative, RecordFile.Write(node));
    }

    /// <summary>Mutates one YAML data file under the fixture root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="relative">The YAML file path under the root.</param>
    /// <param name="mutate">The change to apply to the YAML object.</param>
    public static void MutateYaml(string root, string relative, Action<JsonObject> mutate) =>
        MutateMeta(root, relative, mutate);

    /// <summary>Mutates <c>.litespec/project.yaml</c>.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="mutate">The change to apply to the project object.</param>
    public static void MutateProject(string root, Action<JsonObject> mutate)
    {
        var project = (JsonObject)JsonNode.Parse(ReadFile(root, ".litespec/project.yaml"))!;
        mutate(project);
        WriteFile(root, ".litespec/project.yaml", $"{Stringify(project)}\n");
    }

    /// <summary>Rewrites one file's text through a transform.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="relative">The file path under the root.</param>
    /// <param name="transform">The change to apply to the file text.</param>
    public static void MutateBody(string root, string relative, Func<string, string> transform) =>
        WriteFile(root, relative, transform(ReadFile(root, relative)));

    static string Resolve(string root, string relative) =>
        Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
}
