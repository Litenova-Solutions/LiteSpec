import type { PageLoad } from './$types';

export const prerender = true;

export const load: PageLoad = async () => {
	const catalog = await import('#lib/catalog.js');
	const items = catalog.registryItems.map((item) => ({
		...item,
		category: catalog.categoryOf(item),
		categoryLabel: catalog.categoryLabel(catalog.categoryOf(item)),
		shadcnCommand: catalog.shadcnAddCommand(item),
		litespecCommand: catalog.litespecAddCommand(item),
		props: catalog.propsFor(item.name)
	}));
	return {
		items,
		categories: catalog.registryCategories,
		total: catalog.registryItems.length
	};
};
