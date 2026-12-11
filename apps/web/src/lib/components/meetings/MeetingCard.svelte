<script lang="ts">
  /** One meeting in a list: picture, date tile, name, time and place. */
  import CoverArt from '$components/audio/CoverArt.svelte';
  import { meetingPlace, meetingWhen, type Meeting } from '$lib/meetings/types';

  export let meeting: Meeting;
  export let compact = false;

  $: when = meetingWhen(meeting);
</script>

<a class="mt-card" class:compact href="/meetings/{meeting.slug}">
  <div class="mt-art">
    <CoverArt title={meeting.name} image={meeting.coverUrl} ratio={compact ? '1' : '16 / 9'} showTitle={false} />
  </div>
  <div class="mt-body">
    <div class="mt-date" aria-hidden="true"><span>{when.month}</span><strong>{when.day}</strong></div>
    <div class="mt-text">
      <h3 class="mt-name">{meeting.name}</h3>
      <p class="mt-meta"><time datetime={meeting.startAt}>{compact ? when.date : `${when.date.replace(/, \d{4}$/, '')} · ${when.time} ${when.zone}`}</time></p>
      <p class="mt-meta">
        {#if meeting.online}<span class="mt-online">Online</span>{:else}{meetingPlace(meeting)}{/if}
        {#if meeting.priceLabel && !compact}{' · '}{meeting.priceLabel}{/if}
      </p>
    </div>
  </div>
</a>

<style>
  .mt-card {
    display: flex;
    flex-direction: column;
    gap: 0.875rem;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .mt-art :global(.cover) {
    border-radius: 1.25rem;
  }

  /* phones: picture edge to edge, square corners; text keeps the page line */
  @media (max-width: 640px) {
    .mt-card:not(.compact) .mt-art {
      display: block;
      margin-inline: -1.25rem;
    }

    .mt-card:not(.compact) .mt-art :global(.cover) {
      border-radius: 0;
    }
  }

  .mt-card:hover .mt-name {
    text-decoration: underline;
    text-underline-offset: 3px;
  }

  .mt-body {
    display: flex;
    gap: 0.875rem;
    align-items: flex-start;
  }

  .mt-date {
    flex: none;
    display: grid;
    place-items: center;
    width: 3.25rem;
    padding: 0.375rem 0;
    border-radius: 0.875rem;
    background: var(--ad-surface-2, #f1f3f5);
    line-height: 1.1;
  }

  .mt-date span {
    font-size: 0.6875rem;
    font-weight: 700;
    letter-spacing: 0.06em;
    color: #c8372d;
  }

  .mt-date strong {
    font-size: 1.25rem;
    font-weight: 800;
  }

  .mt-text {
    min-width: 0;
  }

  .mt-name {
    margin: 0 0 0.25rem;
    font-size: 1.0625rem;
    font-weight: 700;
    line-height: 1.3;
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .mt-meta {
    margin: 0;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .mt-online {
    color: #138a4b;
    font-weight: 600;
  }

  .compact {
    flex-direction: row;
    align-items: center;
  }

  .compact .mt-art {
    flex: none;
    width: 4.5rem;
  }

  .compact .mt-art :global(.cover) {
    border-radius: 0.875rem;
  }

  .compact .mt-date {
    display: none;
  }

  .compact .mt-name {
    font-size: 1rem;
  }
</style>
