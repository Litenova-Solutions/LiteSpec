// Tests for the agent-facing text: page descriptions keep the first sentence
// of the lead with page links rewritten, the agent protocol region loads
// from the consumer template and fills every placeholder, the root index
// embeds the filled block with each placeholder explained, no llms.txt
// output keeps a relative link, and every selection index leaves out the
// maintainer page, lists the tool pages, groups pages by artifact kind, names
// the UI Registry in the release index and in svelte selections only, and
// stays under 25 KB.
import { describe, it } from "node:test";
import assert from "node:assert";
import { describe as describePage, rootLlmsText, selectionLlmsText, versionLlmsText } from "./agent-text.ts";
import {
  AGENT_PROTOCOL_CLOSE,
  AGENT_PROTOCOL_OPEN,
  AGENT_PROTOCOL_PLACEHOLDERS,
  SITE_DEFAULT_COMMAND,
  formatSelectionKey,
  loadAgentProtocolRegion,
  precedenceSentence,
  renderAgentProtocol,
  selectionValues,
  siteDefaultValues,
} from "./agent-protocol.ts";
import { SITE_ORIGIN } from "./origin.ts";
import { pageByFile, selectionKey, selections, version, type Page } from "./spec.ts";

describe("page description", () => {
  it("keeps only the first sentence of the lead", () => {
    const page = {
      file: "docs/core/sample.md",
      title: "Sample",
      style: "standard",
      intent: "First sentence states the subject. Second sentence gives detail.",
    } as Page;
    assert.strictEqual(describePage(page), "First sentence states the subject.");
  });

  it("cuts a synthetic lead at its first sentence and rewrites its links", () => {
    const page = {
      file: "docs/core/sample.md",
      title: "Sample",
      style: "standard",
      intent: "First [scope](scope.md)\nline. Second stays out.",
    } as Page;
    assert.strictEqual(describePage(page), `First [scope](${SITE_ORIGIN}/${version}/core/scope.md) line.`);
  });

  it("rewrites relative page links to absolute raw URLs", () => {
    const page = {
      file: "docs/packs/svelte/sample.md",
      title: "Sample",
      style: "standard",
      intent: "See [Components](components.md) and the [Svelte Stack](stack.md).",
    } as Page;
    assert.strictEqual(
      describePage(page),
      `See [Components](${SITE_ORIGIN}/${version}/packs/svelte/components.md) and the [Svelte Stack](${SITE_ORIGIN}/${version}/packs/svelte/stack.md).`,
    );
  });

  it("leaves external links alone", () => {
    const page = {
      file: "docs/guide/sample.md",
      title: "Sample",
      style: "how-to",
      intent: "Fetch the [GitHub release](https://github.com/Litenova-Solutions/LiteSpec/releases) archives.",
    } as Page;
    assert.strictEqual(
      describePage(page),
      "Fetch the [GitHub release](https://github.com/Litenova-Solutions/LiteSpec/releases) archives.",
    );
  });

  it("falls back for the glossary", () => {
    assert.strictEqual(describePage(pageByFile("docs/reference/glossary.md")!), "One heading per term, in alphabetical order.");
  });

  it("falls back for a page with no lead", () => {
    const page = { title: "Sample", style: "standard", intent: "" } as Page;
    assert.strictEqual(describePage(page), `The Sample page of the LiteSpec ${version} release.`);
  });
});

describe("agent protocol region", () => {
  it("loads the fenced region from the consumer template", () => {
    const region = loadAgentProtocolRegion();
    assert.ok(region.startsWith(AGENT_PROTOCOL_OPEN), region.slice(0, 60));
    assert.ok(region.endsWith(AGENT_PROTOCOL_CLOSE), region.slice(-60));
  });

  it("holds 40 lines or fewer", () => {
    assert.ok(loadAgentProtocolRegion().split("\n").length <= 40);
  });

  it("opens with the precedence sentence", () => {
    const lines = loadAgentProtocolRegion().split("\n");
    assert.strictEqual(lines[1], precedenceSentence("__LITESPEC_COMMAND__"));
  });

  it("holds exactly the eight known placeholders", () => {
    const found = [...new Set(loadAgentProtocolRegion().match(/__[A-Z0-9_]+__/g) ?? [])].sort();
    assert.deepStrictEqual(
      found,
      AGENT_PROTOCOL_PLACEHOLDERS.map((entry) => entry.placeholder).sort(),
    );
  });

  it("replaces every placeholder verbatim", () => {
    const region = AGENT_PROTOCOL_PLACEHOLDERS.map((entry) => `${entry.placeholder}=${entry.placeholder}`).join("\n");
    const out = renderAgentProtocol(region, {
      version: "$&1.0",
      packageVersion: "$&1.0-rc.1",
      size: "large",
      shape: "server",
      stacks: "dotnet, svelte",
      extensions: "delivery",
      layers: "intent and behavior: litespec, implementation and proof: own",
      docs: "https://litespec.dev/7.0.0/select/server.dotnet.svelte/llms.txt",
      command: "litespec",
    });
    assert.ok(out.includes("$&1.0-rc.1=$&1.0-rc.1"), out);
    assert.ok(!/__[A-Z0-9_]+__/.test(out), out);
  });

  it("fills the real region with no placeholder left", () => {
    const out = renderAgentProtocol(loadAgentProtocolRegion(), siteDefaultValues());
    assert.ok(!/__[A-Z0-9_]+__/.test(out), out);
    assert.ok(out.includes(precedenceSentence(SITE_DEFAULT_COMMAND)), out);
  });

  it("joins stacks and extensions with comma and space, or none", () => {
    const filled = selectionValues({
      size: "large",
      shape: "server",
      stacks: ["dotnet", "svelte"],
      extensions: ["delivery", "ai-mcp"],
      selectionKey: "server.dotnet.svelte",
    });
    assert.strictEqual(filled.stacks, "dotnet, svelte");
    assert.strictEqual(filled.extensions, "delivery, ai-mcp");
    const bare = selectionValues({ size: "small", shape: "server", stacks: ["dotnet"], extensions: [], selectionKey: "server.dotnet" });
    assert.strictEqual(bare.extensions, "none");
  });

  it("renders none for an empty stack list", () => {
    const bare = selectionValues({ size: "small", shape: "client-only", stacks: [], extensions: [], selectionKey: "client-only" });
    assert.strictEqual(bare.stacks, "none");
  });

  it("joins a selection key from its shape and stacks", () => {
    assert.strictEqual(formatSelectionKey("server", ["dotnet", "svelte"]), "server.dotnet.svelte");
    assert.strictEqual(formatSelectionKey("server", []), "server");
  });
});

describe("root index", () => {
  const block = renderAgentProtocol(loadAgentProtocolRegion(), siteDefaultValues());
  const text = rootLlmsText(block);

  it("embeds the filled default block", () => {
    assert.ok(text.includes("default selection"), text);
    assert.ok(text.includes(AGENT_PROTOCOL_OPEN), text);
    assert.ok(text.includes(precedenceSentence(SITE_DEFAULT_COMMAND)), text);
  });

  it("explains every placeholder", () => {
    for (const entry of AGENT_PROTOCOL_PLACEHOLDERS) {
      assert.ok(text.includes(entry.placeholder), entry.placeholder);
      assert.ok(text.includes(entry.takes), entry.placeholder);
    }
  });
});

/** Every Markdown link target in the text, outside inline code spans. */
function linkTargets(text: string): string[] {
  const withoutCode = text
    .split("`")
    .filter((_, index) => index % 2 === 0)
    .join("");
  return [...withoutCode.matchAll(/\]\(\s*([^)\s]+)/g)].map((match) => match[1]);
}

/** Asserts no target is relative: each names a scheme, an absolute path, or an anchor. */
function assertNoRelativeLinks(text: string, name: string): void {
  for (let target of linkTargets(text)) {
    if (target.startsWith("<") && target.endsWith(">")) target = target.slice(1, -1);
    assert.ok(/^(?:[a-zA-Z][a-zA-Z0-9+.-]*:|\/\/|\/|#)/.test(target) || target === "", `${name} keeps relative link ${target}`);
  }
}

describe("selection index", () => {
  it("lists no maintainer page in any selection", () => {
    for (const selection of selections()) {
      const text = selectionLlmsText(selection);
      assert.ok(!text.includes("/core/maintaining.md"), selectionKey(selection));
      assert.ok(!text.includes("Maintaining the Standards"), selectionKey(selection));
    }
  });

  it("keeps the authoring page in every selection", () => {
    for (const selection of selections()) {
      assert.ok(selectionLlmsText(selection).includes("Authoring Standard"), selectionKey(selection));
    }
  });

  it("lists the tool pages and the published urls page in every selection", () => {
    const files = ["tools/rules", "tools/model", "tools/new", "tools/skill", "reference/published-urls"];
    for (const selection of selections()) {
      const text = selectionLlmsText(selection);
      for (const file of files) {
        assert.ok(text.includes(`${SITE_ORIGIN}/${version}/${file}.md`), `${selectionKey(selection)} misses ${file}`);
      }
    }
  });

  it("groups the selection pages by artifact kind", () => {
    const selection = selections().find((entry) => selectionKey(entry) === "server.dotnet.svelte")!;
    const text = selectionLlmsText(selection);
    assert.ok(text.includes("## By Artifact"), text);
    assert.ok(!text.includes("- any:"), "an any line is listed");
    const line = text.split("\n").find((entry) => entry.startsWith("- endpoint:"));
    assert.ok(line, "no endpoint line");
    assert.ok(line.includes("HTTP API"), line);
    assert.ok(!line.includes("Maintaining the Standards"), line);
  });

  it("keeps every selection index under 25 KB", () => {
    for (const selection of selections()) {
      const bytes = Buffer.byteLength(selectionLlmsText(selection), "utf8");
      assert.ok(bytes < 25 * 1024, `${selectionKey(selection)} is ${bytes} bytes`);
    }
  });
});

describe("UI Registry links", () => {
  it("names the catalog and the index in the release index", () => {
    const text = versionLlmsText();
    assert.ok(text.includes("## UI Registry"), text);
    assert.ok(text.includes(`${SITE_ORIGIN}/${version}/ui-registry/`), text);
    assert.ok(text.includes(`${SITE_ORIGIN}/${version}/r/index.json`), text);
    assert.ok(text.includes("`litespec ui registry`"), text);
  });

  it("names the catalog and the index in a svelte selection index", () => {
    const selection = selections().find((entry) => selectionKey(entry) === "server.dotnet.svelte")!;
    const text = selectionLlmsText(selection);
    assert.ok(text.includes("## UI Registry"), text);
    assert.ok(text.includes(`${SITE_ORIGIN}/${version}/ui-registry/`), text);
    assert.ok(text.includes(`${SITE_ORIGIN}/${version}/r/index.json`), text);
    assert.ok(text.includes("`litespec ui registry add <name>`"), text);
  });

  it("leaves the UI Registry out of a selection with no svelte stack", () => {
    for (const key of ["server.dotnet", "client-only.android"]) {
      const selection = selections().find((entry) => selectionKey(entry) === key)!;
      assert.ok(!selectionLlmsText(selection).includes("## UI Registry"), key);
    }
  });
});

describe("relative links", () => {
  it("keeps no relative link in the release index", () => {
    assertNoRelativeLinks(versionLlmsText(), "release index");
  });

  it("keeps no relative link in any selection index", () => {
    for (const selection of selections()) {
      assertNoRelativeLinks(selectionLlmsText(selection), selectionKey(selection));
    }
  });

  it("keeps no relative link in the root index", () => {
    const block = renderAgentProtocol(loadAgentProtocolRegion(), siteDefaultValues());
    assertNoRelativeLinks(rootLlmsText(block), "root index");
  });
});
