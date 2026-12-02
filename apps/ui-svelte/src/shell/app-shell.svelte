<script lang="ts">
  // The app shell of the LiteSpec shared UI package: the persistent frame
  // that survives navigation, with the sidebar groups, the header, the
  // workspace switcher slot, the main region, and the command palette host.
  // The route passes the generated navigation with labels already
  // translated; the shell filters groups and items to the active detail
  // level and moves focus to the main heading after each navigation.
  import type { Snippet } from "svelte";
  import type { Command, Href, Label } from "../types";
  import Button from "../fields/button.svelte";
  import type { AppNavigation } from "./navigation";

  type Props = {
    appName: Label;
    homeHref: Href;
    navigation: AppNavigation;
    routeKey: string;
    skipLink: Label;
    navigationLabel: Label;
    menuLabel: Label;
    onDetailLevel?: ((id: string) => void) | undefined;
    detailLevelLabel?: Label | undefined;
    paletteTrigger?: Command | undefined;
    workspace?: Snippet | undefined;
    palette?: Snippet | undefined;
    children: Snippet;
  };

  let {
    appName,
    homeHref,
    navigation,
    routeKey,
    skipLink,
    navigationLabel,
    menuLabel,
    onDetailLevel,
    detailLevelLabel,
    paletteTrigger,
    workspace,
    palette,
    children,
  }: Props = $props();

  let mainElement: HTMLElement | undefined = $state(undefined);
  let menuOpen = $state(false);
  // Plain, not state: the effect reads it, and a state would re-run the
  // effect when the first run clears it.
  let firstRoute = true;

  const density = $derived(navigation.density ?? "application-balanced");
  const levelOrder = $derived((navigation.detailLevels ?? []).map((level) => level.id));
  const activeLevel = $derived(navigation.detailLevel ?? levelOrder[0]);

  function levelShown(level: string | undefined): boolean {
    if (level === undefined) return true;
    if (activeLevel === undefined) return true;
    const own = levelOrder.indexOf(level);
    const active = levelOrder.indexOf(activeLevel);
    if (own < 0 || active < 0) return true;
    return own <= active;
  }

  const groups = $derived(
    navigation.groups
      .filter((group) => levelShown(group.detailLevel))
      .map((group) => ({
        ...group,
        items: group.items.filter((item) => levelShown(item.detailLevel)),
      }))
      .filter((group) => group.items.length > 0),
  );

  const showLevels = $derived(
    onDetailLevel !== undefined &&
      detailLevelLabel !== undefined &&
      (navigation.detailLevels ?? []).length > 1,
  );

  // The shell stays mounted while the route changes, so the route address
  // moves focus to the main heading; the first paint keeps natural focus.
  $effect(() => {
    void routeKey;
    if (firstRoute) {
      firstRoute = false;
      return;
    }
    menuOpen = false;
    const heading = mainElement?.querySelector("h1");
    if (heading instanceof HTMLElement) {
      heading.tabIndex = -1;
      heading.focus({ preventScroll: true });
    } else {
      mainElement?.focus({ preventScroll: true });
    }
  });
</script>

<!-- One mounted shell, one outer column frame, so the main column keeps its left edge on every move. -->
<div data-density={density} class="min-h-screen bg-background text-foreground">
  <a
    href="#main-content"
    class="sr-only focus:not-sr-only focus:absolute focus:left-4 focus:top-4 focus:z-50 focus:rounded-md focus:bg-primary focus:px-4 focus:py-2 focus:text-sm focus:font-medium focus:text-primary-foreground"
  >
    {skipLink}
  </a>
  <div class="mx-auto flex w-full max-w-7xl items-start gap-6 px-4 py-6">
    <aside
      aria-label={appName}
      class="grid w-full shrink-0 gap-4 lg:sticky lg:top-6 lg:grid lg:w-60 {menuOpen
        ? 'grid'
        : 'hidden'}"
    >
      {#if workspace}
        <div class="grid gap-2">
          {@render workspace()}
        </div>
      {/if}
      <nav aria-label={navigationLabel} class="grid gap-4">
        {#each groups as group (group.id)}
          <section aria-label={group.label} class="grid gap-2">
            <h2 class="px-2 text-xs font-medium text-muted-foreground">{group.label}</h2>
            <ul class="grid gap-2">
              {#each group.items as item (item.href)}
                <li>
                  <a
                    href={item.href}
                    aria-current={item.active ? "page" : undefined}
                    class="flex h-9 items-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring {item.active
                      ? 'bg-secondary text-secondary-foreground'
                      : 'text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground'}"
                  >
                    {item.label}
                  </a>
                </li>
              {/each}
            </ul>
          </section>
        {/each}
      </nav>
      {#if showLevels && detailLevelLabel !== undefined && onDetailLevel !== undefined}
        <label class="grid gap-1 text-sm">
          <span class="font-medium">{detailLevelLabel}</span>
          <select
            class="h-9 rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
            value={activeLevel ?? ""}
            onchange={(event) => onDetailLevel(event.currentTarget.value)}
          >
            {#each navigation.detailLevels ?? [] as level (level.id)}
              <option value={level.id}>{level.label}</option>
            {/each}
          </select>
        </label>
      {/if}
    </aside>
    <div class="grid min-w-0 flex-1 gap-4">
      <header class="flex flex-wrap items-center gap-2">
        <button
          type="button"
          aria-label={menuLabel}
          aria-expanded={menuOpen}
          onclick={() => (menuOpen = !menuOpen)}
          class="inline-flex h-9 items-center justify-center gap-2 rounded-md bg-secondary px-4 py-2 text-sm font-medium text-secondary-foreground outline-none hover:bg-secondary/80 focus-visible:ring-2 focus-visible:ring-ring lg:hidden"
        >
          {menuLabel}
        </button>
        <a
          href={homeHref}
          class="rounded-md text-lg font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring"
        >
          {appName}
        </a>
        {#if paletteTrigger}
          <div class="ml-auto">
            <Button
              label={paletteTrigger.label}
              href={paletteTrigger.href}
              onSelect={paletteTrigger.onSelect}
              tone={paletteTrigger.tone ?? "secondary"}
              disabled={paletteTrigger.disabled ?? false}
            />
          </div>
        {/if}
      </header>
      <main id="main-content" bind:this={mainElement} tabindex="-1" class="grid min-w-0 gap-4 outline-none">
        {@render children()}
      </main>
    </div>
  </div>
  {#if palette}
    {@render palette()}
  {/if}
</div>
