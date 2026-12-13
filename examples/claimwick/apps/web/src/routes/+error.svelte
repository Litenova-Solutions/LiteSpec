<script lang="ts">
  import { page } from "$app/state";
</script>

<svelte:head>
  <title>Something went wrong</title>
</svelte:head>

<h1>Something went wrong</h1>
<p role="alert">
  The page could not be shown (status {page.status}). {page.error?.message ??
    "Try again in a moment."}
</p>
<p><a href="/expenses">Back to expenses</a></p>
