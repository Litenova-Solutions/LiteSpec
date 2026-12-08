import { defineConfig } from 'vitest/config';
import { svelte } from '@sveltejs/vite-plugin-svelte';
import path from 'node:path';

export default defineConfig({
	plugins: [svelte()],
	resolve: {
		alias: {
			'#lib': path.resolve(import.meta.dirname, 'src/lib'),
			'#blocks': path.resolve(import.meta.dirname, '../../registry/blocks')
		}
	},
	test: {
		environment: 'node',
		include: ['src/**/*.test.ts']
	}
});
