import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import routeTemplate from "../src/route-template.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};

const contract = `export const screens = {
  "screen/storefront-web.expense-list": {
    id: "screen/storefront-web.expense-list",
    route: "/expenses",
    template: "ListPage",
    href: (): string => "/expenses",
  },
} as const;
`;

function projectRoot(text) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "route-template-facet-"));
  const file = path.join(root, "src", "lib", "app", "screen-contracts.generated.ts");
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, text);
  return root;
}

const root = projectRoot(contract);
const expenses = path.join(root, "src", "routes", "expenses", "+page.svelte");
const markOf = (screen) => `<script module lang="ts">\n  export const litespec = { implements: "${screen}" } as const;\n</script>\n\n`;

describe("route-template facet suffix", () => {
  it("strips a #facet suffix before comparing the route mark", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [
        {
          code: `${markOf("screen/storefront-web.expense-list#list")}<ListPage title="Expenses" />`,
          filename: expenses,
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${markOf("screen/storefront-web.unknown#foo")}<p>Unknown</p>`,
          filename: path.join(root, "src", "routes", "unknown", "+page.svelte"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingScreenEntry",
              data: { route: "unknown", screen: "screen/storefront-web.unknown" },
            },
          ],
        },
      ],
    });
  });
});
