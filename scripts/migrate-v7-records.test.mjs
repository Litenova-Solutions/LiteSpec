import { test } from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, writeFileSync, readFileSync, readdirSync, statSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { spawnSync } from "node:child_process";

const here = path.dirname(fileURLToPath(import.meta.url));
const script = path.join(here, "migrate-v7-records.mjs");

function tempDir() {
  return mkdtempSync(path.join(tmpdir(), "migrate-v7-"));
}

function runScript(dir, extra = []) {
  return spawnSync("bun", [script, ...extra, dir], { encoding: "utf8" });
}

function writeFile(dir, rel, content) {
  const full = path.join(dir, rel);
  // ensure parent
  const parent = path.dirname(full);
  if (!statSyncSafe(parent)) {
    // create recursively
  }
}

// simple helper to make dirs
import { mkdirSync } from "node:fs";
function ensureDir(p) {
  mkdirSync(p, { recursive: true });
}

function writeText(dir, rel, content) {
  const full = path.join(dir, rel);
  ensureDir(path.dirname(full));
  writeFileSync(full, content, "utf8");
}

function readText(dir, rel) {
  return readFileSync(path.join(dir, rel), "utf8");
}

function statSyncSafe(p) {
  try { return statSync(p); } catch { return null; }
}

function allFiles(dir) {
  const out = [];
  function walk(d) {
    for (const name of readdirSync(d)) {
      const full = path.join(d, name);
      const st = statSync(full);
      if (st.isDirectory()) walk(full);
      else out.push(path.relative(dir, full));
    }
  }
  walk(dir);
  return out.sort();
}

test("use-case changes -> writes", () => {
  const dir = tempDir();
  writeText(dir, "use-case.yaml", `type: use-case\nid: use-case/a.b\ntitle: Do thing\nchanges:\n- aggregate/x.y\n`);
  const r = runScript(dir);
  assert.equal(r.status, 0, r.stderr || r.stdout);
  const out = readText(dir, "use-case.yaml");
  assert.match(out, /^writes:/m);
  assert.doesNotMatch(out, /^changes:/m);
  rmSync(dir, { recursive: true, force: true });
});

test("screen removals", () => {
  const dir = tempDir();
  writeText(dir, "screen.yaml", `type: screen\nid: screen/a.b\ntitle: Screen\nprimaryAction: use-case/a.b\ntabs:\n- screen/x.y\nwizardSteps:\n- step one\nfieldSources:\n- term/a\nbasedOn: constraint/x\n`);
  const r = runScript(dir);
  assert.equal(r.status, 0, r.stderr || r.stdout);
  const out = readText(dir, "screen.yaml");
  for (const field of ["primaryAction", "fieldSources", "basedOn", "tabs", "wizardSteps"]) {
    assert.doesNotMatch(out, new RegExp(`^${field}:`, "m"), `${field} should be removed`);
  }
  rmSync(dir, { recursive: true, force: true });
});

test("integration-event carries -> fields", () => {
  const dir = tempDir();
  writeText(dir, "ie.yaml", `type: integration-event\nid: integration-event/foo\ncarries:\n- name\n`);
  writeText(dir, "de.yaml", `type: domain-event\nid: domain-event/foo.bar\ncarries:\n- name\n`);
  const r = runScript(dir);
  assert.equal(r.status, 0, r.stderr || r.stdout);
  assert.match(readText(dir, "ie.yaml"), /^fields:/m);
  assert.doesNotMatch(readText(dir, "ie.yaml"), /^carries:/m);
  assert.match(readText(dir, "de.yaml"), /^fields:/m);
  assert.doesNotMatch(readText(dir, "de.yaml"), /^carries:/m);
  rmSync(dir, { recursive: true, force: true });
});

test("setting valueType -> value.type", () => {
  const dir = tempDir();
  writeText(dir, "setting.yaml", `type: setting\nid: setting/a.b\ntitle: Setting\nvalueType: integer\ndefault: 5\nchoices: []\n`);
  const r = runScript(dir);
  assert.equal(r.status, 0, r.stderr || r.stdout);
  const out = readText(dir, "setting.yaml");
  assert.match(out, /^value:/m);
  assert.match(out, /type: integer/);
  assert.doesNotMatch(out, /^valueType:/m);
  rmSync(dir, { recursive: true, force: true });
});

test("--check exits non-zero before and zero after", () => {
  const dir = tempDir();
  writeText(dir, "uc.yaml", `type: use-case\nid: use-case/a.b\ntitle: T\nchanges: []\n`);
  const before = runScript(dir, ["--check"]);
  assert.notEqual(before.status, 0);
  const migrate = runScript(dir);
  assert.equal(migrate.status, 0, migrate.stderr || migrate.stdout);
  const after = runScript(dir, ["--check"]);
  assert.equal(after.status, 0, after.stderr || after.stdout);
  rmSync(dir, { recursive: true, force: true });
});

test("idempotency: second run byte-identical", () => {
  const dir = tempDir();
  writeText(dir, "uc.yaml", `type: use-case\nid: use-case/a.b\ntitle: T\nchanges:\n- aggregate/x.y\ninput: a\noutput: b\n`);
  writeText(dir, "screen.yaml", `type: screen\nid: screen/a.b\ntitle: S\nprimaryAction: x\n`);
  const first = runScript(dir);
  assert.equal(first.status, 0, first.stderr || first.stdout);
  const snapshot = new Map();
  for (const f of allFiles(dir)) snapshot.set(f, readText(dir, f));
  const second = runScript(dir);
  assert.equal(second.status, 0, second.stderr || second.stdout);
  for (const f of allFiles(dir)) {
    assert.equal(readText(dir, f), snapshot.get(f), `${f} changed on second run`);
  }
  // also no files changed count? script prints changed 0; check stdout
  assert.match(second.stdout, /changed 0/);
  rmSync(dir, { recursive: true, force: true });
});

test("skipped files and malformed YAML untouched", () => {
  const dir = tempDir();
  const projectContent = "type: project\nname: x\nchanges: keep\n";
  const glossaryContent = "terms: []\nchanges: keep\n";
  const malformed = "type: screen\n  bad: [\n";
  writeText(dir, "project.yaml", projectContent);
  writeText(dir, "glossary.yaml", glossaryContent);
  writeText(dir, "bad.yaml", malformed);
  // nested model/ and book/ skipped dirs
  writeText(dir, "model/nested.yaml", "type: x\nchanges: keep\n");
  writeText(dir, "book/nested.yaml", "type: x\nchanges: keep\n");
  const before = new Map([
    ["project.yaml", readText(dir, "project.yaml")],
    ["glossary.yaml", readText(dir, "glossary.yaml")],
    ["bad.yaml", readText(dir, "bad.yaml")],
    ["model/nested.yaml", readText(dir, "model/nested.yaml")],
    ["book/nested.yaml", readText(dir, "book/nested.yaml")],
  ]);
  const r = runScript(dir);
  // malformed file skipped; others skipped by name/dir; exit 0 (no changes)
  assert.equal(r.status, 0, r.stderr || r.stdout);
  for (const [rel, content] of before) {
    assert.equal(readText(dir, rel), content, `${rel} was modified`);
  }
  rmSync(dir, { recursive: true, force: true });
});
