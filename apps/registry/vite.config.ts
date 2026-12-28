import adapter from '@sveltejs/adapter-static';
import { sveltekit } from '@sveltejs/kit/vite';
import { vitePreprocess } from '@sveltejs/vite-plugin-svelte';
import tailwindcss from '@tailwindcss/vite';
import path from 'node:path';
import { defineConfig } from 'vite';

const rawBase = process.env.PUBLIC_REGISTRY_BASE ?? '';
const base: '' | `/${string}` = rawBase.startsWith('/') ? `/${rawBase.slice(1)}` : '';
const nm = path.resolve(import.meta.dirname, 'node_modules');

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
			},
			prerender: {
				// The Pages gallery draws the product shell, whose navigation links are stand-in
				// anchors with no target, so only the gallery is exempt from the missing-id check.
				handleMissingId: ({ path, message }) => {
					if (!path.startsWith(`${base}/pages/`)) throw new Error(message);
				}
			}
		})
	],
	resolve: {
		alias: [
			{ find: '#lib', replacement: path.resolve(import.meta.dirname, 'src/lib') },
			{ find: '#blocks', replacement: path.resolve(import.meta.dirname, '../../registry/blocks') },
			{ find: /^@lucide\/svelte\/icons\/(.+)$/, replacement: path.join(nm, '@lucide/svelte/dist/icons/$1.js') },
			{ find: '@lucide/svelte', replacement: path.join(nm, '@lucide/svelte/dist/lucide-svelte.js') },
			{ find: 'mode-watcher', replacement: path.join(nm, 'mode-watcher/dist/index.js') },
			{ find: 'layerchart', replacement: path.join(nm, 'layerchart/dist/index.js') },
			{ find: 'bits-ui', replacement: path.join(nm, 'bits-ui/dist/index.js') },
			{ find: 'svelte-sonner', replacement: path.join(nm, 'svelte-sonner/dist/index.js') },
			{ find: '@internationalized/date', replacement: path.join(nm, '@internationalized/date/dist/import.mjs') }
		]
	},
	server: {
		fs: {
			allow: [path.resolve(import.meta.dirname, '../..')]
		}
	}
});
