<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.settings" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import SettingsPage, {
    type SettingsPageLabels,
    type SettingsRefusal,
  } from "#lib/components/blocks/SettingsPage.svelte";
  import { moneyPartsOf, type FormValue, type FormValues } from "#lib/components/blocks/template-helpers.js";
  import { screens, entryPointFormats } from "#lib/app/screen-contracts.generated.ts";
  import {
    changeReceiptThresholdCommand,
    changeReceiptThresholdSchema,
    changeReminderPreferenceCommand,
    runExpenseCommand,
  } from "#lib/modules/spending/index.ts";
  import { getSessionContext } from "#lib/app/session/session.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["settings"]);
  const contract = screens["screen/claimwick-app.settings"];

  const session = getSessionContext();
  const thresholdId = "use-case/spending.change-receipt-threshold";
  const reminderId = "use-case/spending.change-reminder-preference";

  // Each section keeps its own draft, save and refusal. The manager is the signed-in manager, who is the only option.
  let values = $state<Record<string, FormValues>>({
    [thresholdId]: { threshold: { amount: "", currency: "" } },
    [reminderId]: { manager: session.managerId ?? "", receivesReminders: true, reason: "" },
  });
  const options = $derived({
    manager: session.managerId === null ? [] : [{ value: session.managerId, label: session.managerId }],
  });

  // A refusal of the last save or switch of each section, by section id.
  let failures = $state<Record<string, SettingsRefusal>>({});
  const refusals = $derived<Record<string, SettingsRefusal>>(
    session.managerId === null ? { ...failures, [reminderId]: { text: screen.signedOut } } : failures,
  );

  function setFailure(id: string, failure: SettingsRefusal | null): void {
    failures =
      failure === null
        ? Object.fromEntries(Object.entries(failures).filter(([key]) => key !== id))
        : { ...failures, [id]: failure };
  }

  function reasonOf(value: FormValue | undefined): string | null {
    return typeof value === "string" && value.trim() !== "" ? value.trim() : null;
  }

  async function saveThreshold(draft: FormValues): Promise<void> {
    const money = moneyPartsOf(draft.threshold);
    if (!changeReceiptThresholdSchema.safeParse(money).success) {
      setFailure(thresholdId, { field: "threshold", text: screen.thresholdInvalid });
      return;
    }
    const notice = await runExpenseCommand(
      "threshold",
      () => changeReceiptThresholdCommand(money),
      screen.failed,
    );
    setFailure(thresholdId, notice === null ? null : { text: notice });
  }

  async function saveReminder(draft: FormValues): Promise<void> {
    const manager = session.managerId;
    if (manager === null) return;
    const notice = await runExpenseCommand(
      "reminder",
      () =>
        changeReminderPreferenceCommand({
          manager,
          receivesReminders: draft.receivesReminders === true,
          reason: reasonOf(draft.reason),
        }),
      screen.failed,
    );
    setFailure(reminderId, notice === null ? null : { text: notice });
  }

  async function onSave(sectionId: string, draft: FormValues): Promise<void> {
    if (sectionId === thresholdId) await saveThreshold(draft);
    else await saveReminder(draft);
  }

  // The reminder switch applies its change at once. A refused change throws, so the switch goes back.
  async function applySwitch(): Promise<void> {
    await saveReminder(values[reminderId] ?? {});
    if (refusals[reminderId] !== undefined) throw new Error(screen.failed);
  }

  const labels = $derived<SettingsPageLabels>({ ...screen });
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<SettingsPage
  {contract}
  entryFormats={entryPointFormats}
  {labels}
  bind:values
  {options}
  {refusals}
  {onSave}
  onChange={applySwitch}
/>
