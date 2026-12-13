import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import routeLayoutVocabulary from "../src/route-layout-vocabulary.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const tsSvelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};
const file = "src/routes/expenses/+page.svelte";

/** One expected report for a token and the category it sets. */
const report = (token, category) => ({
  messageId: "layoutClass",
  data: { token, category },
});

describe("route-layout-vocabulary", () => {
  it("allows arrangement classes, a dynamic class part, and files outside routes", () => {
    ruleTester.run("route-layout-vocabulary", routeLayoutVocabulary, {
      valid: [
        { code: `<div class="flex items-center justify-between">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="grid-cols-2 items-start hidden md:flex">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class={\`flex \${size}\`}>A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="p-4">A</div>`, filename: "src/lib/components/ui/card/card.svelte", languageOptions: svelte },
      ],
      invalid: [],
    });
  });

  it("reports spacing, sizing, typography, color, arbitrary values and inline styles in routes", () => {
    ruleTester.run("route-layout-vocabulary", routeLayoutVocabulary, {
      valid: [],
      invalid: [
        {
          code: `<div class="p-4">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<div class="md:mt-4 !text-lg text-muted-foreground">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [
            report("md:mt-4", "spacing"),
            report("!text-lg", "typography"),
            report("text-muted-foreground", "a color"),
          ],
        },
        {
          code: `<ListPage class="w-64" />`,
          filename: file,
          languageOptions: svelte,
          errors: [report("w-64", "a width or height")],
        },
        {
          code: `<div class="[mask-type:luminance]">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("[mask-type:luminance]", "an arbitrary value")],
        },
        {
          code: `<div style="color: red">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [{ messageId: "inlineStyle" }],
        },
        {
          code: `<div style:color="red">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [{ messageId: "inlineStyle" }],
        },
        {
          code: "<div class={`flex ${size} p-4`}>A</div>",
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
      ],
    });
  });

  it("allows const class strings with arrangement classes and names that are not const string bindings", () => {
    ruleTester.run("route-layout-vocabulary", routeLayoutVocabulary, {
      valid: [
        {
          code: `<script>const cls = "flex items-center";</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<script>const cls = "p-4";</script><div class="flex">A</div>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<script>let cls = "p-4";</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<script>import { cls } from "./classes.js";</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<script>let { cls } = $props();</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<script>const cls = "p-4"; const styles = { cls: "flex" };</script><div class={styles.cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<script>const first = second; const second = first;</script><div class={first}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });

  it("reports forbidden classes held in a const and used as the class value or through cn", () => {
    ruleTester.run("route-layout-vocabulary", routeLayoutVocabulary, {
      valid: [],
      invalid: [
        {
          code: `<script>const cls = "p-4 flex";</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script module>const cls = "mt-4";</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("mt-4", "spacing")],
        },
        {
          code: '<script>const cls = `p-4 ${tone}`;</script><div class={cls}>A</div>',
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script>const cls = "text-lg";</script><div class={cn(cls, "flex")}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("text-lg", "typography")],
        },
        {
          code: `<script>const cls = "w-64";</script><div class={clsx(cls)}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("w-64", "a width or height")],
        },
        {
          code: '<script>const cls = "p-4";</script><div class={`${cls} flex`}>A</div>',
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script>const cls = "p-4";</script><div class={flag ? cls : "flex"}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: '<script>const base = "p-4"; const cls = `${base} flex`;</script><div class={cls}>A</div>',
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script>const base = "p-4"; const cls = cn(base, "flex");</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script>const cls = flag ? "p-4" : "flex";</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script>const cls = ["p-4", "flex"];</script><div class={cn(cls)}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script>const cls = { "p-4": active };</script><div class={cn(cls)}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script lang="ts">const cls = "p-4" as const;</script><div class={cls}>A</div>`,
          filename: file,
          languageOptions: tsSvelte,
          errors: [report("p-4", "spacing")],
        },
      ],
    });
  });

  it("applies in domain files and still allows arrangement classes and composed blocks there", () => {
    const domainFile = "src/lib/domain/money.svelte";
    ruleTester.run("route-layout-vocabulary", routeLayoutVocabulary, {
      valid: [
        {
          code: `<div class="flex items-center justify-between">A</div>`,
          filename: domainFile,
          languageOptions: svelte,
        },
        {
          code: `<script>import { DataTable } from "#lib/components/blocks/data-table.svelte";</script><section class="flex"><DataTable /></section>`,
          filename: domainFile,
          languageOptions: svelte,
        },
        {
          code: `<script>const cls = "flex";</script><div class={cls}>A</div>`,
          filename: domainFile,
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<div class="p-4">A</div>`,
          filename: domainFile,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<script>const cls = "p-4";</script><div class={cls}>A</div>`,
          filename: domainFile,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<div style="color: red">A</div>`,
          filename: domainFile,
          languageOptions: svelte,
          errors: [{ messageId: "inlineStyle" }],
        },
      ],
    });
  });
});
