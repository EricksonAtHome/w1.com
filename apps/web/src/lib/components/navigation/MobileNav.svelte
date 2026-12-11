<script lang="ts">
  import { page } from '$app/stores';
  import { playerStore } from '$lib/stores/player';

  export let user: any = null;

  $: items = [
    { label: 'Home', href: '/', icon: 'home' },
    { label: 'News', href: '/news', icon: 'news' },
    { label: 'Radio', href: '/radio', icon: 'radio' },
    { label: 'Podcasts', href: '/podcasts', icon: 'podcast' },
    { label: user ? 'Account' : 'Log in', href: user ? '/profile' : '/login', icon: 'person' }
  ];

  function isActive(href: string) {
    const path = $page.url.pathname;
    if (href === '/') return path === '/';
    return path === href || path.startsWith(`${href}/`);
  }
</script>

<nav class="mini-dock" class:raised={!!$playerStore.currentTrack} aria-label="Mini navigation">
  <div class="mini-dock-inner">
    {#each items as item}
      <a
        href={item.href}
        class="dock-item"
        class:active={isActive(item.href)}
        aria-current={isActive(item.href) ? 'page' : undefined}
      >
        <span class="icon" aria-hidden="true">
          {#if item.icon === 'home'}
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round">
              <path d="m3 9 9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z" />
              <polyline points="9 22 9 12 15 12 15 22" />
            </svg>
          {:else if item.icon === 'news'}
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round">
              <path d="M4 22h16a2 2 0 0 0 2-2V4a2 2 0 0 0-2-2H8a2 2 0 0 0-2 2v16a2 2 0 0 1-2 2zm0 0a2 2 0 0 1-2-2v-9c0-1.1.9-2 2-2h2" />
              <path d="M18 14h-8M15 18h-5M10 6h8v4h-8z" />
            </svg>
          {:else if item.icon === 'radio'}
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round">
              <path d="M4.9 19.1C1 15.2 1 8.8 4.9 4.9M7.8 16.2c-2.3-2.3-2.3-6.1 0-8.5M16.2 7.8c2.3 2.3 2.3 6.1 0 8.5M19.1 4.9C23 8.8 23 15.1 19.1 19" />
              <circle cx="12" cy="12" r="2" />
            </svg>
          {:else if item.icon === 'podcast'}
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round">
              <rect x="9" y="2" width="6" height="12" rx="3" />
              <path d="M19 10v1a7 7 0 0 1-14 0v-1M12 18v4M8 22h8" />
            </svg>
          {:else}
            <img class="person" src="/icons/user.png" alt="" width="20" height="20" />
          {/if}
        </span>
        <span class="label">{item.label}</span>
      </a>
    {/each}
  </div>
</nav>

<style>
  /* Sticky, not fixed: it floats at the bottom of the screen while you scroll,
     and once the footer comes into view it settles into its own spot at the
     bottom of the footer instead of covering the footer links. */
  .mini-dock {
    position: sticky;
    bottom: calc(16px + env(safe-area-inset-bottom, 0px));
    z-index: 96;
    display: flex;
    justify-content: center;
    width: 100%;
    margin: 0.25rem 0 calc(16px + env(safe-area-inset-bottom, 0px));
    pointer-events: none;
  }

  .mini-dock.raised {
    bottom: calc(var(--player-height) + 12px + env(safe-area-inset-bottom, 0px));
  }

  .mini-dock-inner {
    pointer-events: auto;
    display: flex;
    align-items: center;
    gap: 1.25rem;
    padding: 8px 22px;
    background: rgba(255, 255, 255, 0.95);
    border: 1px solid var(--ad-line);
    border-radius: 0.75rem;
    box-shadow: 0 8px 30px rgba(16, 18, 24, 0.14);
    backdrop-filter: blur(12px);
    -webkit-backdrop-filter: blur(12px);
  }

  :global(html.dark) .mini-dock-inner {
    background: rgba(16, 38, 61, 0.94);
    border-color: var(--line);
    box-shadow: 0 8px 30px rgba(0, 0, 0, 0.35);
  }

  .dock-item {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 2px;
    min-width: 44px;
    color: #8a96a3;
    font-size: 10px;
    font-weight: 600;
  }

  .dock-item:hover {
    color: var(--ad-palm);
  }

  .dock-item.active {
    color: var(--ad-navy);
    font-weight: 700;
    transform: scale(1.05);
  }

  :global(html.dark) .dock-item:hover {
    color: #c5d0db;
  }

  :global(html.dark) .dock-item.active {
    color: #f4f7fa;
  }

  .icon svg {
    width: 16px;
    height: 16px;
    stroke-width: 2;
  }

  /* the account picture */
  .icon img.person {
    width: 20px;
    height: 20px;
    margin: -2px 0;
    border-radius: 50%;
  }

  /* small phones: five items must fit without touching the screen edges */
  @media (max-width: 400px) {
    .mini-dock-inner {
      gap: 0.5rem;
      padding: 8px 14px;
    }
  }

  @media (min-width: 768px) {
    .mini-dock {
      bottom: 24px;
      margin-bottom: 24px;
    }

    .mini-dock.raised {
      bottom: calc(var(--player-height) + 16px);
    }

    .mini-dock-inner {
      gap: 1.75rem;
      padding: 10px 28px;
    }

    .dock-item {
      font-size: 11px;
    }

    .icon svg {
      width: 20px;
      height: 20px;
    }

    .icon img.person {
      width: 24px;
      height: 24px;
    }
  }
</style>
