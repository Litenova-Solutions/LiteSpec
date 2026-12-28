import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import useSharedFormCreator from "../src/use-shared-form-creator.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};

describe("use-shared-form-creator", () => {
  it("requires a shared form creator with @*/api/zod or @*/api/schemas and refuses mutations from outside dialogs or buttons", () => {
    ruleTester.run("use-shared-form-creator", useSharedFormCreator, {
      valid: [
        {
          code: `<script lang="ts">import { createExpenseForm } from "#lib/app/form.ts";\nimport { zCreateExpenseRequest } from "@storefront/api/zod";\nconst form = createExpenseForm(zCreateExpenseRequest);</script><form method="post"><input name="note" /></form>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script lang="ts">import { superForm } from "#lib/app/form.ts";\nimport { CreateExpenseSchema } from "@storefront/api/schemas";\nconst form = superForm(data.form, { validators: zod4(CreateExpenseSchema) });</script><form method="post"><input name="note" /></form>`,
          filename: "src/lib/screens/expense-record/view.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script lang="ts">import { createExpenseForm } from "#lib/app/form.ts";\nimport { zCreateExpenseRequest } from "@storefront/api/zod";\nconst schema = zCreateExpenseRequest.extend({ note: zCreateExpenseRequest.shape.note.min(1) });\nconst form = createExpenseForm(schema);</script><form method="post"><Button onclick={() => submitMutation.mutate(form.values)}>Save</Button></form>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script lang="ts">let open = $state(false);\nconst actions = { cancel: () => { open = false; } };\nconst onclick = () => { open = true; };</script><p>Expenses</p><button {onclick}>New</button><ConfirmDialog {open} onConfirm={actions.cancel} />`,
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
        {
          code: `<script lang="ts">import { createExpenseForm } from "#lib/app/form.ts";\nconst form = createExpenseForm();</script><form method="post"><input name="note" /></form>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingFormSchema" }],
        },
        {
          code: `<script lang="ts">import { createExpenseForm } from "#lib/app/form.ts";\nimport { zCreateExpenseRequest } from "@storefront/api/zod";</script><form method="post"><input name="note" /></form>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingFormSchema" }],
        },
        {
          code: `<script lang="ts">import { z } from "zod";\nimport { zCreateExpenseRequest } from "@storefront/api/zod";\nimport { createExpenseForm } from "#lib/app/form.ts";\nconst localSchema = z.object({ note: z.string() });\nconst form = createExpenseForm(localSchema);</script><form method="post"><input name="note" /></form>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingFormSchema" }],
        },
        {
          code: `<script lang="ts">import { z } from "zod";\nimport { superForm } from "#lib/app/form.ts";\nconst localSchema = z.object({ note: z.string() });\nconst form = superForm(data.form, { validators: zod4(localSchema) });</script><form method="post"><input name="note" /></form>`,
          filename: "src/lib/screens/expense-record/view.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingFormSchema" }],
        },
        {
          code: `<script lang="ts">import type { CreateExpense } from "@storefront/api/zod";\nimport { createExpenseForm } from "#lib/app/form.ts";\nconst form = createExpenseForm();</script><form method="post"><input name="note" /></form>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "missingFormSchema" }],
        },
        {
          code: `<script lang="ts">const deleteMutation = createMutation(() => ({}));</script><button onclick={() => deleteMutation.mutate({ id: "1" })}>Delete</button>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "mutationOutsideForm" }],
        },
        {
          code: `<script lang="ts">const { mutate } = createMutation(() => ({}));</script><button onclick={() => mutate({ id: "1" })}>Delete</button>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "mutationOutsideForm" }],
        },
        {
          code: `<script lang="ts">const deleteMutation = createMutation(() => ({}));</script><button on:click={() => deleteMutation.mutate({ id: "1" })}>Delete</button>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "mutationOutsideForm" }],
        },
        {
          code: `<script lang="ts">const deleteMutation = createMutation(() => ({}));\nconst onclick = () => deleteMutation.mutate({ id: "1" });</script><button {onclick}>Delete</button>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "mutationOutsideForm" }],
        },
        {
          code: `<script lang="ts">import { approveExpenseCommand } from "#lib/modules/spending/index.ts";</script><ConfirmDialog onConfirm={() => approveExpenseCommand({ id: "1" })} />`,
          filename: "src/lib/screens/expense-record/view.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "mutationOutsideForm" }],
        },
        {
          code: `<script lang="ts">const approveMutation = createMutation(() => ({}));\nconst actions = { approve: () => approveMutation.mutateAsync({ id: "1" }) };</script><ConfirmSheet onConfirm={actions.approve} />`,
          filename: "src/lib/screens/expense-record/view.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "mutationOutsideForm" }],
        },
        {
          code: `<script lang="ts">const approveMutation = createMutation(() => ({}));\nfunction handleApprove() { return approveMutation.mutateAsync({ id: "1" }); }</script><Dialog.Root><Dialog.Content><Button onclick={handleApprove}>Approve</Button></Dialog.Content></Dialog.Root>`,
          filename: "src/lib/modules/spending/expenses/expense-actions.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "mutationOutsideForm" }],
        },
      ],
    });
  });

  it("binds a generated schema in a runes module, or calls the generated form factory", () => {
    const typescript = { parser: tseslint.parser };
    ruleTester.run("use-shared-form-creator", useSharedFormCreator, {
      valid: [
        {
          code: `import { createForm } from "@tanstack/svelte-form";\nimport { zSubmitExpenseBody } from "@storefront/api/zod";\nexport const form = createForm({ schema: zSubmitExpenseBody });`,
          filename: "src/lib/screens/submit-expense/form.svelte.ts",
          languageOptions: typescript,
        },
        {
          code: `import { createForm } from "@tanstack/svelte-form";\nimport { zSubmitExpenseBody } from "@storefront/api/zod";\nconst schema = zSubmitExpenseBody.extend({ note: zSubmitExpenseBody.shape.note.min(1) });\nexport const form = createForm({ schema });`,
          filename: "src/lib/modules/spending/submit-expense/form.svelte.ts",
          languageOptions: typescript,
        },
        {
          code: `import { createSubmitExpenseForm } from "./forms.generated.svelte.ts";\nexport const form = createSubmitExpenseForm(queryClient);`,
          filename: "src/lib/screens/submit-expense/form.svelte.ts",
          languageOptions: typescript,
        },
        {
          code: `import { createForm } from "@tanstack/svelte-form";\nexport const form = createForm({});`,
          filename: "src/lib/components/form.svelte.ts",
          languageOptions: typescript,
        },
        {
          code: `import { createForm } from "@tanstack/svelte-form";\nexport const form = createForm({});`,
          filename: "src/lib/screens/submit-expense/forms.generated.svelte.ts",
          languageOptions: typescript,
        },
        {
          code: `<script lang="ts">import { createSubmitExpenseForm } from "./forms.generated.svelte.ts";\nconst form = createSubmitExpenseForm(queryClient);</script><form method="post"><input name="note" /></form>`,
          filename: "src/lib/screens/submit-expense/view.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script lang="ts">export const state = {};</script><form method="post"><input name="note" /></form>`,
          filename: "src/lib/screens/submit-expense/SubmitExpenseScreenShell.generated.svelte",
          languageOptions: svelte,
        },
        {
          code: `import { createForm } from "@tanstack/svelte-form";\nexport const form = createForm({});`,
          filename: "src/lib/screens/submit-expense/queries.generated.ts",
          languageOptions: typescript,
        },
        {
          code: `// Written by litespec sync from the records. Edit the records, then run litespec sync.\nimport { createForm } from "@tanstack/svelte-form";\nexport const form = createForm({});`,
          filename: "src/routes/expenses/new/+page.ts",
          languageOptions: typescript,
        },
        {
          code: `// Written by litespec sync from the records. Edit the records, then run litespec sync.\nimport { createForm } from "@tanstack/svelte-form";\nexport const form = createForm({});`,
          filename: "src/lib/screens/submit-expense/state.svelte.ts",
          languageOptions: typescript,
        },
      ],
      invalid: [
        {
          code: `import { createForm } from "@tanstack/svelte-form";\nexport const form = createForm({});`,
          filename: "src/lib/screens/submit-expense/form.svelte.ts",
          languageOptions: typescript,
          errors: [{ messageId: "missingFormSchema" }],
        },
        {
          code: `import { z } from "zod";\nimport { createForm } from "@tanstack/svelte-form";\nconst localSchema = z.object({ note: z.string() });\nexport const form = createForm({ schema: localSchema });`,
          filename: "src/lib/modules/spending/submit-expense/form.svelte.ts",
          languageOptions: typescript,
          errors: [{ messageId: "missingFormSchema" }],
        },
        {
          code: `import { createForm } from "@tanstack/svelte-form";\nexport const form = createForm();`,
          filename: "src/routes/expenses/new/form.svelte.ts",
          languageOptions: typescript,
          errors: [{ messageId: "missingFormSchema" }],
        },
      ],
    });
  });
});
