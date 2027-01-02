// Tests for the compiled executable rule catalog loaded from docs/reference/rules.json.
import { describe, it } from "node:test";
import assert from "node:assert";
import {
  ruleById,
  ruleBySlug,
  ruleCategories,
  ruleDocGuide,
  ruleMarkdown,
  ruleNeighbors,
  ruleSeverities,
  ruleSlug,
  rules,
  rulesCatalog,
  rulesForDocPage,
} from "./rules.ts";
import { pageByPath } from "./spec.ts";

describe("rules catalog", () => {
  it("matches its compiled summary counts", () => {
    assert.strictEqual(rulesCatalog.count, rules.length);
    assert.strictEqual(rulesCatalog.roslynCount, rules.filter((r) => r.engine === "roslyn").length);
    assert.strictEqual(rulesCatalog.cliCount, rules.filter((r) => r.engine === "cli").length);
    assert.strictEqual(rulesCatalog.codeFixCount, rules.filter((r) => r.hasCodeFix).length);
    assert.ok(rulesCatalog.roslynCount >= 90, `expected >= 90 Roslyn rules, got ${rulesCatalog.roslynCount}`);
    assert.ok(rulesCatalog.cliCount >= 300, `expected >= 300 CLI rules, got ${rulesCatalog.cliCount}`);
    assert.ok(rulesCatalog.codeFixCount >= 10, `expected >= 10 CodeFixes, got ${rulesCatalog.codeFixCount}`);
  });

  it("gives every rule a unique ID and slug and a valid docPage", () => {
    const ids = new Set<string>();
    const slugs = new Set<string>();
    for (const rule of rules) {
      assert.ok(!ids.has(rule.id), `duplicate ID ${rule.id}`);
      ids.add(rule.id);
      const slug = ruleSlug(rule);
      assert.ok(!slugs.has(slug), `duplicate slug ${slug}`);
      slugs.add(slug);
      assert.strictEqual(ruleById(rule.id), rule);
      assert.strictEqual(ruleBySlug(slug), rule);
      assert.ok(rule.title.length > 0, rule.id);
      assert.ok(rule.summary.length > 0, rule.id);
      assert.ok(rule.guidance.length > 0, rule.id);
      assert.ok(pageByPath(rule.docPage), `${rule.id} points to missing docPage ${rule.docPage}`);
      assert.ok(ruleDocGuide(rule), `${rule.id} has no guide link`);
    }
  });

  it("exposes categories, severities, docPage grouping, and neighbors", () => {
    assert.ok(ruleCategories().length >= 5);
    assert.ok(ruleSeverities().includes("Error"));
    assert.ok(rulesForDocPage("architecture/domain").length > 0);

    const ls2104 = ruleById("LS2104");
    assert.ok(ls2104, "LS2104 must exist in rules.json");
    assert.strictEqual(ls2104.engine, "roslyn");
    assert.ok(ls2104.examples?.invalid && ls2104.examples?.valid, "LS2104 should include invalid and valid examples");

    const { prev, next } = ruleNeighbors(ls2104);
    assert.ok(prev && next, "LS2104 should have both neighbors");

    const md = ruleMarkdown(ls2104);
    assert.ok(md.startsWith("# LS2104:"), md.slice(0, 40));
    assert.ok(md.includes("dotnet litespec explain LS2104"), md);
    assert.ok(/^[\x00-\x7F]*$/.test(md), "rule Markdown must remain plain ASCII");

    for (const id of ["LS4002", "LS4003", "LS4004", "LS4005", "LS4007"]) {
      const rule = ruleById(id);
      assert.ok(rule, `${id} must exist in rules.json`);
      assert.strictEqual(rule.engine, "roslyn");
      assert.strictEqual(rule.docPage, "architecture/verification");
      assert.ok(rule.examples?.invalid && rule.examples?.valid, `${id} should include invalid and valid examples`);
    }

    for (const code of ["calculation-proof-weak", "concurrency-proof-sequential", "invariant-proof-example-only"]) {
      const rule = ruleById(code);
      assert.ok(rule, `${code} must exist in rules.json`);
      assert.strictEqual(rule.engine, "cli");
    }
  });
});
