<script lang="ts">
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";

  function openPreferences(): void {
    goto(resolve("/account/preferences"));
  }

  function openInvoice(id: string): void {
    goto(resolve("/books/invoices/[id]", { id }));
  }
</script>

<h1>Preferences</h1>
<a href={resolve("/books/invoices/[id]", { id: "9" })}>Latest invoice</a>
