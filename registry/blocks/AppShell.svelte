<script lang="ts" module>
	export interface AppNavItem {
		id?: string;
		href?: string;
		label: string;
		icon?: string;
		active?: boolean;
		badgeCount?: number;
		attention?: boolean;
		children?: AppNavItem[];
		defaultOpen?: boolean;
	}

	export interface AppNavGroup {
		id?: string;
		label: string;
		items: AppNavItem[];
	}

	export interface AppNavigation {
		groups: AppNavGroup[];
		footerItems?: AppNavItem[];
	}

	export interface ShellCrumb {
		label: string;
		href?: string;
	}
</script>

<script lang="ts">
	import * as Sidebar from '#lib/components/ui/sidebar/index.js';
	import * as Breadcrumb from '#lib/components/ui/breadcrumb/index.js';
	import * as Collapsible from '#lib/components/ui/collapsible/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Separator } from '#lib/components/ui/separator/index.js';
	import { Badge } from '#lib/components/ui/badge/index.js';
	import { Kbd } from '#lib/components/ui/kbd/index.js';
	import { cn } from '#lib/utils.js';
	import { mode, toggleMode } from 'mode-watcher';
	import { SvelteMap } from 'svelte/reactivity';
	import { untrack } from 'svelte';
	import type { Component, Snippet } from 'svelte';
	import HouseIcon from '@lucide/svelte/icons/house';
	import InboxIcon from '@lucide/svelte/icons/inbox';
	import LandmarkIcon from '@lucide/svelte/icons/landmark';
	import ReceiptIcon from '@lucide/svelte/icons/receipt';
	import UsersIcon from '@lucide/svelte/icons/users';
	import PercentIcon from '@lucide/svelte/icons/percent';
	import ChartBarIcon from '@lucide/svelte/icons/chart-bar';
	import BookOpenIcon from '@lucide/svelte/icons/book-open';
	import ListTreeIcon from '@lucide/svelte/icons/list-tree';
	import ScaleIcon from '@lucide/svelte/icons/scale';
	import ScrollIcon from '@lucide/svelte/icons/scroll';
	import MonitorIcon from '@lucide/svelte/icons/monitor';
	import SlidersHorizontalIcon from '@lucide/svelte/icons/sliders-horizontal';
	import SettingsIcon from '@lucide/svelte/icons/settings';
	import SearchIcon from '@lucide/svelte/icons/search';
	import SunIcon from '@lucide/svelte/icons/sun';
	import MoonIcon from '@lucide/svelte/icons/moon';
	import ChevronRightIcon from '@lucide/svelte/icons/chevron-right';

	type NavIcon = typeof HouseIcon;

	const iconMap: Record<string, NavIcon> = {
		house: HouseIcon,
		home: HouseIcon,
		inbox: InboxIcon,
		landmark: LandmarkIcon,
		bank: LandmarkIcon,
		receipt: ReceiptIcon,
		users: UsersIcon,
		percent: PercentIcon,
		'chart-bar': ChartBarIcon,
		chart: ChartBarIcon,
		'book-open': BookOpenIcon,
		book: BookOpenIcon,
		'list-tree': ListTreeIcon,
		list: ListTreeIcon,
		scale: ScaleIcon,
		scroll: ScrollIcon,
		monitor: MonitorIcon,
		sliders: SlidersHorizontalIcon,
		settings: SettingsIcon
	};

	const attentionBadgeClass =
		'border-status-destructive-border bg-status-destructive-bg text-status-destructive-fg';

	let {
		navigation,
		breadcrumbs = [],
		brandName = 'App',
		brandHref = '/',
		variant = 'inset',
		contentWidth = 'default',
		paletteVariant = 'outline',
		showBrandRow,
		sidebarHeader,
		sidebarFooter,
		headerActions,
		devBanner,
		children,
		skipToContentLabel = 'Skip to main content',
		openPaletteLabel = 'Search',
		openPaletteHint = 'Ctrl K',
		onOpenPalette,
		showThemeToggle = true,
		toggleThemeLabel,
		switchToLightLabel,
		switchToDarkLabel,
		iconResolver
	}: {
		navigation: AppNavigation;
		breadcrumbs?: ShellCrumb[];
		brandName?: string;
		brandHref?: string;
		variant?: 'inset' | 'sidebar';
		contentWidth?: 'default' | 'wide';
		paletteVariant?: 'outline' | 'ghost';
		showBrandRow?: boolean;
		sidebarHeader?: Snippet;
		sidebarFooter?: Snippet;
		headerActions?: Snippet;
		devBanner?: Snippet;
		children: Snippet;
		skipToContentLabel?: string;
		openPaletteLabel?: string;
		openPaletteHint?: string;
		onOpenPalette?: () => void;
		showThemeToggle?: boolean;
		toggleThemeLabel?: string;
		switchToLightLabel?: string;
		switchToDarkLabel?: string;
		iconResolver?: (name: string) => Component | undefined;
	} = $props();

	const themeToggleLabel = $derived(
		mode.current === 'dark'
			? (switchToLightLabel ?? toggleThemeLabel ?? 'Switch to light theme')
			: (switchToDarkLabel ?? toggleThemeLabel ?? 'Switch to dark theme')
	);

	const resolvedShowBrandRow = $derived(showBrandRow ?? sidebarHeader == null);

	function resolveNavIcon(name: string): Component | undefined {
		if (iconResolver != null) {
			return iconResolver(name);
		}
		return iconMap[name.trim().toLowerCase()];
	}

	const collapsibleOpen = new SvelteMap<string, boolean>();

	function navKey(item: AppNavItem): string {
		return item.id ?? item.href ?? item.label;
	}

	function hasActiveChild(item: AppNavItem): boolean {
		return item.children?.some((child) => child.active === true) ?? false;
	}

	function collapsedBadgeCount(item: AppNavItem): number | undefined {
		if (item.badgeCount != null) {
			return item.badgeCount;
		}
		const sum = item.children?.reduce((total, child) => total + (child.badgeCount ?? 0), 0) ?? 0;
		return sum > 0 ? sum : undefined;
	}

	function collapsedAttention(item: AppNavItem): boolean {
		if (item.attention != null) {
			return item.attention;
		}
		return item.children?.some((child) => child.attention === true) ?? false;
	}

	function isCollapsibleOpen(item: AppNavItem): boolean {
		return collapsibleOpen.get(navKey(item)) ?? (item.defaultOpen === true || hasActiveChild(item));
	}

	function setCollapsibleOpen(item: AppNavItem, open: boolean): void {
		collapsibleOpen.set(navKey(item), open);
	}

	$effect(() => {
		const items = [
			...navigation.groups.flatMap((group) => group.items),
			...(navigation.footerItems ?? [])
		];
		for (const item of items) {
			if (item.children != null && item.children.length > 0 && hasActiveChild(item)) {
				untrack(() => {
					if (collapsibleOpen.get(navKey(item)) !== true) {
						collapsibleOpen.set(navKey(item), true);
					}
				});
			}
		}
	});
</script>

{#snippet navList(items: AppNavItem[])}
	<Sidebar.Menu>
		{#each items as item (navKey(item))}
			{@const ItemIcon = item.icon == null ? undefined : resolveNavIcon(item.icon)}
			{@const leafTooltip =
				item.badgeCount != null && item.badgeCount > 0
					? `${item.label} (${item.badgeCount})`
					: item.label}
			{#if item.children != null && item.children.length > 0}
				{@const open = isCollapsibleOpen(item)}
				{@const rolledCount = collapsedBadgeCount(item)}
				{@const rolledAttention = collapsedAttention(item)}
				{@const showCollapsedBadge = !open && rolledCount != null && rolledCount > 0}
				{@const showCollapsedDot = !open && !showCollapsedBadge && rolledAttention}
				<Sidebar.MenuItem>
					<Collapsible.Root
						{open}
						onOpenChange={(next: boolean) => setCollapsibleOpen(item, next)}
						class="group/collapsible"
					>
						<Collapsible.Trigger>
							{#snippet child({ props })}
								<Sidebar.MenuButton
									{...props}
									isActive={(item.active ?? false) || (hasActiveChild(item) && !open)}
									tooltipContent={rolledCount != null && rolledCount > 0 ? `${item.label} (${rolledCount})` : item.label}
								>
									{#if ItemIcon}
										<ItemIcon class="size-4 shrink-0" aria-hidden="true" />
									{/if}
									<span class="min-w-0 truncate" title={item.label}>{item.label}</span>
									{#if showCollapsedBadge}
										<Badge
											variant={rolledAttention ? 'outline' : 'secondary'}
											class={cn(
												rolledAttention && attentionBadgeClass,
												'ml-auto tabular-nums group-data-[collapsible=icon]:sr-only'
											)}
										>
											{rolledCount > 99 ? '99+' : String(rolledCount)}
										</Badge>
									{:else if showCollapsedDot}
										<span
											class="bg-destructive ml-auto size-1.5 shrink-0 rounded-full group-data-[collapsible=icon]:hidden"
											aria-hidden="true"
										></span>
									{/if}
									<ChevronRightIcon
										class={cn(
											!showCollapsedBadge && !showCollapsedDot && 'ml-auto',
											'size-4 shrink-0 transition-transform duration-200 group-data-[collapsible=icon]:hidden group-data-[state=open]/collapsible:rotate-90'
										)}
										aria-hidden="true"
									/>
								</Sidebar.MenuButton>
							{/snippet}
						</Collapsible.Trigger>
						<Collapsible.Content>
							<Sidebar.MenuSub>
								{#each item.children as childItem (navKey(childItem))}
									<Sidebar.MenuSubItem>
										<Sidebar.MenuSubButton
											href={childItem.href ?? '#'}
											isActive={childItem.active ?? false}
										>
											<span class="min-w-0 truncate" title={childItem.label}>{childItem.label}</span>
											{#if childItem.badgeCount != null && childItem.badgeCount > 0}
												<Badge
													variant={childItem.attention ? 'outline' : 'secondary'}
													class={cn(
														childItem.attention && attentionBadgeClass,
														'ml-auto tabular-nums'
													)}
												>
													{childItem.badgeCount > 99 ? '99+' : String(childItem.badgeCount)}
												</Badge>
											{:else if childItem.attention}
												<span
													class="bg-destructive ml-auto size-1.5 shrink-0 rounded-full"
													aria-hidden="true"
												></span>
											{/if}
										</Sidebar.MenuSubButton>
									</Sidebar.MenuSubItem>
								{/each}
							</Sidebar.MenuSub>
						</Collapsible.Content>
					</Collapsible.Root>
				</Sidebar.MenuItem>
			{:else}
				<Sidebar.MenuItem>
					{#if item.href}
					<Sidebar.MenuButton isActive={item.active ?? false} tooltipContent={leafTooltip}>
						{#snippet child({ props })}
							<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
							<a
								href={item.href ?? '#'}
								{...props}
								data-active={item.active ? 'true' : undefined}
								aria-current={item.active ? 'page' : undefined}
							>
								{#if ItemIcon}
									<ItemIcon class="size-4 shrink-0" aria-hidden="true" />
								{/if}
								<span class="min-w-0 truncate" title={item.label}>{item.label}</span>
								{#if item.badgeCount != null && item.badgeCount > 0}
									<Badge
										variant={item.attention ? 'outline' : 'secondary'}
										class={cn(
											item.attention && attentionBadgeClass,
											'ml-auto tabular-nums group-data-[collapsible=icon]:sr-only'
										)}
									>
										{item.badgeCount > 99 ? '99+' : String(item.badgeCount)}
									</Badge>
								{:else if item.attention}
									<span
										class="bg-destructive ml-auto size-1.5 shrink-0 rounded-full group-data-[collapsible=icon]:hidden"
										aria-hidden="true"
									></span>
								{/if}
							</a>
						{/snippet}
					</Sidebar.MenuButton>
				{:else}
					<Sidebar.MenuButton
						isActive={item.active ?? false}
						tooltipContent={leafTooltip}
						aria-current={item.active ? 'page' : undefined}
					>
						{#if ItemIcon}
							<ItemIcon class="size-4 shrink-0" aria-hidden="true" />
						{/if}
						<span class="min-w-0 truncate" title={item.label}>{item.label}</span>
						{#if item.badgeCount != null && item.badgeCount > 0}
							<Badge
								variant={item.attention ? 'outline' : 'secondary'}
								class={cn(
									item.attention && attentionBadgeClass,
									'ml-auto tabular-nums group-data-[collapsible=icon]:sr-only'
								)}
							>
								{item.badgeCount > 99 ? '99+' : String(item.badgeCount)}
							</Badge>
						{:else if item.attention}
							<span
								class="bg-destructive ml-auto size-1.5 shrink-0 rounded-full group-data-[collapsible=icon]:hidden"
								aria-hidden="true"
							></span>
						{/if}
					</Sidebar.MenuButton>
				{/if}
				</Sidebar.MenuItem>
			{/if}
		{/each}
	</Sidebar.Menu>
{/snippet}

{#snippet shellHeader()}
	<header
		class="bg-background/95 sticky top-0 z-10 flex h-12 shrink-0 items-center gap-2 border-b px-4 backdrop-blur"
	>
		<Sidebar.Trigger />
		<Separator orientation="vertical" class="h-4" />
		{#if breadcrumbs.length > 0}
			<Breadcrumb.Root class="min-w-0">
				<Breadcrumb.List class="flex-nowrap overflow-hidden">
					{#each breadcrumbs as crumb, index (crumb.label + index)}
						{@const isLast = index === breadcrumbs.length - 1}
						<Breadcrumb.Item class={isLast ? 'min-w-0 truncate' : 'hidden min-w-0 truncate @md:inline-flex'}>
							{#if crumb.href != null && !isLast}
								<Breadcrumb.Link href={crumb.href} class="truncate" title={crumb.label}>{crumb.label}</Breadcrumb.Link>
							{:else}
								<Breadcrumb.Page class="truncate" title={crumb.label}>{crumb.label}</Breadcrumb.Page>
							{/if}
						</Breadcrumb.Item>
						{#if !isLast}
							<Breadcrumb.Separator class="hidden @md:inline-flex" />
						{/if}
					{/each}
				</Breadcrumb.List>
			</Breadcrumb.Root>
		{/if}
		<div class="ml-auto flex shrink-0 items-center gap-1">
			{#if onOpenPalette}
				{#if paletteVariant === 'outline'}
					<Button
						variant="outline"
						size="sm"
						class="text-muted-foreground h-9 gap-2 px-2.5 text-xs font-normal @md:h-8"
						onclick={onOpenPalette}
						aria-label={openPaletteLabel}
						title={openPaletteLabel}
					>
						<SearchIcon class="size-4" aria-hidden="true" />
						<span class="hidden @xl:inline">{openPaletteLabel}</span>
						{#if openPaletteHint}
							<Kbd class="hidden @xl:inline-flex">{openPaletteHint}</Kbd>
						{/if}
					</Button>
				{:else}
					<Button variant="ghost" size="sm" onclick={onOpenPalette} aria-label={openPaletteLabel} title={openPaletteLabel}>
						<SearchIcon class="size-4" aria-hidden="true" />
						<span class="hidden @xl:inline">{openPaletteLabel}</span>
						{#if openPaletteHint}
							<Kbd class="hidden @xl:inline-flex">{openPaletteHint}</Kbd>
						{/if}
					</Button>
				{/if}
			{/if}
			{@render headerActions?.()}
			{#if showThemeToggle}
				<Button variant="ghost" size="icon-sm" onclick={toggleMode} aria-label={themeToggleLabel} title={themeToggleLabel}>
					{#if mode.current === 'dark'}
						<SunIcon class="size-4" aria-hidden="true" />
					{:else}
						<MoonIcon class="size-4" aria-hidden="true" />
					{/if}
				</Button>
			{/if}
		</div>
	</header>
{/snippet}

{#snippet bannerRow()}
	{#if devBanner}
		<div class="border-b border-border">
			{@render devBanner()}
		</div>
	{/if}
{/snippet}

{#snippet shellContent()}
	{#if contentWidth === 'wide'}
		<div class="w-full min-w-0">
			{@render children()}
		</div>
	{:else}
		<div class="mx-auto w-full max-w-7xl min-w-0">
			{@render children()}
		</div>
	{/if}
{/snippet}

<Sidebar.Provider>
	<a
		href="#main-content"
		class="sr-only focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:z-50 focus:rounded-md focus:border focus:border-border focus:bg-background focus:px-3 focus:py-1.5 focus:text-sm focus:text-foreground focus:shadow-sm"
	>
		{skipToContentLabel}
	</a>
	<Sidebar.Root variant={variant} collapsible="icon">
		<Sidebar.Header>
			{#if resolvedShowBrandRow}
				<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
				<a
					href={brandHref}
					title={brandName}
					class="flex h-8 min-w-0 items-center truncate px-2 text-sm font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
				>
					<span class="min-w-0 truncate group-data-[collapsible=icon]:hidden">{brandName}</span>
				</a>
			{/if}
			{@render sidebarHeader?.()}
		</Sidebar.Header>
		{#if navigation.groups.length > 0}
			<Sidebar.Content>
				{#each navigation.groups as group (group.id ?? group.label)}
					<Sidebar.Group>
						<Sidebar.GroupLabel>{group.label}</Sidebar.GroupLabel>
						<Sidebar.GroupContent>
							{@render navList(group.items)}
						</Sidebar.GroupContent>
					</Sidebar.Group>
				{/each}
			</Sidebar.Content>
		{/if}
		{#if (navigation.footerItems != null && navigation.footerItems.length > 0) || sidebarFooter != null}
			<Sidebar.Footer>
				{#if navigation.footerItems != null && navigation.footerItems.length > 0}
					{@render navList(navigation.footerItems)}
				{/if}
				{@render sidebarFooter?.()}
			</Sidebar.Footer>
		{/if}
	</Sidebar.Root>
	{#if variant === 'inset'}
		<Sidebar.Inset id="main-content" tabindex={-1} class="@container min-w-0 w-auto">
			{@render shellHeader()}
			{@render bannerRow()}
			<div class="min-w-0 flex-1 p-4 @md:p-6">
				{@render shellContent()}
			</div>
		</Sidebar.Inset>
	{:else}
		<main id="main-content" tabindex="-1" class="@container bg-background relative flex w-full min-w-0 flex-1 flex-col">
			{@render shellHeader()}
			{@render bannerRow()}
			<div class="min-w-0 flex-1 p-4 @md:p-6">
				{@render shellContent()}
			</div>
		</main>
	{/if}
</Sidebar.Provider>
