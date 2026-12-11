<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import FollowButton from '$components/social/FollowButton.svelte';
  import ArticleCard from '$components/news/ArticleCard.svelte';
  import ShareButton from '$components/social/ShareButton.svelte';

  export let data;

  $: creator = data.creator;
  $: schema = {
    '@context': 'https://schema.org',
    '@type': 'Person',
    'name': creator.displayName,
    'alternateName': creator.username,
    'description': creator.bio,
    'image': creator.avatarUrl,
    'url': `https://diraco.com/creators/${creator.username}`,
    'sameAs': creator.websiteUrl ? [creator.websiteUrl] : []
  };
</script>

<SeoHead
  title="{creator.displayName} (@{creator.username}) — Arabic Diraco Creator"
  description={creator.bio || `Explore stories and media published by ${creator.displayName} on Arabic Diraco.`}
  image={creator.avatarUrl}
  type="profile"
  {schema}
/>

<div class="ad-band ad-band--detail">
  <div class="ad-band-inner">
    <a href="/creators" class="ad-back">Back to Creators</a>
    <header class="profile-header">
      <div class="header-main">
        <div class="avatar-large">
          {#if creator.avatarUrl}
            <img src={creator.avatarUrl} alt={creator.displayName} class="avatar-img" />
          {:else}
            <div class="avatar-fallback">{creator.displayName[0]}</div>
          {/if}
        </div>

        <div class="profile-details">
          <div class="name-badge-row">
            <h1 class="creator-name">{creator.displayName}</h1>
            {#if creator.isVerified}
              <svg class="verified-icon" width="22" height="22" viewBox="0 0 24 24" fill="var(--accent)" aria-label="Verified Creator">
                <path d="M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm-2 15l-5-5 1.41-1.41L10 14.17l7.59-7.59L19 8l-9 9z"/>
              </svg>
            {/if}
          </div>

          <span class="handle">@{creator.username}</span>

          {#if creator.bio}
            <p class="bio-text">{creator.bio}</p>
          {/if}

          <div class="stats-row">
            <span class="stat-item">
              <strong>{creator.followerCount || 0}</strong> followers
            </span>
            {#if creator.websiteUrl}
              <a href={creator.websiteUrl} target="_blank" rel="noopener noreferrer" class="website-link">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <circle cx="12" cy="12" r="10"/>
                  <line x1="2" y1="12" x2="22" y2="12"/>
                  <path d="M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z"/>
                </svg>
                <span>{creator.websiteUrl.replace(/^https?:\/\//, '')}</span>
              </a>
            {/if}
          </div>

          <div class="actions-row">
            <FollowButton
              creatorId={creator.id}
            />
            <ShareButton
              title="{creator.displayName} on Arabic Diraco"
              url="https://diraco.com/creators/{creator.username}"
            />
          </div>
        </div>
      </div>
    </header>
  </div>
</div>

<div class="container creator-profile-page">
  <!-- Published Work -->
  <section class="publications-section" aria-labelledby="publications-heading">
    <h2 id="publications-heading" class="section-title">Published Stories</h2>

    {#if data.articles && data.articles.length > 0}
      <div class="articles-grid ad-swipe">
        {#each data.articles as article}
          <ArticleCard {article} />
        {/each}
      </div>
    {:else}
      <p class="empty-text">No published stories available yet.</p>
    {/if}
  </section>
</div>

<style>
  .creator-profile-page {
    max-width: 860px;
    padding-top: 2rem;
    padding-bottom: 5rem;
  }

  .profile-header {
    margin-bottom: 3.5rem;
    padding-bottom: 2.5rem;
    border-bottom: 1px solid var(--border-color);
  }

  .header-main {
    display: flex;
    flex-direction: column;
    gap: 1.5rem;
  }

  @media (min-width: 640px) {
    .header-main {
      flex-direction: row;
      align-items: flex-start;
      gap: 2.5rem;
    }
  }

  .avatar-large {
    width: 104px;
    height: 104px;
    border-radius: 50%;
    overflow: hidden;
    background: var(--bg-secondary);
    flex-shrink: 0;
  }

  .avatar-img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .avatar-fallback {
    width: 100%;
    height: 100%;
    background: var(--accent);
    color: #FFFFFF;
    display: flex;
    align-items: center;
    justify-content: center;
    font-size: 2.25rem;
    font-weight: 800;
  }

  .profile-details {
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
    flex: 1;
  }

  .name-badge-row {
    display: flex;
    align-items: center;
    gap: 0.5rem;
  }

  .creator-name {
    font-size: 2rem;
    font-weight: 900;
    color: var(--text-primary);
    line-height: 1.2;
    letter-spacing: -0.02em;
  }

  .handle {
    font-size: 0.9375rem;
    color: var(--text-muted);
  }

  .bio-text {
    font-size: 1.0625rem;
    line-height: 1.6;
    color: var(--text-secondary);
    margin-top: 0.25rem;
  }

  .stats-row {
    display: flex;
    align-items: center;
    gap: 1.5rem;
    margin-top: 0.5rem;
    font-size: 0.875rem;
    color: var(--text-muted);
  }

  .stat-item strong {
    color: var(--text-primary);
  }

  .website-link {
    display: inline-flex;
    align-items: center;
    gap: 0.35rem;
    color: var(--accent);
  }

  .website-link:hover {
    text-decoration: underline;
  }

  .actions-row {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    margin-top: 1rem;
  }

  .publications-section {
    margin-top: 2rem;
  }

  .section-title {
    font-size: 1.5rem;
    font-weight: 800;
    color: var(--text-primary);
    margin-bottom: 1.5rem;
  }

  .articles-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
    gap: 1.5rem;
  }

  .empty-text {
    color: var(--text-muted);
    font-style: italic;
  }
</style>
