<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MeetingCard from '$components/meetings/MeetingCard.svelte';

  export let data;
</script>

<SeoHead title="Meetings — Arabic Diraco" description="Meetings, talks and events in and around Dubai. Register on Luma." />

<div class="au-page">
  <header class="au-hero">
    <div>
      <p class="au-hero-small">Talks, meetups and events in and around Dubai</p>
      <h1 class="au-hero-big">Meetings</h1>
    </div>
    {#if data.canManage}<a class="au-pill mt-manage" href="/meetings/manage">Manage meetings</a>{/if}
  </header>

  {#if data.upcoming.length === 0}
    <div class="mt-empty">
      <strong>No upcoming meetings</strong>
      {data.available ? 'New meetings in and around Dubai appear here as soon as they are on Luma.' : 'Meetings are not available right now. Please try again later.'}
    </div>
  {:else}
    <section class="au-section" aria-labelledby="mt-up">
      <div class="au-section-head"><h2 class="au-section-title" id="mt-up">Upcoming</h2></div>
      <ul class="mt-grid">
        {#each data.upcoming as m (m.slug)}
          <li><MeetingCard meeting={m} /></li>
        {/each}
      </ul>
    </section>
  {/if}

  {#if data.past.length > 0}
    <section class="au-section" aria-labelledby="mt-past">
      <div class="au-section-head"><h2 class="au-section-title" id="mt-past">Past meetings</h2></div>
      <ul class="mt-list">
        {#each data.past as m (m.slug)}
          <li><MeetingCard meeting={m} compact /></li>
        {/each}
      </ul>
    </section>
  {/if}
</div>

<style>
  .mt-manage {
    align-self: flex-end;
    text-decoration: none;
  }

  .mt-grid {
    list-style: none;
    margin: 0;
    padding: 0;
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(17rem, 1fr));
    gap: 2rem 1.5rem;
  }

  .mt-list {
    list-style: none;
    margin: 0;
    padding: 0;
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(20rem, 1fr));
    gap: 1rem 1.5rem;
  }

  .mt-empty {
    margin: 2rem 0;
    padding: 2.5rem 1.5rem;
    border-radius: 1.5rem;
    background: var(--ad-surface-2, #f4f5f7);
    text-align: center;
    color: var(--ad-muted);
  }

  .mt-empty strong {
    display: block;
    margin-bottom: 0.375rem;
    font-size: 1.125rem;
    color: var(--ad-navy);
  }
</style>
