<script lang="ts">
  // The gallery home: every page type and component page, by package folder.
  import { Section, Stack, ActionList } from "@litespec/ui-svelte";
  import { galleryGroups } from "#lib/pages.ts";
</script>

<Stack gap="lg">
  <h1 class="text-2xl font-medium">Gallery</h1>
  {#each galleryGroups as group (group.title)}
    <Section heading={group.title}>
      <ActionList label={group.title} items={group.pages.map((page) => ({ key: page.href, label: page.label, href: page.href }))} />
    </Section>
  {/each}
</Stack>
