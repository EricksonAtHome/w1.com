<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';

  export let data;

  const tiles = [
    { href: '/saved', title: 'Saved', text: 'Stories, episodes and books you bookmarked', icon: 'M7 4h10a1 1 0 0 1 1 1v15l-6-4-6 4V5a1 1 0 0 1 1-1z' },
    { href: '/playlists', title: 'Playlists', text: 'Your lists of audio and podcasts', icon: 'M4 6h12M4 11h12M4 16h7M18 13v6M15 16h6' },
    { href: '/profile', title: 'Dashboard', text: 'Your activity and profile at a glance', icon: 'M4 13h6V4H4zM14 20h6v-9h-6zM14 4h6v4h-6zM4 20h6v-3H4z' },
    { href: '/profile/edit', title: 'Edit profile', text: 'Name, username, bio and interests', icon: 'M4 20h4L19 9l-4-4L4 16zM13.5 6.5l4 4' },
    { href: '/notifications', title: 'Notifications', text: 'Replies, follows and updates', icon: 'M6 9a6 6 0 1 1 12 0c0 6 2.5 7.5 2.5 7.5h-17S6 15 6 9M10 20a2 2 0 0 0 4 0' },
    { href: '/settings', title: 'Settings', text: 'Preferences, devices and security', icon: 'M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM19.4 13a7.6 7.6 0 0 0 0-2l2-1.6-2-3.4-2.4 1a7.4 7.4 0 0 0-1.7-1L15 3.5h-4l-.4 2.5a7.4 7.4 0 0 0-1.7 1l-2.4-1-2 3.4 2 1.6a7.6 7.6 0 0 0 0 2l-2 1.6 2 3.4 2.4-1a7.4 7.4 0 0 0 1.7 1l.4 2.5h4l.4-2.5a7.4 7.4 0 0 0 1.7-1l2.4 1 2-3.4z' }
  ];
</script>

<SeoHead title="Workspace — Arabic Diraco" description="Your Arabic Diraco workspace." noIndex={true} />

<div class="au-page">
  <header class="pg-head">
    <h1 class="pg-title">Workspace</h1>
    <p class="pg-sub">Everything you keep and manage on Arabic Diraco, {data.user.displayName.split(' ')[0]}.</p>
  </header>

  <ul class="tiles">
    {#each tiles as t (t.href)}
      <li class="tile">
        <span class="tile-icon" aria-hidden="true">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d={t.icon} /></svg>
        </span>
        <div class="tile-main">
          <a class="tile-title" href={t.href}>{t.title}</a>
          <span class="tile-text">{t.text}</span>
        </div>
        <svg class="tile-go" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6" /></svg>
      </li>
    {/each}
  </ul>

  <p class="soon">More tools for your projects, drafts and uploads are coming to the workspace soon.</p>
</div>

<style>
  .pg-head {
    margin-bottom: 1.75rem;
  }

  .pg-title {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.875rem, 4vw, 2.5rem);
    font-weight: 800;
    color: var(--ad-navy);
  }

  .pg-sub {
    margin: 0.375rem 0 0;
    color: var(--ad-muted);
  }

  .tiles {
    list-style: none;
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 1rem;
    margin: 0;
    padding: 0;
  }

  .tile {
    position: relative;
    display: flex;
    align-items: center;
    gap: 1rem;
    padding: 1.125rem 1.25rem;
    border: 1px solid var(--ad-line);
    border-radius: 0.875rem;
    background: #ffffff;
    transition: border-color 0.15s ease, box-shadow 0.15s ease;
  }

  .tile:hover {
    border-color: #cfd7df;
    box-shadow: 0 8px 22px rgba(16, 18, 24, 0.07);
  }

  .tile-icon {
    flex: 0 0 auto;
    display: grid;
    place-items: center;
    width: 3rem;
    height: 3rem;
    border-radius: 0.75rem;
    background: var(--ad-band);
    color: var(--ad-navy);
  }

  .tile-icon svg {
    width: 1.375rem;
    height: 1.375rem;
  }

  .tile-main {
    flex: 1;
    min-width: 0;
    display: flex;
    flex-direction: column;
  }

  .tile-title {
    font-family: var(--ad-heading-font);
    font-size: 1.0625rem;
    font-weight: 700;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .tile-title::after {
    content: '';
    position: absolute;
    inset: 0;
  }

  .tile:hover .tile-title {
    color: var(--ad-palm);
  }

  .tile-text {
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .tile-go {
    flex: 0 0 auto;
    width: 1.25rem;
    height: 1.25rem;
    color: var(--ad-muted);
  }

  .soon {
    margin: 2rem 0 0;
    padding: 1rem 1.25rem;
    border: 1px dashed var(--ad-line);
    border-radius: 0.75rem;
    color: var(--ad-muted);
  }

  @media (max-width: 960px) {
    .tiles {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  @media (max-width: 600px) {
    .tiles {
      grid-template-columns: minmax(0, 1fr);
    }
  }
</style>
