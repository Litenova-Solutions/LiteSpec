// The unit test setup of the __PROJECT__ web app: pure module tests under
// src, with no browser and no server, so the run stays fast and
// deterministic. Browser proof lives in the Playwright route tests.
import { defineConfig } from "vitest/config";

export default defineConfig({
  test: {
    include: ["src/**/*.test.ts"],
  },
});
