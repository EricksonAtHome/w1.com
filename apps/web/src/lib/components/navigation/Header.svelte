<script lang="ts">
  import { page } from '$app/stores';
  import { themeStore } from '$lib/stores/theme';
  import type { PublicNavigation, PublicNavigationLink } from '@arabicdiraco/sdk';
  import type { UserProfile } from '@arabicdiraco/sdk';
  import SmartSearch from './SmartSearch.svelte';

  export let user: UserProfile | null = null;
  export let unreadCount: number = 0;
  export let chatUnread: number = 0;
  /** Sign-in and consent screens: narrow bar with only the lock icon. */
  export let secure = false;
  /** Links shared by every DIRACO website (admin: Menu & footer); null until the API has answered. */
  export let navigation: PublicNavigation | null = null;

  let isUserMenuOpen = false;

  // The DIRACO corporate pages (About, Our Investments, Our Group, Corporate Strategy, Contact)
  // are part of this site, with their content from the CMS site "diraco".
  // Used until the shared navigation has loaded; they match the links the API starts with.
  const defaultLinks: PublicNavigationLink[] = [
    { label: 'About', href: '/about', external: false },
    { label: 'Our Investments', href: '/investments', external: false },
    { label: 'Our Group', href: '/group', external: false },
    { label: 'Corporate Strategy', href: '/strategy', external: false },
    { label: 'News', href: '/news', external: false },
    { label: 'Markets', href: '/markets', external: false },
    { label: 'Meetings', href: '/meetings', external: false },
    { label: 'Contact', href: '/contact', external: false }
  ];

  $: links = navigation?.header ?? defaultLinks;

  function isActive(href: string) {
    if (!href.startsWith('/')) return false;
    const path = $page.url.pathname;
    return path === href || path.startsWith(`${href}/`);
  }

  function closeMenus() {
    isUserMenuOpen = false;
  }
</script>

<svelte:window on:click={closeMenus} on:keydown={(e) => e.key === 'Escape' && closeMenus()} />

<header class="ad-topbar" class:is-secure={secure}>
  <div class="ad-topbar-inner">
    <a href="/" class="ad-brand" aria-label="Arabic Diraco home">
      <img src="/brand/arabic-diraco-logo.svg" alt="Arabic Diraco" width="152" height="40" />
    </a>

    {#if secure}
      <span class="ad-lock" role="img" aria-label="Secure connection">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
          <path d="M17 9h-1V7a4 4 0 0 0-8 0v2H7a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2v-9a2 2 0 0 0-2-2zm-7-2a2 2 0 1 1 4 0v2h-4V7zm3 9.73V18h-2v-1.27a2 2 0 1 1 2 0z" />
        </svg>
      </span>
    {:else}
      <nav class="ad-nav" aria-label="Main">
        {#each links as link}
          <a
            href={link.href}
            class="ad-nav-link"
            class:active={isActive(link.href)}
            aria-current={isActive(link.href) ? 'page' : undefined}
            target={link.external ? '_blank' : undefined}
            rel={link.external ? 'noopener noreferrer' : undefined}>{link.label}</a>
        {/each}
      </nav>

      <div class="ad-search"><SmartSearch /></div>

      <div class="ad-tools">

        {#if user}
          <a href="/messages" class="ad-icon-link" class:active={isActive('/messages')} aria-label={chatUnread > 0 ? `Messages (${chatUnread} unread)` : 'Messages'}>
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 6.5a3 3 0 0 1 3-3h12a3 3 0 0 1 3 3v8a3 3 0 0 1-3 3h-6.6l-4.8 3.6a.6.6 0 0 1-1-.5v-3.1A3 3 0 0 1 3 14.5z" /><circle cx="8.5" cy="10.5" r="0.5" fill="currentColor" /><circle cx="12" cy="10.5" r="0.5" fill="currentColor" /><circle cx="15.5" cy="10.5" r="0.5" fill="currentColor" /></svg>
            {#if chatUnread > 0}<span class="dot"></span>{/if}
          </a>
          <a href="/workspace" class="ad-icon-link" class:active={isActive('/workspace')} aria-label="Workspace">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="7" width="18" height="13" rx="2.5" /><path d="M9 7V5.5A1.5 1.5 0 0 1 10.5 4h3A1.5 1.5 0 0 1 15 5.5V7" /><path d="M3 12.5h7M14 12.5h7" /><rect x="10" y="11" width="4" height="3" rx="0.8" /></svg>
          </a>
          <a href="/notifications" class="ad-icon-link" class:active={isActive('/notifications')} aria-label="Notifications ({unreadCount} unread)">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9" /><path d="M13.73 21a2 2 0 0 1-3.46 0" /></svg>
            {#if unreadCount > 0}<span class="dot"></span>{/if}
          </a>
          <div class="menu-wrap">
            <button type="button" class="avatar-btn" on:click|stopPropagation={() => (isUserMenuOpen = !isUserMenuOpen)} aria-expanded={isUserMenuOpen} aria-haspopup="menu" aria-label="Account menu">
              {#if user.avatarUrl}
                <img src={user.avatarUrl} alt="" />
              {:else}
                <span>{user.displayName ? user.displayName[0].toUpperCase() : 'U'}</span>
              {/if}
            </button>
            {#if isUserMenuOpen}
              <div class="dropdown" role="menu" tabindex="-1" on:click|stopPropagation on:keydown|stopPropagation>
                <div class="dropdown-head">
                  <strong>{user.displayName}</strong>
                  <span>@{user.username}</span>
                </div>
                <a href="/profile" class="dropdown-item" role="menuitem" on:click={closeMenus}>Profile</a>
                <a href="/saved" class="dropdown-item" role="menuitem" on:click={closeMenus}>Saved</a>
                <a href="/settings" class="dropdown-item" role="menuitem" on:click={closeMenus}>Settings</a>
                <button type="button" class="dropdown-item" role="menuitem" on:click={() => themeStore.toggle()}>Toggle theme</button>
                <form action="/api/auth/logout" method="POST">
                  <button type="submit" class="dropdown-item danger" role="menuitem">Sign out</button>
                </form>
              </div>
            {/if}
          </div>
        {:else}
          <a href="/login?redirectTo={encodeURIComponent($page.url.pathname)}" class="ad-nav-link ad-login" data-sveltekit-reload>
            <span class="ad-person" aria-hidden="true">
              <img src="/icons/user.png" alt="" width="40" height="40" />
            </span>
            <span class="ad-login-text">Log in</span>
          </a>
          <a href="/register?redirectTo={encodeURIComponent($page.url.pathname)}" class="ad-join" data-sveltekit-reload>Become a member</a>
        {/if}
      </div>
    {/if}
  </div>
</header>

<style>
  .ad-topbar {
    position: sticky;
    top: 0;
    z-index: 30;
    background: #ffffff;
    border-bottom: 1px solid var(--ad-line);
    box-shadow: 0 1px 2px rgba(16, 18, 24, 0.04);
  }

  .ad-topbar-inner {
    max-width: 72rem;
    margin: 0 auto;
    padding: 0 1.25rem;
    min-height: 4rem;
    display: flex;
    align-items: center;
    gap: 1.5rem;
  }

  .is-secure .ad-topbar-inner {
    max-width: 40rem;
    justify-content: space-between;
    padding-top: 0.75rem;
    padding-bottom: 0.75rem;
  }

  .ad-brand {
    display: inline-flex;
    align-items: center;
    flex-shrink: 0;
    text-decoration: none;
  }

  .ad-brand img {
    height: 2.5rem;
    width: auto;
    display: block;
  }

  .ad-lock {
    color: var(--ad-navy);
    display: inline-flex;
    align-items: center;
  }

  .ad-nav {
    display: flex;
    align-items: stretch;
    gap: 1.25rem;
    margin-left: auto;
    align-self: stretch;
  }

  .ad-nav-link {
    display: inline-flex;
    align-items: center;
    padding: 0 0.125rem;
    border-bottom: 3px solid transparent;
    border-top: 3px solid transparent;
    font-family: var(--ad-heading-font);
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--ad-navy);
    text-decoration: none;
    white-space: nowrap;
  }

  .ad-nav-link:hover {
    color: var(--ad-palm);
  }

  .ad-nav-link.active {
    border-bottom-color: var(--ad-palm);
  }

  .ad-tools {
    display: flex;
    align-items: center;
    align-self: stretch;
    gap: 0.5rem;
    padding-left: 1.25rem;
    border-left: 1px solid var(--ad-line);
    margin: 0.875rem 0;
  }

  .ad-login {
    margin-left: 0.5rem;
    gap: 0.5rem;
    padding: 0;
    border: 0;
  }

  /* only the person icon is shown; the words stay for screen readers */
  .ad-login-text {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
    white-space: nowrap;
  }

  .ad-person {
    display: inline-grid;
    place-items: center;
    /* same height as the Become a member button, so both line up */
    width: 2.5rem;
    height: 2.5rem;
  }

  .ad-person img {
    width: 100%;
    height: 100%;
    border-radius: 50%;
    transition: opacity 0.15s ease;
  }

  .ad-login:hover .ad-person img {
    opacity: 0.85;
  }

  .ad-join {
    display: inline-flex;
    align-items: center;
    height: 2.5rem;
    padding: 0 1.125rem;
    margin-left: 0.75rem;
    border-radius: 0.5rem;
    background: var(--ad-navy);
    color: #ffffff;
    font-family: var(--ad-heading-font);
    font-size: 0.9375rem;
    font-weight: 600;
    white-space: nowrap;
    text-decoration: none;
    transition: background 0.15s ease;
  }

  .ad-join:hover {
    background: var(--ad-palm);
    color: #ffffff;
  }

  .ad-join:focus-visible {
    outline: 2px solid var(--ad-palm);
    outline-offset: 2px;
  }

  .ad-icon-link {
    position: relative;
    width: 2.5rem;
    height: 2.5rem;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    border-radius: var(--radius-md);
    color: var(--ad-navy);
  }

  /* only the icon changes colour: no grey tile behind it */
  .ad-icon-link:hover,
  .ad-icon-link.active {
    color: var(--ad-palm);
  }

  .ad-icon-link svg {
    width: 1.25rem;
    height: 1.25rem;
  }

  .dot {
    position: absolute;
    top: 0.5rem;
    right: 0.5rem;
    width: 0.5rem;
    height: 0.5rem;
    border-radius: 50%;
    background: var(--ad-error);
  }

  .menu-wrap {
    position: relative;
  }

  .avatar-btn {
    width: 2.25rem;
    height: 2.25rem;
    border-radius: 50%;
    overflow: hidden;
    background: var(--ad-icon-bg);
    color: var(--ad-palm);
    font-family: var(--ad-heading-font);
    font-weight: 600;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    border: 1px solid var(--ad-line);
  }

  .avatar-btn img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .dropdown {
    position: absolute;
    top: calc(100% + 0.5rem);
    right: 0;
    min-width: 13rem;
    background: #ffffff;
    border: 1px solid var(--ad-line);
    border-radius: var(--radius-md);
    box-shadow: var(--shadow-md);
    padding: 0.375rem 0;
    z-index: 40;
  }

  .dropdown-head {
    display: flex;
    flex-direction: column;
    padding: 0.5rem 1rem 0.625rem;
    border-bottom: 1px solid var(--ad-line);
    margin-bottom: 0.25rem;
    font-size: 0.875rem;
  }

  .dropdown-head strong {
    color: var(--ad-navy);
  }

  .dropdown-head span {
    color: var(--ad-muted);
    font-size: 0.8125rem;
  }

  .dropdown-item {
    display: block;
    width: 100%;
    text-align: left;
    padding: 0.5rem 1rem;
    font-size: 0.875rem;
    color: var(--ad-text);
    background: none;
  }

  .dropdown-item:hover {
    background: var(--ad-band);
  }

  .dropdown-item.danger {
    color: var(--ad-error);
  }


  /* ---- Main bar: full-width white bar; logo + search on top, menu underneath ---- */
  .ad-topbar:not(.is-secure) .ad-topbar-inner {
    flex-wrap: wrap;
    column-gap: 1.75rem;
    row-gap: 0;
    padding-top: 1.125rem;
    min-height: 0;
  }

  .ad-search {
    position: relative;
    flex: 1 1 18rem;
    max-width: 30rem;
    display: flex;
    align-items: center;
  }

  .ad-topbar:not(.is-secure) .ad-tools {
    margin: 0 0 0 auto;
    padding-left: 0;
    border-left: none;
    align-self: center;
  }

  .ad-topbar:not(.is-secure) .ad-nav {
    order: 3;
    flex: 0 0 100%;
    margin: 1rem 0 0;
    gap: 2rem;
    /* thin grey line between the logo/search row and the menu links */
    border-top: 1px solid var(--ad-line);
  }

  /* web: the line runs the full width of the window, like the line under the menu */
  @media (min-width: 901px) {
    .ad-topbar:not(.is-secure) {
      overflow-x: clip;
    }

    .ad-topbar:not(.is-secure) .ad-nav {
      position: relative;
      border-top: 0;
    }

    .ad-topbar:not(.is-secure) .ad-nav::before {
      content: '';
      position: absolute;
      top: 0;
      left: 50%;
      width: 100vw;
      transform: translateX(-50%);
      border-top: 1px solid var(--ad-line);
      pointer-events: none;
    }
  }

  .ad-topbar:not(.is-secure) .ad-nav-link {
    min-height: 3rem;
    font-size: 1rem;
  }

  /* Mobile: logo row on top, links become one swipeable row underneath */
  @media (max-width: 900px) {
    .ad-topbar:not(.is-secure) .ad-topbar-inner {
      flex-wrap: wrap;
      row-gap: 0;
      column-gap: 0.75rem;
      padding-top: 0.625rem;
      min-height: 0;
    }

    .ad-tools {
      margin: 0 0 0 auto;
      padding-left: 0;
      border-left: none;
      align-self: center;
    }

    .ad-nav {
      order: 3;
      flex: 0 0 calc(100% + 2.5rem);
      margin: 0.5rem -1.25rem 0;
      padding: 0 1.25rem;
      gap: 1.25rem;
      overflow-x: auto;
      scroll-snap-type: x proximity;
      scroll-padding-left: 1.25rem;
      scrollbar-width: none;
      border-top: 1px solid var(--ad-line);
    }

    .ad-nav::-webkit-scrollbar {
      display: none;
    }

    .ad-nav .ad-nav-link {
      min-height: 2.75rem;
      scroll-snap-align: start;
    }
  }

  @media (max-width: 900px) {
    .ad-topbar:not(.is-secure) .ad-topbar-inner {
      padding-top: 0.75rem;
      column-gap: 0.75rem;
    }

    .ad-search {
      order: 2;
      flex: 0 0 100%;
      max-width: none;
      margin-top: 0.75rem;
    }

    .ad-topbar:not(.is-secure) .ad-nav {
      flex: 0 0 calc(100% + 2.5rem);
      margin: 0.625rem -1.25rem 0;
      gap: 1.25rem;
    }
  }

  @media (max-width: 480px) {
    .ad-join {
      height: 2.125rem;
      padding: 0 0.75rem;
      margin-left: 0.25rem;
      font-size: 0.8125rem;
    }

    .ad-login {
      margin-left: 0;
      font-size: 0.875rem;
    }

    .ad-person {
      width: 2.125rem;
      height: 2.125rem;
    }


    .ad-topbar:not(.is-secure) .ad-tools {
      gap: 0.375rem;
    }

    /* signed in: messages, workspace, bell and avatar share the logo row */
    .ad-icon-link {
      width: 2.125rem;
      height: 2.125rem;
    }

    .ad-icon-link svg {
      width: 1.1875rem;
      height: 1.1875rem;
    }

    .ad-brand img {
      height: 2.125rem;
    }
  }

  /* small phones: a slightly smaller logo keeps Log in and the button on the logo row */
  @media (max-width: 380px) {
    .ad-brand img {
      height: 1.75rem;
    }
  }

  /* smallest phones (320px): tighter button so the row never wraps */
  @media (max-width: 340px) {
    .ad-topbar:not(.is-secure) .ad-topbar-inner {
      column-gap: 0.5rem;
    }

    .ad-brand img {
      height: 1.5rem;
    }

    .ad-join {
      padding: 0 0.625rem;
      margin-left: 0;
      font-size: 0.75rem;
    }

    .ad-topbar:not(.is-secure) .ad-tools {
      gap: 0.125rem;
    }
  }
</style>
