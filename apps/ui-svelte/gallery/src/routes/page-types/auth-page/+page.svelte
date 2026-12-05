<script lang="ts">
  // The gallery auth page: the AuthPage page type with the Claimwick sign-in,
  // showing the access asked for with the allow and deny commands.
  import { AuthPage } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Auth page</h1>
  <p class="text-sm text-muted-foreground">
    The Claimwick sign-in with the access it asks for and the allow and deny commands.
  </p>
  <AuthPage
    title="Sign in to Claimwick"
    description="Claimwick asks for access to submit and approve expenses."
    details={[
      { key: "workspace", label: "Workspace", value: "Claimwick" },
      { key: "access", label: "Access", value: "Submit and approve expenses" },
      { key: "sessionEnds", label: "Session ends", value: "2026-12-03", as: "date" },
    ]}
    commands={[
      { label: "Allow access", href: "#allow-access", tone: "primary" },
      { label: "Deny", href: "#deny-access", tone: "secondary" },
    ]}
    state="ready"
    errorText="The sign-in request failed to load."
  />
</div>
