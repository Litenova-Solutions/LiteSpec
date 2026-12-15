import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import useSharedFormCreator from "../src/use-shared-form-creator.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("use-shared-form-creator", () => {
  it("refuses a form with no shared form creator import in routes, screens, and modules", () => {
    ruleTester.run("use-shared-form-creator", useSharedFormCreator, {
      valid: [
        {
          code: `<script>import { createExpenseForm } from "#lib/app/form.ts";\nconst form = createExpenseForm();</script><form method="post"><input name="note" /></form>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script>import { superForm } from "#lib/app/form.ts";\nconst form = superForm();</script><form method="post"><input name="note" /></form>`,
          filename: "src/lib/screens/expense-record/view.svelte",
          languageOptions: svelte,
        },
        {
          code: `<p>Expenses</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `<form><input name="note" /></form>`,
          filename: "src/lib/components/blocks/form-page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<form method="post"><input name="note" /><button>Record</button></form>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingFormCreator" }],
        },
        {
          code: `<script>let note = $state("");</script><form onsubmit={() => note}><input bind:value={note} /></form>`,
          filename: "src/lib/screens/expense-record/view.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingFormCreator" }],
        },
        {
          code: `<form method="post"><input name="amount" /></form>`,
          filename: "src/lib/modules/spending/expenses/expense-form.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingFormCreator" }],
        },
      ],
    });
  });
});
