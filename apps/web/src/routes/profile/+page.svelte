<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import { itemHref } from '$lib/home/sectionPresentation';

  export let data;

  $: user = data.user;
  $: profile = data.profile;
  $: name = profile?.displayName || user.displayName;
  $: username = profile?.username || user.username;

  // how complete the public profile is
  $: steps = [
    { done: Boolean(user.avatarUrl), label: 'Profile photo' },
    { done: Boolean(profile?.bio), label: 'Bio' },
    { done: Boolean(profile?.location), label: 'Location' },
    { done: Boolean(profile?.interests.length), label: 'Interests' },
    { done: Boolean(profile?.website), label: 'Website' }
  ];
  $: completion = Math.round(((1 + steps.filter((s) => s.done).length) / (steps.length + 1)) * 100);
  $: nextStep = steps.find((s) => !s.done)?.label;

  // activity of the last 7 days, one bar per day
  const DAY = 86_400_000;
  function startOfDay(d: Date): number {
    return new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
  }
  $: today = startOfDay(new Date());
  $: week = Array.from({ length: 7 }, (_, i) => {
    const t = today - (6 - i) * DAY;
    const d = new Date(t);
    const count = data.history.filter((h) => h.consumedAtUtc && startOfDay(new Date(h.consumedAtUtc)) === t).length;
    return {
      key: t,
      day: d.toLocaleDateString('en-US', { weekday: 'short' }),
      date: d.getDate(),
      count,
      isToday: t === today
    };
  });
  $: weekTotal = week.reduce((n, d) => n + d.count, 0);
  $: peak = Math.max(1, ...week.map((d) => d.count));

  $: recent = data.history.slice(0, 5);

  function dayLabel(iso?: string): string {
    if (!iso) return '—';
    return new Date(iso).toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
  }
  function timeLabel(iso?: string): string {
    if (!iso) return '';
    return new Date(iso).toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' }).toLowerCase();
  }
  function typeLabel(t: string): string {
    const k = t.toLowerCase();
    if (k === 'article') return 'Article';
    if (k.includes('episode') || k === 'podcast') return 'Podcast';
    if (k === 'book') return 'Book';
    if (k.includes('radio')) return 'Radio';
    return 'Audio';
  }
  function status(p?: number): { text: string; tone: 'done' | 'busy' | 'open' } {
    if (p !== undefined && p >= 95) return { text: 'Finished', tone: 'done' };
    if (p && p > 0) return { text: `${Math.round(p)}% done`, tone: 'busy' };
    return { text: 'Opened', tone: 'open' };
  }
</script>

<SeoHead
  title="Dashboard — Arabic Diraco"
  description="Your Arabic Diraco profile, activity and saved items."
  noIndex={true}
/>

<div class="au-page dash">
  <header class="dash-head">
    <h1 class="dash-title">Dashboard</h1>
    <div class="dash-tools">
      <a class="au-round sm ghost" href="/notifications" aria-label="Notifications">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M6 9a6 6 0 1 1 12 0c0 6 2.5 7.5 2.5 7.5h-17S6 15 6 9" /><path d="M10 20a2 2 0 0 0 4 0" /></svg>
      </a>
      <a class="au-round sm ghost" href="/search" aria-label="Search">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><circle cx="11" cy="11" r="7" /><path d="m20 20-3.5-3.5" /></svg>
      </a>
    </div>
  </header>

  {#if data.justSaved}
    <p class="dash-flash" role="status">Your profile is saved.</p>
  {/if}

  <div class="dash-grid">
    <div class="dash-main">
      <!-- profile card -->
      <section class="me-card" aria-label="Your profile">
        <div class="me-row">
          <span class="me-avatar">
            {#if user.avatarUrl}<img src={user.avatarUrl} alt="" />{:else}{name.charAt(0).toUpperCase()}{/if}
          </span>
          <div class="me-text">
            <p class="me-name">{name}</p>
            <p class="me-handle">@{username}</p>
          </div>
          <div class="me-side">
            <a class="me-edit" href="/profile/edit">Edit</a>
            <span class="me-pct">{completion}% complete</span>
          </div>
        </div>
        <div class="me-links">
          {#if profile}<a href="/p/{username}">View public profile</a>{/if}
          <a href="/saved">Saved</a>
          <a href="/settings">Settings</a>
          {#if nextStep && profile}<a class="me-tip" href="/profile/edit">Add: {nextStep.toLowerCase()}</a>{/if}
        </div>
        <div class="me-bar" role="progressbar" aria-label="Profile completion" aria-valuenow={completion} aria-valuemin="0" aria-valuemax="100">
          <span style="width: {completion}%"></span>
        </div>
      </section>

      <!-- recent activity -->
      <section class="au-section" aria-labelledby="dash-recent">
        <div class="au-section-head">
          <h2 class="au-section-title" id="dash-recent">Recent activity</h2>
          <a class="au-see-all" href="/discover">Discover</a>
        </div>
        {#if recent.length > 0}
          <ul class="act-list">
            {#each recent as h (h.id + (h.consumedAtUtc ?? ''))}
              {@const st = status(h.progressPercentage)}
              <li class="act">
                <div class="act-when">
                  <strong>{dayLabel(h.consumedAtUtc)}</strong>
                  <span>{timeLabel(h.consumedAtUtc)}</span>
                </div>
                <div class="act-what">
                  <a class="act-title" href={itemHref({ type: h.type, id: h.id })}>{h.title}</a>
                  <span class="act-type">{typeLabel(h.type)}{#if h.creator}{" · "}{h.creator}{/if}</span>
                </div>
                <span class="act-status {st.tone}">{st.text}</span>
              </li>
            {/each}
          </ul>
        {:else}
          <p class="dash-empty">What you read and listen to shows up here.</p>
        {/if}
      </section>
    </div>

    <div class="dash-side">
      <!-- weekly report -->
      <section aria-labelledby="dash-report">
        <div class="au-section-head">
          <h2 class="au-section-title" id="dash-report">Activity report</h2>
          <span class="au-see-all">Last 7 days</span>
        </div>
        <div class="chart" role="img" aria-label="{weekTotal} items in the last 7 days">
          {#each week as d (d.key)}
            <div class="col" class:today={d.isToday}>
              <span class="col-day">{d.day}</span>
              <span class="col-date">{d.date}</span>
              <div class="col-track">
                <div class="col-bar" class:zero={d.count === 0} style="height: {d.count === 0 ? 0 : 18 + (d.count / peak) * 82}%">
                  {#if d.count > 0}<span>{d.count}</span>{/if}
                </div>
              </div>
            </div>
          {/each}
        </div>
        <ul class="stats">
          <li><span>This week</span><strong>{weekTotal}</strong></li>
          <li><span>Saved</span><strong>{data.savedCount}</strong></li>
          <li><span>Plan</span><strong>{data.subscription?.tier ?? 'Free'}</strong></li>
        </ul>
      </section>

      <!-- saved -->
      <section class="au-section" aria-labelledby="dash-saved">
        <div class="au-section-head">
          <h2 class="au-section-title" id="dash-saved">Saved</h2>
          {#if data.savedCount > 0}<a class="au-see-all" href="/saved">View all</a>{/if}
        </div>
        {#if data.saved.length > 0}
          <ul class="au-list one">
            {#each data.saved as item (item.id)}
              <li class="au-row">
                <div class="au-row-art sm"><CoverArt title={item.title ?? ''} image={item.imageUrl} showTitle={false} /></div>
                <div class="au-row-main">
                  <h3 class="au-row-title wrap"><a href={itemHref({ type: item.contentType, id: item.slug || item.contentId })}>{item.title ?? 'Untitled'}</a></h3>
                  <p class="au-meta"><span>{typeLabel(item.contentType)}</span>{#if item.author || item.authorOrCreator}<span class="sep"></span><span>{item.author || item.authorOrCreator}</span>{/if}</p>
                </div>
              </li>
            {/each}
          </ul>
        {:else}
          <p class="dash-empty">Bookmark stories, episodes or books to find them here.</p>
        {/if}
      </section>
    </div>
  </div>
</div>

<style>
  .dash-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1rem;
    margin-bottom: 1.75rem;
  }

  .dash-title {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.875rem, 4vw, 2.5rem);
    font-weight: 800;
    color: var(--ad-navy);
  }

  .dash-tools {
    display: flex;
    gap: 0.5rem;
  }

  .dash-flash {
    margin: 0 0 1.5rem;
    padding: 0.75rem 1rem;
    border-radius: 0.625rem;
    background: #e8f5ec;
    color: #1d6b3a;
    font-weight: 600;
  }

  .dash-grid {
    display: grid;
    grid-template-columns: minmax(0, 1.15fr) minmax(0, 1fr);
    gap: 3.5rem;
    align-items: start;
  }

  .dash-main,
  .dash-side {
    min-width: 0;
  }

  /* profile card with completion bar along the bottom */
  .me-card {
    position: relative;
    overflow: hidden;
    padding: 1.25rem 1.25rem 1.5rem;
    border: 1px solid var(--ad-line);
    border-radius: 1rem;
    background: linear-gradient(180deg, #f7f9fb, #f1f4f7);
  }

  .me-row {
    display: flex;
    align-items: center;
    gap: 1rem;
  }

  .me-avatar {
    flex: 0 0 auto;
    display: grid;
    place-items: center;
    width: 4rem;
    height: 4rem;
    overflow: hidden;
    border-radius: 50%;
    background: var(--ad-palm);
    color: #ffffff;
    font-family: var(--ad-heading-font);
    font-size: 1.5rem;
    font-weight: 700;
    box-shadow: 0 0 0 3px #ffffff;
  }

  .me-avatar img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .me-text {
    flex: 1;
    min-width: 0;
  }

  .me-name {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: 1.25rem;
    font-weight: 700;
    color: var(--ad-navy);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .me-handle {
    margin: 0.125rem 0 0;
    color: var(--ad-muted);
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .me-side {
    display: flex;
    flex-direction: column;
    align-items: flex-end;
    gap: 0.625rem;
    text-align: right;
  }

  .me-edit {
    font-weight: 700;
    color: #b42318;
    text-decoration: none;
  }

  .me-edit:hover {
    text-decoration: underline;
  }

  .me-pct {
    font-size: 0.8125rem;
    color: var(--ad-muted);
    white-space: nowrap;
  }

  .me-links {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    margin-top: 1.125rem;
  }

  .me-links a {
    padding: 0.375rem 0.75rem;
    border-radius: 0.5rem;
    background: #ffffff;
    border: 1px solid var(--ad-line);
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .me-links a:hover {
    border-color: var(--ad-palm);
    color: var(--ad-palm);
  }

  .me-links a.me-tip {
    border-style: dashed;
    color: var(--ad-muted);
  }

  .me-bar {
    position: absolute;
    left: 0;
    right: 0;
    bottom: 0;
    height: 4px;
    background: #e2e7ec;
  }

  .me-bar span {
    display: block;
    height: 100%;
    background: linear-gradient(90deg, var(--ad-navy), var(--ad-sky));
    border-radius: 0 4px 4px 0;
  }

  /* activity rows: date block | what | status */
  .act-list {
    list-style: none;
    margin: 0;
    padding: 0;
    display: grid;
    gap: 0.75rem;
  }

  .act {
    position: relative;
    display: grid;
    grid-template-columns: 5.5rem minmax(0, 1fr) auto;
    align-items: center;
    gap: 1rem;
    padding: 1rem 1.125rem;
    border: 1px solid var(--ad-line);
    border-radius: 0.75rem;
    background: #ffffff;
    transition: border-color 0.15s ease, box-shadow 0.15s ease;
  }

  .act:hover {
    border-color: #cfd7df;
    box-shadow: 0 6px 18px rgba(16, 18, 24, 0.06);
  }

  .act-when {
    display: flex;
    flex-direction: column;
    padding-right: 1rem;
    border-right: 1px solid var(--ad-line);
  }

  .act-when strong {
    font-family: var(--ad-heading-font);
    font-size: 1.0625rem;
    color: var(--ad-navy);
    white-space: nowrap;
  }

  .act-when span {
    font-size: 0.8125rem;
    color: var(--ad-muted);
  }

  .act-what {
    min-width: 0;
    display: flex;
    flex-direction: column;
  }

  .act-title {
    font-size: 1.0625rem;
    font-weight: 600;
    color: var(--ad-navy);
    text-decoration: none;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .act-title::after {
    content: '';
    position: absolute;
    inset: 0;
  }

  .act-type {
    font-size: 0.8125rem;
    color: var(--ad-muted);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .act-status {
    font-size: 0.8125rem;
    font-weight: 600;
    white-space: nowrap;
  }

  .act-status.done {
    color: #1f8a4c;
  }

  .act-status.busy {
    color: var(--ad-palm);
  }

  .act-status.open {
    color: var(--ad-muted);
  }

  /* weekly bar chart */
  .chart {
    display: grid;
    grid-template-columns: repeat(7, minmax(0, 1fr));
    height: 15rem;
    border: 1px solid var(--ad-line);
    border-radius: 0.875rem;
    overflow: hidden;
    background: #ffffff;
  }

  .col {
    display: flex;
    flex-direction: column;
    align-items: center;
    padding-top: 0.75rem;
    border-right: 1px solid var(--ad-line);
    min-width: 0;
  }

  .col:last-child {
    border-right: 0;
  }

  .col-day {
    font-size: 0.75rem;
    color: var(--ad-muted);
  }

  .col-date {
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--ad-navy);
  }

  .col.today .col-day,
  .col.today .col-date {
    color: var(--ad-palm);
  }

  .col-track {
    flex: 1;
    width: 100%;
    display: flex;
    align-items: flex-end;
    margin-top: 0.5rem;
  }

  .col-bar {
    width: 100%;
    display: flex;
    align-items: flex-end;
    justify-content: center;
    padding-bottom: 0.5rem;
    background: linear-gradient(180deg, var(--ad-palm), var(--ad-navy));
    transition: height 0.4s ease;
  }

  .col.today .col-bar {
    background: linear-gradient(180deg, var(--ad-sky), var(--ad-palm));
  }

  .col-bar.zero {
    padding: 0;
  }

  .col-bar span {
    font-size: 0.8125rem;
    font-weight: 700;
    color: #ffffff;
  }

  .stats {
    list-style: none;
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 0.625rem;
    margin: 0.875rem 0 0;
    padding: 0;
  }

  .stats li {
    display: flex;
    flex-direction: column;
    gap: 0.125rem;
    padding: 0.75rem 0.875rem;
    border: 1px solid var(--ad-line);
    border-radius: 0.625rem;
  }

  .stats span {
    font-size: 0.8125rem;
    color: var(--ad-muted);
  }

  .stats strong {
    font-family: var(--ad-heading-font);
    font-size: 1.25rem;
    color: var(--ad-navy);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .au-row-art.sm {
    flex-basis: 4rem;
    width: 4rem;
  }

  .dash-empty {
    margin: 0;
    padding: 1.25rem;
    border: 1px dashed var(--ad-line);
    border-radius: 0.75rem;
    color: var(--ad-muted);
  }

  @media (max-width: 960px) {
    .dash-grid {
      grid-template-columns: minmax(0, 1fr);
      gap: 2.5rem;
    }
  }

  @media (max-width: 480px) {
    .act {
      grid-template-columns: 4.25rem minmax(0, 1fr);
      gap: 0.75rem;
      padding: 0.875rem;
    }

    .act-when {
      padding-right: 0.75rem;
    }

    .act-status {
      grid-column: 2;
    }

    .me-row {
      flex-wrap: wrap;
    }

    .me-text {
      flex-basis: calc(100% - 5rem);
    }

    .me-side {
      flex: 1 0 100%;
      flex-direction: row;
      justify-content: space-between;
      align-items: center;
    }

    .chart {
      height: 13rem;
    }
  }
</style>
