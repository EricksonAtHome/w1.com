<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import ShareButton from '$components/social/ShareButton.svelte';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import NewsThumb from '$components/news/NewsThumb.svelte';
  import { articleImage, categoryName, shortDate, todayLine } from '$lib/news/articleView';

  export let data;
</script>

<SeoHead
  title="Arabic Diraco TV & Video — Live and On-Demand"
  description="Watch live broadcasts, verified investigative reporting, documentaries, and video features on Arabic Diraco."
/>

<div class="au-page tv">
  <header class="au-hero">
    <div>
      <p class="tv-date">{todayLine()}</p>
      <h1 class="au-hero-big">Live TV</h1>
    </div>
    <img class="tv-badge" src="/badges/live-tv.svg" alt="Live TV &amp; Video" width="216" height="40" />
  </header>

  <section class="tv-top" aria-labelledby="tv-now">
    <div class="tv-stage">
      <div class="au-section-head">
        <h2 class="au-section-title" id="tv-now">On air now</h2>
      </div>

      <div class="tv-player">
        <span class="tv-live"><span class="dot"></span>LIVE</span>
        <div class="tv-screen">
          <span class="tv-play" aria-hidden="true">
            <svg viewBox="0 0 24 24" fill="currentColor"><path d="M8 5.5v13a1 1 0 0 0 1.5.86l10.2-6.5a1 1 0 0 0 0-1.72L9.5 4.64A1 1 0 0 0 8 5.5z" /></svg>
          </span>
        </div>
      </div>

      <div class="tv-card">
        <p class="tv-kicker">Arabic Diraco TV <span class="sep"></span> 1080p</p>
        <h3 class="tv-title">Arabic Diraco Global Broadcast</h3>
        <p class="tv-blurb">Live satellite feed streaming worldwide, around the clock.</p>
        <div class="tv-actions">
          <ShareButton title="Arabic Diraco Live TV" url="https://diraco.com/tv" />
        </div>
      </div>
    </div>

    {#if data.latest.length > 0}
      <aside aria-labelledby="tv-latest">
        <div class="au-section-head">
          <h2 class="au-section-title" id="tv-latest">Latest reports</h2>
          <a class="au-see-all" href="/news">See all</a>
        </div>
        <ul class="au-list one">
          {#each data.latest as a (a.id)}
            <li class="au-row">
              <div class="au-row-art"><CoverArt title={a.title} image={articleImage(a)} showTitle={false} /></div>
              <div class="au-row-main">
                <h3 class="au-row-title wrap"><a href="/news/{a.slug}">{a.title}</a></h3>
                <p class="au-meta"><span>{categoryName(a) || 'News'}</span><span class="sep"></span><span>{shortDate(a.publishedAtUtc)}</span></p>
              </div>
            </li>
          {/each}
        </ul>
      </aside>
    {/if}
  </section>

  {#if data.featured.length > 0}
    <section class="au-section" aria-labelledby="tv-rec">
      <div class="au-section-head">
        <h2 class="au-section-title" id="tv-rec">Recommended</h2>
      </div>
      <ul class="au-strip">
        {#each data.featured as a (a.id)}
          <li><NewsThumb article={a} /></li>
        {/each}
      </ul>
    </section>
  {/if}
</div>

<style>
  .tv-date {
    margin: 0 0 0.375rem;
    font-size: 0.9375rem;
    font-weight: 500;
    color: var(--ad-muted);
  }

  .tv-badge {
    display: block;
    height: 2.25rem;
    width: auto;
  }

  .tv-top {
    display: grid;
    grid-template-columns: minmax(0, 1.7fr) minmax(0, 1fr);
    gap: 3rem;
    align-items: start;
  }

  .tv-stage {
    position: relative;
    min-width: 0;
  }

  .tv-player {
    position: relative;
    aspect-ratio: 16 / 9;
    border-radius: 1rem;
    overflow: hidden;
    background:
      radial-gradient(120% 90% at 80% 0%, rgba(98, 149, 209, 0.45), transparent 60%),
      radial-gradient(90% 80% at 0% 100%, rgba(176, 141, 87, 0.35), transparent 60%),
      var(--ad-navy);
  }

  .tv-screen {
    position: absolute;
    inset: 0;
    display: grid;
    place-items: center;
    padding-bottom: 2.5rem;
  }

  .tv-play {
    display: grid;
    place-items: center;
    width: 4.5rem;
    height: 4.5rem;
    border-radius: 50%;
    background: #ffffff;
    color: var(--ad-navy);
    box-shadow: 0 10px 28px rgba(0, 0, 0, 0.3);
    transition: transform 0.15s ease;
  }

  .tv-play:hover {
    transform: scale(1.06);
  }

  .tv-play svg {
    width: 1.75rem;
    height: 1.75rem;
    margin-left: 0.125rem;
  }

  .tv-live {
    position: absolute;
    z-index: 1;
    top: 1rem;
    left: 1rem;
    display: inline-flex;
    align-items: center;
    gap: 0.375rem;
    padding: 0.25rem 0.5rem;
    border-radius: 0.375rem;
    background: #d92d20;
    color: #ffffff;
    font-size: 0.75rem;
    font-weight: 800;
    letter-spacing: 0.06em;
  }

  .tv-live .dot {
    width: 0.4375rem;
    height: 0.4375rem;
    border-radius: 50%;
    background: #ffffff;
    animation: tv-blink 1.4s ease-in-out infinite;
  }

  @keyframes tv-blink {
    50% { opacity: 0.3; }
  }

  @media (prefers-reduced-motion: reduce) {
    .tv-live .dot {
      animation: none;
    }
  }

  .tv-card {
    position: relative;
    margin: -3.5rem 1.25rem 0;
    padding: 1.25rem 1.5rem 1.375rem;
    background: #ffffff;
    border-radius: 0.875rem;
    box-shadow: 0 14px 34px rgba(16, 18, 24, 0.1);
  }

  .tv-kicker {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    margin: 0 0 0.5rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.05em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .tv-kicker .sep {
    width: 0.25rem;
    height: 0.25rem;
    border-radius: 50%;
    background: currentColor;
  }

  .tv-title {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.375rem, 2.4vw, 1.875rem);
    font-weight: 700;
    line-height: 1.15;
    color: var(--ad-navy);
  }

  .tv-blurb {
    margin: 0.625rem 0 0;
    font-style: italic;
    font-size: 0.9375rem;
    color: #5b6673;
  }

  .tv-actions {
    margin-top: 1rem;
  }




  @media (max-width: 960px) {
    .tv-top {
      grid-template-columns: minmax(0, 1fr);
      gap: 2.5rem;
    }
  }

  @media (max-width: 600px) {
    .tv-card {
      margin: -2.5rem 0.75rem 0;
      padding: 1rem 1.125rem 1.125rem;
    }

    .tv-play {
      width: 3.5rem;
      height: 3.5rem;
    }
  }
</style>
