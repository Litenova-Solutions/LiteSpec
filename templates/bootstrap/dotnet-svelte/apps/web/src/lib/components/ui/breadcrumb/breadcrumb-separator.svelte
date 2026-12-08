<script lang="ts">
  import ChevronRightIcon from "@lucide/svelte/icons/chevron-right";

  let { class: className = "", ...rest }: { class?: string } = $props();
</script>

<li data-slot="breadcrumb-separator" role="presentation" aria-hidden="true" class={className} {...rest}>
  <ChevronRightIcon class="size-3.5" />
</li>
