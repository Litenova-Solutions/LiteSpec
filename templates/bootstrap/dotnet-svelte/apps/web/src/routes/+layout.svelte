<script lang="ts">
  import '../app.css';
  import type { Snippet } from 'svelte';

  let { children }: { children: Snippet } = $props();
</script>

<div class="min-h-screen bg-background text-foreground">
  <header class="border-b border-border bg-card">
    <div class="mx-auto flex max-w-4xl items-center justify-between px-4 py-3">
      <a href="/" class="text-base font-semibold tracking-tight">__PROJECT__</a>
      <nav aria-label="Primary" class="flex items-center gap-4 text-sm">
        <a href="/" class="text-muted-foreground hover:text-foreground">Expense Claims</a>
        <a href="/new" class="rounded-md bg-primary px-3 py-1.5 font-medium text-primary-foreground">
          New Claim
        </a>
      </nav>
    </div>
  </header>

  <main class="mx-auto max-w-4xl px-4 py-8">
    {@render children()}
  </main>
</div>
