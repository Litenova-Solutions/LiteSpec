// The Pages gallery: one golden page per entry, drawn inside the real shell.
// A route reads its slug from here, and the page reads its state and theme
// from the address, so a golden is one URL per state and theme.

export const GALLERY_STATES = ['ready', 'empty', 'error'] as const;
export type GalleryState = (typeof GALLERY_STATES)[number];

export const GALLERY_THEMES = ['light', 'dark'] as const;
export type GalleryTheme = (typeof GALLERY_THEMES)[number];

export interface GalleryEntry {
	slug: string;
	title: string;
	archetype: 'custom';
	states: readonly GalleryState[];
}

export const GALLERY_ENTRIES: readonly GalleryEntry[] = [
	{
		slug: 'custom-expense-overview',
		title: 'Expense overview',
		archetype: 'custom',
		states: GALLERY_STATES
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
 * Reads the state from the address. A missing or unknown value reads as ready.
 * @param value the state query value, or null when absent.
 * @returns the state the page draws.
 */
export function galleryStateOf(value: string | null): GalleryState {
	return GALLERY_STATES.find((state) => state === value) ?? 'ready';
}

/**
 * Reads the theme from the address. A missing or unknown value reads as light.
 * @param value the theme query value, or null when absent.
 * @returns the theme the page draws.
 */
export function galleryThemeOf(value: string | null): GalleryTheme {
	return value === 'dark' ? 'dark' : 'light';
}
