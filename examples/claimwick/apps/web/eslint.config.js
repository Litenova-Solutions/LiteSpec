// The lint boundary of the Claimwick web frontend: unused names fail,
// modules are read only through their public index.ts entry points, and
// unchecked casts fail. Type-aware Svelte and TypeScript processors extend
// this file once their packages land; the structure suite proves the same
// rules until then.
export default [
  {
    files: ["src/**/*.ts", "src/**/*.js", "tests/**/*.ts", "eslint.config.js"],
    rules: {
      "no-unused-vars": "error",
      "no-restricted-imports": [
        "error",
        {
          patterns: [
            {
              group: ["#lib/modules/*/*/*"],
              message: "Import a module only through its public index.ts entry point.",
            },
            {
              group: ["$app/stores", "**/svelte/store"],
              message: "Read navigation and server state through Svelte 5 $app/state getters.",
            },
          ],
        },
      ],
      "no-restricted-syntax": [
        "error",
        {
          selector: "TSAsExpression",
          message: "Narrow unknown payloads through the generated Zod schema instead of casting; only as const is allowed.",
        },
      ],
    },
  },
];
