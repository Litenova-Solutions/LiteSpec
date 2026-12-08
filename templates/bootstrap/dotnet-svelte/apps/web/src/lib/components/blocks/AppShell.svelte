<script lang="ts" module>
	export interface AppNavItem {
		id?: string;
		href: string;
		label: string;
		icon?: string;
		active?: boolean;
		badgeCount?: number;
		attention?: boolean;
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
	import { Button } from '#lib/components/ui/button/index.js';
	import { Separator } from '#lib/components/ui/separator/index.js';
	import { Badge } from '#lib/components/ui/badge/index.js';
	import { Kbd } from '#lib/components/ui/kbd/index.js';
	import { mode, toggleMode } from 'mode-watcher';
	import type { Snippet } from 'svelte';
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

	function iconFor(name: string): NavIcon | undefined {
		return iconMap[name.trim().toLowerCase()];
	}

	let {
		navigation,
		breadcrumbs = [],
		brandName = 'LiteCount',
		brandHref = '/',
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
		toggleThemeLabel = 'Toggle theme'
	}: {
		navigation: AppNavigation;
		breadcrumbs?: ShellCrumb[];
		brandName?: string;
		brandHref?: string;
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
	} = $props();
</script>

{#snippet navList(items: AppNavItem[])}
	<Sidebar.Menu>
		{#each items as item (item.id ?? item.href)}
			{@const ItemIcon = item.icon == null ? undefined : iconFor(item.icon)}
			<Sidebar.MenuItem>
				<Sidebar.MenuButton isActive={item.active ?? false} tooltipContent={item.label}>
					{#snippet child({ props })}
						<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
						<a
							href={item.href}
							{...props}
							data-active={item.active ? 'true' : undefined}
							aria-current={item.active ? 'page' : undefined}
						>
							{#if ItemIcon}
								<ItemIcon class="size-4 shrink-0" aria-hidden="true" />
							{/if}
							<span class="truncate">{item.label}</span>
							{#if item.badgeCount != null}
								<Badge
									variant={item.attention ? 'destructive' : 'secondary'}
									class="ml-auto group-data-[collapsible=icon]:hidden"
								>
									{item.badgeCount}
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
			</Sidebar.MenuItem>
		{/each}
	</Sidebar.Menu>
{/snippet}

<Sidebar.Provider>
	<a
		href="#main-content"
		class="sr-only focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:z-50 focus:rounded-md focus:border focus:border-border focus:bg-background focus:px-3 focus:py-1.5 focus:text-sm focus:text-foreground"
	>
		{skipToContentLabel}
	</a>
	<Sidebar.Root collapsible="icon">
		<Sidebar.Header>
			<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
			<a href={brandHref} class="flex h-8 items-center px-2 text-sm font-semibold">
				{brandName}
			</a>
			{@render sidebarHeader?.()}
		</Sidebar.Header>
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
		{#if (navigation.footerItems != null && navigation.footerItems.length > 0) || sidebarFooter != null}
			<Sidebar.Footer>
				{#if navigation.footerItems != null && navigation.footerItems.length > 0}
					{@render navList(navigation.footerItems)}
				{/if}
				{@render sidebarFooter?.()}
			</Sidebar.Footer>
		{/if}
	</Sidebar.Root>
	<Sidebar.Inset class="min-w-0">
		<header
			class="bg-background sticky top-0 z-10 flex h-12 shrink-0 items-center gap-2 border-b px-4"
		>
			<Sidebar.Trigger />
			<Separator orientation="vertical" class="h-4" />
			{#if breadcrumbs.length > 0}
				<Breadcrumb.Root class="min-w-0">
					<Breadcrumb.List class="flex-nowrap overflow-hidden">
						{#each breadcrumbs as crumb, index (crumb.label + index)}
							<Breadcrumb.Item class="truncate">
								{#if crumb.href != null && index < breadcrumbs.length - 1}
									<Breadcrumb.Link href={crumb.href} class="truncate">{crumb.label}</Breadcrumb.Link>
								{:else}
									<Breadcrumb.Page class="truncate">{crumb.label}</Breadcrumb.Page>
								{/if}
							</Breadcrumb.Item>
							{#if index < breadcrumbs.length - 1}
								<Breadcrumb.Separator />
							{/if}
						{/each}
					</Breadcrumb.List>
				</Breadcrumb.Root>
			{/if}
			<div class="ml-auto flex shrink-0 items-center gap-1">
				{#if onOpenPalette}
					<Button variant="ghost" size="sm" onclick={onOpenPalette} aria-label={openPaletteLabel} title={openPaletteLabel}>
						<SearchIcon class="size-4" aria-hidden="true" />
						<span class="hidden md:inline">{openPaletteLabel}</span>
						{#if openPaletteHint}
							<Kbd class="hidden sm:inline-flex">{openPaletteHint}</Kbd>
						{/if}
					</Button>
				{/if}
				{#if showThemeToggle}
					<Button variant="ghost" size="icon-sm" onclick={toggleMode} aria-label={toggleThemeLabel}>
						{#if mode.current === 'dark'}
							<SunIcon class="size-4" aria-hidden="true" />
						{:else}
							<MoonIcon class="size-4" aria-hidden="true" />
						{/if}
					</Button>
				{/if}
				{@render headerActions?.()}
			</div>
		</header>
		{#if devBanner}
			<div class="border-b border-border">
				{@render devBanner()}
			</div>
		{/if}
		<div id="main-content" class="min-w-0 flex-1 p-4 md:p-6">
			{@render children()}
		</div>
	</Sidebar.Inset>
</Sidebar.Provider>
