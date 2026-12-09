import registryJson from '../../../../registry/registry.json';

export interface RegistryItemFile {
	path: string;
	type: string;
	target: string;
}

export interface RegistryItem {
	name: string;
	type: string;
	title: string;
	description: string;
	dependencies?: string[];
	registryDependencies?: string[];
	files: RegistryItemFile[];
}

export interface RegistryManifest {
	$schema?: string;
	name: string;
	homepage?: string;
	items: RegistryItem[];
}

export const registryManifest = registryJson as unknown as RegistryManifest;
export const registryItems: readonly RegistryItem[] = registryManifest.items;

export type RegistryCategoryId =
	| 'shells'
	| 'layouts'
	| 'data'
	| 'filters'
	| 'inputs'
	| 'overlays'
	| 'feedback'
	| 'library';

export interface RegistryCategory {
	id: RegistryCategoryId;
	label: string;
}

export const registryCategories: readonly RegistryCategory[] = [
	{ id: 'shells', label: 'Application Shells' },
	{ id: 'layouts', label: 'Page Layouts' },
	{ id: 'data', label: 'Data Display' },
	{ id: 'filters', label: 'Filters and Pagination' },
	{ id: 'inputs', label: 'Input Controls' },
	{ id: 'overlays', label: 'Overlays and Commands' },
	{ id: 'feedback', label: 'Workflow and Feedback' },
	{ id: 'library', label: 'Headless Library' }
];

const categoryByItem: Record<string, RegistryCategoryId> = {
	'litespec-shell-sidebar': 'shells',
	'litespec-shell-topbar': 'shells',
	'litespec-shell-auth': 'shells',
	'litespec-page-frame': 'layouts',
	'litespec-underline-tabs': 'layouts',
	'litespec-rich-list-layout': 'layouts',
	'litespec-master-detail-layout': 'layouts',
	'litespec-dashboard-layout': 'layouts',
	'litespec-wizard-page-layout': 'layouts',
	'litespec-detail-page-layout': 'layouts',
	'litespec-settings-page-layout': 'layouts',
	'litespec-data-table': 'data',
	'litespec-chart-card': 'data',
	'litespec-metric-strip': 'data',
	'litespec-breakdown-list': 'data',
	'litespec-queue-list': 'data',
	'litespec-status-badge': 'data',
	'litespec-empty-state': 'data',
	'litespec-filter-bar': 'filters',
	'litespec-table-toolbar': 'filters',
	'litespec-combobox': 'inputs',
	'litespec-date-picker': 'inputs',
	'litespec-date-range-picker': 'inputs',
	'litespec-date-input': 'inputs',
	'litespec-multi-select-combobox': 'inputs',
	'litespec-confirm-dialog': 'overlays',
	'litespec-companion-sheet': 'overlays',
	'litespec-command-palette': 'overlays',
	'litespec-detail-drawer': 'overlays',
	'litespec-attention-chips': 'feedback',
	'litespec-readiness-checklist': 'feedback',
	'litespec-wizard-stepper': 'feedback',
	'litespec-action-banner-strip': 'feedback',
	'litespec-table-helpers': 'library'
};

export function categoryOf(item: RegistryItem): RegistryCategoryId {
	const category = categoryByItem[item.name];
	if (category === undefined) {
		throw new Error(
			`Registry item ${item.name} has no category in catalog.ts. Add it to categoryByItem.`
		);
	}
	return category;
}

export function categoryLabel(id: RegistryCategoryId): string {
	return registryCategories.find((category) => category.id === id)?.label ?? id;
}

export const PREVIEW_SLUGS: readonly string[] = registryItems.map((item) => item.name);

export function isPreviewSlug(slug: string): boolean {
	return PREVIEW_SLUGS.includes(slug);
}

export function itemOfSlug(slug: string): RegistryItem | undefined {
	return registryItems.find((item) => item.name === slug);
}

export function searchItems(query: string, category: RegistryCategoryId | 'all'): RegistryItem[] {
	const needle = query.trim().toLowerCase();
	return registryItems.filter((item) => {
		if (category !== 'all' && categoryOf(item) !== category) return false;
		if (needle === '') return true;
		const haystack = [
			item.name,
			item.title,
			item.description,
			categoryLabel(categoryOf(item)),
			...(item.dependencies ?? []),
			...(item.registryDependencies ?? []),
			propsFor(item.name).map((prop) => prop.name).join(' ')
		]
			.join(' ')
			.toLowerCase();
		return needle.split(/\s+/).every((token) => haystack.includes(token));
	});
}

function siteBaseUrl(): string {
	const homepage = (registryManifest.homepage ?? 'https://litespec.dev').replace(/\/+$/, '');
	const rawBase = import.meta.env.PUBLIC_REGISTRY_BASE ?? '';
	const match = /^\/([^/]+)\/registry\/?$/.exec(rawBase);
	const version = match?.[1] ?? '7.0.0';
	return `${homepage}/${version}`;
}

export function shadcnAddCommand(item: RegistryItem): string {
	return `npx shadcn-svelte@latest add ${siteBaseUrl()}/r/${item.name}.json`;
}

export function litespecAddCommand(item: RegistryItem): string {
	return `litespec ui registry add ${item.name}`;
}

export function formatCountText(locale: string, value: number): string {
	return new Intl.NumberFormat(locale).format(value);
}

export function formatAmountText(locale: string, value: number): string {
	return new Intl.NumberFormat(locale, {
		minimumFractionDigits: 2,
		maximumFractionDigits: 2
	}).format(value);
}

export type PreviewViewport = 'full' | 'tablet' | 'phone';
export type PreviewTheme = 'light' | 'dark';
export type PreviewLocale = 'en' | 'nl';

export interface PreviewPathOptions {
	theme: PreviewTheme;
	stress: boolean;
	locale: PreviewLocale;
	width?: PreviewViewport;
}

export function previewPath(slug: string, options: PreviewPathOptions): string;
export function previewPath(slug: string, theme: PreviewTheme, stress: boolean): string;
export function previewPath(
	slug: string,
	optionsOrTheme: PreviewPathOptions | PreviewTheme,
	stress?: boolean
): string {
	const options: PreviewPathOptions =
		typeof optionsOrTheme === 'string'
			? { theme: optionsOrTheme, stress: stress ?? false, locale: 'en' }
			: optionsOrTheme;
	const params = new URLSearchParams({
		theme: options.theme,
		stress: options.stress ? '1' : '0',
		locale: options.locale
	});
	if (options.width !== undefined && options.width !== 'full') {
		params.set('width', options.width);
	}
	return `/preview/${slug}/?${params.toString()}`;
}

export interface PropSummary {
	name: string;
	type: string;
	required: boolean;
	description: string;
}

function prop(name: string, type: string, required: boolean, description: string): PropSummary {
	return { name, type, required, description };
}

const propSummaries: Record<string, readonly PropSummary[]> = {
	'litespec-shell-sidebar': [
		prop('navigation', 'AppNavigation', true, 'Grouped navigation items with optional icon names, tinted attention badge counts, and collapsible children.'),
		prop('AppNavItem.children', 'AppNavItem[]', false, 'Child items that make the navigation item collapsible.'),
		prop('AppNavItem.defaultOpen', 'boolean', false, 'Whether a collapsible navigation item starts open.'),
		prop('AppNavItem.badgeCount', 'number', false, 'Badge count shown at the trailing edge of the item; counts above 99 show as 99+.'),
		prop('AppNavItem.attention', 'boolean', false, 'Renders the badge with tinted destructive status colors; without a count it shows a status dot.'),
		prop('children', 'Snippet', true, 'Page content rendered inside the main landmark.'),
		prop('brandName', 'string', false, 'Brand text shown in the sidebar header. Defaults to App.'),
		prop('brandHref', 'string', false, 'Link target of the brand text.'),
		prop('breadcrumbs', 'ShellCrumb[]', false, 'Breadcrumb trail; middle crumbs collapse on narrow containers.'),
		prop('sidebarHeader', 'Snippet', false, 'Extra content under the brand in the sidebar.'),
		prop('sidebarFooter', 'Snippet', false, 'Extra content at the foot of the sidebar.'),
		prop('headerActions', 'Snippet', false, 'Actions rendered at the end of the top header.'),
		prop('devBanner', 'Snippet', false, 'Optional banner above the header.'),
		prop('onOpenPalette', '() => void', false, 'Called when the palette button is activated.'),
		prop('showThemeToggle', 'boolean', false, 'Shows the light and dark theme toggle.'),
		prop('skipToContentLabel', 'string', false, 'Label of the skip link.'),
		prop('openPaletteLabel', 'string', false, 'Label of the palette button.'),
		prop('openPaletteHint', 'string', false, 'Hint shown beside the palette label.'),
		prop('iconResolver', '(name: string) => Component | undefined', false, 'Custom resolver for navigation icon names.'),
		prop('variant', "'inset' | 'sidebar'", false, 'Main area inset beside the sidebar, or flush with it.'),
		prop('contentWidth', "'default' | 'wide'", false, 'Wide lets the main content use the full width; default centers it at a maximum width.'),
		prop('paletteVariant', "'outline' | 'ghost'", false, 'Styling of the palette button in the header.'),
		prop('showBrandRow', 'boolean', false, 'Shows the brand row; shown by default when no sidebar header is given.'),
		prop('toggleThemeLabel', 'string', false, 'Accessible label of the theme toggle.'),
		prop('switchToLightLabel', 'string', false, 'Accessible label of the theme toggle when switching to light.'),
		prop('switchToDarkLabel', 'string', false, 'Accessible label of the theme toggle when switching to dark.')
	],
	'litespec-shell-topbar': [
		prop('children', 'Snippet', true, 'Page content rendered inside the main landmark.'),
		prop('brandName', 'string', false, 'Brand text shown at the start of the topbar. Defaults to App.'),
		prop('brandHref', 'string', false, 'Link target of the brand text.'),
		prop('items', 'TopbarNavItem[]', false, 'Horizontal navigation items with an optional active state.'),
		prop('actions', 'Snippet', false, 'Actions rendered at the end of the topbar.'),
		prop('showThemeToggle', 'boolean', false, 'Shows the light and dark theme toggle.'),
		prop('toggleThemeLabel', 'string', false, 'Accessible label of the theme toggle.'),
		prop('skipToContentLabel', 'string', false, 'Label of the skip link.')
	],
	'litespec-shell-auth': [
		prop('title', 'string', true, 'Single heading of the centered card.'),
		prop('children', 'Snippet', true, 'Form fields rendered in the card body.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('footer', 'Snippet', false, 'Footer content such as a sign-up link.')
	],
	'litespec-page-frame': [
		prop('title', 'string', true, 'The single h1 heading of the page.'),
		prop('state', "PageFrameState", false, 'ready, loading, empty, error, signedOut, noBusiness, or forbidden.'),
		prop('children', 'Snippet', false, 'Page body rendered in the ready state.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('width', "'default' | 'narrow' | 'wide'", false, 'Content width of the frame.'),
		prop('backHref', 'string', false, 'Link target of the back link.'),
		prop('backLabel', 'string', false, 'Label of the back link.'),
		prop('actions', 'Snippet', false, 'Header actions beside the title.'),
		prop('badge', 'Snippet', false, 'Badge rendered beside the title.'),
		prop('tabs', 'Snippet', false, 'Tab strip rendered under the header.'),
		prop('emptyTitle', 'string', false, 'Title of the empty state.'),
		prop('emptyDescription', 'string', false, 'Description of the empty state.'),
		prop('emptyAction', 'Snippet', false, 'Action offered in the empty state.'),
		prop('errorTitle', 'string', false, 'Title of the error state.'),
		prop('errorMessage', 'string | null', false, 'Refusal message shown in the error state.'),
		prop('errorTraceId', 'string | null', false, 'Trace identifier shown in the error state.'),
		prop('onRetry', '() => void', false, 'Called by the retry button of the error state.'),
		prop('retryLabel', 'string', false, 'Label of the retry button.'),
		prop('guardTitle', 'string', false, 'Title of the guard states.'),
		prop('guardDescription', 'string', false, 'Description of the guard states.'),
		prop('guardActionHref', 'string', false, 'Link target of the guard action.'),
		prop('guardActionLabel', 'string', false, 'Label of the guard action.')
	],
	'litespec-data-table': [
		prop('rows', 'readonly T[]', true, 'Rows to render.'),
		prop('columns', 'DataTableColumn<T>[]', true, 'Column definitions with accessors, alignment, priority, summaries, and hideable and defaultHidden flags.'),
		prop('DataTableColumn.hideable', 'boolean', false, 'Whether the column can be hidden through a column chooser. Defaults to true.'),
		prop('DataTableColumn.defaultHidden', 'boolean', false, 'Whether the column starts hidden. Defaults to false.'),
		prop('onRowClick', '(row) => void', false, 'Called when a row is clicked.'),
		prop('getRowId', '(row, index) => string', false, 'Stable row identifier used as the each key.'),
		prop('rowHref', '(row) => string | null', false, 'Makes the first cell a row link when it returns a target.'),
		prop('rowActions', '(row) => DataTableRowAction[]', false, 'Renders the trailing row action menu on every row.'),
		prop('selectable', 'boolean', false, 'Shows row selection checkboxes.'),
		prop('selectedIds', 'string[] (bindable)', false, 'Selected row identifiers.'),
		prop('bulkBar', 'Snippet<[string[], () => void]>', false, 'Bar shown while rows are selected.'),
		prop('surface', "'ledger' | 'framed' | 'plain'", false, 'Ledger rows sit between hairlines on the page; framed rows sit in a bordered panel; plain rows sit on the page with no framing.'),
		prop('density', "'compact' | 'default' | 'comfortable'", false, 'Row padding density; comfortable loosens padding and compact tightens it.'),
		prop('sorting', 'DataTableSortState[]', false, 'Controlled sort state; also the initial state when uncontrolled.'),
		prop('onSortChange', '(next) => void', false, 'Makes sorting controlled when provided.'),
		prop('groups', 'DataTableGroup<T>[]', false, 'Grouped display rows with optional subtotal text.'),
		prop('summaryCells', 'DataTableSummaryCell[]', false, 'Footer summary cells computed by the caller.'),
		prop('summaryLabel', 'string', false, 'Label of the summary row.'),
		prop('expandableRow', 'Snippet<[T]>', false, 'Detail content shown under an expanded row.'),
		prop('toolbar', 'Snippet', false, 'Content rendered above the table.'),
		prop('footer', 'Snippet', false, 'Content rendered below the table, outside the scroll container.'),
		prop('loading', 'boolean', false, 'Shows skeleton rows in an aria-busy region.'),
		prop('skeletonRows', 'number', false, 'Number of skeleton rows while loading.'),
		prop('hasMore', 'boolean', false, 'Shows the load more button.'),
		prop('loadingMore', 'boolean', false, 'Pending state of the load more button.'),
		prop('onLoadMore', '() => void', false, 'Called by the load more button.'),
		prop('loadMoreLabel', 'string', false, 'Label of the load more button.'),
		prop('caption', 'string', false, 'Table caption.'),
		prop('emptyTitle', 'string', false, 'Title of the empty state.'),
		prop('emptyDescription', 'string', false, 'Description of the empty state.'),
		prop('emptyAction', 'Snippet', false, 'Action offered in the empty state.'),
		prop('actionsLabel', 'string', false, 'Accessible label of the row action menu.'),
		prop('selectAllLabel', 'string', false, 'Accessible label of the select all checkbox.'),
		prop('selectRowLabel', 'string', false, 'Accessible label of each row checkbox.'),
		prop('hiddenColumns', 'readonly string[]', false, 'Ids of columns hidden through a column chooser.'),
		prop('loadingLabel', 'string', false, 'Accessible label of the loading state.'),
		prop('expandLabel', 'string', false, 'Accessible label of the expand row button.'),
		prop('collapseLabel', 'string', false, 'Accessible label of the collapse row button.'),
		prop('error', 'string | null', false, 'Error message shown with a retry action.'),
		prop('onRetry', '() => void', false, 'Called by the retry button of the error state.'),
		prop('retryLabel', 'string', false, 'Label of the retry button.')
	],
	'litespec-filter-bar': [
		prop('search', 'string (bindable)', false, 'Search text.'),
		prop('searchPlaceholder', 'string', false, 'Placeholder of the search box.'),
		prop('showSearch', 'boolean', false, 'Shows the search box.'),
		prop('tabs', 'FilterTab[]', false, 'View toggle buttons rendered as a pressed-state group.'),
		prop('activeTab', 'string (bindable)', false, 'Value of the active tab.'),
		prop('onTabChange', '(value) => void', false, 'Called when a tab is activated.'),
		prop('filters', 'Snippet', false, 'Inline filter controls beside the search box.'),
		prop('secondaryFilters', 'Snippet', false, 'Extra filters behind the more filters button.'),
		prop('secondaryOpen', 'boolean (bindable)', false, 'Whether the secondary filters are shown; controlled by the caller when bound.'),
		prop('trailing', 'Snippet', false, 'Trailing content such as an export action.'),
		prop('hasActiveFilters', 'boolean', false, 'Shows the reset button.'),
		prop('onReset', '() => void', false, 'Called by the reset button.'),
		prop('resetLabel', 'string', false, 'Label of the reset button.'),
		prop('moreFiltersLabel', 'string', false, 'Label of the secondary filter toggle.'),
		prop('clearSearchLabel', 'string', false, 'Accessible label of the clear search button.'),
		prop('searchAriaLabel', 'string', false, 'Accessible label of the search box.'),
		prop('tabsAriaLabel', 'string', false, 'Accessible label of the tab group.'),
		prop('resultCountText', 'string', false, 'Pre-formatted result count shown at the end of the bar.'),
		prop('busy', 'boolean', false, 'Busy state that disables the search box and its clear button.')
	],
	'litespec-confirm-dialog': [
		prop('open', 'boolean (bindable)', false, 'Visibility of the dialog.'),
		prop('title', 'string', true, 'Dialog heading.'),
		prop('description', 'string', true, 'Explanation of the action being confirmed.'),
		prop('confirmLabel', 'string', true, 'Label of the confirm button.'),
		prop('onConfirm', '() => void | Promise<void>', true, 'Called on confirm; the dialog closes when it resolves.'),
		prop('cancelLabel', 'string', false, 'Label of the cancel button.'),
		prop('variant', "'default' | 'destructive'", false, 'Destructive styling for irreversible actions.'),
		prop('pending', 'boolean', false, 'Pending state with a spinner; blocks dismissal.'),
		prop('error', 'string | null', false, 'Structured refusal message shown inside the dialog.'),
		prop('children', 'Snippet', false, 'Extra content rendered in the dialog body.')
	],
	'litespec-status-badge': [
		prop('label', 'string', true, 'Badge text.'),
		prop('tone', 'StatusTone', false, 'neutral, positive, caution, destructive, or info.'),
		prop('truncateLabel', 'boolean', false, 'Truncates long labels with a title tooltip.'),
		prop('showIcon', 'boolean', false, 'Shows the tone icon.'),
		prop('class', 'string', false, 'Additional classes on the badge.')
	],
	'litespec-combobox': [
		prop('options', 'ComboboxOption[]', true, 'Selectable options, optionally grouped with codes.'),
		prop('value', 'string (bindable)', false, 'Selected option value.'),
		prop('placeholder', 'string', false, 'Placeholder shown when nothing is selected.'),
		prop('searchPlaceholder', 'string', false, 'Placeholder of the search field in the popover.'),
		prop('emptyText', 'string', false, 'Text shown when no option matches.'),
		prop('clearable', 'boolean', false, 'Shows a clear button when a value is selected.'),
		prop('clearLabel', 'string', false, 'Accessible label of the clear button.'),
		prop('loading', 'boolean', false, 'Loading state of the trigger.'),
		prop('loadingLabel', 'string', false, 'Label shown while loading.'),
		prop('disabled', 'boolean', false, 'Disables the combobox.'),
		prop('size', "'default' | 'sm'", false, 'Trigger height: default (36px) for forms or sm (32px) for filter bars.'),
		prop('onValueChange', '(value) => void', false, 'Called when the selection changes.')
	],
	'litespec-date-picker': [
		prop('value', 'string (bindable)', false, 'Selected date as an ISO YYYY-MM-DD string.'),
		prop('locale', 'string', false, 'Locale used to format the selected date.'),
		prop('placeholder', 'string', false, 'Placeholder shown when no date is selected.'),
		prop('minValue', 'string', false, 'Earliest selectable date as an ISO string.'),
		prop('maxValue', 'string', false, 'Latest selectable date as an ISO string.'),
		prop('clearable', 'boolean', false, 'Shows a clear button when a date is selected.'),
		prop('clearLabel', 'string', false, 'Accessible label of the clear button.'),
		prop('disabled', 'boolean', false, 'Disables the picker.'),
		prop('defaultMonthIso', 'string', false, 'Month shown first when no date is selected.'),
		prop('onValueChange', '(iso) => void', false, 'Called when the selected date changes.')
	],
	'litespec-chart-card': [
		prop('title', 'string', true, 'Card heading.'),
		prop('series', 'ChartSeries[]', true, 'Named data series with an optional color variable.'),
		prop('data', 'Record<string, string | number>[]', true, 'Chart rows keyed by the series keys and xKey.'),
		prop('xKey', 'string', true, 'Field of each row used as the category axis.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('xLabel', 'string', false, 'Accessible label of the category axis.'),
		prop('chartType', "'bar' | 'line' (bindable)", false, 'Chart rendering type.'),
		prop('allowChartTypeToggle', 'boolean', false, 'Shows the bar and line toggle in the header.'),
		prop('barLabel', 'string', false, 'Label of the bar chart type option.'),
		prop('lineLabel', 'string', false, 'Label of the line chart type option.'),
		prop('chartTypeGroupLabel', 'string', false, 'Accessible label of the chart type toggle group.'),
		prop('controls', 'Snippet', false, 'Extra controls rendered in the card header.'),
		prop('surface', "'card' | 'plain'", false, 'Bordered card, or plain content with no card chrome.'),
		prop('formatValue', '(value) => string', false, 'Formats axis and tooltip values.'),
		prop('locale', 'string', false, 'Locale used by the built-in number formatting.'),
		prop('loading', 'boolean', false, 'Shows skeleton content while data loads.'),
		prop('loadingLabel', 'string', false, 'Accessible label of the loading state.'),
		prop('error', 'string | null', false, 'Error message shown with a retry action.'),
		prop('errorTitle', 'string', false, 'Title of the error state.'),
		prop('onRetry', '() => void', false, 'Called by the retry button.'),
		prop('retryLabel', 'string', false, 'Label of the retry button.'),
		prop('emptyText', 'string', false, 'Text shown when there is no data.'),
		prop('chartViewLabel', 'string', false, 'Accessible label of the chart view toggle.'),
		prop('tableViewLabel', 'string', false, 'Accessible label of the table view toggle.')
	],
	'litespec-table-helpers': [
		prop('DataTableColumn', 'interface', true, 'Column definition consumed by the data table, with hideable and defaultHidden flags.'),
		prop('DataTableDensity', 'type', true, 'Row density values: compact, default, or comfortable.'),
		prop('DataTableSurface', 'type', true, 'Table surface values: ledger, framed, or plain.'),
		prop('DataTableSortState', 'interface', true, 'One active sort key in priority order.'),
		prop('DataTableGroup', 'interface', true, 'One contiguous group of rows sharing a group key.'),
		prop('DataTableSummaryCell', 'interface', true, 'One rendered summary cell of a table footer.'),
		prop('ChartSeries', 'interface', true, 'One named data series of a chart card.'),
		prop('FilterTab', 'interface', true, 'One tab of a filter bar.'),
		prop('FacetOption', 'interface', true, 'One selectable option of a facet filter.'),
		prop('formatCellText', '(value) => string', false, 'Formats a cell value for display.'),
		prop('numericCellClass', '(numeric, align) => string', false, 'Returns the numeric alignment classes of a cell.'),
		prop('columnPriorityClass', '(priority) => string', false, 'Returns container visibility classes for a priority tier.'),
		prop('compareTableValues', '(a, b) => number', false, 'Compares two cell values for sorting.'),
		prop('sortTableRows', '(rows, columns, sorting) => T[]', false, 'Sorts rows by the active sort keys.'),
		prop('groupTableRows', '(rows, getKey, getLabel, order, subtotal) => groups', false, 'Groups rows with optional subtotals.'),
		prop('computeSummaryCells', '(rows, columns) => cells', false, 'Computes footer summary cells for a row set.'),
		prop('escapeCsvCell', '(raw) => string', false, 'Escapes one CSV cell and neutralizes spreadsheet formulas.'),
		prop('serializeCsv', '(rows, columns) => string', false, 'Serializes rows to CSV text.'),
		prop('downloadCsv', '(filename, content) => void', false, 'Downloads CSV text as a UTF-8 file with a BOM.'),
		prop('createClientTableQuery', '(options) => query', false, 'Rune-backed client query for bounded in-memory datasets.')
	],
	'litespec-table-toolbar': [
		prop('FacetPopover.title', 'string', true, 'Trigger label of the facet popover.'),
		prop('FacetPopover.options', 'FacetOption[]', true, 'Selectable facet options with counts.'),
		prop('FacetPopover.selected', 'string[] (bindable)', false, 'Selected facet values.'),
		prop('FacetPopover.onChange', '(selected) => void', false, 'Called when the selection changes.'),
		prop('RangePopover.title', 'string', true, 'Trigger label of the range popover.'),
		prop('RangePopover.min', 'string (bindable)', false, 'Minimum bound as text.'),
		prop('RangePopover.max', 'string (bindable)', false, 'Maximum bound as text.'),
		prop('RangePopover.presets', 'RangePreset[]', false, 'One-click range presets.'),
		prop('RangePopover.onApply', '(min, max) => void', false, 'Called when the range is applied.'),
		prop('ActiveFilterChips.chips', 'ActiveFilterChip[]', true, 'Active filters with remove callbacks.'),
		prop('ActiveFilterChips.onResetAll', '() => void', false, 'Shows the reset all button when provided.'),
		prop('PaginationBar.pageIndex', 'number', true, 'Zero-based current page.'),
		prop('PaginationBar.pageSize', 'number', true, 'Rows shown per page.'),
		prop('PaginationBar.totalCount', 'number', true, 'Total matching rows.'),
		prop('PaginationBar.onPageChange', '(pageIndex) => void', true, 'Called when the page changes.'),
		prop('PaginationBar.onPageSizeChange', '(pageSize) => void', false, 'Called when the page size changes.'),
		prop('PaginationBar.firstLabel', 'string', false, 'Accessible label of the first page button.'),
		prop('PaginationBar.lastLabel', 'string', false, 'Accessible label of the last page button.'),
		prop('TableViewControls.columns', 'TableViewColumn[]', false, 'Columns offered in the column chooser; each column may set hideable.'),
		prop('TableViewControls.hiddenColumns', 'string[] (bindable)', false, 'Ids of hidden columns.'),
		prop('TableViewControls.onHiddenColumnsChange', '(next) => void', false, 'Called when the hidden columns change.'),
		prop('TableViewControls.density', 'DataTableDensity (bindable)', false, 'Row density: compact, default, or comfortable.'),
		prop('TableViewControls.onDensityChange', '(next) => void', false, 'Called when the density changes.'),
		prop('TableViewControls.showDensity', 'boolean', false, 'Shows the density choice in the view menu.'),
		prop('TableViewControls.groupOptions', 'TableGroupOption[]', false, 'Grouping choices offered in the group menu.'),
		prop('TableViewControls.groupBy', 'string (bindable)', false, 'Id of the active grouping, or an empty string for no grouping.'),
		prop('TableViewControls.onGroupByChange', '(next) => void', false, 'Called when the grouping changes.'),
		prop('TableViewControls.onExport', '() => void', false, 'Shows the export action when provided.'),
		prop('TableViewControls.exportDisabled', 'boolean', false, 'Disables the export action.'),
		prop('TableViewControls.groupByLabel', 'string', false, 'Label of the grouping menu.'),
		prop('TableViewControls.noGroupLabel', 'string', false, 'Label of the no grouping choice.'),
		prop('TableViewControls.viewLabel', 'string', false, 'Label of the view menu trigger.'),
		prop('TableViewControls.columnsHeading', 'string', false, 'Heading of the column chooser section.'),
		prop('TableViewControls.densityHeading', 'string', false, 'Heading of the density section.'),
		prop('TableViewControls.densityLabels', 'Partial<Record<DataTableDensity, string>>', false, 'Localized labels for each density value.'),
		prop('TableViewControls.resetColumnsLabel', 'string', false, 'Label of the show all columns action.'),
		prop('TableViewControls.exportLabel', 'string', false, 'Label of the export action.'),
		prop('TableViewControls.toolbarLabel', 'string', false, 'Accessible label of the toolbar group.')
	],
	'litespec-metric-strip': [
		prop('items', 'MetricStripItem[]', true, 'Labeled metrics with pre-formatted values and optional badges; value may be omitted for a badge-only metric.'),
		prop('MetricStripItem.value', 'string', false, 'Optional metric value; omit it for a badge-only metric.'),
		prop('density', "'kpi' | 'meta'", false, 'Value size of the strip.'),
		prop('columns', "'auto' | 2 | 3 | 4", false, 'Fixed column count at wider sizes; auto derives the count from the item count.'),
		prop('variant', "'strip' | 'cards'", false, 'Strip renders one bordered row; cards renders each item in its own card with the badge and help button in the card header.'),
		prop('explainLabel', '(label) => string', false, 'Accessible label of each help button.')
	],
	'litespec-wizard-stepper': [
		prop('steps', 'WizardStep[]', true, 'Steps with explicit statuses and optional markers.'),
		prop('currentStep', 'number', false, 'Zero-based index of the current step when statuses are derived.'),
		prop('finished', 'boolean', false, 'Explicit finished state; never inferred from the last step.'),
		prop('onStepClick', '(index) => void', false, 'Called for completed, skipped, or failed steps.'),
		prop('ariaLabel', 'string', false, 'Accessible label of the progress list.'),
		prop('stepOfLabel', '(current, total) => string', false, 'Called to read the current position.'),
		prop('goToStepLabel', '(title) => string', false, 'Accessible label of clickable steps.')
	],
	'litespec-readiness-checklist': [
		prop('title', 'string', true, 'Card heading.'),
		prop('progressLabel', 'string', true, 'Text stating how many steps are complete.'),
		prop('completedCount', 'number', true, 'Number of completed steps.'),
		prop('totalCount', 'number', true, 'Total number of steps.'),
		prop('steps', 'ReadinessStep[]', true, 'Checklist steps with done, todo, or blocked states.'),
		prop('onDismiss', '() => void', false, 'Shows the dismiss button when provided.'),
		prop('dismissLabel', 'string', false, 'Accessible label of the dismiss button.'),
		prop('loading', 'boolean', false, 'Loading state of the card.')
	],
	'litespec-attention-chips': [
		prop('items', 'AttentionChipItem[]', true, 'Clickable chips with pre-formatted count text and tones.'),
		prop('action', 'AttentionChipAction', false, 'Optional trailing action link or button.'),
		prop('ariaLabel', 'string', false, 'Accessible label of the chip group.')
	],
	'litespec-breakdown-list': [
		prop('items', 'BreakdownListItem[]', true, 'Entries with pre-formatted amounts, shares, and optional deltas.'),
		prop('title', 'string', false, 'Heading shown above the list.'),
		prop('subtitle', 'string', false, 'Supporting text under the heading.'),
		prop('variant', "'bars' | 'stacked' | 'variance'", false, 'Bars, stacked share, or variance presentation.'),
		prop('headingLevel', '2 | 3 | 4', false, 'Heading level of the title.'),
		prop('emptyText', 'string', false, 'Text shown when there are no items.'),
		prop('loading', 'boolean', false, 'Loading state of the list.')
	],
	'litespec-queue-list': [
		prop('sections', 'QueueListSection[]', true, 'Sections with items, counts, and per-section states.'),
		prop('layout', "'tabbed' | 'sections'", false, 'Tabbed single section or stacked sections.'),
		prop('variant', "'plain' | 'card'", false, 'Plain renders the queue on the page; card renders it in a rounded card with a header, for attention queues.'),
		prop('description', 'string', false, 'Supporting text under the title in the card header.'),
		prop('headerBadge', 'string', false, 'Pre-formatted badge text at the trailing edge of the card header.'),
		prop('activeSectionId', 'string (bindable)', false, 'Active section in the tabbed layout.'),
		prop('onSectionChange', '(id) => void', false, 'Called when the active section changes.'),
		prop('title', 'string', false, 'Heading shown above the queue, or in the card header.'),
		prop('headingLevel', '2 | 3 | 4', false, 'Heading level of the title.'),
		prop('actionsLabel', 'string', false, 'Accessible label of each row action menu.'),
		prop('sectionsLabel', 'string', false, 'Accessible label of the tabbed sections region.'),
		prop('emptyText', 'string', false, 'Text shown when a section has no items.'),
		prop('QueueListItem.icon', 'Snippet', false, 'Leading icon snippet shown in a muted tile beside the item text.'),
		prop('QueueListItem.actionVariant', "'ghost' | 'outline'", false, 'Style of the single row action button; the card variant defaults to outline.'),
		prop('QueueListItem.actionShowArrow', 'boolean', false, 'Shows a trailing arrow on the single row action button; defaults to true for outline actions.')
	],
	'litespec-companion-sheet': [
		prop('title', 'string', true, 'Panel heading.'),
		prop('messages', 'CompanionMessage[]', true, 'Conversation messages with statuses, details, and sources.'),
		prop('open', 'boolean (bindable)', false, 'Visibility of the sheet.'),
		prop('subtitle', 'string', false, 'Supporting text under the title.'),
		prop('scopeId', 'string', false, 'Conversation boundary; a change aborts and clears the draft.'),
		prop('shortcutHint', 'string', false, 'Keyboard shortcut hint such as Mod+J.'),
		prop('starterPrompts', 'CompanionStarterPrompt[]', false, 'Suggested questions shown before the first exchange.'),
		prop('pending', 'boolean', false, 'Pending state while an answer is expected.'),
		prop('allowFreeText', 'boolean', false, 'Shows the free-text composer.'),
		prop('onAsk', '(question, options) => void | Promise<void>', false, 'Called to ask a question with an abort signal.'),
		prop('onSelectPrompt', '(prompt) => void', false, 'Called when a starter prompt is chosen.'),
		prop('onStop', '() => void', false, 'Called to stop the pending answer.'),
		prop('onReset', '() => void', false, 'Called to reset the conversation.'),
		prop('labels', 'Partial<CompanionSheetLabels>', false, 'Localized chrome text overrides.')
	],
	'litespec-date-range-picker': [
		prop('value', 'DateRangeValue (bindable)', false, 'Selected range as ISO start and end dates.'),
		prop('presets', 'DateRangePreset[]', false, 'Quick range buttons with fixed ISO bounds.'),
		prop('placeholder', 'string', false, 'Placeholder shown when no range is selected.'),
		prop('locale', 'string', false, 'Locale used to format the selected dates.'),
		prop('minValue', 'string', false, 'Earliest selectable date as an ISO string.'),
		prop('maxValue', 'string', false, 'Latest selectable date as an ISO string.'),
		prop('clearable', 'boolean', false, 'Shows a clear button when a range is selected.'),
		prop('disabled', 'boolean', false, 'Disables the picker.'),
		prop('onValueChange', '(range) => void', false, 'Called when the applied range changes.')
	],
	'litespec-date-input': [
		prop('value', 'string (bindable)', false, 'Selected date as an ISO YYYY-MM-DD string.'),
		prop('locale', 'string', false, 'Locale that decides the typed field order.'),
		prop('minValue', 'string', false, 'Earliest accepted date as an ISO string.'),
		prop('maxValue', 'string', false, 'Latest accepted date as an ISO string.'),
		prop('placeholder', 'string', false, 'Placeholder shown when no date is entered.'),
		prop('showCalendarTrigger', 'boolean', false, 'Shows the calendar button beside the text field.'),
		prop('clearable', 'boolean', false, 'Shows a clear button when a date is entered.'),
		prop('disabled', 'boolean', false, 'Disables the input.'),
		prop('onValueChange', '(iso) => void', false, 'Called when the entered date is valid and changes.'),
		prop('onInvalidChange', '(invalid) => void', false, 'Called when the entered text becomes valid or invalid.')
	],
	'litespec-multi-select-combobox': [
		prop('options', 'MultiSelectOption[]', true, 'Selectable options, optionally grouped.'),
		prop('values', 'string[] (bindable)', false, 'Selected option values.'),
		prop('placeholder', 'string', false, 'Placeholder shown when nothing is selected.'),
		prop('searchPlaceholder', 'string', false, 'Placeholder of the search field in the popover.'),
		prop('emptyText', 'string', false, 'Text shown when no option matches.'),
		prop('maxSelected', 'number', false, 'Maximum number of selections allowed.'),
		prop('chipDisplay', "'chips' | 'count'", false, 'Chips in the trigger, or a selected count.'),
		prop('clearAllLabel', 'string', false, 'Label of the clear all button in the popover.'),
		prop('loading', 'boolean', false, 'Loading state of the trigger.'),
		prop('disabled', 'boolean', false, 'Disables the combobox.'),
		prop('onValuesChange', '(values) => void', false, 'Called when the selection changes.')
	],
	'litespec-command-palette': [
		prop('open', 'boolean (bindable)', false, 'Visibility of the palette dialog.'),
		prop('items', 'CommandPaletteItem[]', true, 'Commands grouped by their group label.'),
		prop('recentIds', 'string[]', false, 'Item ids shown in the recent group first.'),
		prop('recentGroupLabel', 'string', false, 'Heading of the recent group.'),
		prop('defaultGroupLabel', 'string', false, 'Heading for items without a group.'),
		prop('title', 'string', false, 'Accessible dialog title.'),
		prop('description', 'string', false, 'Accessible dialog description.'),
		prop('searchPlaceholder', 'string', false, 'Placeholder of the search field.'),
		prop('emptyText', 'string', false, 'Text shown when no command matches.'),
		prop('onSelect', '(item) => void', false, 'Called when a command is chosen; the dialog closes.')
	],
	'litespec-action-banner-strip': [
		prop('variant', "'cta-bar' | 'inline-alert'", false, 'Full-width call to action bar, or a compact inline alert.'),
		prop('tone', 'StatusTone', false, 'Tone of the icon and the default pill styling.'),
		prop('title', 'string', true, 'Banner heading.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('pills', 'ActionBannerPill[]', false, 'Counted pills that link or fire onSelect.'),
		prop('actions', 'Snippet', false, 'Trailing actions such as a dismiss button.'),
		prop('compact', 'boolean', false, 'Reduces banner and pill padding for a denser layout.')
	],
	'litespec-empty-state': [
		prop('title', 'string', true, 'Empty state heading.'),
		prop('description', 'string', false, 'Supporting text under the heading.'),
		prop('density', "'compact' | 'default' | 'page'", false, 'Vertical padding of the empty state.'),
		prop('bordered', 'boolean', false, 'Dashed border around the empty state.'),
		prop('icon', 'Snippet', false, 'Custom icon; an inbox icon is the default.'),
		prop('actions', 'Snippet', false, 'Action buttons offered in the empty state.')
	],
	'litespec-underline-tabs': [
		prop('items', 'UnderlineTabItem[]', true, 'Tabs with optional counts, links, and disabled state.'),
		prop('value', 'string (bindable)', false, 'Id of the selected tab.'),
		prop('ariaLabel', 'string', false, 'Accessible label of the tab list.'),
		prop('onValueChange', '(id) => void', false, 'Called when the selected tab changes.')
	],
	'litespec-detail-drawer': [
		prop('open', 'boolean (bindable)', false, 'Visibility of the drawer.'),
		prop('title', 'string', true, 'Drawer heading.'),
		prop('description', 'string', false, 'Supporting text under the heading.'),
		prop('status', 'DetailDrawerStatus', false, 'Status badge shown beside the heading.'),
		prop('size', "'sm' | 'md' | 'lg'", false, 'Drawer width on wider containers.'),
		prop('headerActions', 'Snippet', false, 'Actions rendered beside the close button.'),
		prop('footer', 'Snippet', false, 'Footer actions pinned below the scrolling body.'),
		prop('children', 'Snippet', false, 'Scrolling detail content.'),
		prop('onOpenChange', '(open) => void', false, 'Called when the drawer opens or closes.')
	],
	'litespec-rich-list-layout': [
		prop('title', 'string', true, 'Page heading from the page frame.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('state', 'PageFrameState', false, 'Frame state such as ready, loading, empty, or error.'),
		prop('metricsItems', 'MetricStripItem[]', false, 'Metrics row shown above the list.'),
		prop('metricsDensity', "'kpi' | 'meta'", false, 'Value size of the metrics row.'),
		prop('tabs', 'Snippet', false, 'Tab strip rendered between the metrics and the toolbar.'),
		prop('toolbar', 'Snippet', false, 'Search and filter controls above the list.'),
		prop('children', 'Snippet', false, 'The list itself.'),
		prop('footer', 'Snippet', false, 'Content below the list and above pagination.'),
		prop('pagination', 'RichListPaginationProps', false, 'Pagination bar data and callbacks.'),
		prop('detailDrawer', 'Snippet', false, 'Drawer rendered outside the page frame.'),
		prop('actions', 'Snippet', false, 'Header actions beside the title.')
	],
	'litespec-master-detail-layout': [
		prop('title', 'string', true, 'Page heading from the page frame.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('state', 'PageFrameState', false, 'Frame state such as ready, loading, empty, or error.'),
		prop('summary', 'Snippet', false, 'Summary content above the two panes.'),
		prop('listLabel', 'string', true, 'Accessible label of the list section.'),
		prop('detailLabel', 'string', true, 'Accessible label of the detail section.'),
		prop('narrowView', "'list' | 'detail' (bindable)", false, 'Pane shown on narrow containers.'),
		prop('hasDetail', 'boolean', false, 'Shows the detail pane; false keeps only the list.'),
		prop('ratio', "'split-5-7' | 'split-4-8'", false, 'List and detail column split on wide containers; split-4-8 gives the detail pane more width.'),
		prop('stickyDetail', 'boolean', false, 'Pins the detail pane while the list scrolls on wide containers. Defaults to true.'),
		prop('emptyDetailText', 'string', false, 'Text shown before an item is selected.'),
		prop('list', 'Snippet', false, 'The master list content.'),
		prop('detail', 'Snippet', false, 'The detail content for the selected item.'),
		prop('detailFooter', 'Snippet', false, 'Actions pinned below the detail pane.'),
		prop('onBackToList', '() => void', false, 'Called by the back to list button on narrow containers.')
	],
	'litespec-dashboard-layout': [
		prop('title', 'string', true, 'Page heading from the page frame.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('state', 'PageFrameState', false, 'Frame state such as ready, loading, empty, or error.'),
		prop('controls', 'Snippet', false, 'Controls row above the metrics.'),
		prop('metricsItems', 'MetricStripItem[]', false, 'Metrics row data.'),
		prop('metricsDensity', "'kpi' | 'meta'", false, 'Value size of the metrics row.'),
		prop('banner', 'Snippet', false, 'Banner shown between metrics and attention.'),
		prop('attentionItems', 'AttentionChipItem[]', false, 'Attention chips row data.'),
		prop('attentionAction', 'AttentionChipAction', false, 'Trailing action of the attention row.'),
		prop('primary', 'Snippet', false, 'Main column; paired with secondary on wide containers.'),
		prop('secondary', 'Snippet', false, 'Side column beside primary on wide containers.'),
		prop('queues', 'Snippet', false, 'Full-width queue content below the columns.'),
		prop('splitRatio', "'weighted' | 'equal'", false, 'Weighted gives the primary column more width; equal splits the columns evenly.'),
		prop('children', 'Snippet', false, 'Extra content below the queues.')
	],
	'litespec-wizard-page-layout': [
		prop('title', 'string', false, 'Page heading; empty with hideHeader.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('variant', "'card' | 'spotlight' | 'split-aside'", false, 'Step body presentation.'),
		prop('hideHeader', 'boolean', false, 'Hides the page frame header.'),
		prop('steps', 'WizardStep[]', true, 'Wizard steps shown in the stepper.'),
		prop('currentStep', 'number', false, 'Zero-based current step index.'),
		prop('finished', 'boolean', false, 'Explicit finished state of the wizard.'),
		prop('onStepClick', '(index) => void', false, 'Called for completed, skipped, or failed steps.'),
		prop('readiness', 'object', false, 'Readiness checklist data shown beside the steps.'),
		prop('alert', 'Snippet', false, 'Alert shown above the step body.'),
		prop('aside', 'Snippet', false, 'Summary aside in the split-aside variant.'),
		prop('footerActions', 'Snippet', false, 'Custom footer; replaces back, next, and submit.'),
		prop('onBack', '() => void', false, 'Called by the back button.'),
		prop('onNext', '() => void', false, 'Called by the next button.'),
		prop('onSubmit', '() => void', false, 'Called by the submit button on the last step.'),
		prop('submitting', 'boolean', false, 'Pending state of the footer buttons.'),
		prop('children', 'Snippet', false, 'Fields of the current step.')
	],
	'litespec-detail-page-layout': [
		prop('title', 'string', true, 'Page heading from the page frame.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('state', 'PageFrameState', false, 'Frame state such as ready, loading, empty, or error.'),
		prop('status', '{ label, tone }', false, 'Status badge shown beside the title.'),
		prop('asideLabel', 'string', false, 'Accessible label of the aside.'),
		prop('asideWidth', "'default' | 'wide'", false, 'Width of the aside column on wide containers.'),
		prop('stickyAside', 'boolean', false, 'Pins the aside while the main content scrolls on wide containers.'),
		prop('aside', 'Snippet', false, 'Side details column beside the main content.'),
		prop('children', 'Snippet', false, 'Main detail content.'),
		prop('footer', 'Snippet', false, 'Sticky footer actions below the content.'),
		prop('actions', 'Snippet', false, 'Header actions beside the title.')
	],
	'litespec-settings-page-layout': [
		prop('title', 'string', true, 'Page heading from the page frame.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('state', 'PageFrameState', false, 'Frame state such as ready, loading, empty, or error.'),
		prop('navItems', 'SettingsNavItem[]', true, 'Settings sections shown in the navigation.'),
		prop('activeId', 'string (bindable)', false, 'Id of the active settings section.'),
		prop('onSelect', '(id) => void', false, 'Called when a section is selected.'),
		prop('navLabel', 'string', false, 'Accessible label of the section navigation.'),
		prop('mobileNav', "'pills' | 'select'", false, 'Section navigation on narrow containers: pills, or a select dropdown.'),
		prop('dirty', 'boolean', false, 'Shows the unsaved changes bar.'),
		prop('saving', 'boolean', false, 'Pending state of the save button.'),
		prop('onSave', '() => void', false, 'Called by the save button of the unsaved bar.'),
		prop('onDiscard', '() => void', false, 'Called by the discard button of the unsaved bar.'),
		prop('unsavedLabel', 'string', false, 'Text of the unsaved changes bar.'),
		prop('saveLabel', 'string', false, 'Label of the save button of the unsaved bar.'),
		prop('discardLabel', 'string', false, 'Label of the discard button of the unsaved bar.'),
		prop('children', 'Snippet', false, 'Fields of the active section.')
	]
};

export function propsFor(slug: string): readonly PropSummary[] {
	return propSummaries[slug] ?? [];
}
