import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import noStateSyncEffect from "../src/no-state-sync-effect.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const ts = { parser: tseslint.parser };

describe("no-state-sync-effect", () => {
  it("refuses an effect whose whole body copies a plain value into $state", () => {
    ruleTester.run("no-state-sync-effect", noStateSyncEffect, {
      valid: [
        {
          code: `<script>let { title } = $props(); let draft = $state(""); $effect(() => { forced = readForcedState(title); });</script><p>{draft}</p>`,
          filename: "src/lib/components/blocks/panel.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script>let { title } = $props(); let draft = $state(""); $effect(() => { if (title === draft) return; draft = title; });</script><p>{draft}</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script>let { title } = $props(); $effect(() => { document.title = title; });</script><h1>{title}</h1>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `let notified = $state(""); $effect(() => { notified = search; onSearch(search); }); export const view = () => notified;`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
        },
        {
          code: `let language = $state(""); $effect(() => { const observer = new MutationObserver(() => {}); observer.observe(document); return () => observer.disconnect(); }); export const current = () => language;`,
          filename: "src/lib/app/i18n/reader-words.svelte.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `<script>let { title } = $props(); let draft = $state(""); $effect(() => { draft = title; });</script><p>{draft}</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "stateSyncEffect", data: { target: "draft" } }],
        },
        {
          code: `let draft = $state(""); $effect(() => (draft = expense.name)); export const view = () => draft;`,
          filename: "src/lib/screens/expense-record/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "stateSyncEffect", data: { target: "draft" } }],
        },
        {
          code: `export function expenseListScreen() { let draft = $state(""); $effect.pre(() => { draft = currentSearch; }); return { draft }; }`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "stateSyncEffect", data: { target: "draft" } }],
        },
      ],
    });
  });
});
