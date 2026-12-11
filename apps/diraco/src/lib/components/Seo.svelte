<script lang="ts">
  import { page } from '$app/stores';
  import type { Site } from '@arabicdiraco/sdk';
  import { ARABIC_PREFIX, stripLanguage } from '$lib/language';

  export let site: Site;
  export let title: string | null | undefined = null;
  export let description: string | null | undefined = null;
  export let image: string | null | undefined = null;
  export let type = 'website';
  /** Adds structured data (schema.org) describing DIRACO as an organization; used on the home page. */
  export let organization = false;

  $: fullTitle = title ? (title.includes(site.name) ? title : `${title} | ${site.name}`) : site.defaultSeoTitle || site.name;
  $: desc = description || site.defaultSeoDescription || site.tagline || '';
  $: base = ($page.data.siteUrl as string) || $page.url.origin;
  $: canonical = `${base}${$page.url.pathname === '/' ? '' : $page.url.pathname}` || base;
  // The same page in both languages, so search engines show the right one (hreflang)
  $: plainPath = stripLanguage($page.url.pathname);
  $: englishUrl = `${base}${plainPath === '/' ? '' : plainPath}` || base;
  $: arabicUrl = `${base}${ARABIC_PREFIX}${plainPath === '/' ? '' : plainPath}`;
  $: ogImage = image || site.defaultOgImageUrl || `${base}/brand/arabic-diraco-mark-640.png`;
  $: structuredData = organization ? organizationJsonLd(site, base, desc) : '';

  /** schema.org Organization, built only from the site settings in the CMS. "<" is escaped so the JSON cannot close the script tag. */
  function organizationJsonLd(site: Site, base: string, description: string): string {
    const data: Record<string, unknown> = {
      '@context': 'https://schema.org',
      '@type': 'Organization',
      name: site.name,
      url: base,
      logo: site.logoUrl || `${base}/brand/arabic-diraco-mark-640.png`,
      description: description || undefined,
      email: site.contactEmail || undefined,
      telephone: site.contactPhone || undefined,
      address: site.address || undefined,
      sameAs: site.socialLinks.length ? site.socialLinks.map((l) => l.href) : undefined
    };
    return JSON.stringify(data).replace(/</g, '\\u003c');
  }
</script>

<svelte:head>
  <title>{fullTitle}</title>
  {#if desc}<meta name="description" content={desc} />{/if}
  <link rel="canonical" href={canonical} />
  <link rel="alternate" hreflang="en" href={englishUrl} />
  <link rel="alternate" hreflang="ar" href={arabicUrl} />
  <link rel="alternate" hreflang="x-default" href={englishUrl} />
  <meta property="og:locale" content={$page.data.lang === 'ar' ? 'ar_AR' : 'en_GB'} />
  <meta property="og:site_name" content={site.name} />
  <meta property="og:type" content={type} />
  <meta property="og:title" content={fullTitle} />
  {#if desc}<meta property="og:description" content={desc} />{/if}
  <meta property="og:url" content={canonical} />
  <meta property="og:image" content={ogImage} />
  <meta name="twitter:card" content="summary_large_image" />
  <meta name="twitter:title" content={fullTitle} />
  {#if desc}<meta name="twitter:description" content={desc} />{/if}
  {#if structuredData}
    {@html `<script type="application/ld+json">${structuredData}</script>`}
  {/if}
</svelte:head>
