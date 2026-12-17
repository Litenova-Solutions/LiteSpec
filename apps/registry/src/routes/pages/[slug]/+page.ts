import { GALLERY_SLUGS } from '#lib/pages/gallery.js';

export const prerender = true;

export const entries = () => GALLERY_SLUGS.map((slug) => ({ slug }));
