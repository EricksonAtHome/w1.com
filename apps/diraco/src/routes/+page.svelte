<script lang="ts">
  import Blocks from '$lib/components/Blocks.svelte';
  import Seo from '$lib/components/Seo.svelte';
  import HeroArt from '$lib/components/HeroArt.svelte';
  import { link } from '$lib/i18n';
  import type { PageData } from './$types';

  export let data: PageData;

  $: page = data.page;
  // The header of the home page: title, kicker and summary of the page, buttons and an optional image from its hero block.
  $: hero = page.sections.find((b) => b.type === 'hero');
  $: heroImage = hero?.imageUrl || page.heroImageUrl || '';
</script>

<Seo site={data.site} title={page.seoTitle || data.site.defaultSeoTitle} description={page.seoDescription || page.summary} image={page.ogImageUrl} organization />

<section class="hero" aria-labelledby="hero-title">
  <div class="hero-inner">
    <div class="hero-text">
      {#if page.kicker}<p class="hero-kicker">{page.kicker}</p>{/if}
      <h1 id="hero-title" class="hero-title">{page.title}</h1>
      {#if page.summary}<p class="hero-summary">{page.summary}</p>{/if}
      {#if (hero?.buttonLabel && hero?.buttonHref) || (hero?.linkLabel && hero?.linkHref)}
        <div class="hero-actions">
          {#if hero?.buttonLabel && hero?.buttonHref}
            <a class="hero-btn hero-btn--primary" href={$link(hero.buttonHref)}>{hero.buttonLabel}</a>
          {/if}
          {#if hero?.linkLabel && hero?.linkHref}
            <a class="hero-btn hero-btn--secondary" href={$link(hero.linkHref)}>{hero.linkLabel}</a>
          {/if}
        </div>
      {/if}
    </div>
    <div class="hero-visual" class:photo={!!heroImage} aria-hidden="true">
      {#if heroImage}
        <img src={heroImage} alt="" />
      {:else}
        <HeroArt />
      {/if}
    </div>
  </div>
</section>

<div class="ad-main">
  <Blocks site={data.site} sections={page.sections} collections={data.collections} />
</div>

<style>
  /* Home header: deep navy, as an institutional investment company presents itself. */
  .hero {
    position: relative;
    overflow: hidden;
    background:
      radial-gradient(ellipse at 78% 40%, rgba(77, 116, 164, 0.35), transparent 60%),
      linear-gradient(160deg, #0e2a3f 0%, #0a2031 55%, #081a28 100%);
    color: #fff;
  }

  /* A thin gold line closes the header */
  .hero::after {
    content: '';
    position: absolute;
    left: 0;
    right: 0;
    bottom: 0;
    height: 2px;
    background: linear-gradient(90deg, transparent, var(--ad-gold) 20%, var(--ad-gold) 80%, transparent);
    opacity: 0.7;
  }

  .hero-inner {
    position: relative;
    max-width: var(--ad-wide);
    min-height: 34rem;
    margin: 0 auto;
    padding: 4.5rem 1.25rem;
    display: grid;
    grid-template-columns: minmax(0, 1.15fr) minmax(0, 0.85fr);
    align-items: center;
    gap: 3rem;
  }

  .hero-kicker {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    margin-bottom: 1.25rem;
    color: var(--ad-gold-light);
    font-family: var(--ad-heading-font);
    font-size: 0.8125rem;
    font-weight: 600;
    letter-spacing: 0.14em;
    text-transform: uppercase;
  }

  .hero-kicker::before {
    content: '';
    width: 2.25rem;
    height: 1px;
    background: var(--ad-gold);
  }

  .hero-title {
    max-width: 16ch;
    color: #fff;
    font-weight: 800;
    font-size: clamp(2.375rem, 5vw, 3.75rem);
    line-height: 1.06;
    letter-spacing: -0.02em;
  }

  .hero-summary {
    max-width: 34rem;
    margin-top: 1.5rem;
    color: rgba(255, 255, 255, 0.78);
    font-size: 1.125rem;
    line-height: 1.65;
  }

  .hero-actions {
    display: flex;
    flex-wrap: wrap;
    gap: 0.875rem;
    margin-top: 2.25rem;
  }

  .hero-btn {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    min-height: 3.125rem;
    padding: 0 1.75rem;
    border-radius: 4px;
    font-family: var(--ad-heading-font);
    font-size: 0.9375rem;
    font-weight: 600;
    letter-spacing: 0.01em;
    text-decoration: none;
    transition: background 0.2s ease, color 0.2s ease, border-color 0.2s ease;
  }

  .hero-btn--primary {
    background: #fff;
    color: var(--ad-navy);
  }

  .hero-btn--primary:hover {
    background: var(--ad-gold-light);
  }

  .hero-btn--secondary {
    border: 1px solid rgba(255, 255, 255, 0.45);
    color: #fff;
  }

  .hero-btn--secondary:hover {
    border-color: var(--ad-gold-light);
    color: var(--ad-gold-light);
  }

  .hero-btn:focus-visible {
    outline: 2px solid var(--ad-gold-light);
    outline-offset: 3px;
  }

  .hero-visual {
    display: flex;
    justify-content: center;
  }

  /* An image chosen in the CMS: framed, with a fine gold border */
  .hero-visual.photo img {
    width: 100%;
    aspect-ratio: 4 / 5;
    max-height: 30rem;
    object-fit: cover;
    border-radius: 4px;
    box-shadow: 0 30px 60px rgba(0, 0, 0, 0.35);
    outline: 1px solid rgba(176, 141, 87, 0.6);
    outline-offset: 10px;
  }

  @media (max-width: 900px) {
    .hero-inner {
      grid-template-columns: 1fr;
      min-height: 0;
      padding-top: 3rem;
      padding-bottom: 3.5rem;
      gap: 0;
    }

    /* Phones and small tablets: the text only, without the artwork */
    .hero-visual {
      display: none;
    }
  }

  @media (max-width: 480px) {
    .hero-summary {
      font-size: 1rem;
    }

    .hero-actions {
      flex-direction: column;
    }

    .hero-btn {
      width: 100%;
    }
  }
</style>
