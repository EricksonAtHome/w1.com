import { describe, it, expect, beforeEach } from 'vitest';
import { get } from 'svelte/store';
import { themeStore } from '../../src/lib/stores/theme';

describe('themeStore', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it('updates and persists theme on set', () => {
    themeStore.set('dark');
    expect(get(themeStore)).toBe('dark');
    expect(localStorage.getItem('arabicdiraco_theme')).toBe('dark');
    expect(document.documentElement.classList.contains('dark')).toBe(true);

    themeStore.set('light');
    expect(get(themeStore)).toBe('light');
    expect(localStorage.getItem('arabicdiraco_theme')).toBe('light');
    expect(document.documentElement.classList.contains('dark')).toBe(false);
  });

  it('toggles theme between dark and light', () => {
    themeStore.set('dark');
    expect(get(themeStore)).toBe('dark');

    themeStore.toggle();
    expect(get(themeStore)).toBe('light');

    themeStore.toggle();
    expect(get(themeStore)).toBe('dark');
  });
});
