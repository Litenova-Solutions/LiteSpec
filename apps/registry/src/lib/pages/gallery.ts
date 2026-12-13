// The Pages gallery: one golden page per entry, drawn inside the real shell.
// A route reads its slug from here, and the page reads its state and theme
// from the address, so a golden is one URL per state and theme. Each entry
// declares the states it draws; a state it does not declare reads as ready.

// The display state tokens of the screen record, plus ready for the page drawing its data.
export const GALLERY_STATES = [
	'ready',
	'loading',
	'empty',
	'first-use',
	'no-results',
	'not-found',
	'forbidden',
	'error',
	'submitting',
	'refused'
] as const;
export type GalleryState = (typeof GALLERY_STATES)[number];

export const GALLERY_THEMES = ['light', 'dark'] as const;
export type GalleryTheme = (typeof GALLERY_THEMES)[number];

// The archetypes that have a gallery page. A page template adds its archetype here with its page.
export type GalleryArchetype = 'custom' | 'detail' | 'form' | 'home' | 'list';

// The product whose shell, navigation and seeded copy a page draws: the Claimwick expense product or the library product.
export type GalleryProduct = 'claimwick' | 'library';

export interface GalleryEntry {
	slug: string;
	product: GalleryProduct;
	// The navigation item the page sits under, and the breadcrumb labels after Home.
	current: string;
	trail: readonly string[];
	title: string;
	archetype: GalleryArchetype;
	states: readonly GalleryState[];
}

export const GALLERY_ENTRIES: readonly GalleryEntry[] = [
	{
		slug: 'custom-expense-overview',
		product: 'claimwick',
		current: '#expenses',
		trail: ['Expenses'],
		title: 'Expense overview',
		archetype: 'custom',
		states: ['ready', 'empty', 'error']
	},
	{
		slug: 'list-expenses',
		product: 'claimwick',
		current: '#expenses',
		trail: ['Expenses'],
		title: 'Expense list',
		archetype: 'list',
		states: ['ready', 'first-use', 'error']
	},
	{
		slug: 'home-expenses',
		product: 'claimwick',
		current: '#home',
		trail: [],
		title: 'Home',
		archetype: 'home',
		states: ['ready', 'empty', 'error']
	},
	{
		slug: 'detail-expense',
		product: 'claimwick',
		current: '#expenses',
		trail: ['Expenses', 'EXP-1042'],
		title: 'Expense record',
		archetype: 'detail',
		states: ['ready', 'not-found', 'error']
	},
	{
		slug: 'new-expense',
		product: 'claimwick',
		current: '#new-expense',
		trail: ['New expense'],
		title: 'New expense',
		archetype: 'form',
		states: ['ready', 'refused', 'error']
	}
];

export const GALLERY_SLUGS: readonly string[] = GALLERY_ENTRIES.map((entry) => entry.slug);

/**
 * Finds a gallery entry by its slug.
 * @param slug the slug from the address.
 * @returns the entry, or undefined when no entry has the slug.
 */
export function galleryEntryOf(slug: string): GalleryEntry | undefined {
	return GALLERY_ENTRIES.find((entry) => entry.slug === slug);
}

/**
 * Reads the state from the address for an entry. A missing value, or one the entry does not declare, reads as ready.
 * @param value the state query value, or null when absent.
 * @param entry the entry the page draws.
 * @returns the state the page draws.
 */
export function galleryStateOf(value: string | null, entry: GalleryEntry): GalleryState {
	return entry.states.find((state) => state === value) ?? 'ready';
}

/**
 * Reads the theme from the address. A missing or unknown value reads as light.
 * @param value the theme query value, or null when absent.
 * @returns the theme the page draws.
 */
export function galleryThemeOf(value: string | null): GalleryTheme {
	return value === 'dark' ? 'dark' : 'light';
}
