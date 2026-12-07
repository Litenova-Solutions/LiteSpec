<script lang="ts">
  // The app shell of the LiteSpec shared UI package: the persistent frame
  // that survives navigation, with the topbar, the sidebar rail, the main
  // column, the companion region, and the command palette host. The route
  // passes the generated navigation with labels already translated; the
  // shell filters groups and items to the active detail level and moves
  // focus to the main heading after each navigation.
  import type { Snippet } from "svelte";
  import type { AccentSlot, BreadcrumbItem, Command, Href, Label, StyleOptions } from "../types";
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
    style?: StyleOptions | undefined;
    breadcrumbs?: BreadcrumbItem[] | undefined;
    accent?: AccentSlot | undefined;
    companion?: Snippet | undefined;
    companionTitle?: Label | undefined;
    companionOpen?: boolean | undefined;
    companionMode?: "collapsed" | "docked" | undefined;
    onCompanionToggle?: (() => void) | undefined;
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
    style,
    breadcrumbs,
    accent,
    companion,
    companionTitle,
    companionOpen,
    companionMode,
    onCompanionToggle,
  }: Props = $props();

  let mainElement: HTMLElement | undefined = $state(undefined);
  let menuOpen = $state(false);
  // Plain, not state: the effect reads it, and a state would re-run the
  // effect when the first run clears it.
  let firstRoute = true;

  const preset = $derived(style?.preset ?? "bordered");
  const surface = $derived(style?.surface ?? (preset === "layered" ? "filled" : "outlined"));
  const cardHeader = $derived(style?.cardHeader ?? (preset === "layered" ? "banded" : "divided"));
  const cardFooter = $derived(style?.cardFooter ?? (preset === "layered" ? "plain" : "divided"));
  const areaMark = $derived(style?.areaMark ?? (preset === "layered" ? "bar" : "chip"));
  const primaryStyle = $derived(style?.primary ?? "ink");
  const radius = $derived(style?.radius ?? "standard");
  const figures = $derived(style?.figures ?? "split-decimals");
  const density = $derived(style?.density ?? navigation.density ?? "application-balanced");
  const companionId = $props.id();

  const levelOrder = $derived((navigation.detailLevels ?? []).map((level) => level.id));
  const activeLevel = $derived(navigation.detailLevel ?? levelOrder[0]);

  // The companion region stays beside the main column while docked, and
  // overlays it as a fixed panel while explicitly open.
  const companionVisible = $derived(
    companion !== undefined &&
      (companionOpen === true || (companionMode === "docked" && companionOpen !== false)),
  );
  const companionOverlay = $derived(companion !== undefined && companionOpen === true);
  const showCompanionToggle = $derived(companion !== undefined && onCompanionToggle !== undefined);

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
<div
  data-preset={preset}
  data-surface={surface}
  data-card-header={cardHeader}
  data-card-footer={cardFooter}
  data-area-mark={areaMark}
  data-primary-style={primaryStyle}
  data-radius={radius}
  data-figures={figures}
  data-density={density}
  data-accent={accent}
  class="min-h-screen bg-background text-foreground"
>
  <a
    href="#main-content"
    class="sr-only focus:not-sr-only focus:absolute focus:left-4 focus:top-4 focus:z-50 focus:rounded-md focus:bg-primary focus:px-4 focus:py-2 focus:text-sm focus:font-medium focus:text-primary-foreground"
  >
    {skipLink}
  </a>
  <header class="flex h-14 items-center gap-2 border-b border-border bg-card px-4">
    <button
      type="button"
      aria-label={menuLabel}
      aria-expanded={menuOpen}
      onclick={() => (menuOpen = !menuOpen)}
      class="inline-flex h-9 items-center justify-center gap-2 rounded-md bg-secondary px-4 py-2 text-sm font-medium text-secondary-foreground outline-none hover:bg-secondary/80 focus-visible:ring-2 focus-visible:ring-ring lg:hidden"
    >
      {menuLabel}
    </button>
    {#if breadcrumbs !== undefined && breadcrumbs.length > 0}
      <nav aria-label="Breadcrumb" class="flex h-9 min-w-0 flex-1 items-center overflow-hidden">
        <ol class="flex min-w-0 items-center gap-1">
          {#each breadcrumbs as crumb, index (index)}
            <li class="flex min-w-0 items-center gap-1">
              {#if index > 0}
                <span aria-hidden="true" class="text-muted-foreground">/</span>
              {/if}
              {#if crumb.href !== undefined && index < breadcrumbs.length - 1}
                <a
                  href={crumb.href}
                  class="inline-flex h-9 items-center rounded-md text-sm font-medium text-muted-foreground outline-none hover:text-secondary-foreground focus-visible:ring-2 focus-visible:ring-ring"
                >
                  {crumb.label}
                </a>
              {:else}
                <span aria-current="page" class="truncate text-sm font-medium">{crumb.label}</span>
              {/if}
            </li>
          {/each}
        </ol>
      </nav>
    {:else}
      <a
        href={homeHref}
        class="inline-flex h-9 items-center rounded-md text-lg font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        {appName}
      </a>
    {/if}
    <div class="ml-auto flex h-9 items-center gap-2">
      {#if paletteTrigger}
        <Button
          label={paletteTrigger.label}
          href={paletteTrigger.href}
          onSelect={paletteTrigger.onSelect}
          tone={paletteTrigger.tone ?? "secondary"}
          disabled={paletteTrigger.disabled ?? false}
        />
      {/if}
      {#if showCompanionToggle}
        <button
          type="button"
          aria-label={companionTitle ?? "Assistant"}
          aria-expanded={companionOpen ?? false}
          aria-controls={companionId}
          onclick={() => onCompanionToggle?.()}
          class="inline-flex h-9 items-center justify-center gap-2 rounded-md bg-secondary px-4 py-2 text-sm font-medium text-secondary-foreground outline-none hover:bg-secondary/80 focus-visible:ring-2 focus-visible:ring-ring"
        >
          {companionTitle ?? "Assistant"}
        </button>
      {/if}
    </div>
  </header>
  <div class="mx-auto flex w-full max-w-7xl items-start gap-6 px-4 py-6">
    <aside
      aria-label={appName}
      class="grid w-full shrink-0 gap-4 rounded-lg border border-border bg-card p-4 lg:sticky lg:top-6 lg:w-60 {menuOpen
        ? 'grid'
        : 'hidden'} lg:grid"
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
            class="h-9 rounded-md border border-input bg-background px-3 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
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
      <main id="main-content" bind:this={mainElement} tabindex="-1" class="grid min-w-0 gap-4 outline-none">
        <div class="mx-auto w-full max-w-7xl">
          {@render children()}
        </div>
      </main>
    </div>
    {#if companionVisible && companion !== undefined}
      {#if companionOverlay}
        <aside
          id={companionId}
          aria-label={companionTitle ?? "Assistant"}
          data-companion
          class="fixed inset-y-0 right-0 z-40 w-80 overflow-y-auto border-l border-border bg-card xl:sticky xl:top-0 xl:h-screen xl:w-80 xl:shrink-0 xl:border-l xl:border-border xl:bg-card"
        >
          {@render companion()}
        </aside>
      {:else}
        <aside
          id={companionId}
          aria-label={companionTitle ?? "Assistant"}
          data-companion
          class="hidden xl:sticky xl:top-0 xl:block xl:h-screen xl:w-80 xl:shrink-0 xl:border-l xl:border-border xl:bg-card"
        >
          {@render companion()}
        </aside>
      {/if}
    {/if}
  </div>
  {#if palette}
    {@render palette()}
  {/if}
</div>
