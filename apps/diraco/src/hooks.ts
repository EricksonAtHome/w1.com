import type { Reroute } from '@sveltejs/kit';
import { isArabicPath, stripLanguage } from '$lib/language';

/** /ar/about shows the same page as /about, in Arabic (the language is read from the URL in hooks.server.ts). */
export const reroute: Reroute = ({ url }) => (isArabicPath(url.pathname) ? stripLanguage(url.pathname) : undefined);
