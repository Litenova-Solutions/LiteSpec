<script lang="ts">
  // The gallery dialog page: the form variant inviting a Claimwick member and
  // the confirm variant removing one, both with Cancel on the left and the
  // submit on the right.
  import { Button, Dialog, Select, Stack, TextField } from "@litespec/ui-svelte";

  let formOpen = $state(false);
  let confirmOpen = $state(false);
  let memberName = $state("");
  let memberRole = $state<string | null>("Approver");

</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Dialogs</h1>
  <p class="text-sm text-muted-foreground">The form and confirm variants with Claimwick membership tasks.</p>
  <div class="flex flex-wrap gap-2">
    <Button label="Invite member" onSelect={() => (formOpen = true)} tone="primary" />
    <Button label="Remove member" onSelect={() => (confirmOpen = true)} tone="secondary" />
  </div>
</div>

<Dialog
  open={formOpen}
  onOpenChange={(value) => (formOpen = value)}
  title="Invite member"
  description="The new member joins the Claimwick finance team as an approver."
  variant="form"
  submit={{ label: "Send invite", onSelect: () => (formOpen = false) }}
>
  <Stack>
    <TextField id="member-name" label="Full name" value={memberName} placeholder="Jordan Lee" onInput={(value) => (memberName = value)} />
    <Select
      id="member-role"
      label="Role"
      value={memberRole}
      options={[
        { value: "Approver", label: "Approver" },
        { value: "Submitter", label: "Submitter" },
      ]}
      onSelect={(value) => (memberRole = value)}
    />
  </Stack>
</Dialog>

<Dialog
  open={confirmOpen}
  onOpenChange={(value) => (confirmOpen = value)}
  title="Remove member"
  description="Robin can no longer submit or approve Claimwick expenses. This cannot be undone."
  variant="confirm"
  submit={{ label: "Remove member", onSelect: () => (confirmOpen = false) }}
>
  <p class="text-sm text-muted-foreground">Two open expense reports are reassigned to the finance team.</p>
</Dialog>
