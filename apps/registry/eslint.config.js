import litespec from '@litespec/eslint-plugin';

// The lint script runs ESLint from the repository root, so the config base
// covers both apps/registry/src and registry/blocks. The plugin's recommended
// patterns are written for an app folder, so they are anchored here to
// apps/registry/. The UI Registry items in registry/blocks take the app
// parsers and the block rules.
/** @param {readonly (string | readonly string[])[]} patterns */
const anchor = (patterns) => patterns.map((pattern) => `apps/registry/${pattern}`);

const recommended = litespec.configs.recommended.map((entry) => ({
	...entry,
	...(entry.files && { files: anchor(entry.files) }),
	...(entry.ignores && { ignores: anchor(entry.ignores) })
}));

const [svelteFiles = {}, typescriptFiles = {}] = recommended;

export default [
	{
		ignores: anchor(['.svelte-kit/**', 'build/**', 'src/lib/components/ui/**', 'src/lib/hooks/**'])
	},
	...recommended,
	{
		files: ['registry/blocks/**/*.svelte'],
		languageOptions: svelteFiles.languageOptions
	},
	{
		files: ['registry/blocks/**/*.ts'],
		languageOptions: typescriptFiles.languageOptions
	},
	{
		files: ['registry/blocks/**/*.{svelte,ts}'],
		plugins: { '@litespec': litespec },
		rules: {
			'@litespec/no-raw-color': 'error',
			'@litespec/no-iso-date-constructor': 'error',
			'@litespec/no-style-element': 'error',
			'@litespec/no-unpaired-overflow-x': 'error',
			'@litespec/no-sm-container-in-blocks': 'error',
			'@litespec/block-imports': 'error',
			'@litespec/logical-direction': 'error',
			'@litespec/no-block-outer-margin': 'error',
			'@litespec/block-chrome': 'error'
		}
	},
	{
		files: ['apps/registry/src/**/*.{svelte,ts}'],
		plugins: { '@litespec': litespec },
		rules: {
			'@litespec/logical-direction': 'error'
		}
	},
	{
		// A unit test states the expected value of a color the code reads as data, such as a tenant theme.
		files: ['apps/registry/src/**/*.test.ts'],
		plugins: { '@litespec': litespec },
		rules: {
			'@litespec/no-raw-color': 'off'
		}
	},
	{
		files: ['apps/registry/src/routes/**'],
		plugins: { '@litespec': litespec },
		rules: {
			'@litespec/route-imports': ['error', { allow: ['#lib/catalog.js', '#lib/demos/index.js', '#lib/pages/PagesIndex.svelte', '#lib/pages/GalleryPage.svelte', '#lib/pages/gallery.js'] }],
			// The routes here draw the UI Registry Preview itself, not a product page, so the
			// layout vocabulary of a product route does not apply to them.
			'@litespec/route-layout-vocabulary': 'off'
		}
	}
];
