<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import { lumaEmbedUrl, meetingPlace, meetingWhen } from '$lib/meetings/types';

  export let data;


  $: m = data.meeting;
  $: when = meetingWhen(m);
  $: paragraphs = m.description.split(/\n{2,}|(?<=[.!?])\s{2,}/).filter((p) => p.trim());
  $: schema = {
    '@context': 'https://schema.org',
    '@type': 'Event',
    name: m.name,
    startDate: m.startAt,
    ...(m.endAt ? { endDate: m.endAt } : {}),
    url: m.url,
    ...(m.coverUrl ? { image: [m.coverUrl] } : {}),
    eventAttendanceMode: m.online ? 'https://schema.org/OnlineEventAttendanceMode' : 'https://schema.org/OfflineEventAttendanceMode',
    location: m.online ? { '@type': 'VirtualLocation', url: m.url } : { '@type': 'Place', name: meetingPlace(m) }
  };
</script>

<SeoHead title="{m.name} — Meetings — Arabic Diraco" description={m.description.slice(0, 160) || `${when.date} · ${meetingPlace(m)}`} image={m.coverUrl ?? undefined} {schema} noIndex={m.hidden || data.outside} />

<div class="au-page mt-page">
  <a class="mt-back" href="/meetings">← All meetings</a>

  <div class="mt-layout">
    <div class="mt-main">
      <div class="mt-cover"><CoverArt title={m.name} image={m.coverUrl} ratio="16 / 9" showTitle={false} /></div>
      {#if m.hidden}<p class="mt-flag">Hidden from the meetings list</p>{/if}
      {#if data.outside}<p class="mt-flag">Outside the Dubai area: not shown to visitors</p>{/if}
      <h1 class="mt-title">{m.name}</h1>
      {#if m.organizer}<p class="mt-by">Hosted by {m.organizer}</p>{/if}

      <ul class="mt-facts">
        <li>
          <span class="mt-icon" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="5" width="18" height="16" rx="3" /><path d="M3 10h18M8 3v4M16 3v4" /></svg></span>
          <div><strong>{when.date}</strong><span>{when.time} · {when.zone}</span></div>
        </li>
        <li>
          <span class="mt-icon" aria-hidden="true">
            {#if m.online}<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="6" width="13" height="12" rx="3" /><path d="m16 10 5-3v10l-5-3" /></svg>
            {:else}<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 21s-7-6.2-7-12a7 7 0 0 1 14 0c0 5.8-7 12-7 12Z" /><circle cx="12" cy="9" r="2.5" /></svg>{/if}
          </span>
          <div>
            <strong>{meetingPlace(m)}</strong>
            <span>{m.online ? 'The link is sent to registered guests by Luma' : [m.city, m.country].filter(Boolean).join(', ') || 'Full address on Luma'}</span>
          </div>
        </li>
        {#if m.priceLabel}
          <li>
            <span class="mt-icon" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 9V5a2 2 0 0 1 2-2h4l12 12-6 6L3 9Z" /><circle cx="8" cy="8" r="1.5" /></svg></span>
            <div><strong>{m.priceLabel}</strong><span>Tickets on Luma</span></div>
          </li>
        {/if}
      </ul>

      {#if data.upcoming && m.lumaEventId}
        <section class="mt-reg" id="register" aria-labelledby="mt-reg-h">
          <h2 id="mt-reg-h">Register</h2>
          <iframe src={lumaEmbedUrl(m.lumaEventId)} title="Register for {m.name} on Luma" loading="lazy" allow="fullscreen; payment"></iframe>
        </section>
      {/if}

      {#if paragraphs.length}
        <section class="mt-about" aria-labelledby="mt-about-h">
          <h2 id="mt-about-h">About this meeting</h2>
          {#each paragraphs as p}<p>{p}</p>{/each}
        </section>
      {/if}
    </div>

    <aside class="mt-side" aria-label="Registration">
      <div class="mt-register">
        {#if data.upcoming}
          <h2>Join this meeting</h2>
          {#if m.priceLabel}<p class="mt-price">{m.priceLabel}</p>{/if}
          <a class="mt-cta" class:has-inline={!!m.lumaEventId} href={m.lumaEventId ? '#register' : m.url} target={m.lumaEventId ? undefined : '_blank'} rel={m.lumaEventId ? undefined : 'noopener noreferrer'}>Register</a>
          <a class="mt-luma" href={m.url} target="_blank" rel="noopener noreferrer">Open on Luma ↗</a>
          <p class="mt-note">Registration, tickets and reminders are handled by Luma.</p>
        {:else}
          <h2>This meeting has ended</h2>
          <a class="mt-luma" href={m.url} target="_blank" rel="noopener noreferrer">See it on Luma ↗</a>
        {/if}
      </div>
      {#if data.canManage}<a class="mt-edit" href="/meetings/manage">Manage meetings</a>{/if}
    </aside>
  </div>
</div>



<style>
  .mt-back {
    display: inline-block;
    margin: 0.5rem 0 1.25rem;
    font-weight: 600;
    color: var(--ad-muted);
    text-decoration: none;
  }

  .mt-layout {
    display: grid;
    grid-template-columns: minmax(0, 1fr) 22rem;
    gap: 3rem;
    align-items: start;
  }

  .mt-cover :global(.cover) {
    border-radius: 1.5rem;
  }

  .mt-flag {
    display: inline-block;
    margin: 1rem 0 0;
    padding: 0.25rem 0.625rem;
    border-radius: 999px;
    background: #fdecea;
    color: #c8372d;
    font-size: 0.8125rem;
    font-weight: 600;
  }

  .mt-title {
    margin: 1.25rem 0 0.375rem;
    font-size: clamp(1.75rem, 4vw, 2.5rem);
    line-height: 1.15;
    color: var(--ad-navy);
  }

  .mt-by {
    margin: 0;
    color: var(--ad-muted);
  }

  .mt-facts {
    list-style: none;
    margin: 1.5rem 0 0;
    padding: 0;
    display: grid;
    gap: 1rem;
  }

  .mt-facts li {
    display: flex;
    gap: 0.875rem;
    align-items: center;
  }

  .mt-facts div {
    display: grid;
    min-width: 0;
  }

  .mt-facts strong {
    color: var(--ad-navy);
  }

  .mt-facts span:not(.mt-icon) {
    font-size: 0.9375rem;
    color: var(--ad-muted);
  }

  .mt-icon {
    flex: none;
    display: grid;
    place-items: center;
    width: 2.75rem;
    height: 2.75rem;
    border-radius: 0.875rem;
    background: var(--ad-surface-2, #f1f3f5);
    color: var(--ad-navy);
  }

  .mt-icon svg {
    width: 1.25rem;
    height: 1.25rem;
  }

  .mt-about {
    margin-top: 2rem;
  }

  .mt-about h2,
  .mt-register h2 {
    margin: 0 0 0.75rem;
    font-size: 1.25rem;
    color: var(--ad-navy);
  }

  .mt-about p {
    margin: 0 0 1rem;
    line-height: 1.65;
    color: var(--ad-text, #29323d);
    overflow-wrap: anywhere;
  }

  .mt-side {
    position: sticky;
    top: 6rem;
  }

  .mt-register {
    padding: 1.5rem;
    border-radius: 1.5rem;
    background: var(--ad-surface-2, #f4f5f7);
  }

  .mt-price {
    margin: -0.25rem 0 1rem;
    color: var(--ad-muted);
    font-weight: 600;
  }

  .mt-cta {
    display: flex;
    align-items: center;
    justify-content: center;
    height: 3.25rem;
    border-radius: 999px;
    background: var(--ad-navy);
    color: #fff;
    font-weight: 700;
    font-size: 1.0625rem;
    text-decoration: none;
  }

  .mt-cta:hover {
    opacity: 0.92;
  }

  .mt-luma {
    display: block;
    margin-top: 0.875rem;
    text-align: center;
    font-weight: 600;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .mt-reg {
    margin-top: 2rem;
    scroll-margin-top: 7rem;
  }

  .mt-reg h2 {
    margin: 0 0 0.75rem;
    font-size: 1.25rem;
    color: var(--ad-navy);
  }

  .mt-reg iframe {
    display: block;
    width: 100%;
    height: 34rem;
    border: 0;
    border-radius: 1.5rem;
    background: var(--ad-surface-2, #f4f5f7);
  }

  @media (max-width: 640px) {
    .mt-cover {
      margin-inline: -1.25rem;
    }

    .mt-cover :global(.cover) {
      border-radius: 0;
    }

    .mt-register {
      margin-inline: -1.25rem;
      padding-inline: 1.25rem;
      border-radius: 0;
    }

    /* full width on phones: Luma's own 20px inset then lines its card
       up with the page text, and there are no rounded corners */
    .mt-reg iframe {
      width: 100vw;
      margin-inline: calc(50% - 50vw);
      height: 52rem;
      border-radius: 0;
    }
  }

  .mt-note {
    margin: 0.75rem 0 0;
    font-size: 0.8125rem;
    color: var(--ad-muted);
    text-align: center;
  }

  .mt-edit {
    display: block;
    margin-top: 1rem;
    text-align: center;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  @media (max-width: 900px) {
    .mt-layout {
      grid-template-columns: minmax(0, 1fr);
      gap: 2rem;
    }

    .mt-side {
      position: static;
    }

    /* the form is right on the page above: no second button needed */
    .mt-cta.has-inline {
      display: none;
    }
  }
</style>
