<script lang="ts">
  import { page } from '$app/stores';

  const tabs = [
    { href: '/markets', label: 'Overview' },
    { href: '/markets/stocks', label: 'Stocks' },
    { href: '/markets/crypto', label: 'Crypto' },
    { href: '/markets/watchlist', label: 'Watchlist' },
    { href: '/invest', label: 'Practice' }
  ];

  $: path = $page.url.pathname;
  const current = (href: string, p: string) => (href === '/markets' ? p === href : p === href || p.startsWith(`${href}/`));
</script>

<nav aria-label="Markets">
  <ul class="mk-tabs">
    {#each tabs as t}
      <li><a href={t.href} aria-current={current(t.href, path) ? 'page' : undefined}>{t.label}</a></li>
    {/each}
  </ul>
</nav>
