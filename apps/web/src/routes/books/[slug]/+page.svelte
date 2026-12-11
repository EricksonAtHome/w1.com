<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import SaveButton from '$components/social/SaveButton.svelte';
  import ShareButton from '$components/social/ShareButton.svelte';

  export let data;

  $: book = data.book;
  $: chapters = data.chapters;
  $: progress = data.progress;

  $: schema = {
    '@context': 'https://schema.org',
    '@type': 'Book',
    'name': book.title,
    'description': book.description,
    'image': book.coverImageUrl,
    'author': {
      '@type': 'Person',
      'name': book.author || book.creator?.displayName || 'Arabic Diraco Author'
    },
    'isbn': book.isbn,
    'numberOfPages': book.pageCount
  };

  $: resumeChapterId = progress?.chapterId || chapters[0]?.id;
  $: resumeChapterNum = progress?.chapterNumber || 1;
</script>

<SeoHead
  title="{book.title} — {book.author || 'Arabic Diraco Books'}"
  description={book.description || `Read ${book.title} on Arabic Diraco.`}
  image={book.coverImageUrl}
  type="book"
  {schema}
/>

<div class="ad-band ad-band--detail">
  <div class="ad-band-inner">
    <a href="/books" class="ad-back">Back to Books</a>
    <header class="book-header">
      <div class="book-cover-box">
        {#if book.coverImageUrl}
          <img src={book.coverImageUrl} alt={book.title} class="book-cover" />
        {:else}
          <div class="book-cover-placeholder">
            <span>{book.title}</span>
          </div>
        {/if}
      </div>

      <div class="book-info">
        {#if book.genre}
          <span class="genre-pill">{book.genre}</span>
        {/if}

        <h1 class="book-title">{book.title}</h1>
        <p class="book-author">By <strong>{book.author || book.creator?.displayName || 'Arabic Diraco Author'}</strong></p>

        {#if book.description}
          <p class="book-desc">{book.description}</p>
        {/if}

        <!-- Reading Progress -->
        {#if progress}
          <div class="progress-box">
            <div class="progress-labels">
              <span class="progress-title">Your Reading Progress</span>
              <span class="progress-pct">{Math.round(progress.percentage)}% completed</span>
            </div>
            <div class="progress-bar-track" role="progressbar" aria-valuenow={Math.round(progress.percentage)} aria-valuemin="0" aria-valuemax="100">
              <div class="progress-bar-fill" style="width: {progress.percentage}%"></div>
            </div>
          </div>
        {/if}

        <!-- Actions -->
        <div class="book-actions">
          {#if chapters.length > 0}
            <a
              href="/books/{book.slug || book.id}/read/{resumeChapterId}"
              class="read-cta-btn"
            >
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M2 3h6a4 4 0 0 1 4 4v14a3 3 0 0 0-3-3H2z"/>
                <path d="M22 3h-6a4 4 0 0 0-4 4v14a3 3 0 0 1 3-3h7z"/>
              </svg>
              <span>{progress ? `Continue Reading (Ch. ${resumeChapterNum})` : 'Start Reading'}</span>
            </a>
          {/if}

          <div class="social-row">
            <SaveButton
              contentId={book.id}
              contentType="Book"
              isSaved={book.isSaved || false}
            />
            <ShareButton
              title={book.title}
              url="https://diraco.com/books/{book.slug || book.id}"
            />
          </div>
        </div>
      </div>
    </header>
  </div>
</div>

<div class="container book-details-page">
  <!-- Table of Contents -->
  <section class="toc-section" aria-labelledby="toc-heading">
    <h2 id="toc-heading" class="toc-heading">Table of Contents ({chapters.length} Chapters)</h2>

    <div class="chapters-list">
      {#each chapters as ch, idx}
        <a href="/books/{book.slug || book.id}/read/{ch.id}" class="chapter-item">
          <div class="ch-left">
            <span class="ch-number">0{idx + 1}</span>
            <span class="ch-title">{ch.title}</span>
          </div>
          {#if ch.estimatedReadMinutes}
            <span class="ch-time">{ch.estimatedReadMinutes} min</span>
          {/if}
        </a>
      {/each}
    </div>
  </section>
</div>

<style>
  .book-details-page {
    max-width: 860px;
    padding-top: 1.5rem;
    padding-bottom: 5rem;
  }

  .book-header {
    display: flex;
    flex-direction: column;
    gap: 2rem;
    margin-bottom: 3.5rem;
    padding-bottom: 2.5rem;
    border-bottom: 1px solid var(--border-color);
  }

  @media (min-width: 640px) {
    .book-header {
      flex-direction: row;
      align-items: flex-start;
      gap: 2.5rem;
    }
  }

  .book-cover-box {
    width: 200px;
    height: 290px;
    flex-shrink: 0;
    border-radius: var(--radius-lg);
    overflow: hidden;
    box-shadow: var(--shadow-xl);
    background: var(--bg-secondary);
  }

  .book-cover {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .book-cover-placeholder {
    width: 100%;
    height: 100%;
    background: linear-gradient(135deg, var(--bg-secondary), var(--bg-tertiary));
    display: flex;
    align-items: center;
    justify-content: center;
    padding: 1.5rem;
    text-align: center;
    font-weight: 700;
    color: var(--text-secondary);
  }

  .book-info {
    display: flex;
    flex-direction: column;
    gap: 0.6rem;
    flex: 1;
  }

  .genre-pill {
    display: inline-block;
    font-size: 0.75rem;
    font-weight: 700;
    text-transform: uppercase;
    color: var(--accent);
    letter-spacing: 0.05em;
  }

  .book-title {
    font-size: 2.25rem;
    font-weight: 900;
    color: var(--text-primary);
    line-height: 1.2;
    letter-spacing: -0.02em;
  }

  .book-author {
    font-size: 1.0625rem;
    color: var(--text-secondary);
  }

  .book-desc {
    font-size: 1rem;
    line-height: 1.6;
    color: var(--text-secondary);
    margin-top: 0.5rem;
  }

  .progress-box {
    margin: 1rem 0;
    padding: 1rem;
    background: var(--bg-secondary);
    border-radius: var(--radius-md);
  }

  .progress-labels {
    display: flex;
    justify-content: space-between;
    font-size: 0.8125rem;
    font-weight: 600;
    margin-bottom: 0.4rem;
  }

  .progress-title {
    color: var(--text-primary);
  }

  .progress-pct {
    color: var(--accent);
  }

  .progress-bar-track {
    height: 6px;
    border-radius: var(--radius-md);
    background: var(--border-color);
    overflow: hidden;
  }

  .progress-bar-fill {
    height: 100%;
    background: var(--accent);
    border-radius: var(--radius-md);
    transition: width 0.3s ease;
  }

  .book-actions {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 1rem;
    margin-top: 1rem;
  }

  .read-cta-btn {
    display: inline-flex;
    align-items: center;
    gap: 0.6rem;
    padding: 0.75rem 1.75rem;
    background: var(--accent);
    color: #FFFFFF;
    font-weight: 700;
    font-size: 0.9375rem;
    border-radius: var(--radius-md);
    transition: transform 0.15s ease, background 0.15s ease;
  }

  .read-cta-btn:hover {
    transform: scale(1.02);
    background: var(--accent-hover);
  }

  .social-row {
    display: flex;
    align-items: center;
    gap: 0.5rem;
  }

  /* Table of Contents */
  .toc-section {
    margin-top: 2rem;
  }

  .toc-heading {
    font-size: 1.5rem;
    font-weight: 800;
    color: var(--text-primary);
    margin-bottom: 1.5rem;
  }

  .chapters-list {
    display: flex;
    flex-direction: column;
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    overflow: hidden;
    background: var(--bg-card);
  }

  .chapter-item {
    display: flex;
    justify-content: space-between;
    align-items: center;
    padding: 1rem 1.25rem;
    border-bottom: 1px solid var(--border-subtle);
    transition: background 0.15s ease;
  }

  .chapter-item:last-child {
    border-bottom: none;
  }

  .chapter-item:hover {
    background: var(--bg-secondary);
  }

  .ch-left {
    display: flex;
    align-items: center;
    gap: 1rem;
  }

  .ch-number {
    font-size: 0.875rem;
    font-weight: 700;
    color: var(--text-muted);
  }

  .ch-title {
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--text-primary);
  }

  .ch-time {
    font-size: 0.8125rem;
    color: var(--text-muted);
  }
</style>
