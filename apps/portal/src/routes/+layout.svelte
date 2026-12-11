<script lang="ts">
  import '../app.css';
  import { page } from '$app/state';
  import { safeHref, telHref } from '$lib/text';
  import { mainSiteLinks } from '$lib/mainSite';

  let { data, children } = $props();

  const site = $derived(data.site);
  // Menu bar and footer shared by every DIRACO website (admin: Menu & footer). The API leaves out the links an
  // administrator hid on this product; safeHref is a second check before anything becomes a link.
  type Link = { label: string; href: string; external: boolean };
  const usable = (links: Link[] | undefined) => (links ?? []).filter((l) => l.label && safeHref(l.href));
  const nav = $derived(usable(data.navigation?.header));
  const groups = $derived((data.navigation?.footer ?? []).map((g) => ({ title: g.title, links: usable(g.links) })).filter((g) => g.links.length));
  const primary = $derived(groups[0]);
  const moreLinks = $derived(groups.slice(1).flatMap((g) => g.links));
  // Search, log in and Become a member: the same as on the main website, and they lead there. Only the menu links differ per site.
  const main = $derived(mainSiteLinks(data.navigation?.mainSiteUrl));
  const diracoAbout = $derived(data.navigation?.mainSiteUrl ? `${data.navigation.mainSiteUrl}/about` : null);
  const ar = $derived(data.lang === 'ar');
  const year = new Date().getFullYear();
  const email = $derived(data.settings.supportEmail || site?.contactEmail);
  const phone = $derived(data.settings.supportPhone || site?.contactPhone);

  /** The page's own SEO wins, then the product's settings, then the website's defaults, then the product name. */
  const pageData = $derived(page.data as { page?: { seoTitle?: string | null; seoDescription?: string | null; ogImageUrl?: string | null; title?: string } });
  const title = $derived(
    pageData.page?.seoTitle ||
      (pageData.page?.title && page.url.pathname !== '/' ? `${pageData.page.title} · ${data.product.name}` : null) ||
      data.settings.seoTitle ||
      site?.defaultSeoTitle ||
      data.product.name
  );
  const description = $derived(
    pageData.page?.seoDescription || data.settings.seoDescription || site?.defaultSeoDescription || data.product.description || ''
  );
  const ogImage = $derived(pageData.page?.ogImageUrl || data.settings.ogImageUrl || site?.defaultOgImageUrl);
  const canonical = $derived(data.primaryHost ? `https://${data.primaryHost}${page.url.pathname === '/' ? '' : page.url.pathname}` : null);
  const analyticsId = $derived(data.settings.analyticsId && /^[A-Za-z0-9._-]{2,64}$/.test(data.settings.analyticsId) ? data.settings.analyticsId : null);

  function isActive(href: string) {
    if (!href.startsWith('/') || href.startsWith('//')) return false;
    const path = page.url.pathname;
    return href === '/' ? path === '/' : path === href || path.startsWith(`${href}/`);
  }
</script>

<svelte:head>
  <title>{title}</title>
  {#if description}<meta name="description" content={description} />{/if}
  <meta property="og:title" content={title} />
  <meta property="og:site_name" content={data.product.name} />
  {#if description}<meta property="og:description" content={description} />{/if}
  {#if ogImage}<meta property="og:image" content={ogImage} />{/if}
  {#if canonical}<link rel="canonical" href={canonical} />{/if}
  {#if analyticsId && data.settings.analyticsProvider === 'plausible'}
    <script defer data-domain={analyticsId} src="https://plausible.io/js/script.js"></script>
  {:else if analyticsId && data.settings.analyticsProvider === 'google'}
    <script async src="https://www.googletagmanager.com/gtag/js?id={analyticsId}"></script>
    <script src="/ga-init.js" data-id={analyticsId}></script>
  {/if}
</svelte:head>

<a class="skip" href="#main">Skip to content</a>

<header class="ad-topbar">
  <div class="p-wrap ad-topbar-inner">
    <!-- Every DIRACO product shows the same logo and wordmark as the main site (static/brand, kept equal by brand.test.ts). -->
    <a class="ad-brand" href="/" aria-label={`${data.product.name} home`}>
      <img src="/brand/arabic-diraco-logo.svg" alt="" width="152" height="40" />
    </a>
    {#if nav.length}
      <nav class="ad-nav" aria-label={ar ? 'القائمة الرئيسية' : 'Main'}>
        {#each nav as link}
          <a
            href={link.href}
            class="ad-nav-link"
            class:active={isActive(link.href)}
            aria-current={isActive(link.href) ? 'page' : undefined}
            target={link.external ? '_blank' : undefined}
            rel={link.external ? 'noopener noreferrer' : undefined}>{link.label}</a>
        {/each}
      </nav>
    {/if}
    {#if main}
      <form class="ad-search" action={main.search} method="GET" role="search">
        <svg class="ad-search-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><circle cx="11" cy="11" r="7" /><line x1="20" y1="20" x2="16.2" y2="16.2" /></svg>
        <input
          type="search"
          name="q"
          autocomplete="off"
          spellcheck="false"
          dir="auto"
          placeholder={ar ? 'ابحث عن الأسهم والعملات المشفرة والأخبار…' : 'Search stocks, crypto, news…'}
          aria-label={ar ? 'بحث' : 'Search'}
        />
      </form>
      <div class="ad-tools">
        <a href={main.login} class="ad-login">
          <span class="ad-person" aria-hidden="true"><img src="/icons/user.png" alt="" width="40" height="40" /></span>
          <span class="ad-login-text">{ar ? 'تسجيل الدخول' : 'Log in'}</span>
        </a>
        <a href={main.register} class="ad-join">{ar ? 'انضم كعضو' : 'Become a member'}</a>
      </div>
    {/if}
  </div>
</header>

<main id="main">
  {@render children()}
</main>

<footer class="ad-footer">
  <div class="p-wrap ad-footer-inner">
    {#if primary}
      <nav class="ad-footer-primary" aria-label={primary.title}>
        {#each primary.links as link}
          <a href={link.href} target={link.external ? '_blank' : undefined} rel={link.external ? 'noopener noreferrer' : undefined}>{link.label}</a>
        {/each}
      </nav>
      <hr />
    {/if}
    {#if moreLinks.length}
      <nav class="ad-footer-links" aria-label={ar ? 'المزيد' : 'More'}>
        {#each moreLinks as link}
          <a href={link.href} target={link.external ? '_blank' : undefined} rel={link.external ? 'noopener noreferrer' : undefined}>{link.label}</a>
        {/each}
      </nav>
    {/if}
    {#if email || phone}
      <p class="ad-footer-contact">
        {#if email}<a href="mailto:{email}">{email}</a>{/if}
        {#if phone}<a href={telHref(phone)} dir="ltr">{phone}</a>{/if}
      </p>
    {/if}
    <p class="ad-footer-copy">
      {data.product.name} &copy; {year} &middot; {ar ? 'جزء من' : 'Part of'}
      {#if diracoAbout}<a href={diracoAbout}>DIRACO</a>{:else}DIRACO{/if}
    </p>
    {#if site?.legalNotice}<p class="ad-footer-legal">{site.legalNotice}</p>{/if}
  </div>
</footer>

<style>
  .skip {
    position: absolute;
    left: -9999px;
  }
  .skip:focus {
    left: 1rem;
    top: 1rem;
    z-index: 10;
    background: #fff;
    padding: 0.5rem 1rem;
    border-radius: var(--p-radius);
  }
  /* Menu bar and footer: the same as the main DIRACO website (apps/web Header.svelte and Footer.svelte). */
  .ad-topbar {
    position: sticky;
    top: 0;
    z-index: 30;
    background: #ffffff;
    border-bottom: 1px solid #ebecef;
    box-shadow: 0 1px 2px rgba(16, 18, 24, 0.04);
  }
  .ad-topbar-inner {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    column-gap: 1.75rem;
    padding-top: 1.125rem;
  }
  .ad-topbar-inner:not(:has(.ad-nav)) {
    padding-bottom: 1.125rem;
  }
  .ad-brand {
    display: inline-flex;
    align-items: center;
    flex-shrink: 0;
    text-decoration: none;
  }
  /* same sizes as the main site's header */
  .ad-brand img {
    height: 2.5rem;
    width: auto;
    display: block;
  }
  /* Search, log in and Become a member: the same sizes and colours as the main site (apps/web Header.svelte, SmartSearch.svelte). */
  .ad-search {
    position: relative;
    flex: 1 1 18rem;
    max-width: 30rem;
    display: flex;
    align-items: center;
  }
  .ad-search-icon {
    position: absolute;
    inset-inline-start: 0.875rem;
    width: 1.125rem;
    height: 1.125rem;
    color: var(--p-muted);
    pointer-events: none;
  }
  .ad-search input {
    width: 100%;
    height: 2.75rem;
    padding-block: 0;
    padding-inline: 2.625rem 1rem;
    border: 1px solid transparent;
    border-radius: 0.375rem;
    background: var(--p-band);
    color: var(--p-text);
    font: inherit;
    font-size: 0.9375rem;
    appearance: none;
    -webkit-appearance: none;
  }
  .ad-search input::placeholder {
    color: var(--p-muted);
  }
  .ad-search input:focus {
    outline: none;
    background: #ffffff;
    border-color: var(--p-accent);
    box-shadow: 0 0 0 3px rgba(77, 116, 164, 0.18);
  }
  .ad-search input::-webkit-search-decoration,
  .ad-search input::-webkit-search-cancel-button {
    -webkit-appearance: none;
  }
  .ad-tools {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    margin-inline-start: auto;
  }
  .ad-login {
    display: inline-flex;
    align-items: center;
    /* as tall as a menu link on the main site, so the logo row has the same height there and here */
    min-height: 3rem;
    margin-inline-start: 0.5rem;
    text-decoration: none;
  }
  /* only the person picture is shown; the words stay for screen readers */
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
  .ad-login:focus-visible,
  .ad-join:focus-visible {
    outline: 2px solid var(--p-accent);
    outline-offset: 2px;
    border-radius: 0.5rem;
  }
  .ad-join {
    display: inline-flex;
    align-items: center;
    height: 2.5rem;
    padding: 0 1.125rem;
    margin-inline-start: 0.75rem;
    border-radius: 0.5rem;
    background: var(--p-ink);
    color: #ffffff;
    font-family: var(--p-heading-font);
    font-size: 0.9375rem;
    font-weight: 600;
    white-space: nowrap;
    text-decoration: none;
    transition: background 0.15s ease;
  }
  .ad-join:hover {
    background: var(--p-accent);
    color: #ffffff;
  }
  .ad-nav {
    order: 3;
    flex: 0 0 100%;
    display: flex;
    align-items: stretch;
    gap: 2rem;
    margin-top: 1rem;
    position: relative;
  }
  /* the line between the logo row and the menu runs the full width of the window */
  .ad-topbar {
    overflow-x: clip;
  }
  .ad-nav::before {
    content: '';
    position: absolute;
    top: 0;
    left: 50%;
    width: 100vw;
    transform: translateX(-50%);
    border-top: 1px solid #ebecef;
    pointer-events: none;
  }
  .ad-nav-link {
    display: inline-flex;
    align-items: center;
    min-height: 3rem;
    padding: 0 0.125rem;
    border-top: 3px solid transparent;
    border-bottom: 3px solid transparent;
    font-family: var(--p-heading-font);
    font-size: 1rem;
    font-weight: 600;
    color: var(--p-ink);
    text-decoration: none;
    white-space: nowrap;
  }
  .ad-nav-link:hover {
    color: var(--p-accent);
  }
  .ad-nav-link.active {
    border-bottom-color: var(--p-accent);
  }
  main {
    min-height: 50vh;
  }
  .ad-footer {
    margin-top: clamp(2.5rem, 6vw, 4rem);
    background: #ffffff;
    border-top: 1px solid #ebecef;
    color: #737373;
    font-size: 0.75rem;
  }
  .ad-footer-inner {
    padding-top: 1.25rem;
    padding-bottom: 1.5rem;
  }
  .ad-footer nav,
  .ad-footer-contact {
    display: flex;
    flex-wrap: wrap;
    column-gap: 1.25rem;
    row-gap: 0.375rem;
    margin: 0;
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
  .ad-footer hr {
    border: 0;
    border-top: 1px solid #ebecef;
    margin: 0.625rem 0;
  }
  .ad-footer-contact {
    margin-top: 0.75rem;
  }
  .ad-footer-copy {
    margin: 1.25rem 0 0;
  }
  .ad-footer-legal {
    margin: 0.5rem 0 0;
    max-width: 72ch;
  }
  /* Phones and tablets: logo row on top, the links become one row you swipe sideways */
  @media (max-width: 900px) {
    .ad-topbar-inner {
      padding-top: 0.75rem;
      column-gap: 0.75rem;
    }
    /* phones and tablets: the search box gets its own row under the logo, like on the main site */
    .ad-search {
      order: 2;
      flex: 0 0 100%;
      max-width: none;
      margin-top: 0.75rem;
    }
    .ad-topbar-inner:not(:has(.ad-nav)) {
      padding-bottom: 0.75rem;
    }
    .ad-nav {
      flex: 0 0 calc(100% + 2 * var(--p-gutter));
      margin: 0.625rem calc(-1 * var(--p-gutter)) 0;
      padding: 0 var(--p-gutter);
      gap: 1.25rem;
      overflow-x: auto;
      scroll-snap-type: x proximity;
      scroll-padding-inline: var(--p-gutter);
      scrollbar-width: none;
    }
    .ad-nav::-webkit-scrollbar {
      display: none;
    }
    .ad-nav {
      border-top: 1px solid #ebecef;
    }
    .ad-nav::before {
      display: none;
    }
    .ad-nav-link {
      min-height: 2.75rem;
      scroll-snap-align: start;
    }
  }
  @media (max-width: 480px) {
    .ad-brand img {
      height: 2.125rem;
    }
    .ad-tools {
      gap: 0.375rem;
    }
    .ad-join {
      height: 2.125rem;
      padding: 0 0.75rem;
      margin-inline-start: 0.25rem;
      font-size: 0.8125rem;
    }
    .ad-login {
      margin-inline-start: 0;
    }
    .ad-person {
      width: 2.125rem;
      height: 2.125rem;
    }
  }
  /* small phones: a smaller logo keeps the picture and the button on the logo row */
  @media (max-width: 380px) {
    .ad-brand img {
      height: 1.75rem;
    }
  }
  @media (max-width: 340px) {
    .ad-topbar-inner {
      column-gap: 0.5rem;
    }
    .ad-brand img {
      height: 1.5rem;
    }
    .ad-join {
      padding: 0 0.625rem;
      margin-inline-start: 0;
      font-size: 0.75rem;
    }
    .ad-tools {
      gap: 0.125rem;
    }
  }
</style>
