<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MediaCard from '$components/media/MediaCard.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';

  export let data;

  const genres = [
    { name: 'All Books', href: '/books' },
    { name: 'Non-Fiction', href: '/books?genre=Non-Fiction' },
    { name: 'Philosophy', href: '/books?genre=Philosophy' },
    { name: 'Technology', href: '/books?genre=Technology' },
    { name: 'Economics', href: '/books?genre=Economics' },
    { name: 'History', href: '/books?genre=History' },
    { name: 'Fiction', href: '/books?genre=Fiction' }
  ];

  $: totalPages = Math.ceil(data.totalCount / data.pageSize);
</script>

<SeoHead
  title="Digital Books & Longform Literature — Arabic Diraco"
  description="Explore independent digital books, essays, monographs, and longform literature on Arabic Diraco."
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <h1 class="ad-title">Digital Books & Literature</h1>
    <p class="ad-subtitle">Longform thinking, investigative monographs, essays, and literature formatted for an effortless reading experience.</p>

    <!-- Genre Filter Pills -->
    <nav class="ad-chips" aria-label="Book Genres">
      {#each genres as g}
        <a
          href={g.href}
          class="ad-chip"
          class:active={(!data.selectedGenre && g.href === '/books') || (data.selectedGenre && g.href.includes(data.selectedGenre))}
        >
          {g.name}
        </a>
      {/each}
    </nav>
  </div>
</div>

<div class="container books-page">

  {#if data.books && data.books.length > 0}
    <div class="books-grid">
      {#each data.books as book}
        <MediaCard
          id={book.id}
          title={book.title}
          creator={book.author || book.creator?.displayName || 'Arabic Diraco Author'}
          artworkUrl={book.coverImageUrl}
          type="book"
          href="/books/{book.slug || book.id}"
          badge={book.genre}
        />
      {/each}
    </div>

    <!-- Pagination -->
    {#if totalPages > 1}
      <nav class="pagination" aria-label="Books pages">
        {#if data.currentPage > 1}
          <a href="/books?page={data.currentPage - 1}{data.selectedGenre ? `&genre=${data.selectedGenre}` : ''}" class="page-btn">Previous</a>
        {/if}

        <span class="page-info">Page {data.currentPage} of {totalPages}</span>

        {#if data.currentPage < totalPages}
          <a href="/books?page={data.currentPage + 1}{data.selectedGenre ? `&genre=${data.selectedGenre}` : ''}" class="page-btn">Next</a>
        {/if}
      </nav>
    {/if}
  {:else}
    <EmptyState
      title="No Books Found"
      description="There are currently no books matching your selection."
    />
  {/if}
</div>

<style>
  .books-page {
    padding-top: 2rem;
    padding-bottom: 4rem;
  }

  .books-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(180px, 1fr));
    gap: 2rem;
  }

  .pagination {
    display: flex;
    justify-content: center;
    align-items: center;
    gap: 1rem;
    margin-top: 3.5rem;
    padding-top: 2rem;
    border-top: 1px solid var(--border-subtle);
  }

  .page-btn {
    padding: 0.5rem 1.25rem;
    border-radius: var(--radius-md);
    background: var(--bg-secondary);
    color: var(--text-primary);
    font-weight: 600;
    font-size: 0.875rem;
    transition: background 0.15s ease;
  }

  .page-btn:hover {
    background: var(--bg-tertiary);
  }

  .page-info {
    font-size: 0.875rem;
    color: var(--text-secondary);
  }
</style>
