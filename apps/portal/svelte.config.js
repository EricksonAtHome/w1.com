import adapter from '@sveltejs/adapter-node';
import { vitePreprocess } from '@sveltejs/vite-plugin-svelte';

/** Analytics a product may switch on in its settings; nothing else may load scripts. */
const analytics = {
  script: ['https://plausible.io', 'https://www.googletagmanager.com'],
  connect: ['https://plausible.io', 'https://www.google-analytics.com', 'https://region1.google-analytics.com', 'https://www.googletagmanager.com']
};

/** @type {import('@sveltejs/kit').Config} */
const config = {
  preprocess: vitePreprocess(),
  kit: {
    adapter: adapter(),
    csp: {
      mode: 'auto',
      directives: {
        'default-src': ['self'],
        'script-src': ['self', ...analytics.script],
        'connect-src': ['self', ...analytics.connect],
        'img-src': ['self', 'data:', 'https:'],
        'style-src': ['self', 'unsafe-inline'],
        'font-src': ['self', 'https://fonts.gstatic.com'],
        'frame-ancestors': ['none'],
        'base-uri': ['self'],
        'form-action': ['self'],
        'object-src': ['none']
      }
    }
  }
};

export default config;
