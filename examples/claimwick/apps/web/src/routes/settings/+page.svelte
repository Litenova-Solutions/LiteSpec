<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.settings" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import { Checkbox } from "#lib/components/ui/checkbox/index.js";
  import { Input } from "#lib/components/ui/input/index.js";
  import { Label } from "#lib/components/ui/label/index.js";
  import { Textarea } from "#lib/components/ui/textarea/index.js";
  import * as Alert from "#lib/components/ui/alert/index.js";
  import {
    changeReceiptThresholdCommand,
    changeReceiptThresholdSchema,
    changeReminderPreferenceCommand,
    runExpenseCommand,
  } from "#lib/modules/spending/index.ts";
  import { createSharedForm } from "#lib/app/ui/forms.svelte.ts";
  import { getSessionContext } from "#lib/app/session/session.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["settings"]);

  const session = getSessionContext();

  const threshold = createSharedForm(changeReceiptThresholdSchema, { amount: "", currency: "" });
  let thresholdBusy = $state(false);
  let thresholdNotice = $state<string | null>(null);
  let thresholdSaved = $state(false);

  let receivesReminders = $state(true);
  let reason = $state("");
  let reminderBusy = $state(false);
  let reminderNotice = $state<string | null>(null);
  let reminderSaved = $state(false);

  async function saveThreshold(): Promise<void> {
    if (!threshold.validate()) return;
    thresholdBusy = true;
    thresholdSaved = false;
    thresholdNotice = await runExpenseCommand(
      "threshold",
      () => changeReceiptThresholdCommand({ amount: threshold.values.amount, currency: threshold.values.currency }),
      screen.failed,
    );
    thresholdBusy = false;
    thresholdSaved = thresholdNotice === null;
  }

  async function saveReminder(): Promise<void> {
    const manager = session.managerId;
    if (manager === null) return;
    reminderBusy = true;
    reminderSaved = false;
    reminderNotice = await runExpenseCommand(
      "reminder",
      () =>
        changeReminderPreferenceCommand({
          manager,
          receivesReminders,
          reason: reason.trim() === "" ? null : reason.trim(),
        }),
      screen.failed,
    );
    reminderBusy = false;
    reminderSaved = reminderNotice === null;
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame title={screen.title} description={screen.description} state="ready" backHref={resolve("/expenses")} backLabel={words.current.expenses.listTitle}>
  {#snippet children()}
    <div class="grid gap-8">
      <form
        class="grid max-w-md gap-4"
        onsubmit={(event) => {
          event.preventDefault();
          void saveThreshold();
        }}
      >
        <div class="grid gap-1">
          <h2 class="text-base font-medium">{screen.threshold.title}</h2>
          <p class="text-muted-foreground text-sm">{screen.threshold.description}</p>
        </div>
        <div class="grid gap-2">
          <Label for="threshold-amount">{screen.threshold.amount}</Label>
          <Input
            id="threshold-amount"
            value={threshold.values.amount}
            oninput={(event) => threshold.set("amount", event.currentTarget.value)}
            aria-invalid={threshold.errors.amount == null ? undefined : true}
          />
          {#if threshold.errors.amount != null}<p class="text-destructive text-sm">{threshold.errors.amount}</p>{/if}
        </div>
        <div class="grid gap-2">
          <Label for="threshold-currency">{screen.threshold.currency}</Label>
          <Input
            id="threshold-currency"
            value={threshold.values.currency}
            maxlength={3}
            oninput={(event) => threshold.set("currency", event.currentTarget.value.toUpperCase())}
            aria-invalid={threshold.errors.currency == null ? undefined : true}
          />
          {#if threshold.errors.currency != null}<p class="text-destructive text-sm">{threshold.errors.currency}</p>{/if}
        </div>
        {#if thresholdNotice !== null}
          <Alert.Root variant="destructive">
            <Alert.Description>{thresholdNotice}</Alert.Description>
          </Alert.Root>
        {/if}
        {#if thresholdSaved}<p class="text-sm">{screen.threshold.saved}</p>{/if}
        <div>
          <Button type="submit" disabled={thresholdBusy}>{thresholdBusy ? screen.working : screen.threshold.command}</Button>
        </div>
      </form>

      <form
        class="grid max-w-md gap-4"
        onsubmit={(event) => {
          event.preventDefault();
          void saveReminder();
        }}
      >
        <div class="grid gap-1">
          <h2 class="text-base font-medium">{screen.reminders.title}</h2>
        </div>
        {#if session.managerId === null}
          <p class="text-muted-foreground text-sm">{screen.reminders.signedOut}</p>
        {:else}
          <div class="flex items-center gap-2">
            <Checkbox.Root id="reminder-receives" bind:checked={receivesReminders} />
            <Label for="reminder-receives">{screen.reminders.receives}</Label>
          </div>
          <div class="grid gap-2">
            <Label for="reminder-reason">{screen.reminders.reason}</Label>
            <Textarea id="reminder-reason" bind:value={reason} />
          </div>
          {#if reminderNotice !== null}
            <Alert.Root variant="destructive">
              <Alert.Description>{reminderNotice}</Alert.Description>
            </Alert.Root>
          {/if}
          {#if reminderSaved}<p class="text-sm">{screen.reminders.saved}</p>{/if}
          <div>
            <Button type="submit" disabled={reminderBusy}>{reminderBusy ? screen.working : screen.reminders.command}</Button>
          </div>
        {/if}
      </form>
    </div>
  {/snippet}
</PageFrame>
