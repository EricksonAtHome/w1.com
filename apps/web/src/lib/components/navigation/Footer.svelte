<script lang="ts">
  import type { PublicNavigation, PublicNavigationGroup } from '@arabicdiraco/sdk';

  /** Narrow footer for sign-in and form pages (640px), wide elsewhere (1152px). */
  export let narrow = false;
  /** Link groups shared by every DIRACO website (admin: Menu & footer); null until the API has answered. */
  export let navigation: PublicNavigation | null = null;
  const year = new Date().getFullYear();

  // Used until the shared navigation has loaded; they match the groups the API starts with.
  const defaultColumns: PublicNavigationGroup[] = [
    {
      title: 'Media',
      links: [
        { label: 'News', href: '/news', external: false },
        { label: 'Podcasts', href: '/podcasts', external: false },
        { label: 'Live Radio', href: '/radio', external: false },
        { label: 'TV', href: '/tv', external: false },
        { label: 'Books', href: '/books', external: false },
        { label: 'Audio', href: '/audio', external: false }
      ]
    },
    {
      title: 'Explore',
      links: [
        { label: 'Discover', href: '/discover', external: false },
        { label: 'Creators', href: '/creators', external: false },
        { label: 'Search', href: '/search', external: false },
        { label: 'My library', href: '/saved', external: false }
      ]
    },
    {
      title: 'DIRACO',
      links: [
        { label: 'About', href: '/about', external: false },
        { label: 'Our Investments', href: '/investments', external: false },
        { label: 'Our Group', href: '/group', external: false },
        { label: 'Corporate Strategy', href: '/strategy', external: false },
        { label: 'Contact', href: '/contact', external: false }
      ]
    }
  ];

  // The first group is the row on top; the others follow "Become a member" and "Log in".
  $: columns = navigation?.footer ?? defaultColumns;
  $: primary = columns[0];
  $: rest = columns.slice(1);
</script>

<footer class="ad-footer" class:narrow>
  <div class="ad-footer-inner">
    {#if !narrow}
      <nav class="ad-footer-primary" aria-label={primary?.title || 'Media'}>
        {#each primary?.links ?? [] as link}
          <a href={link.href} target={link.external ? '_blank' : undefined} rel={link.external ? 'noopener noreferrer' : undefined}>{link.label}</a>
        {/each}
        <span class="ad-footer-ar" lang="ar" dir="rtl">درعكو العربية</span>
      </nav>

      <hr />

      <nav class="ad-footer-links" aria-label="More">
        <a href="/register" data-sveltekit-reload>Become a member</a>
        <a href="/login" data-sveltekit-reload>Log in</a>
        {#each rest as col}
          {#each col.links as link}
            <a href={link.href} target={link.external ? '_blank' : undefined} rel={link.external ? 'noopener noreferrer' : undefined}>{link.label}</a>
          {/each}
        {/each}
      </nav>
    {/if}

    <p class="ad-footer-copy">Arabic Diraco &copy; {year} &middot; Part of <a href="/about">DIRACO</a></p>
  </div>
</footer>

<style>
  .ad-footer {
    margin-top: auto;
    background: #ffffff;
    border-top: 1px solid var(--ad-line);
    color: #737373;
    font-size: 0.75rem;
  }

  .ad-footer-inner {
    max-width: 72rem;
    margin: 0 auto;
    padding: 1.25rem 1.25rem 1.5rem;
  }

  .narrow .ad-footer-inner {
    max-width: 40rem;
  }

  .ad-footer nav {
    display: flex;
    flex-wrap: wrap;
    column-gap: 1.25rem;
    row-gap: 0.375rem;
  }

  .ad-footer a {
    color: inherit;
    text-decoration: none;
  }

  .ad-footer a:hover {
    text-decoration: underline;
  }

  .ad-footer-primary {
    font-size: 0.8125rem;
  }

  .ad-footer-ar {
    font-size: 0.8125rem;
  }

  .ad-footer hr {
    border: 0;
    border-top: 1px solid var(--ad-line);
    margin: 0.625rem 0;
  }

  .ad-footer-copy {
    margin: 1.25rem 0 0;
  }

  .narrow .ad-footer-copy {
    margin-top: 0;
  }
</style>
