<script lang="ts" context="module">
  export type HeaderCard = {
    label: string;
    title: string;
    href: string;
    image?: string;
    /** Background colour used when there is no image. */
    tint?: string;
    icon?: 'news' | 'podcast' | 'radio' | 'audio' | 'book' | 'creators' | 'discover';
  };
</script>

<script lang="ts">
  export let wordWide = 'ARABIC';
  export let wordNarrow = 'DIRACO';
  export let intro =
    'Independent news, podcasts, live radio and books from across the Arab world and beyond. Carefully chosen stories, made to inform and to stay with you.';
  export let cards: HeaderCard[] = [];

  /*
   * Each column gets its own picture size, vertical offset and caption position,
   * so the row reads as a loose, staggered gallery rather than a grid.
   */
  const shapes = [
    { w: 15.5, h: 17, top: 4, caption: 'above' },
    { w: 10, h: 17, top: 0, caption: 'below' },
    { w: 19, h: 19, top: 5, caption: 'below' },
    { w: 14.5, h: 17, top: 0, caption: 'below' },
    { w: 10.5, h: 17, top: -4, caption: 'below' },
    { w: 11, h: 17, top: 2.5, caption: 'above' },
    { w: 16, h: 17, top: -1, caption: 'below' }
  ] as const;

  $: shown = cards.slice(0, shapes.length).map((card, i) => ({ card, shape: shapes[i] }));
</script>

<section class="eh" aria-labelledby="eh-title">
  <div class="eh-inner">
    <h1 id="eh-title" class="wordmark">
      <span class="wide">{wordWide}</span>
      <span class="narrow">{wordNarrow}</span>
    </h1>

    <p class="intro">{intro}</p>

    <ul class="gallery">
      {#each shown as { card, shape }}
        <li
          class="item"
          class:caption-above={shape.caption === 'above'}
          style="--w:{shape.w}; --h:{shape.h}; --top:{shape.top};"
        >
          <a href={card.href}>
            <div class="caption">
              <span class="label">{card.label}</span>
              <span class="title">{card.title}</span>
            </div>
            <div class="pic" style={card.tint ? `--tint:${card.tint}` : ''}>
              {#if card.image}
                <img src={card.image} alt="" loading="lazy" />
              {:else}
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.2" aria-hidden="true">
                  {#if card.icon === 'podcast'}
                    <path d="M3 18v-6a9 9 0 0 1 18 0v6" /><path d="M21 19a2 2 0 0 1-2 2h-1a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2h3zM3 19a2 2 0 0 0 2 2h1a2 2 0 0 0 2-2v-3a2 2 0 0 0-2-2H3z" />
                  {:else if card.icon === 'radio'}
                    <circle cx="12" cy="12" r="2" /><path d="M16.24 7.76a6 6 0 0 1 0 8.49m-8.48-.01a6 6 0 0 1 0-8.49m11.31-2.82a10 10 0 0 1 0 14.14m-14.14 0a10 10 0 0 1 0-14.14" />
                  {:else if card.icon === 'audio'}
                    <path d="M9 18V5l12-2v13" /><circle cx="6" cy="18" r="3" /><circle cx="18" cy="16" r="3" />
                  {:else if card.icon === 'book'}
                    <path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20V2H6.5A2.5 2.5 0 0 0 4 4.5z" /><path d="M4 19.5A2.5 2.5 0 0 0 6.5 22H20v-5" />
                  {:else if card.icon === 'creators'}
                    <circle cx="9" cy="7" r="4" /><path d="M3 21v-2a4 4 0 0 1 4-4h4a4 4 0 0 1 4 4v2" /><path d="M16 3.13a4 4 0 0 1 0 7.75M21 21v-2a4 4 0 0 0-3-3.85" />
                  {:else if card.icon === 'discover'}
                    <circle cx="12" cy="12" r="10" /><polygon points="16.24 7.76 14.12 14.12 7.76 16.24 9.88 9.88 16.24 7.76" />
                  {:else}
                    <path d="M4 22h16a2 2 0 0 0 2-2V4a2 2 0 0 0-2-2H8a2 2 0 0 0-2 2v16a2 2 0 0 1-2 2Zm0 0a2 2 0 0 1-2-2v-9c0-1.1.9-2 2-2h2" /><path d="M18 14h-8M15 18h-5M10 6h8v4h-8z" />
                  {/if}
                </svg>
              {/if}
            </div>
          </a>
        </li>
      {/each}
    </ul>
  </div>
</section>

<style>
  .eh {
    --eh-ink: var(--ad-navy, #0e2a3f);
    --eh-mono: 'JetBrains Mono', 'IBM Plex Mono', ui-monospace, monospace;
    background: var(--ad-band, #f2f4f6);
    color: var(--eh-ink);
    overflow: hidden;
  }

  /* same content width as the navbar (.ad-topbar-inner) */
  .eh-inner {
    max-width: 72rem;
    margin: 0 auto;
    padding: clamp(24px, 4vw, 56px) 1.25rem clamp(40px, 5vw, 72px);
    container-type: inline-size;
  }

  /* ---- Wordmark: one extra-wide word, one tall condensed word, filling the width ---- */
  .wordmark {
    display: flex;
    align-items: flex-end;
    justify-content: space-between;
    gap: 1.5cqi;
    margin: 0;
    line-height: 0.8;
    font-family: 'Archivo', var(--font-sans);
    white-space: nowrap;
  }

  .wide {
    font-size: 12.2cqi;
    font-weight: 800;
    font-stretch: expanded;
    letter-spacing: -0.02em;
  }

  .narrow {
    font-size: 12.6cqi;
    font-weight: 400;
    font-stretch: extra-condensed;
    letter-spacing: 0.03em;
  }

  .intro {
    max-width: 39em;
    margin: clamp(20px, 3cqi, 40px) 0 0;
    font-family: var(--eh-mono);
    font-size: clamp(13px, 1.25cqi, 15px);
    line-height: 1.4;
    color: var(--ad-text, #1f2b36);
  }

  /* ---- Staggered gallery ---- */
  .gallery {
    list-style: none;
    margin: clamp(32px, 4cqi, 64px) 0 0;
    padding: 0;
    display: flex;
    align-items: flex-start;
    gap: 0.6cqi;
  }

  .item {
    flex: 0 0 calc(var(--w) * 1cqi);
    margin-top: calc((var(--top) + 4) * 1cqi);
  }

  .item a {
    display: flex;
    flex-direction: column;
    color: inherit;
    text-decoration: none;
  }

  .caption {
    order: 2;
    display: flex;
    flex-direction: column;
    gap: 4px;
    padding-top: 12px;
    font-family: var(--eh-mono);
  }

  .caption-above .caption {
    order: 0;
    padding: 0 0 10px;
  }

  .pic {
    order: 1;
    height: calc(var(--h) * 1cqi);
    background: var(--tint, var(--ad-icon-bg, #eef3f9));
    overflow: hidden;
    display: grid;
    place-items: center;
    color: rgba(255, 255, 255, 0.85);
  }

  .pic img {
    width: 100%;
    height: 100%;
    object-fit: cover;
    transition: transform 0.5s ease;
  }

  .pic svg {
    width: 38%;
    height: auto;
  }

  .item a:hover .pic img {
    transform: scale(1.04);
  }

  .label {
    font-size: clamp(10px, 0.95cqi, 12px);
    color: var(--ad-muted, #5b6874);
  }

  .title {
    font-size: clamp(11px, 1.05cqi, 13px);
    font-weight: 700;
    letter-spacing: 0.02em;
    text-transform: uppercase;
    line-height: 1.35;
  }

  .item a:hover .title {
    text-decoration: underline;
    text-underline-offset: 3px;
  }

  /* ---- Small screens: stacked wordmark and a swipeable row ---- */
  @media (max-width: 760px) {
    .wordmark {
      flex-direction: column;
      align-items: flex-start;
      gap: 2cqi;
    }

    .wide {
      font-size: 17.5cqi;
    }

    .narrow {
      font-size: 30cqi;
    }

    .intro {
      font-size: 12px;
    }

    .gallery {
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      gap: 12px;
      padding-bottom: 8px;
      margin-right: -1.25rem;
    }

    .item {
      flex-basis: calc(var(--w) * 3.2cqi);
      margin-top: calc((var(--top) + 4) * 2.2cqi);
      scroll-snap-align: start;
    }

    .pic {
      height: calc(var(--h) * 3.2cqi);
    }

    .label {
      font-size: 10px;
    }

    .title {
      font-size: 11px;
    }
  }

  @media (prefers-reduced-motion: reduce) {
    .pic img {
      transition: none;
    }
  }
</style>
