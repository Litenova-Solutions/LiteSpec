/** The context key that AppShell sets and ShellAuth reads, so the auth shell draws a div inside the shell. */
export const appShellContextKey = 'litespec.app-shell';

/** The fields the shell rules read from a navigation item. */
export interface NavEntry {
	href?: string;
	active?: boolean;
	badgeCount?: number;
	attention?: boolean;
	children?: NavEntry[];
}

/** A path without trailing slashes; the root path stays as it is. */
function normalizePath(path: string): string {
	return path === '/' ? path : path.replace(/\/+$/, '');
}

/**
 * The length of the href when it matches the current path, or -1 when it does
 * not. An href matches the same path, or a path nested under it on a segment
 * boundary. The root href matches only the root path.
 */
function matchedLength(href: string, currentPath: string): number {
	const target = normalizePath(href);
	const path = normalizePath(currentPath);
	if (target === '') {
		return -1;
	}
	if (path === target) {
		return target.length;
	}
	if (target !== '/' && path.startsWith(`${target}/`)) {
		return target.length;
	}
	return -1;
}

/**
 * The index of the one current navigation entry, or -1 when none is current.
 *
 * With no current path, the current entry is the first one with `active` set.
 * With a current path, the current entry is the entry whose href matches the path
 * most specifically (the longest href); when two entries share that href, the
 * first one wins. Entries without an href never match a path, and a path
 * overrides the `active` flags.
 */
export function currentEntryIndex<T extends NavEntry>(entries: readonly T[], currentPath?: string): number {
	if (currentPath === undefined) {
		return entries.findIndex((entry) => entry.active === true);
	}
	let index = -1;
	let longest = -1;
	entries.forEach((entry, position) => {
		if (entry.href === undefined) {
			return;
		}
		const length = matchedLength(entry.href, currentPath);
		if (length > longest) {
			index = position;
			longest = length;
		}
	});
	return index;
}

/** The count a collapsed parent shows: its own count, else the sum of its children's counts, else none. */
export function rolledUpCount(item: NavEntry): number | undefined {
	if (item.badgeCount != null) {
		return item.badgeCount;
	}
	const sum = item.children?.reduce((total, child) => total + (child.badgeCount ?? 0), 0) ?? 0;
	return sum > 0 ? sum : undefined;
}

/** The attention a collapsed parent shows: its own flag, else whether any child has attention. */
export function rolledUpAttention(item: NavEntry): boolean {
	if (item.attention != null) {
		return item.attention;
	}
	return item.children?.some((child) => child.attention === true) ?? false;
}

/** Whether a count badge shows: a count above zero. */
export function hasCount(count: number | undefined): count is number {
	return count != null && count > 0;
}
