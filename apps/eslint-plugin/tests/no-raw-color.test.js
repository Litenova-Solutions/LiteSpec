import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noRawColor from "../src/no-raw-color.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("no-raw-color", () => {
  it("refuses raw colors in TypeScript strings and template literals", () => {
    ruleTester.run("no-raw-color", noRawColor, {
      valid: [
        {
          code: `const token = "var(--color-primary)";`,
          filename: "src/lib/modules/expenses/ink.ts",
        },
        {
          code: `const names = "bg-card text-muted-foreground";`,
          filename: "src/lib/modules/expenses/ink.ts",
        },
      ],
      invalid: [
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/modules/expenses/ink.ts",
          errors: [{ messageId: "rawColor", data: { color: "#fff" } }],
        },
        {
          code: `const brand = "#2563eb";`,
          filename: "src/lib/modules/expenses/ink.ts",
          errors: [{ messageId: "rawColor", data: { color: "#2563eb" } }],
        },
        {
          code: `const wash = "rgb(15 15 20 / 0.1)";`,
          filename: "src/lib/modules/expenses/ink.ts",
          errors: [{ messageId: "rawColor", data: { color: "rgb(15 15 20 / 0.1)" } }],
        },
        {
          code: `const glow = "oklch(0.5 0.1 240)";`,
          filename: "src/lib/modules/expenses/ink.ts",
          errors: [{ messageId: "rawColor", data: { color: "oklch(0.5 0.1 240)" } }],
        },
        {
          code: "const wash = `background: ${base} #2563eb`;",
          filename: "src/lib/modules/expenses/ink.ts",
          errors: [{ messageId: "rawColor", data: { color: "#2563eb" } }],
        },
      ],
    });
  });

  it("refuses raw colors in Svelte attributes", () => {
    ruleTester.run("no-raw-color", noRawColor, {
      valid: [
        {
          code: `<p class="bg-card text-muted-foreground">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `<p style="color: var(--color-primary)">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<g fill="#2563eb"><circle r="8" /></g>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "rawColor", data: { color: "#2563eb" } }],
        },
        {
          code: `<p class="text-[#111]">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "rawColor", data: { color: "#111" } }],
        },
        {
          code: `<p style="color: #fff">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "rawColor", data: { color: "#fff" } }],
        },
      ],
    });
  });

  it("passes on module paths, fragment links and app.css", () => {
    ruleTester.run("no-raw-color", noRawColor, {
      valid: [
        {
          code: `import theme from "#lib/app/ui/theme.ts";\nconst name = theme.name;`,
          filename: "src/lib/modules/expenses/theme.ts",
        },
        {
          code: `<a href="#invoices">Invoices</a>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `const ink = "#fff";`,
          filename: "src/app.css",
        },
        {
          code: `const brand = "oklch(0.5 0.1 240)";`,
          filename: "src/app.css",
        },
      ],
      invalid: [
        {
          code: `<g fill="#2563eb"><circle r="8" /></g>`,
          filename: "src/lib/seat-map.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "rawColor", data: { color: "#2563eb" } }],
        },
      ],
    });
  });

  it("passes in files named by the allowFiles option, by suffix and by wildcard", () => {
    ruleTester.run("no-raw-color", noRawColor, {
      valid: [
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/qr-renderer.ts",
          options: [{ allowFiles: ["src/lib/qr/qr-renderer.ts"] }],
        },
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/qr-renderer.ts",
          options: [{ allowFiles: ["qr/qr-renderer.ts"] }],
        },
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/qr-renderer.ts",
          options: [{ allowFiles: ["qr-renderer.ts"] }],
        },
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/qr-renderer.ts",
          options: [{ allowFiles: ["src/lib/qr/*"] }],
        },
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/canvas/share-image.ts",
          options: [{ allowFiles: ["**/canvas/**"] }],
        },
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/canvas/share-image.ts",
          options: [{ allowFiles: ["src/lib/canvas/*.ts"] }],
        },
        {
          code: `<g fill="#2563eb"><circle r="8" /></g>`,
          filename: "src/lib/qr/qr-renderer.svelte",
          options: [{ allowFiles: ["src/lib/qr/*"] }],
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/other.ts",
          options: [{ allowFiles: ["src/lib/qr/qr-renderer.ts"] }],
          errors: [{ messageId: "rawColor", data: { color: "#fff" } }],
        },
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/canvas/share-image.ts",
          options: [{ allowFiles: ["src/lib/qr/*"] }],
          errors: [{ messageId: "rawColor", data: { color: "#fff" } }],
        },
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/modules/expenses/ink.ts",
          options: [{ allowFiles: ["qr-renderer.ts"] }],
          errors: [{ messageId: "rawColor", data: { color: "#fff" } }],
        },
      ],
    });
  });
});
