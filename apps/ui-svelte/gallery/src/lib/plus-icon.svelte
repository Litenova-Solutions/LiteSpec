<script lang="ts">
  // The gallery plus icon: the mark the fields gallery passes as a button
  // leading icon, drawn from two strokes at the requested size.
  import type { ClassValue } from "svelte/elements";

  type Props = {
    size?: number | string | undefined;
    class?: ClassValue | null | undefined;
  };

  let { size = 16, class: cls }: Props = $props();
</script>

<svg
  width={size}
  height={size}
  viewBox="0 0 24 24"
  fill="none"
  stroke="currentColor"
  stroke-width="2"
  stroke-linecap="round"
  stroke-linejoin="round"
  class={cls}
  aria-hidden="true"
>
  <path d="M5 12h14" />
  <path d="M12 5v14" />
</svg>
