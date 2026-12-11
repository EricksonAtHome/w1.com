<script lang="ts">
  import type { SiteBlock, SitePage } from '@arabicdiraco/sdk';
  import { isExternal, safeHref } from '$lib/text';

  /**
   * Hero with the headline on a large picture (the block's image, else the page's hero image). Without a picture the
   * box is dark with a payment card drawing. The first item with a title or value floats on it as a small card.
   */
  let { page, block }: { page: SitePage; block: SiteBlock } = $props();

  const image = $derived(block.imageUrl || page.heroImageUrl || null);
  const card = $derived((block.items ?? []).find((i) => i.title || i.value));
  const button = $derived(block.buttonLabel ? safeHref(block.buttonHref) : undefined);
  const link = $derived(block.linkLabel ? safeHref(block.linkHref) : undefined);
</script>

<header class="cover p-wrap">
  <div class="box" class:has-image={!!image}>
    {#if image}
      <img class="photo" src={image} alt="" />
    {:else}
      <img class="art" src="/illustrations/card.svg" alt="" />
    {/if}
    <div class="shade"></div>

    <div class="content">
      <div class="top">
        {#if page.kicker}<p class="kicker">{page.kicker}</p>{/if}
        <h1>{page.title}</h1>
      </div>

      <div class="bottom">
        {#if card}
          <div class="glass">
            <span class="glass-icon" aria-hidden="true">
              <svg viewBox="0 0 24 24" width="18" height="18"><path d="M5 12.5l4.2 4.2L19 7" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
            </span>
            <span class="glass-text">
              {#if card.title}<strong>{card.title}</strong>{/if}
              {#if card.text}<span>{card.text}</span>{/if}
            </span>
            {#if card.value}<span class="glass-value">{card.value}</span>{/if}
          </div>
        {/if}

        {#if page.summary || button || link}
          <div class="side">
            {#if page.summary}<p>{page.summary}</p>{/if}
            {#if button || link}
              <div class="actions">
                {#if button}<a class="p-btn btn-light" href={button} target={isExternal(button) ? '_blank' : undefined} rel={isExternal(button) ? 'noopener noreferrer' : undefined}>{block.buttonLabel}</a>{/if}
                {#if link}<a class="ghost" href={link} target={isExternal(link) ? '_blank' : undefined} rel={isExternal(link) ? 'noopener noreferrer' : undefined}>{block.linkLabel}</a>{/if}
              </div>
            {/if}
          </div>
        {/if}
      </div>
    </div>
  </div>
</header>

<style>
  .cover {
    padding-top: clamp(1rem, 3vw, 1.5rem);
  }
  .box {
    position: relative;
    overflow: hidden;
    border-radius: var(--p-radius-xl);
    min-height: clamp(30rem, 62vw, 40rem);
    background: radial-gradient(120% 90% at 85% 30%, #2b3038 0%, var(--p-ink) 62%);
    color: #fff;
    display: flex;
  }
  .photo {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    object-fit: cover;
  }
  .art {
    position: absolute;
    right: -2%;
    top: 50%;
    width: min(52%, 34rem);
    transform: translateY(-50%);
    opacity: 0.95;
  }
  .shade {
    position: absolute;
    inset: 0;
    background: linear-gradient(180deg, rgba(18, 20, 23, 0.55) 0%, rgba(18, 20, 23, 0.05) 45%, rgba(18, 20, 23, 0.6) 100%);
  }
  .box:not(.has-image) .shade {
    background: none;
  }
  .content {
    position: relative;
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    gap: 2rem;
    width: 100%;
    padding: clamp(1.5rem, 4.5vw, 3.5rem);
  }
  .kicker {
    color: rgba(255, 255, 255, 0.72);
    font-weight: 600;
    font-size: 0.875rem;
    margin-bottom: 0.75rem;
  }
  h1 {
    color: #fff;
    font-size: clamp(2.25rem, 6vw, 4.25rem);
    line-height: 1.05;
    letter-spacing: -0.03em;
    max-width: 13ch;
    margin: 0;
  }
  .bottom {
    display: flex;
    align-items: flex-end;
    justify-content: space-between;
    gap: 1.5rem;
    flex-wrap: wrap;
  }
  .glass {
    display: flex;
    align-items: center;
    gap: 0.875rem;
    min-width: min(100%, 19rem);
    padding: 0.875rem 1.125rem;
    border-radius: var(--p-radius-lg);
    background: rgba(255, 255, 255, 0.14);
    border: 1px solid rgba(255, 255, 255, 0.22);
    backdrop-filter: blur(14px) saturate(1.3);
    -webkit-backdrop-filter: blur(14px) saturate(1.3);
  }
  .glass-icon {
    display: grid;
    place-items: center;
    width: 2.25rem;
    height: 2.25rem;
    border-radius: 50%;
    background: #fff;
    color: var(--p-ink);
    flex: none;
  }
  .glass-text {
    display: flex;
    flex-direction: column;
    min-width: 0;
    line-height: 1.3;
  }
  .glass-text strong {
    font-family: var(--p-heading-font);
    font-weight: 700;
  }
  .glass-text span {
    font-size: 0.8125rem;
    color: rgba(255, 255, 255, 0.72);
  }
  .glass-value {
    margin-inline-start: auto;
    font-family: var(--p-heading-font);
    font-weight: 700;
    white-space: nowrap;
  }
  .side {
    max-width: 22rem;
  }
  .side p {
    color: rgba(255, 255, 255, 0.82);
    margin-bottom: 1.125rem;
  }
  .actions {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.75rem;
  }
  .btn-light {
    background: #fff;
    color: var(--p-ink);
  }
  .ghost {
    display: inline-flex;
    align-items: center;
    min-height: 44px;
    padding: 0 1.125rem;
    border-radius: 999px;
    border: 1px solid rgba(255, 255, 255, 0.4);
    color: #fff;
    font-weight: 600;
    text-decoration: none;
  }
  .ghost:hover {
    background: rgba(255, 255, 255, 0.1);
  }
  @media (max-width: 760px) {
    .cover {
      padding-left: 0;
      padding-right: 0;
      padding-top: 0;
    }
    .box {
      border-radius: 0;
      min-height: 34rem;
    }
    .art {
      top: auto;
      bottom: 9.5rem;
      right: -12%;
      width: 78%;
      transform: none;
      opacity: 0.55;
    }
    .side {
      max-width: none;
    }
    .glass {
      width: 100%;
    }
  }
</style>
