<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.new-expense" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import { useQueryClient } from "@tanstack/svelte-query";
  import FormPage from "#lib/components/blocks/FormPage.svelte";
  import type { FormRefusal, FormValues, TemplateCommand } from "#lib/components/blocks/template-helpers.js";
  import { textValueOf } from "#lib/components/blocks/template-helpers.js";
  import { screens } from "#lib/app/screen-contracts.generated.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import { sentenceFor, submitExpenseCommand, submitExpenseSchema } from "#lib/modules/spending/index.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["new-expense"]);
  const contract = screens["screen/claimwick-app.new-expense"];

  const queryClient = useQueryClient();
  let values = $state<FormValues>({ description: "", amount: "", currency: "", receipt: "" });
  let errors = $state<Record<string, string>>({});
  let refusal = $state<FormRefusal | undefined>(undefined);
  let form = $state<{ guard: (proceed: () => void) => void } | undefined>(undefined);

  const commands = $derived<TemplateCommand[]>([
    {
      id: "screen/claimwick-app.expense-list",
      label: screen.back,
      onclick: () => form?.guard(() => void goto(resolve("/expenses"))),
    },
  ]);

  async function submit(draft: FormValues): Promise<void> {
    refusal = undefined;
    const receipt = textValueOf(draft.receipt);
    const parsed = submitExpenseSchema.safeParse({
      description: textValueOf(draft.description),
      amount: textValueOf(draft.amount),
      currency: textValueOf(draft.currency),
      receiptId: receipt === "" ? null : receipt,
    });
    if (!parsed.success) {
      const fieldErrors = parsed.error.flatten().fieldErrors;
      errors = Object.fromEntries(
        Object.entries(fieldErrors).flatMap(([name, messages]) => (messages?.[0] === undefined ? [] : [[name, messages[0]]])),
      );
      return;
    }
    errors = {};
    try {
      const expenseId = await submitExpenseCommand(parsed.data, queryClient);
      await goto(resolve("/expenses/[expenseId]/submitted", { expenseId }));
    } catch (error) {
      refusal = { text: sentenceFor("submit", error, screen.failed) };
    }
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<FormPage
  bind:this={form}
  {contract}
  entryFormats={{ money: "code-and-the-currency-s-own-decimals" }}
  labels={screen}
  bind:values
  {errors}
  {refusal}
  {commands}
  backHref={resolve("/expenses")}
  onSubmit={submit}
/>
