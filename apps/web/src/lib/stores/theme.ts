import { writable } from 'svelte/store';
import { browser } from '$app/environment';

export type Theme = 'light' | 'dark' | 'system';

function createThemeStore() {
  const initialTheme: Theme = browser
    ? ((localStorage.getItem('arabicdiraco_theme') as Theme) || 'light')
    : 'light';

  const { subscribe, set } = writable<Theme>(initialTheme);

  function applyTheme(theme: Theme) {
    if (!browser) return;

    localStorage.setItem('arabicdiraco_theme', theme);
    document.cookie = `arabicdiraco_theme=${theme}; path=/; max-age=31536000; SameSite=Lax`;

    const isDark =
      theme === 'dark' ||
      (theme === 'system' && window.matchMedia('(prefers-color-scheme: dark)').matches);

    if (isDark) {
      document.documentElement.classList.add('dark');
    } else {
      document.documentElement.classList.remove('dark');
    }
  }

  return {
    subscribe,
    set: (theme: Theme) => {
      set(theme);
      applyTheme(theme);
    },
    toggle: () => {
      const current = browser ? (localStorage.getItem('arabicdiraco_theme') as Theme) || 'system' : 'system';
      const next: Theme = current === 'dark' ? 'light' : 'dark';
      set(next);
      applyTheme(next);
    },
    init: () => {
      if (browser) {
        applyTheme(initialTheme);
        window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', () => {
          const current = (localStorage.getItem('arabicdiraco_theme') as Theme) || 'system';
          if (current === 'system') applyTheme('system');
        });
      }
    }
  };
}

export const themeStore = createThemeStore();
