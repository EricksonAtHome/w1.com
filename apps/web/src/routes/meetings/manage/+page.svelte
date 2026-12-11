<script lang="ts">
  import { enhance } from '$app/forms';
  import SeoHead from '$components/common/SeoHead.svelte';
  import { meetingPlace, meetingWhen, type Meeting } from '$lib/meetings/types';

  export let data;
  export let form;

  let busy = false;
  const submit = () => {
    busy = true;
    return async ({ update }: { update: (o?: { reset?: boolean }) => Promise<void> }) => {
      await update({ reset: true });
      busy = false;
    };
  };

  function sub(m: Meeting) {
    const w = meetingWhen(m);
    return `${w.date} · ${w.time} ${w.zone} · ${meetingPlace(m)}`;
  }
</script>

<SeoHead title="Manage meetings — Arabic Diraco" noIndex />

<div class="au-page">
  <header class="au-hero">
    <div>
      <p class="au-hero-small"><a href="/meetings">Meetings</a></p>
      <h1 class="au-hero-big">Manage</h1>
    </div>
  </header>

  {#if !data.available}
    <p class="mg-msg err">The database is not configured, so meetings can't be saved.</p>
  {/if}

  <section class="mg-add" aria-labelledby="mg-add-h">
    <h2 id="mg-add-h">Add a meeting from Luma</h2>
    <p>
      Public events on <a href="https://luma.com/{data.city}" target="_blank" rel="noopener noreferrer">luma.com/{data.city}</a> are added automatically every 30 minutes{data.apiSync ? ', with the events of your Luma calendar' : ''}.
      To add another event, paste its Luma link. Only in-person meetings within {data.radiusKm} km of Dubai are shown.
    </p>
    <form method="POST" action="?/add" use:enhance={submit} class="mg-form">
      <input type="url" name="url" required placeholder="https://luma.com/…" aria-label="Luma event link" value={form && 'url' in form ? form.url : ''} />
      <button class="au-pill" type="submit" disabled={busy}>{busy ? 'Adding…' : 'Add meeting'}</button>
    </form>
    <form method="POST" action="?/sync" use:enhance={submit} class="mg-sync">
      <button class="mg-link" type="submit" disabled={busy}>{busy ? 'Working…' : 'Check Luma now'}</button>
    </form>
    {#if form?.error}<p class="mg-msg err" role="alert">{form.error}</p>{/if}
    {#if form?.added}<p class="mg-msg ok" role="status">Added “{form.added}”.</p>{/if}
    {#if form?.refreshed}<p class="mg-msg ok" role="status">Updated “{form.refreshed}” from Luma.</p>{/if}
    {#if form && 'synced' in form && form.synced !== undefined}
      <p class="mg-msg ok" role="status">
        Luma lists {form.synced} events: {form.newCount} new{form.removedCount ? `, ${form.removedCount} cancelled removed` : ''}{form.skippedCount ? `, ${form.skippedCount} outside the Dubai area skipped` : ''}.
      </p>
    {/if}
  </section>

  {#each [{ title: 'Upcoming', list: data.upcoming }, { title: 'Past', list: data.past }] as group}
    {#if group.list.length}
      <section class="au-section" aria-label={group.title}>
        <div class="au-section-head"><h2 class="au-section-title">{group.title}</h2></div>
        <ul class="mg-list">
          {#each group.list as m (m.slug)}
            <li class:hidden={m.hidden || m.outside}>
              <div class="mg-main">
                <a href="/meetings/{m.slug}" class="mg-name">{m.name}</a>
                <p>{sub(m)}</p>
                <p class="mg-tags">
                  <span>{m.source === 'api' ? 'Automatic from Luma' : 'Added by link'}</span>
                  {#if m.hidden}<span class="warn">Hidden</span>{/if}
                  {#if m.outside}<span class="warn">Outside Dubai area · not shown</span>{/if}
                  <a href={m.url} target="_blank" rel="noopener noreferrer">luma.com/{m.slug} ↗</a>
                </p>
              </div>
              <div class="mg-actions">
                <form method="POST" action="?/refresh" use:enhance={submit}><input type="hidden" name="slug" value={m.slug} /><button class="mg-link" disabled={busy}>Refresh</button></form>
                <form method="POST" action="?/hide" use:enhance={submit}>
                  <input type="hidden" name="slug" value={m.slug} /><input type="hidden" name="hidden" value={m.hidden ? '0' : '1'} />
                  <button class="mg-link" disabled={busy}>{m.hidden ? 'Show' : 'Hide'}</button>
                </form>
                {#if m.source === 'link'}
                  <form method="POST" action="?/remove" use:enhance={submit} on:submit={(e) => { if (!confirm(`Remove “${m.name}” from the site? The event stays on Luma.`)) e.preventDefault(); }}>
                    <input type="hidden" name="slug" value={m.slug} /><button class="mg-link danger" disabled={busy}>Remove</button>
                  </form>
                {/if}
              </div>
            </li>
          {/each}
        </ul>
      </section>
    {/if}
  {/each}
</div>

<style>
  .au-hero-small a {
    color: inherit;
  }

  .mg-add {
    padding: 1.5rem;
    border-radius: 1.5rem;
    background: var(--ad-surface-2, #f4f5f7);
  }

  .mg-add h2 {
    margin: 0 0 0.375rem;
    font-size: 1.25rem;
    color: var(--ad-navy);
  }

  .mg-add > p {
    margin: 0 0 1rem;
    color: var(--ad-muted);
  }

  .mg-form {
    display: flex;
    gap: 0.75rem;
    flex-wrap: wrap;
  }

  .mg-form input {
    flex: 1 1 16rem;
    min-width: 0;
    height: 3rem;
    padding: 0 1rem;
    border: 0;
    border-radius: 999px;
    background: #fff;
    font: inherit;
  }

  .mg-sync {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    align-items: baseline;
    margin-top: 1rem;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .mg-msg {
    margin: 1rem 0 0;
    font-weight: 600;
  }

  .mg-msg.err {
    color: #c8372d;
  }

  .mg-msg.ok {
    color: #138a4b;
  }

  .mg-list {
    list-style: none;
    margin: 0;
    padding: 0;
    display: grid;
    gap: 0.5rem;
  }

  .mg-list li {
    display: flex;
    gap: 1rem;
    align-items: center;
    justify-content: space-between;
    padding: 1rem 1.25rem;
    border-radius: 1.25rem;
    background: var(--ad-surface-2, #f4f5f7);
  }

  .mg-list li.hidden {
    opacity: 0.65;
  }

  .mg-main {
    min-width: 0;
  }

  .mg-name {
    font-weight: 700;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .mg-main p {
    margin: 0.25rem 0 0;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .mg-tags {
    display: flex;
    flex-wrap: wrap;
    gap: 0.75rem;
  }

  .mg-tags .warn {
    color: #c8372d;
    font-weight: 600;
  }

  .mg-tags a {
    color: inherit;
  }

  .mg-actions {
    display: flex;
    gap: 1rem;
    flex: none;
  }

  .mg-link {
    padding: 0;
    border: 0;
    background: none;
    font: inherit;
    font-weight: 600;
    color: var(--ad-navy);
    cursor: pointer;
  }

  .mg-link.danger {
    color: #c8372d;
  }

  .mg-link:disabled {
    opacity: 0.5;
    cursor: default;
  }

  @media (max-width: 640px) {
    .mg-list li {
      flex-direction: column;
      align-items: flex-start;
    }
  }
</style>
