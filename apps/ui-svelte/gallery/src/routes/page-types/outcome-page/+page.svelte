<script lang="ts">
  // The gallery outcome page: the OutcomePage page type with the Claimwick
  // submission confirmation and the one command to the expense list.
  import { OutcomePage } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Outcome page</h1>
  <p class="text-sm text-muted-foreground">
    The Claimwick submission confirmation with the one command to the expense list.
  </p>
  <OutcomePage
    title="Expense submitted"
    sentence="Expense e-1042 is waiting for approval."
    next={{ label: "Open the expense list", href: "#expenses", tone: "primary" }}
    state="ready"
    errorText="The confirmation failed to load."
  />
</div>
