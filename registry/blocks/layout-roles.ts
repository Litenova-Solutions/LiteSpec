// Pure maps for the layout primitives (Stack, Cluster, Grid, Split, Section).
// Each class string is written out in full so Tailwind can see it: a class
// built at run time would not be generated.

export type GapRole = 'tight' | 'group' | 'section' | 'page';
export type JustifyRole = 'start' | 'center' | 'end' | 'between';
export type GridMin = 'xs' | 'sm' | 'md' | 'lg';
export type AsideSide = 'start' | 'end';
export type AsideWidth = 'sm' | 'md' | 'lg';
export type MeasureRole = 'prose' | 'form';
export type HeadingLevel = 2 | 3 | 4 | 5 | 6;

// The spacing roles from the L0 tokens in app.css (--spacing-tight and so on).
export const gapClass: Record<GapRole, string> = {
	tight: 'gap-tight',
	group: 'gap-group',
	section: 'gap-section',
	page: 'gap-page'
};

export const justifyClass: Record<JustifyRole, string> = {
	start: 'justify-start',
	center: 'justify-center',
	end: 'justify-end',
	between: 'justify-between'
};

// Minimum item width of a Grid. Each value is the width one item needs to
// stay readable at the stated content: xs 10rem (160px) holds a figure and
// its label, sm 14rem (224px) a short form field, md 18rem (288px) a card
// with a heading and a line of text, lg 24rem (384px) a panel that holds a
// small table or chart. min(100%, ...) keeps one item inside a narrow
// container instead of overflowing it.
export const gridMinClass: Record<GridMin, string> = {
	xs: 'grid-cols-[repeat(auto-fit,minmax(min(100%,10rem),1fr))]',
	sm: 'grid-cols-[repeat(auto-fit,minmax(min(100%,14rem),1fr))]',
	md: 'grid-cols-[repeat(auto-fit,minmax(min(100%,18rem),1fr))]',
	lg: 'grid-cols-[repeat(auto-fit,minmax(min(100%,24rem),1fr))]'
};

// Split puts the aside beside the main column from the @lg container width
// (32rem) up, and stacks both below it. The aside column is 16rem, 20rem or
// 24rem wide; the main column takes the rest.
const splitColumns: Record<AsideSide, Record<AsideWidth, string>> = {
	end: {
		sm: '@lg:grid-cols-[minmax(0,1fr)_16rem]',
		md: '@lg:grid-cols-[minmax(0,1fr)_20rem]',
		lg: '@lg:grid-cols-[minmax(0,1fr)_24rem]'
	},
	start: {
		sm: '@lg:grid-cols-[16rem_minmax(0,1fr)]',
		md: '@lg:grid-cols-[20rem_minmax(0,1fr)]',
		lg: '@lg:grid-cols-[24rem_minmax(0,1fr)]'
	}
};

export function splitColumnsClass(side: AsideSide, width: AsideWidth): string {
	return splitColumns[side][width];
}

// With the aside at the start, both columns are placed explicitly, the main
// column second and the aside first, on the same row.
export const splitMainPlacementClass: Record<AsideSide, string> = {
	end: '',
	start: '@lg:col-start-2 @lg:row-start-1'
};

export const splitAsidePlacementClass: Record<AsideSide, string> = {
	end: '',
	start: '@lg:col-start-1 @lg:row-start-1'
};

export const measureClass: Record<MeasureRole, string> = {
	prose: 'max-w-prose',
	form: 'max-w-form-body'
};

// A top-level Section (depth 1) titles its region with an h2, because the
// route template owns the page h1. Each nested Section goes one level down
// and the last level is h6.
export function headingLevelForDepth(depth: number): HeadingLevel {
	const level = Math.min(6, Math.max(2, depth + 1));
	return level as HeadingLevel;
}
