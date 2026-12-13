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
	'litespec-auth-page': 'shells',
	'litespec-page-frame': 'layouts',
	'litespec-stack': 'layouts',
	'litespec-cluster': 'layouts',
	'litespec-grid': 'layouts',
	'litespec-split': 'layouts',
	'litespec-section': 'layouts',
	'litespec-underline-tabs': 'layouts',
	'litespec-list-page': 'layouts',
	'litespec-report-page': 'layouts',
	'litespec-form-page': 'layouts',
	'litespec-outcome-page': 'layouts',
	'litespec-landing-page': 'layouts',
	'litespec-form-fields': 'inputs',
	'litespec-unsaved-changes-guard': 'feedback',
	'litespec-error-summary': 'feedback',
	'litespec-home-page': 'layouts',
	'litespec-wizard-page': 'layouts',
	'litespec-fact-list': 'data',
	'litespec-detail-page': 'layouts',
	'litespec-workbench-page': 'layouts',
	'litespec-settings-page': 'layouts',
	'litespec-data-table': 'data',
	'litespec-chart-card': 'data',
	'litespec-metric-strip': 'data',
	'litespec-breakdown-list': 'data',
	'litespec-queue-list': 'data',
	'litespec-status-badge': 'data',
	'litespec-empty-state': 'data',
	'litespec-table-toolbar': 'filters',
	'litespec-combobox': 'inputs',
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
	'litespec-table-helpers': 'library',
	'litespec-shell-helpers': 'library',
	'litespec-overlay-helpers': 'library',
	'litespec-combobox-helpers': 'library',
	'litespec-chart-helpers': 'library',
	'litespec-table-toolbar-helpers': 'library',
	'litespec-workflow-helpers': 'library',
	'litespec-fact-list-helpers': 'library',
	'litespec-date-input-helpers': 'library',
	'litespec-layout-list-detail-helpers': 'library',
	'litespec-layout-flow-helpers': 'library',
	'litespec-layout-helpers': 'library',
	'litespec-value-format': 'library',
	'litespec-template-helpers': 'library',
	'litespec-home-page-helpers': 'library'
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

const classProp = prop('class', 'string', false, 'Extra classes merged into the root element through cn().');

const pageFrameStateProps: readonly PropSummary[] = [
	prop('state', 'PageFrameState', false, 'ready, loading, empty, error, signedOut, noBusiness, or forbidden. Defaults to ready.'),
	prop('backHref', 'string', false, 'Link target of the back link.'),
	prop('backLabel', 'string', false, 'Label of the back link. Defaults to Back.'),
	prop('emptyTitle', 'string', false, 'Title of the empty state. Defaults to Nothing here yet.'),
	prop('emptyDescription', 'string', false, 'Description of the empty state.'),
	prop('emptyAction', 'Snippet', false, 'Action offered in the empty state.'),
	prop('errorTitle', 'string', false, 'Title of the error state. Defaults to Something went wrong.'),
	prop('errorMessage', 'string | null', false, 'Refusal message shown in the error state.'),
	prop('errorTraceId', 'string | null', false, 'Trace identifier shown in the error state.'),
	prop('onRetry', '() => void', false, 'Called by the retry button of the error state.'),
	prop('retryLabel', 'string', false, 'Label of the retry button. Defaults to Try again.'),
	prop('guardTitle', 'string', false, 'Title of the guard states. Defaults to Not available.'),
	prop('guardDescription', 'string', false, 'Description of the guard states. Defaults to This page is not available right now.'),
	prop('guardActionHref', 'string', false, 'Link target of the guard action.'),
	prop('guardActionLabel', 'string', false, 'Label of the guard action. Defaults to Back to home.')
];

const layoutHeadingProps: readonly PropSummary[] = [
	prop('title', 'string', true, 'Page heading from the page frame.'),
	prop('description', 'string', false, 'Supporting text under the title.')
];

const propSummaries: Record<string, readonly PropSummary[]> = {
	'litespec-shell-sidebar': [
		prop('navigation', 'AppNavigation', true, 'Navigation groups and footer items. Each group holds a label and items; footerItems render at the foot of the sidebar.'),
		prop('AppNavItem.label', 'string', true, 'Text of the navigation item.'),
		prop('AppNavItem.href', 'string', false, 'Link target of the navigation item.'),
		prop('AppNavItem.icon', 'string', false, 'Icon name resolved through iconResolver.'),
		prop('AppNavItem.active', 'boolean', false, 'Marks the item current when currentPath is absent.'),
		prop('AppNavItem.children', 'AppNavItem[]', false, 'Child items that make the navigation item collapsible.'),
		prop('AppNavItem.defaultOpen', 'boolean', false, 'Whether a collapsible navigation item starts open.'),
		prop('AppNavItem.badgeCount', 'number', false, 'Badge count shown at the trailing edge of the item; counts above 99 show as 99+.'),
		prop('AppNavItem.attention', 'boolean', false, 'Renders the badge with tinted destructive status colors; without a count it shows a status dot.'),
		prop('children', 'Snippet', true, 'Page content rendered inside the main landmark.'),
		prop('brandName', 'string', false, 'Brand text shown in the sidebar header. Defaults to App.'),
		prop('brandHref', 'string', false, 'Link target of the brand text. Defaults to /.'),
		prop('breadcrumbs', 'ShellCrumb[]', false, 'Breadcrumb trail of label and optional href; middle crumbs collapse on narrow containers.'),
		prop('currentPath', 'string', false, 'When given, the item whose href matches the path is current; when absent, the first item with active set is current.'),
		prop('sidebarHeader', 'Snippet', false, 'Extra content under the brand in the sidebar.'),
		prop('sidebarFooter', 'Snippet', false, 'Extra content at the foot of the sidebar.'),
		prop('headerActions', 'Snippet', false, 'Actions rendered at the end of the top header.'),
		prop('devBanner', 'Snippet', false, 'Optional banner above the header.'),
		prop('onOpenPalette', '() => void', false, 'Called when the palette button is activated.'),
		prop('showThemeToggle', 'boolean', false, 'Shows the light and dark theme toggle. Defaults to true.'),
		prop('skipToContentLabel', 'string', false, 'Label of the skip link. Defaults to Skip to main content.'),
		prop('openPaletteLabel', 'string', false, 'Label of the palette button. Defaults to Search.'),
		prop('openPaletteHint', 'string', false, 'Hint shown beside the palette label. Defaults to Ctrl K.'),
		prop('iconResolver', '(name: string) => Component | undefined', false, 'Custom resolver for navigation icon names.'),
		prop('variant', "'inset' | 'sidebar'", false, 'Main area inset beside the sidebar, or flush with it. Defaults to inset.'),
		prop('paletteVariant', "'outline' | 'ghost'", false, 'Styling of the palette button in the header. Defaults to outline.'),
		prop('showBrandRow', 'boolean', false, 'Shows the brand row. When not set, the brand row shows unless a sidebarHeader is given.'),
		prop('toggleThemeLabel', 'string', false, 'Accessible label of the theme toggle.'),
		prop('switchToLightLabel', 'string', false, 'Accessible label of the theme toggle when switching to light.'),
		prop('switchToDarkLabel', 'string', false, 'Accessible label of the theme toggle when switching to dark.'),
		classProp
	],
	'litespec-shell-topbar': [
		prop('children', 'Snippet', true, 'Page content rendered inside the main landmark.'),
		prop('brandName', 'string', false, 'Brand text shown at the start of the topbar. Defaults to App.'),
		prop('brandHref', 'string', false, 'Link target of the brand text. Defaults to /.'),
		prop('items', 'TopbarNavItem[]', false, 'Horizontal navigation items of href, label and an optional active flag.'),
		prop('navLabel', 'string', false, 'Accessible label of the navigation. Defaults to Primary.'),
		prop('actions', 'Snippet', false, 'Actions rendered at the end of the topbar.'),
		prop('showThemeToggle', 'boolean', false, 'Shows the light and dark theme toggle. Defaults to true.'),
		prop('toggleThemeLabel', 'string', false, 'Accessible label of the theme toggle. Defaults to Toggle theme.'),
		prop('skipToContentLabel', 'string', false, 'Label of the skip link. Defaults to Skip to main content.'),
		classProp
	],
	'litespec-auth-page': [
		prop('fields', 'AuthField[]', true, 'The sign-in fields in record order. A field may carry an autocomplete value and a secret marker, which draws it as a password with the reveal toggle.'),
		prop('labels', 'AuthPageLabels', true, 'Title, description, the label, hint and placeholder of each field, the reveal toggle names, the submit text, the required and invalid sentences, the error summary title and the copy of each state.'),
		prop('entryFormats', 'FormEntryFormats', true, 'The money pattern of the entry point, which the fields the page hands to FormFields use.'),
		prop('values', 'FormValues (bindable)', false, 'The draft by field name. Defaults to an empty draft.'),
		prop('errors', 'Record<string, string>', false, 'Messages from the route by field name, such as a check the server ran. Defaults to none.'),
		prop('refusal', '{ field?, text }', false, 'The sentence for a wrong sign-in. It sits in the error summary and names no field.'),
		prop('state', 'TemplateState', false, 'ready, submitting, refused, error or forbidden. Defaults to ready. A forced state from the address takes its place.'),
		prop('command', 'string', true, 'The id the submit carries as data-command. A sign-in names no use case, so the route passes the id of its screen.'),
		prop('onSubmit', '(values) => void | Promise<void>', true, 'Called with the draft once the required fields pass. The form is held until it returns.'),
		prop('recoveryHref', 'string', false, 'Link target of the recovery link. Drawn only when given.'),
		prop('recoveryLabel', 'string', false, 'Label of the recovery link. Defaults to Forgot your password?.'),
		prop('footer', 'Snippet', false, 'Content under the recovery link, such as a link to the other auth screen.'),
		classProp
	],
	'litespec-outcome-page': [
		prop('tone', "'success' | 'info' | 'warning' | 'danger'", true, 'The tone of a ready result. A not-found result draws a warning and a failed load draws a danger.'),
		prop('labels', 'OutcomePageLabels', true, 'The h1 and description of a ready result, the text of each tone, the accessible name of the facts and the copy of each state that is not ready.'),
		prop('facts', 'OutcomeFact[]', false, 'Reference facts of the result, such as an identifier, drawn in a definition list. Each value is already formatted text.'),
		prop('commands', 'TemplateCommand[]', false, 'The next commands: one primary and at most two secondary. The primary is marked primary.'),
		prop('state', 'TemplateState', false, 'ready, loading, not-found or error. Defaults to ready. A forced state from the address takes its place.'),
		classProp
	],
	'litespec-landing-page': [
		prop('labels', 'LandingPageLabels', true, 'The product name as the one h1, the sentence that says what the product is for, and the copy of the error state.'),
		prop('commands', 'TemplateCommand[]', false, 'The next job, marked primary, and at most one secondary control.'),
		prop('state', "'ready' | 'error'", false, 'ready or error. Defaults to ready.'),
		classProp
	],
	'litespec-page-frame': [
		prop('title', 'string', true, 'The single h1 heading of the page.'),
		prop('children', 'Snippet', false, 'Page body rendered in the ready state.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('hideHeader', 'boolean', false, 'Hides the header with the title and actions. Defaults to false.'),
		prop('actions', 'Snippet', false, 'Header actions beside the title.'),
		prop('badge', 'Snippet', false, 'Badge rendered beside the title.'),
		prop('tabs', 'Snippet', false, 'Tab strip rendered under the header.'),
		...pageFrameStateProps,
		classProp
	],
	'litespec-data-table': [
		prop('rows', 'readonly T[]', true, 'Rows to render.'),
		prop('columns', 'DataTableColumn<T>[]', true, 'Column definitions. Each column sets its kind, and the kind decides alignment, summing and truncation.'),
		prop('DataTableColumn.kind', 'DataTableColumnKind', true, 'Kind of the column: money, quantity, date, date-time, status, id, or text. Money and quantity columns sum exact decimal text.'),
		prop('DataTableColumn.hideable', 'boolean', false, 'Whether the column can be hidden through a column chooser. Defaults to true.'),
		prop('DataTableColumn.defaultHidden', 'boolean', false, 'Whether the column starts hidden. Defaults to false.'),
		prop('DataTableColumn.priority', "'primary' | 'secondary' | 'optional'", false, 'How early the column hides as the container narrows.'),
		prop('DataTableColumn.summaryValue', '(row) => DecimalText', false, 'Exact decimal text summed in the footer for a money or quantity column.'),
		prop('DataTableColumn.summaryFormat', '(total: DecimalText) => string', false, 'Formats the summed total for display.'),
		prop('DataTableColumn.truncate', 'boolean', false, 'Truncates long cell text with a title tooltip.'),
		prop('DataTableColumn.wrap', 'boolean', false, 'Wraps long cell text instead of truncating it.'),
		prop('onRowClick', '(row) => void', false, 'Called when a row is clicked.'),
		prop('getRowId', '(row, index) => string', false, 'Stable row identifier used as the each key.'),
		prop('rowHref', '(row) => string | null', false, 'Makes the first cell a row link when it returns a target.'),
		prop('rowActions', '(row) => DataTableRowAction[]', false, 'Renders the trailing row action menu on every row.'),
		prop('selectable', 'boolean', false, 'Shows row selection checkboxes. Defaults to false.'),
		prop('selectedIds', 'string[] (bindable)', false, 'Selected row identifiers. Defaults to none selected.'),
		prop('bulkBar', 'Snippet<[string[], () => void]>', false, 'Bar shown while rows are selected; receives the selected ids and a clear function.'),
		prop('surface', "'ledger' | 'framed' | 'plain'", false, 'Ledger rows sit between hairlines on the page; framed rows sit in a bordered panel; plain rows sit on the page with no framing. Defaults to ledger.'),
		prop('density', "'compact' | 'default' | 'comfortable'", false, 'Row padding density; comfortable loosens padding and compact tightens it. Defaults to default.'),
		prop('sorting', 'DataTableSortState[]', false, 'Controlled sort state; also the initial state when uncontrolled.'),
		prop('onSortChange', '(next) => void', false, 'Makes sorting controlled when provided.'),
		prop('groups', 'DataTableGroup<T>[]', false, 'Grouped display rows with optional subtotal text.'),
		prop('summaryCells', 'DataTableSummaryCell[]', false, 'Footer summary cells computed by the caller.'),
		prop('summaryLabel', 'string', false, 'Label of the summary row. Defaults to Total.'),
		prop('expandableRow', 'Snippet<[T]>', false, 'Detail content shown under an expanded row.'),
		prop('toolbar', 'Snippet', false, 'Content rendered above the table.'),
		prop('footer', 'Snippet', false, 'Content rendered below the table, outside the scroll container.'),
		prop('loading', 'boolean', false, 'Shows skeleton rows in an aria-busy region. Defaults to false.'),
		prop('skeletonRows', 'number', false, 'Number of skeleton rows while loading. Defaults to 5.'),
		prop('hasMore', 'boolean', false, 'Shows the load more button. Defaults to false.'),
		prop('loadingMore', 'boolean', false, 'Pending state of the load more button. Defaults to false.'),
		prop('onLoadMore', '() => void', false, 'Called by the load more button.'),
		prop('loadMoreLabel', 'string', false, 'Label of the load more button. Defaults to Load more.'),
		prop('caption', 'string', false, 'Table caption.'),
		prop('emptyTitle', 'string', false, 'Title of the empty state. Defaults to Nothing here yet.'),
		prop('emptyDescription', 'string', false, 'Description of the empty state.'),
		prop('emptyAction', 'Snippet', false, 'Action offered in the empty state.'),
		prop('actionsLabel', 'string', false, 'Accessible label of the row action menu. Defaults to Row actions.'),
		prop('selectAllLabel', 'string', false, 'Accessible label of the select all checkbox. Defaults to Select all rows.'),
		prop('selectRowLabel', 'string', false, 'Accessible label of each row checkbox. Defaults to Select row.'),
		prop('hiddenColumns', 'readonly string[]', false, 'Ids of columns hidden through a column chooser.'),
		prop('loadingLabel', 'string', false, 'Accessible label of the loading state. Defaults to Loading.'),
		prop('expandLabel', 'string', false, 'Accessible label of the expand row button. Defaults to Expand row.'),
		prop('collapseLabel', 'string', false, 'Accessible label of the collapse row button. Defaults to Collapse row.'),
		prop('error', 'string | null', false, 'Error message shown with a retry action. Defaults to null.'),
		prop('onRetry', '() => void', false, 'Called by the retry button of the error state.'),
		prop('retryLabel', 'string', false, 'Label of the retry button. Defaults to Retry.'),
		classProp
	],
	'litespec-confirm-dialog': [
		prop('open', 'boolean (bindable)', false, 'Visibility of the dialog. Defaults to false.'),
		prop('title', 'string', true, 'Dialog heading.'),
		prop('description', 'string', true, 'Explanation of the action being confirmed.'),
		prop('confirmLabel', 'string', true, 'Label of the confirm button.'),
		prop('onConfirm', '() => void | Promise<void>', true, 'Called on confirm; the dialog closes when it resolves.'),
		prop('cancelLabel', 'string', false, 'Label of the cancel button. Defaults to Cancel.'),
		prop('confirmName', 'string', false, 'When set, the confirm button stays disabled until the user types this name.'),
		prop('nameLabel', 'string', false, 'Label of the typed name field. Defaults to Type the name to confirm.'),
		prop('variant', "'default' | 'destructive'", false, 'Destructive styling for irreversible actions. A destructive confirm ignores outside clicks: only Cancel or Escape dismiss it. Defaults to default.'),
		prop('pending', 'boolean', false, 'Pending state with a spinner; blocks dismissal. Defaults to false.'),
		prop('error', 'string | null', false, 'Structured refusal message shown inside the dialog. Defaults to null.'),
		prop('errorLabel', 'string', false, 'Message shown when the confirm fails without a message. Defaults to Something went wrong. Please try again.'),
		prop('children', 'Snippet', false, 'Extra content rendered in the dialog body.'),
		classProp
	],
	'litespec-status-badge': [
		prop('label', 'string', true, 'Badge text.'),
		prop('tone', 'StatusTone', false, 'neutral, positive, caution, destructive, or info. Defaults to neutral.'),
		prop('labelMode', 'StatusLabelMode', false, 'truncate or wrap. Defaults to truncate.'),
		prop('showIcon', 'boolean', false, 'Shows the tone icon. Defaults to true.'),
		classProp
	],
	'litespec-combobox': [
		prop('options', 'ComboboxOption[]', true, 'Selectable options, optionally grouped with codes.'),
		prop('label', 'string', true, 'Label of the field. Hidden with hideLabel, but always present for screen readers.'),
		prop('value', 'string (bindable)', false, 'Selected option value. Defaults to empty.'),
		prop('hideLabel', 'boolean', false, 'Visually hides the label while keeping it for screen readers. Defaults to false.'),
		prop('description', 'string', false, 'Help text under the label.'),
		prop('error', 'string | null', false, 'Error message shown under the field. Sets the field invalid.'),
		prop('ariaInvalid', 'boolean', false, 'Marks the field invalid without an error message. Defaults to false.'),
		prop('id', 'string', false, 'Id of the trigger button.'),
		prop('placeholder', 'string', false, 'Placeholder shown when nothing is selected. Defaults to Select an option.'),
		prop('searchPlaceholder', 'string', false, 'Placeholder of the search field in the popup. Defaults to Search options...'),
		prop('searchLabel', 'string', false, 'Accessible label of the search field. Defaults to Search options.'),
		prop('emptyText', 'string', false, 'Text shown when no option matches. Defaults to No results found.'),
		prop('clearable', 'boolean', false, 'Shows a clear button when a value is selected. Defaults to false.'),
		prop('clearLabel', 'string', false, 'Accessible label of the clear button. Defaults to Clear selection.'),
		prop('loading', 'boolean', false, 'Loading state of the trigger. Defaults to false.'),
		prop('loadingLabel', 'string', false, 'Label shown while loading. Defaults to Loading options...'),
		prop('disabled', 'boolean', false, 'Disables the combobox. Defaults to false.'),
		prop('size', "'default' | 'sm'", false, 'Trigger height: default (36px) for forms or sm (32px) for filter bars. Defaults to default.'),
		prop('onValueChange', '(value) => void', false, 'Called when the selection changes.'),
		classProp
	],
	'litespec-date-input': [
		prop('label', 'string', false, 'Label of the field. Hidden when it is not given.'),
		prop('value', 'string (bindable)', false, 'Selected date as an ISO YYYY-MM-DD string. Defaults to empty.'),
		prop('locale', 'string', false, 'Locale that decides the typed field order and the format pattern.'),
		prop('minValue', 'string', false, 'Earliest accepted date as an ISO string.'),
		prop('maxValue', 'string', false, 'Latest accepted date as an ISO string.'),
		prop('defaultMonthIso', 'string', false, 'Month the calendar shows first when no date is selected.'),
		prop('placeholder', 'string', false, 'Placeholder shown when no date is entered.'),
		prop('showHint', 'boolean', false, 'Shows the format hint under the field. Defaults to true.'),
		prop('invalidLabel', 'string', false, 'Message shown for text that is not a valid date in range.'),
		prop('showCalendarTrigger', 'boolean', false, 'Shows the calendar button beside the text field. Defaults to true.'),
		prop('calendarLabel', 'string', false, 'Accessible label of the calendar button. Defaults to Open calendar.'),
		prop('clearable', 'boolean', false, 'Shows a clear button when a date is entered. Defaults to false.'),
		prop('clearLabel', 'string', false, 'Accessible label of the clear button. Defaults to Clear date.'),
		prop('disabled', 'boolean', false, 'Disables the input. Defaults to false.'),
		prop('readonly', 'boolean', false, 'Makes the input read only. Defaults to false.'),
		prop('id', 'string', false, 'Id of the text field.'),
		prop('ariaLabel', 'string', false, 'Accessible label when no visible label is given.'),
		prop('describedBy', 'string', false, 'Id of the element that describes the field.'),
		prop('name', 'string', false, 'Form field name.'),
		prop('ariaInvalid', 'boolean', false, 'Marks the field invalid. Defaults to false.'),
		prop('onValueChange', '(iso) => void', false, 'Called when the entered date is valid and changes.'),
		prop('onInvalidChange', '(invalid) => void', false, 'Called when the entered text becomes valid or invalid.'),
		classProp
	],
	'litespec-date-range-picker': [
		prop('label', 'string', true, 'Label of the range field.'),
		prop('value', 'DateRangeValue (bindable)', false, 'Selected range as ISO start and end dates. Defaults to empty start and end.'),
		prop('presets', 'DateRangePreset[]', false, 'Quick range buttons with fixed ISO bounds, each with a label.'),
		prop('presetsLabel', 'string', false, 'Accessible label of the preset group. Defaults to Quick ranges.'),
		prop('startLabel', 'string', false, 'Label of the start date field. Defaults to Start date.'),
		prop('endLabel', 'string', false, 'Label of the end date field. Defaults to End date.'),
		prop('placeholder', 'string', false, 'Placeholder shown when no range is selected.'),
		prop('locale', 'string', false, 'Locale used to format the selected dates.'),
		prop('minValue', 'string', false, 'Earliest selectable date as an ISO string.'),
		prop('maxValue', 'string', false, 'Latest selectable date as an ISO string.'),
		prop('clearable', 'boolean', false, 'Shows a clear button when a range is selected. Defaults to true.'),
		prop('clearLabel', 'string', false, 'Accessible label of the clear button. Defaults to Clear date range.'),
		prop('calendarLabel', 'string', false, 'Accessible label of the calendar button. Defaults to Open calendar.'),
		prop('rangeErrorLabel', 'string', false, 'Message shown when the end date is before the start date.'),
		prop('invalidLabel', 'string', false, 'Message shown for an invalid range. Defaults to Enter a valid date range.'),
		prop('applyLabel', 'string', false, 'Label of the apply button. Defaults to Apply.'),
		prop('cancelLabel', 'string', false, 'Label of the cancel button. Defaults to Cancel.'),
		prop('disabled', 'boolean', false, 'Disables the picker. Defaults to false.'),
		prop('id', 'string', false, 'Id of the trigger.'),
		prop('ariaInvalid', 'boolean', false, 'Marks the field invalid. Defaults to false.'),
		prop('onValueChange', '(range) => void', false, 'Called when the applied range changes.'),
		classProp
	],
	'litespec-multi-select-combobox': [
		prop('options', 'MultiSelectOption[]', true, 'Selectable options, optionally grouped.'),
		prop('label', 'string', true, 'Label of the field. Hidden with hideLabel, but always present for screen readers.'),
		prop('values', 'string[] (bindable)', false, 'Selected option values. Defaults to none.'),
		prop('hideLabel', 'boolean', false, 'Visually hides the label while keeping it for screen readers. Defaults to false.'),
		prop('description', 'string', false, 'Help text under the label.'),
		prop('error', 'string | null', false, 'Error message shown under the field. Sets the field invalid.'),
		prop('ariaInvalid', 'boolean', false, 'Marks the field invalid without an error message. Defaults to false.'),
		prop('id', 'string', false, 'Id of the trigger button.'),
		prop('placeholder', 'string', false, 'Placeholder shown when nothing is selected. Defaults to Select options.'),
		prop('searchPlaceholder', 'string', false, 'Placeholder of the search field in the popup. Defaults to Search...'),
		prop('searchLabel', 'string', false, 'Accessible label of the search field. Defaults to Search options.'),
		prop('emptyText', 'string', false, 'Text shown when no option matches. Defaults to No matching options.'),
		prop('maxSelected', 'number', false, 'Maximum number of selections allowed.'),
		prop('maxSelectedLabel', 'string', false, 'Message shown when the maximum is reached. Defaults to Maximum selections reached.'),
		prop('chipDisplay', "'chips' | 'count'", false, 'Chips in the trigger, or a selected count. Defaults to chips.'),
		prop('countLabel', '(count: number) => string', false, 'Builds the selected count text when chipDisplay is count.'),
		prop('removeLabel', '(label: string) => string', false, 'Builds the accessible label of each chip remove button.'),
		prop('clearAllLabel', 'string', false, 'Label of the clear all button in the popup. Defaults to Clear all.'),
		prop('loading', 'boolean', false, 'Loading state of the trigger. Defaults to false.'),
		prop('loadingLabel', 'string', false, 'Label shown while loading. Defaults to Loading options.'),
		prop('disabled', 'boolean', false, 'Disables the combobox. Defaults to false.'),
		prop('onValuesChange', '(values) => void', false, 'Called when the selection changes.'),
		classProp
	],
	'litespec-chart-card': [
		prop('title', 'string', true, 'Card heading.'),
		prop('series', 'ChartSeries[]', true, 'Named data series with an optional color variable.'),
		prop('data', 'Record<string, string | number>[]', true, 'Chart rows keyed by the series keys and xKey.'),
		prop('xKey', 'string', true, 'Field of each row used as the category axis.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('xLabel', 'string', false, 'Accessible label of the category axis.'),
		prop('chartType', "'bar' | 'line' (bindable)", false, 'Chart rendering type. Defaults to bar.'),
		prop('allowChartTypeToggle', 'boolean', false, 'Shows the bar and line toggle in the header. Defaults to false.'),
		prop('barLabel', 'string', false, 'Label of the bar chart type option. Defaults to Bar.'),
		prop('lineLabel', 'string', false, 'Label of the line chart type option. Defaults to Line.'),
		prop('chartTypeGroupLabel', 'string', false, 'Accessible label of the chart type toggle group. Defaults to Chart type.'),
		prop('viewGroupLabel', 'string', false, 'Accessible label of the chart or table view toggle group. Defaults to Chart or table.'),
		prop('chartViewLabel', 'string', false, 'Accessible label of the chart view toggle. Defaults to Chart view.'),
		prop('tableViewLabel', 'string', false, 'Accessible label of the table view toggle. Defaults to Table view.'),
		prop('controls', 'Snippet', false, 'Extra controls rendered in the card header.'),
		prop('formatValue', '(value: number) => string', false, 'Formats axis and tooltip values.'),
		prop('locale', 'string', false, 'Locale used by the built-in number formatting.'),
		prop('loading', 'boolean', false, 'Shows skeleton content while data loads. Defaults to false.'),
		prop('loadingLabel', 'string', false, 'Accessible label of the loading state. Defaults to Loading chart data.'),
		prop('error', 'string | null', false, 'Error message shown with a retry action. Defaults to null.'),
		prop('errorTitle', 'string', false, 'Title of the error state. Defaults to Unable to load chart.'),
		prop('onRetry', '() => void', false, 'Called by the retry button.'),
		prop('retryLabel', 'string', false, 'Label of the retry button. Defaults to Retry.'),
		prop('emptyText', 'string', false, 'Text shown when there is no data. Defaults to No data yet.'),
		classProp
	],
	'litespec-table-toolbar': [
		prop('search', 'string (bindable)', false, 'Search text. Defaults to empty.'),
		prop('searchPlaceholder', 'string', false, 'Placeholder of the search box. Defaults to Search.'),
		prop('searchAriaLabel', 'string', false, 'Accessible label of the search box.'),
		prop('clearSearchLabel', 'string', false, 'Accessible label of the clear search button. Defaults to Clear search.'),
		prop('showSearch', 'boolean', false, 'Shows the search box. Defaults to true.'),
		prop('busy', 'boolean', false, 'Busy state that disables the search box and its clear button. Defaults to false.'),
		prop('tabs', 'FilterTab[]', false, 'View toggle buttons of value and label, rendered as a pressed-state group.'),
		prop('activeTab', 'string (bindable)', false, 'Value of the active tab.'),
		prop('tabsAriaLabel', 'string', false, 'Accessible label of the tab group.'),
		prop('onTabChange', '(value) => void', false, 'Called when a tab is activated.'),
		prop('filters', 'Snippet', false, 'Inline filter controls beside the search box.'),
		prop('secondaryFilters', 'Snippet', false, 'Extra filters behind the more filters button.'),
		prop('secondaryOpen', 'boolean (bindable)', false, 'Whether the secondary filters are shown; controlled by the caller when bound. Defaults to false.'),
		prop('moreFiltersLabel', 'string', false, 'Label of the secondary filter toggle. Defaults to More filters.'),
		prop('hasActiveFilters', 'boolean', false, 'Shows the reset button. Defaults to false.'),
		prop('onReset', '() => void', false, 'Called by the reset button.'),
		prop('resetLabel', 'string', false, 'Label of the reset button. Defaults to Reset.'),
		prop('trailing', 'Snippet', false, 'Trailing content such as an export action.'),
		prop('resultCountText', 'string', false, 'Pre-formatted result count shown at the end of the bar.'),
		classProp,
		prop('FacetPopover.title', 'string', true, 'Trigger label of the facet popover.'),
		prop('FacetPopover.options', 'FacetOption[]', true, 'Selectable facet options with counts.'),
		prop('FacetPopover.selected', 'string[] (bindable)', false, 'Selected facet values. Defaults to none.'),
		prop('FacetPopover.onChange', '(selected) => void', false, 'Called when the selection changes.'),
		prop('FacetPopover.clearLabel', 'string', false, 'Label of the clear button. Defaults to Clear.'),
		prop('FacetPopover.searchPlaceholder', 'string', false, 'Placeholder of the search field. Defaults to Search.'),
		prop('FacetPopover.emptyLabel', 'string', false, 'Text shown when no option matches. Defaults to No options match.'),
		prop('RangePopover.title', 'string', true, 'Trigger label of the range popover.'),
		prop('RangePopover.unit', 'string', false, 'Unit shown beside the bounds.'),
		prop('RangePopover.min', 'string (bindable)', false, 'Minimum bound as text.'),
		prop('RangePopover.max', 'string (bindable)', false, 'Maximum bound as text.'),
		prop('RangePopover.presets', 'RangePreset[]', false, 'One-click range presets.'),
		prop('RangePopover.onApply', '(min, max) => void', false, 'Called when the range is applied.'),
		prop('RangePopover.onClear', '() => void', false, 'Called when the range is cleared.'),
		prop('RangePopover.minLabel', 'string', false, 'Label of the minimum field. Defaults to Min.'),
		prop('RangePopover.maxLabel', 'string', false, 'Label of the maximum field. Defaults to Max.'),
		prop('RangePopover.fromLabel', 'string', false, 'Label of a preset that sets only the minimum. Defaults to From.'),
		prop('RangePopover.upToLabel', 'string', false, 'Label of a preset that sets only the maximum. Defaults to Up to.'),
		prop('RangePopover.applyLabel', 'string', false, 'Label of the apply button. Defaults to Apply.'),
		prop('RangePopover.clearLabel', 'string', false, 'Label of the clear button. Defaults to Clear.'),
		prop('RangePopover.invalidLabel', 'string', false, 'Message shown for an invalid bound. Defaults to Enter a valid number.'),
		prop('ActiveFilterChips.chips', 'ActiveFilterChip[]', true, 'Active filters of id, label, value and an onRemove callback.'),
		prop('ActiveFilterChips.onResetAll', '() => void', false, 'Shows the reset all button when provided.'),
		prop('ActiveFilterChips.resetAllLabel', 'string', false, 'Label of the reset all button. Defaults to Reset all.'),
		prop('ActiveFilterChips.removeLabel', 'string', false, 'Accessible label of each remove button. Defaults to Remove filter.'),
		prop('PaginationBar.pageIndex', 'number', true, 'Zero-based current page.'),
		prop('PaginationBar.pageSize', 'number', true, 'Rows shown per page.'),
		prop('PaginationBar.totalCount', 'number', true, 'Total matching rows.'),
		prop('PaginationBar.onPageChange', '(pageIndex) => void', true, 'Called when the page changes.'),
		prop('PaginationBar.pageSizeOptions', 'number[]', false, 'Page sizes offered in the rows per page control.'),
		prop('PaginationBar.onPageSizeChange', '(pageSize) => void', false, 'Called when the page size changes.'),
		prop('PaginationBar.firstLabel', 'string', false, 'Accessible label of the first page button. Defaults to First page.'),
		prop('PaginationBar.lastLabel', 'string', false, 'Accessible label of the last page button. Defaults to Last page.'),
		prop('PaginationBar.previousLabel', 'string', false, 'Accessible label of the previous page button. Defaults to Previous.'),
		prop('PaginationBar.nextLabel', 'string', false, 'Accessible label of the next page button. Defaults to Next.'),
		prop('PaginationBar.showingLabel', 'string', false, 'Summary text with the {from}, {to} and {total} placeholders. Defaults to Showing {from} to {to} of {total}.'),
		prop('PaginationBar.pageLabel', 'string', false, 'Page text with the {page} and {pages} placeholders. Defaults to Page {page} of {pages}.'),
		prop('PaginationBar.rowsPerPageLabel', 'string', false, 'Label of the rows per page control. Defaults to Rows per page.'),
		prop('PaginationBar.paginationLabel', 'string', false, 'Accessible label of the pagination region. Defaults to Pagination.'),
		prop('PaginationBar.locale', 'string', false, 'Locale used to format the counts.'),
		prop('TableViewControls.columns', 'TableViewColumn[]', false, 'Columns offered in the column chooser: id, header and an optional hideable flag.'),
		prop('TableViewControls.hiddenColumns', 'string[] (bindable)', false, 'Ids of hidden columns. Defaults to none.'),
		prop('TableViewControls.onHiddenColumnsChange', '(next) => void', false, 'Called when the hidden columns change.'),
		prop('TableViewControls.resetColumnsLabel', 'string', false, 'Label of the show all columns action. Defaults to Show all columns.'),
		prop('TableViewControls.columnsHeading', 'string', false, 'Heading of the column chooser section. Defaults to Toggle columns.'),
		prop('TableViewControls.density', "'compact' | 'default' | 'comfortable' (bindable)", false, 'Row density. Defaults to default.'),
		prop('TableViewControls.onDensityChange', '(next) => void', false, 'Called when the density changes.'),
		prop('TableViewControls.showDensity', 'boolean', false, 'Shows the density choice in the view menu. Defaults to true.'),
		prop('TableViewControls.densityHeading', 'string', false, 'Heading of the density section. Defaults to Row density.'),
		prop('TableViewControls.densityLabels', 'Partial<Record<DataTableDensity, string>>', false, 'Localized labels for each density value.'),
		prop('TableViewControls.groupOptions', 'TableGroupOption[]', false, 'Grouping choices offered in the group menu: id and label.'),
		prop('TableViewControls.groupBy', 'string (bindable)', false, 'Id of the active grouping, or an empty string for no grouping.'),
		prop('TableViewControls.onGroupByChange', '(next) => void', false, 'Called when the grouping changes.'),
		prop('TableViewControls.groupByLabel', 'string', false, 'Label of the grouping menu. Defaults to Group by.'),
		prop('TableViewControls.noGroupLabel', 'string', false, 'Label of the no grouping choice. Defaults to No grouping.'),
		prop('TableViewControls.onExport', '() => void', false, 'Shows the export action when provided.'),
		prop('TableViewControls.exportDisabled', 'boolean', false, 'Disables the export action.'),
		prop('TableViewControls.exportLabel', 'string', false, 'Label of the export action. Defaults to Export CSV.'),
		prop('TableViewControls.viewLabel', 'string', false, 'Label of the view menu trigger. Defaults to View.'),
		prop('TableViewControls.toolbarLabel', 'string', false, 'Accessible label of the toolbar group. Defaults to Table view options.')
	],
	'litespec-metric-strip': [
		prop('items', 'MetricStripItem[]', true, 'Labeled metrics: id and label, with an optional value, comparison, subtext, badge, help text and href.'),
		prop('MetricStripItem.value', 'string', false, 'Pre-formatted metric value; omit it for a badge-only metric.'),
		prop('MetricStripItem.comparison', '{ figure, label, trend, tone? }', false, 'Comparison against a prior period: figure and label text, trend of up, down or flat, and an optional tone.'),
		prop('MetricStripItem.subtext', 'string', false, 'Supporting text under the value.'),
		prop('MetricStripItem.badge', '{ label, tone }', false, 'Badge shown beside the label.'),
		prop('MetricStripItem.helpTitle', 'string', false, 'Title of the help dialog that explains the metric.'),
		prop('MetricStripItem.helpBody', 'string', false, 'Body text of the help dialog that explains the metric.'),
		prop('MetricStripItem.href', 'string', false, 'Link target of the metric.'),
		prop('explainLabel', '(label: string) => string', false, 'Accessible label of each help button. Defaults to Explain and the label.'),
		classProp
	],
	'litespec-wizard-stepper': [
		prop('steps', 'WizardStep[]', true, 'Steps with id, title, optional description, explicit status and optional flag.'),
		prop('WizardStep.status', "'complete' | 'current' | 'upcoming' | 'error' | 'skipped' | 'disabled'", false, 'Explicit status of the step. Derived from currentStep when not given.'),
		prop('currentStep', 'number', false, 'Zero-based index of the current step when statuses are derived.'),
		prop('finished', 'boolean', false, 'Explicit finished state; never inferred from the last step. Defaults to false.'),
		prop('onStepClick', '(index) => void', false, 'Called for completed, skipped, or failed steps.'),
		prop('ariaLabel', 'string', false, 'Accessible label of the progress list. Defaults to Wizard progress.'),
		prop('stepOfLabel', '(current, total) => string', false, 'Builds the position text of the current step.'),
		prop('goToStepLabel', '(title) => string', false, 'Accessible label of clickable steps.'),
		prop('failedLabel', 'string', false, 'Visible label of a failed step. Defaults to Failed.'),
		prop('optionalLabel', 'string', false, 'Visible label of an optional step. Defaults to Optional.'),
		classProp
	],
	'litespec-readiness-checklist': [
		prop('title', 'string', true, 'Card heading.'),
		prop('progressLabel', 'string', true, 'Text stating how many steps are complete.'),
		prop('completedCount', 'number', true, 'Number of completed steps; the progress bar and percentage count the same steps.'),
		prop('totalCount', 'number', true, 'Total number of steps.'),
		prop('steps', 'ReadinessStep[]', true, 'Checklist steps of id, label, optional detail and href, state (done, todo or blocked), and optional actionLabel.'),
		prop('onDismiss', '() => void', false, 'Shows the dismiss button when provided.'),
		prop('dismissLabel', 'string', false, 'Accessible label of the dismiss button. Defaults to Dismiss.'),
		prop('loading', 'boolean', false, 'Loading state of the card. Defaults to false.'),
		prop('loadingLabel', 'string', false, 'Accessible label of the loading state. Defaults to Loading.'),
		prop('doneLabel', 'string', false, 'Visible state word of a done step. Defaults to Done.'),
		prop('todoLabel', 'string', false, 'Visible state word of a to do step. Defaults to To do.'),
		prop('blockedLabel', 'string', false, 'Visible state word of a blocked step. Defaults to Blocked.'),
		prop('emptyText', 'string', false, 'Text shown when there are no steps. Defaults to No steps yet.'),
		classProp
	],
	'litespec-attention-chips': [
		prop('items', 'AttentionChipItem[]', true, 'Chips of id, label, optional countText, href or onSelect, and optional tone. A chip with neither href nor onSelect renders as a non-interactive badge.'),
		prop('action', 'AttentionChipAction', false, 'Optional trailing action of label and href or onSelect. An action given an href renders as a link.'),
		prop('ariaLabel', 'string', false, 'Accessible label of the chip group. Defaults to Items needing attention.'),
		classProp
	],
	'litespec-breakdown-list': [
		prop('items', 'BreakdownListItem[]', true, 'Entries of id, label, amountText, sharePercent, and optional priorText and delta.'),
		prop('title', 'string', false, 'Heading shown above the list.'),
		prop('subtitle', 'string', false, 'Supporting text under the heading.'),
		prop('headingLevel', '2 | 3 | 4', false, 'Heading level of the title. Defaults to 3.'),
		prop('emptyText', 'string', false, 'Text shown when there are no items. Defaults to No data yet.'),
		prop('loading', 'boolean', false, 'Loading state of the list. Defaults to false.'),
		prop('loadingLabel', 'string', false, 'Accessible label of the loading state. Defaults to Loading breakdown.'),
		prop('error', 'string | null', false, 'Error message shown with a retry action. Defaults to null.'),
		prop('onRetry', '() => void', false, 'Called by the retry button.'),
		prop('retryLabel', 'string', false, 'Label of the retry button. Defaults to Retry.'),
		prop('priorLabel', 'string', false, 'Label of the prior period figure. Defaults to Prior.'),
		prop('ofTotalLabel', 'string', false, 'Label beside each share. Defaults to of total.'),
		classProp
	],
	'litespec-queue-list': [
		prop('sections', 'QueueListSection[]', true, 'Sections of id, label, optional countText, items, and per-section states.'),
		prop('QueueListSection.items', 'QueueListItem[]', true, 'Rows of id, title, and optional kindLabel, subtitle, meta, amountText, status, href, actions, actionVariant, actionShowArrow and icon.'),
		prop('QueueListSection.viewAllHref', 'string', false, 'Link target of the view all link under the section.'),
		prop('QueueListSection.viewAllLabel', 'string', false, 'Label of the view all link.'),
		prop('QueueListSection.loading', 'boolean', false, 'Loading state of the section.'),
		prop('QueueListSection.error', 'string | null', false, 'Error message shown with a retry action.'),
		prop('QueueListSection.onRetry', '() => void', false, 'Called by the retry button of the section error.'),
		prop('QueueListSection.retryLabel', 'string', false, 'Label of the section retry button.'),
		prop('QueueListSection.emptyText', 'string', false, 'Text shown when the section has no items.'),
		prop('title', 'string', false, 'Heading shown above the queue.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('headerBadge', 'string', false, 'Pre-formatted badge text at the trailing edge of the header.'),
		prop('headingLevel', '2 | 3 | 4', false, 'Heading level of the title. Defaults to 2.'),
		prop('activeSectionId', 'string (bindable)', false, 'Active section in the tabbed sections region.'),
		prop('onSectionChange', '(id) => void', false, 'Called when the active section changes.'),
		prop('sectionsLabel', 'string', false, 'Accessible label of the sections region. Defaults to Sections.'),
		prop('actionsLabel', 'string', false, 'Accessible label of each row action menu. Defaults to Row actions.'),
		prop('emptyText', 'string', false, 'Text shown when there is nothing in the queue. Defaults to Nothing waiting in this list.'),
		classProp
	],
	'litespec-companion-sheet': [
		prop('title', 'string', true, 'Panel heading.'),
		prop('messages', 'CompanionMessage[]', true, 'Conversation messages with statuses, details, and sources.'),
		prop('open', 'boolean (bindable)', false, 'Visibility of the sheet. Defaults to false.'),
		prop('subtitle', 'string', false, 'Supporting text under the title.'),
		prop('scopeId', 'string', false, 'Conversation boundary; a change aborts and clears the draft.'),
		prop('shortcutHint', 'string', false, 'Keyboard shortcut hint such as Mod+J.'),
		prop('starterPrompts', 'CompanionStarterPrompt[]', false, 'Suggested questions shown before the first exchange.'),
		prop('pending', 'boolean', false, 'Pending state while an answer is expected. Defaults to false.'),
		prop('allowFreeText', 'boolean', false, 'Shows the free-text composer. Defaults to true.'),
		prop('onAsk', '(question, { signal }) => void | Promise<void>', false, 'Called to ask a question with an abort signal.'),
		prop('onSelectPrompt', '(prompt) => void', false, 'Called when a starter prompt is chosen.'),
		prop('onStop', '() => void', false, 'Called by the Stop control, which stays reachable while an answer is in flight.'),
		prop('onReset', '() => void', false, 'Called to reset the conversation.'),
		prop('labels', 'Partial<CompanionSheetLabels>', false, 'Localized chrome text overrides.'),
		prop('footer', 'Snippet', false, 'Content rendered below the conversation.'),
		classProp
	],
	'litespec-command-palette': [
		prop('open', 'boolean (bindable)', false, 'Visibility of the palette dialog. Defaults to false.'),
		prop('items', 'CommandPaletteItem[]', true, 'Commands of id, label, optional group, keywords, shortcut and href.'),
		prop('recentIds', 'string[]', false, 'Item ids shown in the recent group first.'),
		prop('recentGroupLabel', 'string', false, 'Heading of the recent group. Defaults to Recent.'),
		prop('defaultGroupLabel', 'string', false, 'Heading for items without a group. Defaults to Commands.'),
		prop('title', 'string', false, 'Accessible dialog title. Defaults to Command palette.'),
		prop('description', 'string', false, 'Accessible dialog description. Defaults to Search pages and actions.'),
		prop('searchPlaceholder', 'string', false, 'Placeholder of the search field. Defaults to Type a command or search...'),
		prop('emptyText', 'string', false, 'Text shown when no command matches. Defaults to No matching commands.'),
		prop('onSelect', '(item) => void', false, 'Called when a command is chosen; the dialog closes.'),
		classProp
	],
	'litespec-detail-drawer': [
		prop('open', 'boolean (bindable)', false, 'Visibility of the drawer. Defaults to false.'),
		prop('title', 'string', true, 'Drawer heading.'),
		prop('description', 'string', false, 'Supporting text under the heading.'),
		prop('status', '{ label, tone? }', false, 'Status badge shown beside the heading.'),
		prop('size', "'sm' | 'md' | 'lg'", false, 'Drawer width on wider containers. Defaults to md.'),
		prop('detailHref', 'string', false, 'Canonical detail address of the record. The drawer does not load it in place; the open full page link goes there.'),
		prop('detailLabel', 'string', false, 'Label of the open full page link. Defaults to Open full page.'),
		prop('closeLabel', 'string', false, 'Accessible label of the close button. Defaults to Close.'),
		prop('headerActions', 'Snippet', false, 'Actions rendered beside the close button.'),
		prop('footer', 'Snippet', false, 'Footer actions pinned below the scrolling body.'),
		prop('children', 'Snippet', false, 'Scrolling detail content.'),
		prop('onOpenChange', '(open) => void', false, 'Called when the drawer opens or closes.'),
		classProp
	],
	'litespec-empty-state': [
		prop('title', 'string', true, 'Empty state heading.'),
		prop('description', 'string', false, 'Supporting text under the heading.'),
		prop('kind', "'first-use' | 'no-results'", false, 'Why the state is empty: first-use when nothing exists yet, or no-results when a search or filter matches nothing. Defaults to first-use.'),
		prop('density', "'compact' | 'default' | 'page'", false, 'Vertical padding of the empty state. Defaults to default.'),
		prop('bordered', 'boolean', false, 'Dashed border around the empty state. Defaults to true.'),
		prop('icon', 'Snippet', false, 'Custom icon; the default icon follows kind.'),
		prop('actions', 'Snippet', false, 'Action buttons offered in the empty state.'),
		classProp
	],
	'litespec-action-banner-strip': [
		prop('title', 'string', true, 'Banner heading.'),
		prop('variant', "'cta-bar' | 'inline-alert'", false, 'Full-width call to action bar, or a compact inline alert. Defaults to cta-bar.'),
		prop('tone', 'StatusTone', false, 'Tone of the icon and the default pill styling. Defaults to caution.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('pills', 'ActionBannerPill[]', false, 'Counted pills of id, label, optional count, tone, and href or onSelect. Each pill is drawn as an attention chip.'),
		prop('actions', 'Snippet', false, 'Trailing actions such as a dismiss button. The cta-bar stacks them under the text at every width.'),
		prop('compact', 'boolean', false, 'Reduces banner and pill padding for a denser layout. Defaults to false.'),
		classProp
	],
	'litespec-underline-tabs': [
		prop('items', 'UnderlineTabItem[]', true, 'Tabs of id, label, optional count or countText, disabled, and href.'),
		prop('value', 'string (bindable)', false, 'Id of the selected tab. Defaults to empty.'),
		prop('mode', "'tabs' | 'navigation'", false, 'tabs selects a value and renders the stock Tabs with the line variant; navigation renders links with aria-current. Defaults to tabs.'),
		prop('ariaLabel', 'string', false, 'Accessible label of the tab list. Defaults to Sections.'),
		prop('onValueChange', '(id) => void', false, 'Called when the selected tab changes.'),
		classProp
	],
	'litespec-list-page': [
		prop('contract', 'ListContract', true, 'The list screen contract: columns with their kinds, list filters, the identity field and the default page size.'),
		prop('entryFormats', 'ListEntryFormats', true, 'The money and moment patterns of the entry point, which format the cells.'),
		prop('labels', 'ListPageLabels', true, 'Title, description, column header text, filter and choice text, status tones, the count, the zone line and the copy of each state.'),
		prop('rows', 'ListRow[]', true, 'The rows of the page. Money is { amount, currency } with decimal text; moments are ISO 8601 text.'),
		prop('total', 'number', true, 'The number of matching rows. The count and the pager read it.'),
		prop('pageIndex', 'number', false, 'The zero-based page shown. Defaults to 0.'),
		prop('appliedFilters', 'Record<string, string | null>', false, 'The value applied to each filter, by filter name. Defaults to none.'),
		prop('state', 'TemplateState', false, 'The state drawn: ready, loading, first-use, no-results, error or forbidden. Defaults to ready. A forced state from the address takes its place.'),
		prop('commands', 'TemplateCommand[]', false, 'The commands of the one command zone in the header. The primary command is filled.'),
		prop('onFilter', '(name, value) => void', false, 'Called with the filter name and the chosen value, or null to clear it.'),
		prop('onPage', '(pageIndex) => void', false, 'Called with the page the pager chose.'),
		prop('rowHref', '(row) => string | null', false, 'The address each row opens. The first text column carries the link, and the link covers the row.'),
		prop('summary', 'Snippet', false, 'Figures drawn above the table in the results region, such as a metric strip.'),
		prop('bulkBar', 'Snippet', false, 'Bar drawn below the results. Drawn only when given.'),
		prop('detailDrawer', 'Snippet', false, 'Drawer rendered after the page, outside its regions.'),
		classProp
	],
	'litespec-report-page': [
		prop('contract', 'ReportContract', true, 'The report screen contract: the parameters the query takes, its columns with their kinds, and the export use case ids.'),
		prop('entryFormats', 'ReportEntryFormats', true, 'The money and moment patterns of the entry point, which format the cells, the totals and the zone line.'),
		prop('labels', 'ReportPageLabels', true, 'Title, description, column and parameter text, the apply text, the applied-parameters sentence, the results title, the totals label, the zone line, export text and the copy of each state.'),
		prop('rows', 'ReportRow[]', true, 'The rows of the report. Money is { amount, currency } with decimal text; quantities are decimal text; moments are ISO 8601 text.'),
		prop('values', 'FormValues', false, 'The parameters, bound. Apply takes them into the report.'),
		prop('errors', 'Record<string, string>', false, 'The message of each parameter that has one, by parameter name.'),
		prop('options', 'Record<string, ComboboxOption[]>', false, 'The options of each reference parameter, by parameter name.'),
		prop('state', 'TemplateState', false, 'The state drawn: ready, loading, empty, refused, error or forbidden. Defaults to ready. A forced state from the address takes its place.'),
		prop('commands', 'TemplateCommand[]', false, 'The commands of the one command zone in the header. The primary command is filled.'),
		prop('exportLinks', 'TemplateCommand[]', false, 'Download links added to the export buttons, for an export the record does not name as a command.'),
		prop('onApply', '(values) => void', true, 'Called with the parameters when Apply runs. Apply is enabled only when they differ from the set last applied.'),
		prop('onExport', '(useCaseId) => void', false, 'Called with the use case id of an export button.'),
		prop('sections', 'Snippet', false, 'Charts and breakdowns drawn after the results. Drawn in the ready and loading states only.'),
		classProp
	],
	'litespec-form-page': [
		prop('contract', 'FormContract', true, 'The form screen contract: the command the form submits, its fields in record order, and the states the screen declares.'),
		prop('entryFormats', 'FormEntryFormats', true, 'The money pattern of the entry point, which formats the amount under a money field.'),
		prop('labels', 'FormPageLabels', true, 'Title, description, back text, the label, hint and placeholder of each field, the money parts, the submit text, the required and invalid sentences, the leave dialog and the copy of each state.'),
		prop('values', 'FormValues (bindable)', false, 'The draft by field name. A nested field is keyed by its path, such as address.city. Defaults to an empty draft.'),
		prop('errors', 'Record<string, string>', false, 'Messages from the route by field name, such as a check the server ran. Defaults to none.'),
		prop('refusal', '{ field?, text }', false, 'The refusal sentence. It sits beside the field the rule governs when it names one.'),
		prop('state', 'TemplateState', false, 'ready, submitting, refused, error or forbidden. Defaults to ready. A forced state from the address takes its place.'),
		prop('commands', 'TemplateCommand[]', false, 'Secondary commands beside the submit button, such as cancel. The submit is the one primary action.'),
		prop('options', 'Record<string, ComboboxOption[]>', false, 'The options of each reference field, by field name.'),
		prop('onSubmit', '(values) => void | Promise<void>', true, 'Called with the draft once the required fields and their shapes pass. The form is held until it returns.'),
		prop('review', 'Snippet', false, 'Drawn after the field groups and before the actions. Drawn only when given.'),
		prop('documentTitle', '(title) => string', false, 'Builds the document title from the page title. Without it the template sets no document title.'),
		prop('backHref', 'string', false, 'Address of the back link in the header.'),
		prop('guard', '(proceed) => void', false, 'An exported method. Runs proceed at once when the draft is unchanged; otherwise asks to stay or leave, and runs proceed only on leave.'),
		prop('markSaved', '() => void', false, 'An exported method. Takes the draft as saved, so the guard and the unload warning stop until it changes again.'),
		classProp
	],
	'litespec-workbench-page': [
		prop('contract', 'WorkbenchContract', true, 'The workbench screen contract: the facts of the record read, and one decision per offered command with its fields in record order.'),
		prop('entryFormats', 'WorkbenchEntryFormats', true, 'The money and moment patterns of the entry point, which format the fact values and the money fields.'),
		prop('labels', 'WorkbenchPageLabels', true, 'Title, description, back text, the fact labels and status, each decision with its label, sentence and confirmation, the field labels, the submit text, the sentences of invalid fields and the copy of each state.'),
		prop('record', 'WorkbenchRecord | null', false, 'The record drawn: the value of each fact name. Null draws no record.'),
		prop('values', 'Record<string, FormValues> (bindable)', false, 'The draft of each decision, by command id, then by field name. Defaults to empty drafts, which the template creates.'),
		prop('errors', 'Record<string, string>', false, 'Messages from the route for the selected decision, by field name. Defaults to none.'),
		prop('refusal', '{ command, field?, text }', false, 'The refusal of a decision. It sits beside the field the rule governs when it names one, and the draft is kept.'),
		prop('decision', 'string (bindable)', false, 'The command of the decision the person chose. Defaults to the first decision.'),
		prop('state', 'TemplateState', false, 'The state drawn: ready, loading, not-found, forbidden, refused, submitting or error. Defaults to ready. A forced state from the address takes its place.'),
		prop('commands', 'TemplateCommand[]', false, 'The commands of the header that are not decisions. The primary command is filled.'),
		prop('options', 'Record<string, ComboboxOption[]>', false, 'The options of each reference field, by field name.'),
		prop('modes', 'UnderlineTabItem[]', false, 'The modes of the record, drawn as tabs. Drawn only when given.'),
		prop('modeId', 'string (bindable)', false, 'The mode the person chose.'),
		prop('backHref', 'string', false, 'Address of the back link in the header.'),
		prop('onDecide', '(command, values) => void | Promise<void>', true, 'Called with the decision and its draft once its fields pass, or with an empty draft for a decision with no fields. The region is held until it returns.'),
		prop('documentBody', 'Snippet', false, 'The record document, beside the facts on wide containers and below them on narrow ones. Absent when not given.'),
		prop('guard', '(proceed) => void', false, 'An exported method. Runs proceed at once when no decision draft is changed; otherwise asks to stay or leave, and runs proceed only on leave.'),
		classProp
	],
	'litespec-form-fields': [
		prop('fields', '(FormField & FormFieldMarks)[]', true, 'The caller inputs of the form in record order. Each draws the control its record type and option count give. A text field marked secret draws as a password with a reveal toggle, and one with an autocomplete value passes it to its input.'),
		prop('values', 'FormValues (bindable)', false, 'The draft by field name. A nested field is keyed by its path, such as address.city. Defaults to an empty draft.'),
		prop('errors', 'Record<string, string>', false, 'The message of each field that has one, by field name. Defaults to none.'),
		prop('labels', 'FormFieldsLabels', false, 'The label, hint, placeholder and choice text of each field, by field name. A label defaults to the last part of the field name.'),
		prop('options', 'Record<string, ComboboxOption[]>', false, 'The options of each reference field, by field name.'),
		prop('entryFormats', 'FormEntryFormats', true, 'The money pattern of the entry point, which formats the amount under a money field.'),
		prop('moneyParts', '{ amount, currency }', false, 'The text of the two parts of a money field. Defaults to Amount and Currency.'),
		prop('revealLabels', '{ show, hide }', false, 'The accessible names of the reveal toggle of a secret field. Required when a field is secret; defaults to Show and Hide.'),
		prop('disabled', 'boolean', false, 'Holds every control of the group. Defaults to false.'),
		prop('idPrefix', 'string', false, 'The prefix of each control id. Defaults to field-, so two forms on one page pass different prefixes.'),
		prop('booleanControl', "'checkbox' | 'switch'", false, 'How a boolean draws: a checkbox in a submit form, or a switch that applies at once in a settings section. Defaults to checkbox.'),
		classProp
	],
	'litespec-unsaved-changes-guard': [
		prop('dirty', 'boolean', true, 'True while the draft differs from its saved value. The guard asks only when it is true.'),
		prop('labels', '{ title, description, stay, leave }', true, 'The text of the leave dialog: its title and description, and the buttons that stay and leave.'),
		prop('guard', '(proceed) => void', false, 'An exported method. Runs proceed at once when not dirty; otherwise opens the dialog, and runs proceed only on leave.')
	],
	'litespec-error-summary': [
		prop('items', 'ErrorSummaryItem[]', true, 'Each message, with the id of the field it names or null when it names none. The summary takes focus when it appears.'),
		prop('title', 'string', false, 'Heading of the summary. Defaults to There is a problem.'),
		classProp
	],
	'litespec-value-format': [
		prop('formatMoney', '(amount, currency, pattern) => string', false, 'Exact decimal amount to the code and the currency own decimals. Refuses text that is not decimal text.'),
		prop('formatMoment', '(iso, pattern, locale?) => string', false, 'Instant to the wall-clock date and time in its own offset. The zone is stated on every value only by the last pattern.'),
		prop('formatDay', '(date, locale?) => string', false, 'Calendar date to the day, with no time.'),
		prop('momentZone', '(isos) => string | null', false, 'The zone a table states once, when every instant shares one offset; null otherwise.'),
		prop('MoneyPattern', 'type', true, 'The three money patterns of the Writing an Amount record.'),
		prop('MomentPattern', 'type', true, 'The three moment patterns of the Writing a Moment record.')
	],
	'litespec-template-helpers': [
		prop('TemplateState', 'type', true, 'The ten state tokens: ready and the nine tokens of a screen record.'),
		prop('TemplateCommand', 'interface', true, 'One command of a page: its use case id, label, href or click handler, and whether it is primary.'),
		prop('readForcedState', '(allowed) => TemplateState | null', false, 'The state the address forces through litespec-state, when the template can draw it.'),
		prop('forcedStateOf', '(search, allowed) => TemplateState | null', false, 'The forced state of a query string.'),
		prop('filterControlOf', '(choiceCount) => FilterControl', false, 'none for no choices, tabs for one to five, facet above five.'),
		prop('listColumnPriorityOf', '(kind, firstText) => DataTableColumnPriority', false, 'Container-size priority of a list column from its kind.'),
		prop('controlOf', '(field) => FormControl', false, 'The control a form field draws, from its record type and option count (plan Appendix C).'),
		prop('validationErrorsOf', '(fields, values, labelOf, messages) => Record<string, string>', false, 'The required and invalid messages of a draft, by field name. Object and list fields are not checked.'),
		prop('formErrorItemsOf', '(fields, errors, refusal?) => FormErrorItem[]', false, 'The error summary entries in record order, each message once; the refusal replaces its field message.'),
		prop('draftChanged', '(initial, current) => boolean', false, 'Whether a draft differs from its first value.')
	],
	'litespec-home-page-helpers': [
		prop('homeFigureText', '(kind, value, formats) => string | undefined', false, 'Text of one summary figure: money by the money pattern, dates by the day and moment formats, undefined for no value.'),
		prop('HomeFigureFormats', 'interface', true, 'The money and moment patterns a figure is drawn in.')
	],
	'litespec-home-page': [
		prop('contract', 'HomeContract', true, 'The home screen contract: the states the screen declares.'),
		prop('entryFormats', 'HomeEntryFormats', true, 'The money and moment patterns of the entry point, which format the summary figures.'),
		prop('labels', 'HomePageLabels', true, 'Title, description, back link text, the attention and queue headings, the retry text and the copy of each state.'),
		prop('state', 'TemplateState', false, 'The state drawn: ready, loading, empty, error or forbidden. Defaults to ready. A forced state from the address takes its place when the contract declares it.'),
		prop('commands', 'TemplateCommand[]', false, 'The commands of the one command zone in the header. The primary command is filled.'),
		prop('backHref', 'string', false, 'Address of the back link in the header.'),
		prop('tabs', 'Snippet', false, 'Tab strip rendered under the header.'),
		prop('attention', 'AttentionChipItem[]', false, 'Attention chips, drawn first. A chip with a count links to the list it counts.'),
		prop('attentionAction', 'AttentionChipAction', false, 'Trailing action of the attention chips.'),
		prop('banner', 'Snippet', false, 'Banner drawn in the attention region, below the chips.'),
		prop('queues', 'QueueListSection[]', false, 'Queues of the work that needs the person first, drawn in the attention region.'),
		prop('controls', 'Snippet', false, 'Controls drawn above the summary figures, such as a reporting period.'),
		prop('figures', 'HomeFigure[]', false, 'Summary figures, one MetricStrip. A money value is formatted by the money pattern; a date by the moment pattern.'),
		prop('primary', 'Snippet', false, 'Main card of the content region. Paired with secondary on wide containers, where both stretch to one height.'),
		prop('secondary', 'Snippet', false, 'Side card beside primary on wide containers.'),
		prop('content', 'Snippet', false, 'Content below the paired cards, or alone when there are no cards.'),
		prop('emptyActions', 'Snippet', false, 'Actions of the empty state that replaces the content region.'),
		prop('guardActionHref', 'string', false, 'Address of the button on the forbidden state.'),
		prop('errorTraceId', 'string | null', false, 'Trace identifier shown with the error state, when the route has one.'),
		prop('onRetry', '() => void', false, 'Called by the retry button of the error state.'),
		classProp
	],
	'litespec-wizard-page': [
		prop('title', 'string', true, 'Page heading, drawn in the header.'),
		prop('description', 'string', false, 'Supporting text under the title.'),
		prop('contract', 'WizardContract', true, 'The wizard form: its command, its fields in record order and the states it draws.'),
		prop('entryFormats', '{ money, moment }', true, 'The money and moment patterns of the entry point.'),
		prop('labels', 'WizardPageLabels', true, 'The page text: title, back link, previous and next, step list name, field text, review words, submit text, messages and the copy of each state.'),
		prop('steps', 'WizardPageStep[]', true, 'The steps in order, each with its id, its label and the names of the fields it asks. The last step is the review.'),
		prop('stepId', 'string', false, 'Bindable id of the current step. Unset or unknown, the page starts on its first step.'),
		prop('values', 'FormValues', false, 'Bindable draft of every answer, by field name.'),
		prop('errors', 'Record<string, string>', false, 'Messages from the route, by field name.'),
		prop('refusal', '{ field?, text }', false, 'A refused submit. Drawn beside its field when the step asks that field, otherwise in the summary.'),
		prop('state', 'TemplateState', false, 'The state drawn: ready, loading, submitting, refused, error or forbidden. Defaults to ready.'),
		prop('commands', 'TemplateCommand[]', false, 'Commands beside the step buttons, such as cancel.'),
		prop('options', 'Record<string, ComboboxOption[]>', false, 'Options of each reference field, by field name.'),
		prop('backHref', 'string', false, 'Address of the back link in the header.'),
		prop('alert', 'Snippet', false, 'Notice drawn above the step list.'),
		prop('readiness', 'Snippet', false, 'Readiness checklist drawn below the step list.'),
		prop('stepContent', 'Snippet<[stepId]>', false, 'Content of a step that asks no field.'),
		prop('review', 'Snippet', false, 'Replaces the answers of the review step.'),
		prop('onSubmit', '(values) => void | Promise<void>', true, 'Called by the final command once every step passes.'),
		classProp
	],
	'litespec-fact-list': [
		prop('facts', 'FactListItem[]', true, 'One fact each, in draw order: name, kind, label and value, with an optional change link (changeHref, or onChange with changeLabel).'),
		prop('entryFormats', '{ money, moment }', true, 'The money and moment patterns of the entry point.'),
		prop('choices', 'Record<fact, Record<value, string>>', false, 'Text of a status value by fact name; the value itself when absent.'),
		prop('tones', 'Record<fact, Record<value, StatusTone>>', false, 'Tone of a status value by fact name; neutral when absent.'),
		classProp
	],
	'litespec-detail-page': [
		prop('contract', 'DetailContract', true, 'The detail screen contract: the facts of the read query, each with its column kind.'),
		prop('entryFormats', 'DetailEntryFormats', true, 'The money and moment patterns of the entry point, which format the fact values.'),
		prop('labels', 'DetailPageLabels', true, 'Title, description, back link text, fact and value text, the fact names of the title and the status, status tones, and the copy of each state.'),
		prop('record', 'DetailRecord | null', false, 'The record drawn: the value of each fact name. Null draws no record.'),
		prop('state', 'TemplateState', false, 'The state drawn: ready, loading, not-found, forbidden, error or refused. Defaults to ready. A forced state from the address takes its place.'),
		prop('commands', 'TemplateCommand[]', false, 'The commands of the one command zone in the header. The primary command is filled. Drawn only with a record.'),
		prop('backHref', 'string', false, 'Link target of the back link and of the not-found action.'),
		prop('onRetry', '() => void', false, 'Called by the retry button of the error state.'),
		prop('detailHref', 'string', false, 'Canonical detail address of the selected record, linked from the master pane.'),
		prop('master', 'Snippet', false, 'The list beside the record. Given, the page is a master-detail page: the list is the aside of a Split.'),
		prop('narrowView', "'list' | 'detail' (bindable)", false, 'Pane shown on narrow containers when there is a master pane. Defaults to list.'),
		prop('onBackToList', '() => void', false, 'Called by the back to list button on narrow containers.'),
		prop('documentBody', 'Snippet', false, 'The record document: beside the facts on wide containers, below them on narrow ones. Absent when not given.'),
		prop('activity', 'Snippet', false, 'The activity of the record, drawn last. Absent when not given.'),
		classProp
	],
	'litespec-settings-page': [
	prop('contract', 'SettingsContract', true, 'The settings screen contract: one section per command in record order, each with its fields, and the states the screen declares. A section whose fields all save together sets saveAll.'),
	prop('entryFormats', 'FormEntryFormats', true, 'The money pattern of the entry point, which formats the amount under a money field.'),
	prop('labels', 'SettingsPageLabels', true, 'Title, description, back text, the rail label, the title, description, save, saving, saved and applying text of each section, the label, hint and choice text of each field, the money parts, the required and invalid sentences, the leave dialog and the copy of each state.'),
	prop('values', 'Record<sectionId, FormValues> (bindable)', false, 'The draft of each section, by section id and then field name. Each section gets an empty draft when none is given.'),
	prop('errors', 'Record<sectionId, Record<string, string>>', false, 'Messages from the route, by section id and then field name. Defaults to none.'),
	prop('refusals', 'Record<sectionId, { field?, text }>', false, 'The refusal of each section, set by the route before onSave or onChange returns. It sits beside the field it names, or above the fields when it names none. A refused draft stays changed.'),
	prop('state', 'TemplateState', false, 'ready, loading, submitting, refused, error or forbidden. Defaults to ready. A forced state from the address takes its place when the contract declares it.'),
	prop('commands', 'TemplateCommand[]', false, 'The commands of the one command zone in the header. The primary command is filled.'),
	prop('options', 'Record<string, ComboboxOption[]>', false, 'The options of each reference field, by field name.'),
	prop('backHref', 'string', false, 'Address of the back link in the header.'),
	prop('onSave', '(sectionId, values) => void | Promise<void>', true, 'Saves the draft of one section. The section is held while it runs. The route must not throw; it reports a refusal through refusals.'),
	prop('onChange', '(sectionId, name, value) => void | Promise<void>', true, 'Applies one boolean of a section that does not save all at once. The switch is held while it runs, and a rejected change reverts it.'),
	prop('guard', '(proceed) => void', false, 'An exported method. Runs proceed at once when no section is changed; otherwise asks to stay or leave, and runs proceed only on leave.'),
	prop('markSaved', '(sectionId) => void', false, 'An exported method. Takes the draft of one section as saved, so the guard stops asking for it until it changes again.'),
	classProp
	],
	'litespec-table-helpers': [
		prop('DataTableColumn', 'interface', true, 'Column definition consumed by the data table: id, header, kind, accessor or sortValue, cell, priority, hideable and defaultHidden flags, truncate or wrap, and summary functions.'),
		prop('DataTableColumnKind', "'money' | 'quantity' | 'date' | 'date-time' | 'status' | 'id' | 'text'", true, 'The kind of a column, taken from the type of the record field it shows. Money and quantity columns sum exact decimal text.'),
		prop('dataTableColumnKinds', 'readonly string[]', true, 'The seven column kinds as a list.'),
		prop('DataTableDensity', 'type', true, 'Row density values: compact, default, or comfortable.'),
		prop('DataTableSurface', 'type', true, 'Table surface values: ledger, framed, or plain.'),
		prop('DataTableColumnPriority', 'type', true, 'Column priority values: primary, secondary, or optional.'),
		prop('DataTableSortState', 'interface', true, 'One active sort key in priority order.'),
		prop('DataTableGroup', 'interface', true, 'One contiguous group of rows sharing a group key.'),
		prop('DataTableSubtotal', 'interface', true, 'Exact decimal subtotal of a group: a value function and a format function.'),
		prop('DataTableSummaryCell', 'interface', true, 'One rendered summary cell of a table footer.'),
		prop('DataTableRowAction', 'interface', true, 'One row action of a row action menu.'),
		prop('DecimalText', 'type', true, 'Exact decimal number written as text, with an optional minus sign and no rounding.'),
		prop('ChartSeries', 'interface', true, 'One named data series of a chart card.'),
		prop('FilterTab', 'interface', true, 'One tab of a table toolbar.'),
		prop('FacetOption', 'interface', true, 'One selectable option of a facet filter.'),
		prop('RangePreset', 'interface', true, 'One preset of a range filter.'),
		prop('CsvColumnSpec', 'interface', true, 'One column of a CSV export: header and value.'),
		prop('formatCellText', '(value) => string', false, 'Formats a cell value for display.'),
		prop('isSummableColumnKind', '(kind) => boolean', false, 'Whether a column kind can be summed: money and quantity only.'),
		prop('columnKindCellClass', '(kind) => string', false, 'Returns the alignment and figure classes of a cell from its column kind.'),
		prop('columnTruncates', '(column) => boolean', false, 'Whether a column truncates its cell text, from its kind and truncate or wrap flags.'),
		prop('columnPriorityClass', '(priority) => string', false, 'Returns container visibility classes for a priority tier.'),
		prop('columnVisibilityPriority', '(column) => priority', false, 'Returns the priority a column is hidden by as the container narrows.'),
		prop('defaultHiddenColumnIds', '(columns) => string[]', false, 'Ids of the columns that start hidden.'),
		prop('toggleHiddenColumn', '(current, columnId, columns) => string[]', false, 'Returns the hidden column ids with one column toggled.'),
		prop('sumDecimalText', '(values) => DecimalText', false, 'Sums exact decimal text without rounding.'),
		prop('compareDecimalText', '(a, b) => number', false, 'Compares two exact decimal texts.'),
		prop('compareTableValues', '(a, b) => number', false, 'Compares two cell values for sorting.'),
		prop('sortTableRows', '(rows, columns, sorting) => T[]', false, 'Sorts rows by the active sort keys.'),
		prop('groupTableRows', '(rows, getKey, getLabel, order, subtotal) => groups', false, 'Groups rows with optional subtotals.'),
		prop('computeSummaryCells', '(rows, columns) => cells', false, 'Computes footer summary cells for a row set.'),
		prop('rowActionMode', '(actionLists) => inline | menu', false, 'Decides one row action control for a whole table from the actions of all rows.'),
		prop('rowSelectLabel', '(selectRowLabel, rowText, rowId) => string', false, 'Accessible label of one row checkbox.'),
		prop('escapeCsvCell', '(raw) => string', false, 'Escapes one CSV cell and neutralizes spreadsheet formulas.'),
		prop('serializeCsv', '(rows, columns) => string', false, 'Serializes rows to CSV text.'),
		prop('downloadCsv', '(filename, content) => boolean', false, 'Downloads CSV text as a UTF-8 file with a BOM.'),
		prop('createClientTableQuery', '(options) => ClientTableQuery', false, 'Rune-backed client query for bounded in-memory datasets; from client-table-query.svelte.ts.')
	],
	'litespec-table-toolbar-helpers': [
		prop('RangeApplied', 'interface', true, 'An applied numeric range: exact decimal min and max, with null for an open bound.'),
		prop('RangeCheck', 'interface', true, 'The result of checking a range: the problem found with null range, or null problem with the normalized range.'),
		prop('RangeProblem', "'invalid-min' | 'invalid-max' | 'min-above-max'", true, 'Problem found in a range.'),
		prop('ToolbarFilterEntry', 'interface', true, 'One active filter of the toolbar, as input to deriveFilterChips.'),
		prop('FilterChipSpec', 'interface', true, 'One active filter chip derived from a filter entry.'),
		prop('OffsetPageState', 'interface', true, 'Page state of an offset-paged list.'),
		prop('CursorPageState', 'interface', true, 'Page state of a cursor-paged list.'),
		prop('normalizeRangeText', '(raw) => DecimalText | null', false, 'Normalizes range bound text to exact decimal text, or null when it is not a number.'),
		prop('checkRange', '(minText, maxText) => RangeCheck', false, 'Checks a range for invalid bounds and a minimum above the maximum.'),
		prop('clearedRange', '() => RangeApplied', false, 'The range with both bounds empty.'),
		prop('isInRange', '(value, range) => boolean', false, 'Whether a value lies inside an applied range.'),
		prop('deriveFilterChips', '(entries, hiddenFacetIds) => FilterChipSpec[]', false, 'Derives the active filter chips from the toolbar filters.'),
		prop('groupFilteredRows', '(filteredRows, getKey, getLabel, order) => groups', false, 'Groups the filtered rows by a key.'),
		prop('offsetPageState', '(totalCount, pageSize, pageIndex) => OffsetPageState', false, 'Page state of an offset-paged list.'),
		prop('cursorPageState', '(history, nextCursor) => CursorPageState', false, 'Page state of a cursor-paged list.'),
		prop('facetOptionsFor', '(values, counts) => FacetOption[]', false, 'Builds the facet options of a column from its values and counts.')
	],
	'litespec-shell-helpers': [
		prop('appShellContextKey', 'string', true, 'Key of the context the shell provides to its items.'),
		prop('NavEntry', 'interface', true, 'The fields the shell rules read from a navigation item: label, href, active, count, attention and children.'),
		prop('currentEntryIndex', '(entries, currentPath) => number', false, 'Index of the entry whose href is the longest match of currentPath; without currentPath, the first entry with active set.'),
		prop('rolledUpCount', '(item) => number | undefined', false, 'Count a parent shows: its own badgeCount, else the sum of its children counts; undefined when zero.'),
		prop('rolledUpAttention', '(item) => boolean', false, 'Whether a parent shows attention: its own flag, else any child with attention.'),
		prop('hasCount', '(count) => boolean', false, 'Whether a count is set and above zero.')
	],
	'litespec-overlay-helpers': [
		prop('confirmNameMatches', '(expected, typed) => boolean', false, 'Whether the typed name matches the required name; always true when no name is required.'),
		prop('outsideClickDismisses', '(variant, pending) => boolean', false, 'Whether an outside click dismisses a confirm dialog: never for a destructive confirm, and never while pending.'),
		prop('isCompanionBusy', '(pending, inFlight, hasActiveStatus) => boolean', false, 'Whether the companion sheet is busy: pending, in flight, or with an active status.'),
		prop('isPaletteToggle', '(event) => boolean', false, 'Whether a key event is the Mod+K palette toggle.'),
		prop('isBrowserReservedShortcut', '(tokens) => boolean', false, 'Whether a shortcut is owned by the browser or by the palette, so it is not displayed.'),
		prop('DetailDrawerSize', "'sm' | 'md' | 'lg'", true, 'Drawer width values.'),
		prop('detailDrawerSizeClass', '(size) => string', false, 'Returns the width classes of a drawer size.')
	],
	'litespec-combobox-helpers': [
		prop('canClearValue', '(clearable, disabled, loading, value) => boolean', false, 'Whether the clear button is offered: clearable, enabled, not loading, and a value is selected.'),
		prop('hasErrorMessage', '(error) => boolean', false, 'Whether an error message is set and non-empty.'),
		prop('ToggleSelectionResult', 'interface', true, 'The selection after one toggle, and whether the toggle was refused by the maximum.'),
		prop('toggleSelection', '(values, value, maxSelected) => ToggleSelectionResult', false, 'Toggles one value in a multi-select, refusing a new value past maxSelected.'),
		prop('lastRemovableValue', '(values, isLocked) => string | undefined', false, 'The last selected value that can be removed by Backspace.')
	],
	'litespec-chart-helpers': [
		prop('safeSharePercent', '(value) => number', false, 'Clamps a share to 0 through 100; a non-finite value becomes 0.'),
		prop('breakdownBarWidth', '(value) => number', false, 'Width of a breakdown bar as a percentage.'),
		prop('shareText', '(value) => string', false, 'Formats a share as a percentage with one decimal place.'),
		prop('shareBarLabel', '(value, ofTotalLabel) => string', false, 'Accessible label of a breakdown bar: the share text and the of-total label.'),
		prop('hasErrorText', '(error) => boolean', false, 'Whether an error text is set and non-empty.'),
		prop('ComparisonLike', 'interface', true, 'The fields a metric comparison exposes to the helpers: figure, label, trend and tone.'),
		prop('comparisonTone', '(comparison) => StatusTone', false, 'Tone of a comparison; neutral when it has none.'),
		prop('comparisonFigure', '(comparison) => string', false, 'Trimmed figure text of a comparison; throws when the figure is empty.'),
		prop('selectGroupValue', '(options, value, current) => T', false, 'Returns the option equal to value, else the current value.'),
		prop('chartTextAlternative', '(title, seriesLabels) => string', false, 'Text alternative of a chart: the title, then the series labels; the title alone when there are no series.'),
		prop('QueueRowLike', 'interface', true, 'The fields a queue row exposes to the helpers.'),
		prop('queueReservedSlots', '(items) => { ... }', false, 'Whether any queue row has an amount and whether any has actions, so the columns stay aligned.'),
		prop('effectiveSectionId', '(sectionIds, activeId) => string', false, 'The active section id, falling back to the first section when activeId is unknown.'),
		prop('rowActionVariant', "(variant) => 'ghost' | 'outline'", false, 'Style of a single row action; defaults to ghost.'),
		prop('rowActionShowsArrow', '(variant, showArrow) => boolean', false, 'Whether a single row action shows a trailing arrow.'),
		prop('splitRowActions', '(actions) => { ... }', false, 'Splits row actions into the first row action and the menu of the rest.')
	],
	'litespec-fact-list-helpers': [
		prop('factTextOf', '(kind, value, formats) => string', false, 'Text of a fact value that is not a status: money in its pattern, a moment and a day by kind, other values as they are.'),
		prop('rawTextOf', '(value) => string', false, 'Plain text of a value, for looking up a status choice or tone; empty for no value.'),
		prop('isNoFactValue', '(value) => boolean', false, 'Whether a fact draws a dash: no value or an empty text. False and zero are values.')
	],
	'litespec-workflow-helpers': [
		prop('stepFieldsOf', '(fields, names) => FormField[]', false, 'The fields a step asks, in record order.'),
		prop('stepIndexOf', '(steps, id) => number', false, 'Index of the step with the id, or 0 when none has it.'),
		prop('firstStepWithErrorOf', '(steps, errors) => number', false, 'Index of the first step that asks a field with an error, or -1.'),
		prop('reviewFactsOf', '(input) => FactListItem[]', false, 'One fact for each field of every step before the last, each with a change action to its step.'),
		prop('tabCountText', '(item) => string | undefined', false, 'Count text of an underline tab: countText, else the count as text.'),
		prop('resolveWizardStatus', '(step, index, total, currentStep, finished) => WizardStepStatus', false, 'Status of a wizard step: its explicit status, else one derived from the current step and the finished flag.'),
		prop('stepProgressPercent', '(statuses, finished) => number', false, 'Percentage of steps complete or skipped; 100 when the wizard is finished with no error step.'),
		prop('readinessPercent', '(completedCount, totalCount) => number', false, 'Percentage of readiness steps complete.'),
		prop('pillToChip', '(pill, bannerTone) => AttentionChipItem', false, 'Maps an action banner pill to an attention chip; a pill without a tone takes the banner tone.')
	],
	'litespec-date-input-helpers': [
		prop('TypedValueState', "'empty' | 'valid' | 'invalid'", true, 'State of the text typed into a date input: empty, valid, or invalid.'),
		prop('strictCalendarDate', '(year, month, day) => CalendarDate | undefined', false, 'A calendar date, or undefined when the day or month is impossible.'),
		prop('parseIsoDate', '(iso) => CalendarDate | undefined', false, 'Parses an ISO YYYY-MM-DD string.'),
		prop('localeIsDayFirst', '(activeLocale) => boolean', false, 'Whether the locale types the day before the month.'),
		prop('dateFormatPattern', '(activeLocale) => string', false, 'Format pattern shown as the hint for the locale.'),
		prop('parseTypedDate', '(raw, preferDayFirst) => CalendarDate | undefined', false, 'Parses the text a user typed into a date.'),
		prop('isWithinBounds', '(date, minDate, maxDate) => boolean', false, 'Whether a date lies inside the minimum and maximum.'),
		prop('formatTypedDate', '(date, activeLocale, preferDayFirst) => string', false, 'Formats a date as the user types it.'),
		prop('typedValueState', '(value, preferDayFirst, minDate, maxDate) => TypedValueState', false, 'State of the typed text: empty, valid or invalid.'),
		prop('stepTypedDate', '(base, days, minDate, maxDate) => CalendarDate | undefined', false, 'Moves a date by a number of days; undefined when there is no base date.'),
		prop('calendarSelectionIso', '(next) => string | undefined', false, 'ISO string of a calendar selection.'),
		prop('orderRange', '(start, end) => { start, end }', false, 'Orders a start and end date so the start is not after the end, and reports whether they were swapped.')
	],
	'litespec-layout-list-detail-helpers': [
		prop('MasterDetailPaneState', "'hidden' | 'empty' | 'selected'", true, 'State of the detail pane of a detail page.'),
		prop('showsPager', '(totalCount, pageSize) => boolean', false, 'Whether a list shows its pager: only when its rows need more than one page. A page size of null (paging mode none) never shows one.'),
		prop('masterDetailPaneState', '(hasDetail, hasSelection) => MasterDetailPaneState', false, 'State of the detail pane of a detail page from whether it has a master pane and whether a record is selected.'),
		prop('factsToShow', '(facts, shownInHeader) => facts', false, 'The facts a detail page lists: the facts its header does not show.')
	],
	'litespec-layout-helpers': [
		prop('gapClass', 'Record<GapRole, string>', false, 'Gap role to the spacing class: tight, group, section, page.'),
		prop('justifyClass', 'Record<JustifyRole, string>', false, 'Justify role to the flex class: start, center, end, between.'),
		prop('gridMinClass', 'Record<GridMin, string>', false, 'Grid minimum item width to the auto-fit track class.'),
		prop('splitColumnsClass', '(side, width) => string', false, 'Split aside side and width to the container-query column class.'),
		prop('splitMainPlacementClass', 'Record<AsideSide, string>', false, 'Places the main column second when the aside starts.'),
		prop('splitAsidePlacementClass', 'Record<AsideSide, string>', false, 'Places the aside first when it starts.'),
		prop('measureClass', 'Record<MeasureRole, string>', false, 'Section measure to the text width class: prose or form.'),
		prop('headingLevelForDepth', '(depth) => HeadingLevel', false, 'Heading level of a Section at a nesting depth: h2 at depth 1, h6 at most.')
	],
	'litespec-layout-flow-helpers': [
		prop('wizardIsLastStep', '(currentStep, stepCount, finished) => boolean', false, 'Whether the wizard is on its last step.'),
		prop('wizardShowsBack', '(currentStep, hasBack, showBackOnFirstStep) => boolean', false, 'Whether the back button is shown.'),
		prop('wizardSubmitLabel', '(submitting, submitLabel, submitPendingLabel) => string', false, 'Label of the submit button, showing the pending label while submitting.'),
		prop('wizardCompletedCount', '(completedCount, stepCount) => number', false, 'Completed count clamped to 0 through the step count.'),
		prop('settingsSectionAnchorOf', '(sectionId) => string', false, 'The DOM id of a settings section, made from its use case id, so the rail can link to it.'),
		prop('settingsChangedIds', '(sections, saved, values) => string[]', false, 'The sections whose draft differs from its saved value. A switch that applies at once does not count.'),
		prop('settingsHasSave', '(section) => boolean', false, 'Whether a settings section draws a Save button: it saves all its fields, or it has a field that is not a switch.'),
		prop('homeHasAttention', '(chipCount, hasAction) => boolean', false, 'Whether the home page shows the attention row: any chip or an action.'),
		prop('attentionChipsWithoutLink', '(items) => string[]', false, 'Ids of attention chips with a count text but neither href nor onSelect.')
	]
};

export function propsFor(slug: string): readonly PropSummary[] {
	return propSummaries[slug] ?? [];
}
