<script lang="ts">
  import type { PageRegion, RecordFields } from "$lib/frame";
  import SlotValue from "./SlotValue.svelte";

  // One page drawing: the page type with its regions in display order, each
  // region with the slot the screen fills it with, or a short state when the
  // screen states no regions.
  type Props = {
    title: string;
    pageType: string;
    why?: string | null;
    regions: PageRegion[];
    slots: RecordFields;
  };
  let { title, pageType, why = null, regions, slots }: Props = $props();
</script>

<figure class="m-0 overflow-hidden bg-background" aria-label={"Page drawing of " + title}>
  {#if regions.length}
    <div class="px-4 py-3">
      <div class="text-xs tracking-[0.32px] text-text-secondary">
        <span class="font-mono">{pageType}</span>
        {#if why}<span> {why}</span>{/if}
      </div>
      <dl class="m-0 mt-2 grid gap-3">
        {#each regions as region (region.name)}
          {@const value = slots[region.name]}
          <div>
            <dt class="text-xs tracking-[0.32px] text-text-secondary">
              <span class="font-mono">{region.name}</span>
              <span> holds {region.holds}{#if region.required}, required{/if}</span>
            </dt>
            <dd class="m-0 mt-0.5 text-sm">
              {#if value === undefined || value === null}
                Empty.
              {:else}
                <SlotValue {value} />
              {/if}
            </dd>
          </div>
        {/each}
      </dl>
    </div>
  {:else}
    <div class="px-4 py-6 text-center">
      <div class="text-sm font-medium text-foreground">{title}</div>
      <p class="m-0 mt-1 text-xs text-text-secondary">No page drawing.</p>
    </div>
  {/if}
</figure>
