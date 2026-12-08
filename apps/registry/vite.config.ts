import adapter from '@sveltejs/adapter-static';
import { sveltekit } from '@sveltejs/kit/vite';
import { vitePreprocess } from '@sveltejs/vite-plugin-svelte';
import tailwindcss from '@tailwindcss/vite';
import path from 'node:path';
import { defineConfig } from 'vite';

const rawBase = process.env.PUBLIC_REGISTRY_BASE ?? '';
const base: '' | `/${string}` = rawBase.startsWith('/') ? `/${rawBase.slice(1)}` : '';

export default defineConfig({
	plugins: [
		tailwindcss(),
		sveltekit({
			adapter: adapter({
				pages: 'build',
				assets: 'build',
				fallback: undefined,
				precompress: false,
				strict: true
			}),
			preprocess: vitePreprocess(),
			paths: {
				base
			}
		})
	],
	resolve: {
		alias: {
			'#lib': path.resolve(import.meta.dirname, 'src/lib'),
			'#blocks': path.resolve(import.meta.dirname, '../../registry/blocks')
		}
	},
	server: {
		fs: {
			allow: [path.resolve(import.meta.dirname, '../..')]
		}
	}
});
