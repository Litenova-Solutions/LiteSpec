import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import visualFilesOnlyDraw from "../src/visual-files-only-draw.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("visual-files-only-draw", () => {
  it("refuses components in a visual file", () => {
    ruleTester.run("visual-files-only-draw", visualFilesOnlyDraw, {
      valid: [
        {
          code: `<svg viewBox="0 0 100 100"><circle cx="50" cy="50" r="8" /></svg>`,
          filename: "src/lib/seat-map.visual.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        ...["Textarea", "Combobox", "RadioGroup", "Switch", "SegmentedControl"].map((name) => ({
          code: `<svg viewBox="0 0 100 100"><circle cx="50" cy="50" r="8" /></svg><${name} label="Seat" />`,
          filename: "src/lib/seat-map.visual.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "componentInVisualFile", data: { name } }],
        })),
        {
          code: `<svg viewBox="0 0 100 100"><circle cx="50" cy="50" r="8" /></svg><Button label="Save" />`,
          filename: "src/lib/seat-map.visual.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "componentInVisualFile", data: { name: "Button" } }],
        },
        {
          code: `<svg viewBox="0 0 100 100"><circle cx="50" cy="50" r="8" /></svg><button>Go</button>`,
          filename: "src/lib/seat-map.visual.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "componentInVisualFile", data: { name: "button" } }],
        },
        {
          code: `<svg viewBox="0 0 100 100"><circle cx="50" cy="50" r="8" /></svg><ListPage title="Seats" />`,
          filename: "src/lib/seat-map.visual.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "componentInVisualFile", data: { name: "ListPage" } }],
        },
      ],
    });
  });

  it("refuses a visual file with no drawing element", () => {
    ruleTester.run("visual-files-only-draw", visualFilesOnlyDraw, {
      valid: [
        {
          code: `<canvas aria-label="Loan trend"></canvas>`,
          filename: "src/lib/loan-trend.visual.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<p>Plain text</p>`,
          filename: "src/lib/loan-trend.visual.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingDrawing" }],
        },
      ],
    });
  });

  it("ignores components outside visual files", () => {
    ruleTester.run("visual-files-only-draw", visualFilesOnlyDraw, {
      valid: [
        {
          code: `<ListPage title="Seats"><Button label="Save" /></ListPage>`,
          filename: "src/routes/seats/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });
});
