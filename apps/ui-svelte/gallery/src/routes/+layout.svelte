<script lang="ts">
  // The gallery shell: a link home above the rendered page, in the balanced
  // density. The home page lists every page from src/lib/pages.ts.
  import "../app.css";

  let { children } = $props();
</script>

<div data-density="application-balanced" class="mx-auto grid w-full max-w-7xl gap-6 px-4 py-6">
  <header class="flex flex-wrap items-center justify-between gap-2">
    <p class="text-lg font-medium">Component Gallery</p>
    <nav aria-label="Gallery pages" class="flex flex-wrap items-center gap-2">
      <a
        href="/"
        class="inline-flex h-8 items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground"
      >
        Home
      </a>
    </nav>
  </header>
  {@render children()}
</div>
