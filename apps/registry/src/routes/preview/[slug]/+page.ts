import type { EntryGenerator, PageLoad } from './$types';

export const prerender = true;

export const entries: EntryGenerator = async () => {
	const { PREVIEW_SLUGS } = await import('#lib/catalog.js');
	return PREVIEW_SLUGS.map((slug) => ({ slug }));
};

export const load: PageLoad = async ({ params }) => {
	const catalog = await import('#lib/catalog.js');
	if (!catalog.isPreviewSlug(params.slug)) {
		const { error } = await import('@sveltejs/kit');
		error(404, `Unknown registry block preview: ${params.slug}`);
	}
	return {
		slug: params.slug,
		title: catalog.itemOfSlug(params.slug)?.title ?? params.slug
	};
};
