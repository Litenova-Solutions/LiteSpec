import { describe, expect, it } from "vitest";
import litespec from "../index.js";

describe("recommended config helper", () => {
  it("exports createRecommendedConfig and recommendedWith", () => {
    expect(typeof litespec.createRecommendedConfig).toBe("function");
    expect(typeof litespec.recommendedWith).toBe("function");
  });

  it("returns a new array and leaves recommended unchanged", () => {
    const before = litespec.configs.recommended;
    const next = litespec.recommendedWith({ allowFiles: ["src/lib/qr/*"] });
    expect(next).not.toBe(before);
    expect(litespec.configs.recommended).toBe(before);
    const entry = next.find((c) => c.rules?.["@litespec/no-raw-color"]);
    expect(entry.rules["@litespec/no-raw-color"]).toEqual(["error", { allowFiles: ["src/lib/qr/*"] }]);
  });

  it("merges ignores", () => {
    const next = litespec.createRecommendedConfig({ ignores: ["**/*.gen.ts"] });
    const entry = next.find((c) => c.rules?.["@litespec/no-raw-color"]);
    expect(entry.ignores).toContain("**/*.gen.ts");
  });
});
