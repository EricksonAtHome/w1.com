import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

// Every DIRACO product site shows the same logo, wordmark, browser-tab icon and log-in picture as the main site.
// The portal keeps its own copies (each app serves its own static files); this test fails when they drift apart.
const files = ['brand/arabic-diraco-logo.svg', 'favicon.svg', 'favicon.ico', 'apple-touch-icon.png', 'icons/user.png'];
const read = (app: string, file: string) => readFileSync(fileURLToPath(new URL(`../../../${app}/static/${file}`, import.meta.url)));

describe('shared DIRACO logo', () => {
  it.each(files)('%s is the same as on the main site', (file) => {
    expect(read('portal', file).equals(read('web', file))).toBe(true);
  });
});
