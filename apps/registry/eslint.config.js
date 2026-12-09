import litespec from '@litespec/eslint-plugin';

export default [
	{
		ignores: ['.svelte-kit/**', 'build/**', 'src/lib/components/ui/**', 'src/lib/hooks/**']
	},
	...litespec.configs.recommended
];
