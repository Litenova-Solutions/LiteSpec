import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noIsoDateConstructor from "../src/no-iso-date-constructor.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("no-iso-date-constructor", () => {
  it("refuses date-only string literals passed to the Date constructor and to Date.parse", () => {
    ruleTester.run("no-iso-date-constructor", noIsoDateConstructor, {
      valid: [
        {
          code: `export const now = new Date();`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `export const epoch = new Date(0);`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `export const start = new Date(value);`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `export const start = new Date(2026, 0, 15);`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `export const start = new Date("2026-01-15T10:30:00");`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `export const stamp = "2026-01-15";`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `export const parsed = Date.parse("2026-01-15T10:30:00Z");`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `export const parsed = Date.parse(value);`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `const day = "2026-01-15"; export const parsed = Date.parse(day);`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `export const parsed = other.parse("2026-01-15");`,
          filename: "src/lib/modules/expenses/dates.ts",
        },
        {
          code: `<script>const today = new Date();</script><p>{today.toDateString()}</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `export const start = new Date("2026-01-15");`,
          filename: "src/lib/modules/expenses/dates.ts",
          errors: [{ messageId: "isoDateLiteral", data: { value: "2026-01-15" } }],
        },
        {
          code: `export const start = new Date('2026-01-15');`,
          filename: "src/lib/modules/expenses/dates.ts",
          errors: [{ messageId: "isoDateLiteral", data: { value: "2026-01-15" } }],
        },
        {
          code: "export const start = new Date(`2026-01-15`);",
          filename: "src/lib/modules/expenses/dates.ts",
          errors: [{ messageId: "isoDateLiteral", data: { value: "2026-01-15" } }],
        },
        {
          code: `<script>const start = new Date("2026-01-15");</script><p>{start.getDate()}</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "isoDateLiteral", data: { value: "2026-01-15" } }],
        },
        {
          code: `export const parsed = Date.parse("2026-01-15");`,
          filename: "src/lib/modules/expenses/dates.ts",
          errors: [{ messageId: "isoDateLiteral", data: { value: "2026-01-15" } }],
        },
        {
          code: "export const parsed = Date.parse(`2026-01-15`);",
          filename: "src/lib/modules/expenses/dates.ts",
          errors: [{ messageId: "isoDateLiteral", data: { value: "2026-01-15" } }],
        },
      ],
    });
  });
});
