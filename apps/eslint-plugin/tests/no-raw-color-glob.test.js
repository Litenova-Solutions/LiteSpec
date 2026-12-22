import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import noRawColor from "../src/no-raw-color.js";

const ruleTester = new RuleTester();

describe("no-raw-color glob and app-relative allowFiles", () => {
  it("supports ? single-character globs", () => {
    ruleTester.run("no-raw-color", noRawColor, {
      valid: [
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/qr-renderer.ts",
          options: [{ allowFiles: ["src/lib/qr/qr-renderer.?s"] }],
        },
      ],
      invalid: [
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/qr-renderer.tsx",
          options: [{ allowFiles: ["src/lib/qr/qr-renderer.?s"] }],
          errors: [{ messageId: "rawColor", data: { color: "#fff" } }],
        },
      ],
    });
  });

  it("keeps exact-path configs working", () => {
    ruleTester.run("no-raw-color", noRawColor, {
      valid: [
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/qr-renderer.ts",
          options: [{ allowFiles: ["qr-renderer.ts"] }],
        },
      ],
      invalid: [
        {
          code: `const ink = "#fff";`,
          filename: "src/lib/qr/other.ts",
          options: [{ allowFiles: ["qr-renderer.ts"] }],
          errors: [{ messageId: "rawColor", data: { color: "#fff" } }],
        },
      ],
    });
  });
});
