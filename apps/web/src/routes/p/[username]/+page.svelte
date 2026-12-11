<script lang="ts">
  import { page } from '$app/stores';
  import SeoHead from '$components/common/SeoHead.svelte';
  import ShareButton from '$components/social/ShareButton.svelte';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import { interestOptions } from '$lib/profile/interests';

  export let data;

  $: p = data.profile;
  $: shown = interestOptions.filter((o) => p.interests.includes(o.id));
  $: joined = new Date(p.createdAt).toLocaleDateString('en-US', { month: 'long', year: 'numeric' });
  $: websiteLabel = p.website ? p.website.replace(/^https?:\/\//, '').replace(/\/$/, '') : '';
  $: profileUrl = `${$page.url.origin}/p/${p.username}`;

  let tab: 'interests' | 'about' = 'interests';
  $: if (shown.length === 0 && tab === 'interests') tab = 'about';

  const icons: Record<string, string> = {
    news: 'M5 5h11v14H6a1 1 0 0 1-1-1zM16 9h3v8.5a1.5 1.5 0 0 1-3 0M8 8.5h5M8 12h5M8 15.5h3',
    podcasts: 'M12 3a3 3 0 0 0-3 3v5a3 3 0 0 0 6 0V6a3 3 0 0 0-3-3zM6 11a6 6 0 0 0 12 0M12 17v4',
    radio: 'M9 9a4.2 4.2 0 0 0 0 6M15 9a4.2 4.2 0 0 1 0 6M6.5 6.5a8 8 0 0 0 0 11M17.5 6.5a8 8 0 0 1 0 11M12 12h.01',
    tv: 'M4 6h16v11H4zM9 21h6M12 17v4',
    books: 'M5 4.5h5a2 2 0 0 1 2 2V20a1.5 1.5 0 0 0-1.5-1.5H5zM19 4.5h-5a2 2 0 0 0-2 2V20a1.5 1.5 0 0 1 1.5-1.5H19z',
    audio: 'M9 18V6l10-2v12M9 18a2.5 2.5 0 1 1-5 0 2.5 2.5 0 0 1 5 0zM19 16a2.5 2.5 0 1 1-5 0 2.5 2.5 0 0 1 5 0z'
  };
</script>

<SeoHead
  title="{p.displayName} (@{p.username}) — Arabic Diraco"
  description={p.bio || `${p.displayName} on Arabic Diraco.`}
  image={p.avatarUrl ?? undefined}
/>

<div class="pp">
  <!-- cover with tools on top, like a profile photo header -->
  <div class="pp-cover">
    {#if p.avatarUrl}
      <img class="pp-cover-photo" src={p.avatarUrl} alt="" aria-hidden="true" />
    {:else}
      <CoverArt title={p.username} showTitle={false} ratio="4 / 1" />
    {/if}
    <div class="pp-tools">
      {#if data.isOwner}
        <a class="tool edit" href="/profile/edit" aria-label="Edit profile">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 20h4L19 9l-4-4L4 16zM13.5 6.5l4 4" /></svg>
        </a>
      {/if}
    </div>
  </div>

  <section class="pp-card">
    <span class="pp-avatar">
      {#if p.avatarUrl}<img src={p.avatarUrl} alt="" />{:else}{p.displayName.charAt(0).toUpperCase()}{/if}
    </span>

    <div class="pp-headrow">
      <div class="pp-id">
        <h1 class="pp-name">{p.displayName}</h1>
        <p class="pp-role">Member of <strong>Arabic Diraco</strong></p>
        <p class="pp-handle">@{p.username}</p>
      </div>
      <div class="pp-actions">
        <ShareButton title="{p.displayName} on Arabic Diraco" url={profileUrl} />
        {#if data.isOwner}
          <a class="pp-edit" href="/profile/edit">Edit profile</a>
        {:else if data.canMessage}
          <form class="pp-msg-form" method="POST" action="/messages/new">
            <input type="hidden" name="to" value={p.username} />
            <button class="pp-edit" type="submit">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 6.5a3 3 0 0 1 3-3h12a3 3 0 0 1 3 3v8a3 3 0 0 1-3 3h-6.6l-4.8 3.6a.6.6 0 0 1-1-.5v-3.1A3 3 0 0 1 3 14.5z" /></svg>
              Message
            </button>
          </form>
        {/if}
      </div>
    </div>

    <ul class="pp-facts">
      {#if p.location}
        <li>
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 21s-6.5-5.6-6.5-11a6.5 6.5 0 0 1 13 0c0 5.4-6.5 11-6.5 11z" /><circle cx="12" cy="10" r="2.3" /></svg>
          {p.location}
        </li>
      {/if}
      <li>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="4" y="5" width="16" height="15" rx="2" /><path d="M4 10h16M9 3v4M15 3v4" /></svg>
        Joined {joined}
      </li>
      {#if p.website}
        <li>
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1" /></svg>
          <a href={p.website} rel="nofollow noopener ugc" target="_blank">{websiteLabel}</a>
        </li>
      {/if}
    </ul>

    {#if p.bio}
      <p class="pp-bio">{p.bio}</p>
    {:else if data.isOwner}
      <p class="pp-bio muted">You haven't written a bio yet. <a href="/profile/edit">Add one</a>.</p>
    {/if}

    <div class="pp-tabs" role="tablist" aria-label="Profile sections">
      {#if shown.length > 0}
        <button type="button" role="tab" aria-selected={tab === 'interests'} class:active={tab === 'interests'} on:click={() => (tab = 'interests')}>Interests</button>
      {/if}
      <button type="button" role="tab" aria-selected={tab === 'about'} class:active={tab === 'about'} on:click={() => (tab = 'about')}>About</button>
    </div>

    {#if tab === 'interests' && shown.length > 0}
      <p class="pp-hint">Tap a card to explore, or press + to open the section.</p>
      <div role="tabpanel"><ul class="pp-cards">
        {#each shown as o, i (o.id)}
          <li class="pp-item">
            <div class="pp-item-art">
              <CoverArt title={o.label} tone={i} showTitle={false}>
                <svg slot="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d={icons[o.id]} /></svg>
              </CoverArt>
            </div>
            <div class="pp-item-main">
              <a class="pp-item-title" href={o.href}>{o.label}</a>
              <span class="pp-item-blurb">{o.blurb}</span>
            </div>
            <a class="pp-plus" href={o.href} aria-label="Open {o.label}">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><circle cx="12" cy="12" r="9" /><path d="M12 8v8M8 12h8" /></svg>
            </a>
          </li>
        {/each}
      </ul></div>
    {:else}
      <div role="tabpanel"><dl class="pp-about">
        <div><dt>Name</dt><dd>{p.displayName}</dd></div>
        <div><dt>Username</dt><dd>@{p.username}</dd></div>
        {#if p.location}<div><dt>Location</dt><dd>{p.location}</dd></div>{/if}
        <div><dt>Member since</dt><dd>{joined}</dd></div>
        {#if p.website}<div><dt>Website</dt><dd><a href={p.website} rel="nofollow noopener ugc" target="_blank">{websiteLabel}</a></dd></div>{/if}
      </dl></div>
    {/if}
  </section>
</div>

<style>
  .pp {
    max-width: 72rem;
    margin: 0 auto;
    padding: 0 1.25rem 3rem;
  }

  .pp-cover {
    position: relative;
    height: 13rem;
    overflow: hidden;
  }

  .pp-cover :global(.cover) {
    position: absolute;
    inset: 0;
    height: 100%;
    aspect-ratio: auto !important;
    border-radius: 0;
  }

  .pp-cover :global(.cover svg) {
    width: 100%;
    height: 100%;
  }

  /* the profile photo, blurred, as a soft backdrop */
  .pp-cover-photo {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    object-fit: cover;
    object-position: center 30%;
    filter: blur(22px) saturate(1.15);
    transform: scale(1.2);
  }

  .pp-cover::after {
    content: '';
    position: absolute;
    inset: 0;
    background: linear-gradient(180deg, rgba(16, 18, 24, 0.15), rgba(16, 18, 24, 0.35));
    pointer-events: none;
  }

  .pp-tools {
    z-index: 1;
    position: absolute;
    inset: 1rem 1rem auto;
    display: flex;
    justify-content: space-between;
  }

  .tool {
    display: grid;
    place-items: center;
    width: 2.75rem;
    height: 2.75rem;
    border-radius: 50%;
    background: rgba(255, 255, 255, 0.85);
    backdrop-filter: blur(6px);
    color: var(--ad-navy);
    transition: background 0.15s ease;
  }

  .tool.edit {
    margin-left: auto;
  }

  .tool:hover {
    background: #ffffff;
  }

  .tool svg {
    width: 1.25rem;
    height: 1.25rem;
  }

  /* white sheet that curves up over the cover */
  .pp-card {
    position: relative;
    margin: -4rem 0 0;
    padding: 4.25rem 2.5rem 2.5rem;
    border-radius: 2rem 2rem 1.25rem 1.25rem;
    background: #ffffff;
    box-shadow: 0 -12px 30px rgba(16, 18, 24, 0.06);
  }

  .pp-avatar {
    position: absolute;
    top: -3.25rem;
    left: 2.5rem;
    display: grid;
    place-items: center;
    width: 6.5rem;
    height: 6.5rem;
    overflow: hidden;
    border-radius: 50%;
    background: var(--ad-palm);
    color: #ffffff;
    font-family: var(--ad-heading-font);
    font-size: 2.5rem;
    font-weight: 700;
    box-shadow: 0 0 0 5px #ffffff, 0 10px 24px rgba(16, 18, 24, 0.15);
  }

  .pp-avatar img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .pp-headrow {
    display: flex;
    align-items: flex-start;
    justify-content: space-between;
    gap: 1rem;
    flex-wrap: wrap;
  }

  .pp-id {
    min-width: 0;
  }

  .pp-name {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.875rem, 4vw, 2.5rem);
    font-weight: 800;
    line-height: 1.1;
    color: var(--ad-navy);
    overflow-wrap: anywhere;
  }

  .pp-role {
    margin: 0.375rem 0 0;
    font-size: 1rem;
    color: #4f5b68;
  }

  .pp-role strong {
    color: var(--ad-navy);
  }

  .pp-handle {
    margin: 0.125rem 0 0;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  /* Share and Edit: same height, corners and baseline, centred on the name line */
  .pp-actions {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    min-height: 2.75rem;
  }

  .pp-actions :global(.share-btn),
  .pp-edit {
    box-sizing: border-box;
    display: inline-flex;
    align-items: center;
    gap: 0.4rem;
    height: 2.5rem;
    padding: 0 1rem;
    border: 0;
    border-radius: 0.5rem;
    font-size: 0.875rem;
    font-weight: 700;
    line-height: 1;
  }

  .pp-actions :global(.share-btn) {
    background: var(--ad-band);
    color: var(--ad-navy);
  }

  .pp-actions :global(.share-btn:hover) {
    background: var(--ad-fill-hover);
  }

  .pp-edit {
    background: var(--ad-navy);
    color: #ffffff;
    text-decoration: none;
    font-family: inherit;
    cursor: pointer;
  }

  .pp-edit svg {
    width: 1rem;
    height: 1rem;
  }

  .pp-msg-form {
    display: contents;
  }

  .pp-edit:hover {
    background: var(--ad-palm);
  }

  .pp-facts {
    list-style: none;
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem 1.25rem;
    margin: 1rem 0 0;
    padding: 0;
    font-size: 0.9375rem;
    color: #4f5b68;
  }

  .pp-facts li {
    display: inline-flex;
    align-items: center;
    gap: 0.375rem;
    min-width: 0;
  }

  .pp-facts svg {
    flex: 0 0 auto;
    width: 1.125rem;
    height: 1.125rem;
    color: var(--ad-gold);
  }

  .pp-facts a {
    color: var(--ad-palm);
    overflow-wrap: anywhere;
  }

  .pp-bio {
    max-width: 44rem;
    margin: 1.25rem 0 0;
    font-size: 1.0625rem;
    line-height: 1.65;
    color: #2f3b47;
    white-space: pre-line;
    overflow-wrap: anywhere;
  }

  .pp-bio.muted {
    color: var(--ad-muted);
  }

  .pp-bio a {
    color: var(--ad-palm);
  }

  .pp-tabs {
    display: flex;
    gap: 1.75rem;
    margin-top: 2rem;
    padding-top: 1.25rem;
    border-top: 1px solid var(--ad-line);
  }

  .pp-tabs button {
    padding: 0 0 0.375rem;
    border: 0;
    border-bottom: 2px solid transparent;
    background: none;
    font: inherit;
    font-size: 1rem;
    font-weight: 500;
    color: var(--ad-muted);
    cursor: pointer;
  }

  .pp-tabs button.active {
    border-bottom-color: var(--ad-navy);
    font-weight: 700;
    color: var(--ad-navy);
  }

  .pp-hint {
    margin: 0.75rem 0 0;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .pp-cards {
    list-style: none;
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 0.875rem;
    margin: 1.25rem 0 0;
    padding: 0;
  }

  .pp-item {
    position: relative;
    display: flex;
    align-items: center;
    gap: 1rem;
    padding: 0.875rem 1rem;
    border-radius: 0.875rem;
    background: #f5f7fa;
    transition: background 0.15s ease;
  }

  .pp-item:hover {
    background: #edf1f5;
  }

  .pp-item-art {
    flex: 0 0 3.75rem;
    width: 3.75rem;
  }

  .pp-item-art :global(.cover-icon) {
    width: 55%;
  }

  .pp-item-main {
    flex: 1;
    min-width: 0;
    display: flex;
    flex-direction: column;
  }

  .pp-item-title {
    font-family: var(--ad-heading-font);
    font-size: 1.0625rem;
    font-weight: 700;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .pp-item-title::after {
    content: '';
    position: absolute;
    inset: 0;
  }

  .pp-item-blurb {
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .pp-plus {
    position: relative;
    z-index: 1;
    color: var(--ad-navy);
  }

  .pp-plus svg {
    width: 2rem;
    height: 2rem;
  }

  .pp-plus:hover {
    color: var(--ad-palm);
  }

  .pp-about {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 0.75rem;
    margin: 1.25rem 0 0;
  }

  .pp-about div {
    padding: 0.875rem 1rem;
    border-radius: 0.75rem;
    background: #f5f7fa;
    min-width: 0;
  }

  .pp-about dt {
    font-size: 0.8125rem;
    color: var(--ad-muted);
  }

  .pp-about dd {
    margin: 0.125rem 0 0;
    font-weight: 600;
    color: var(--ad-navy);
    overflow-wrap: anywhere;
  }

  .pp-about a {
    color: var(--ad-palm);
  }

  @media (max-width: 700px) {
    .pp {
      padding: 0 0 2rem;
    }

    .pp-cover {
      height: 13rem;
      border-radius: 0;
    }

    .pp-card {
      margin-top: -2rem;
      padding: 3.75rem 1.25rem 1.75rem;
      border-radius: 1.75rem 1.75rem 0 0;
    }

    .pp-avatar {
      top: -3rem;
      left: 1.25rem;
      width: 5.5rem;
      height: 5.5rem;
      font-size: 2rem;
    }

    .pp-cards,
    .pp-about {
      grid-template-columns: minmax(0, 1fr);
    }
  }
</style>
