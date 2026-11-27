<script lang="ts">
  import { page } from "$app/state";
  import { ListPage } from "@claimwick/ui/floorplans";

  const detail = $derived(page.error?.message ?? "The page could not be shown.");
</script>

<svelte:head>
  <title>Something went wrong</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<ListPage title="Something went wrong">
  <p role="alert">{detail} Try again in a moment.</p>
  <p><a href="/expenses">Back to expenses.</a></p>
</ListPage>
