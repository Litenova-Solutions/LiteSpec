<script lang="ts">
  import * as Card from '#lib/components/ui/card/index.js';
  import { cn } from '#lib/utils.js';
  import type { Snippet } from 'svelte';

  let {
    title,
    description,
    footer,
    children,
    class: className = '',
  }: {
    title: string;
    description?: string;
    footer?: Snippet;
    children: Snippet;
    class?: string;
  } = $props();
</script>

<main
  id="main-content"
  class={cn('flex min-h-screen items-center justify-center bg-background p-4', className)}
>
  <Card.Root class="w-full max-w-md">
    <Card.Header class="space-y-1">
      <h1 class="break-words text-xl font-semibold tracking-tight text-foreground [overflow-wrap:anywhere]">{title}</h1>
      {#if description}
        <Card.Description>{description}</Card.Description>
      {/if}
    </Card.Header>
    <Card.Content class="space-y-4">
      {@render children()}
    </Card.Content>
    {#if footer}
      <Card.Footer>
        <div class="min-w-0 break-words [overflow-wrap:anywhere]">
          {@render footer()}
        </div>
      </Card.Footer>
    {/if}
  </Card.Root>
</main>
