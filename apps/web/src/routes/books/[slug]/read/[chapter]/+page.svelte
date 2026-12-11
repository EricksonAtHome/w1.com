<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import SeoHead from '$components/common/SeoHead.svelte';
  import { getBrowserClient } from '$lib/api';

  export let data;

  $: book = data.book;
  $: chapter = data.currentChapter;
  $: prevChapter = data.prevChapter;
  $: nextChapter = data.nextChapter;

  let fontSize: 'sm' | 'md' | 'lg' | 'xl' = 'md';
  let readerWidth: 'narrow' | 'normal' | 'wide' = 'normal';
  let readerTheme: 'default' | 'sepia' | 'dark' = 'default';
  let isTocOpen = false;

  let scrollProgress = 0;
  let syncTimeout: any = null;

  onMount(() => {
    // Restore reading preferences
    const savedSize = localStorage.getItem('arabicdiraco_reader_size');
    if (savedSize) fontSize = savedSize as any;

    const savedWidth = localStorage.getItem('arabicdiraco_reader_width');
    if (savedWidth) readerWidth = savedWidth as any;

    const savedTheme = localStorage.getItem('arabicdiraco_reader_theme');
    if (savedTheme) readerTheme = savedTheme as any;

    window.addEventListener('scroll', handleScroll, { passive: true });
    handleScroll();
  });

  onDestroy(() => {
    if (typeof window !== 'undefined') {
      window.removeEventListener('scroll', handleScroll);
    }
    if (syncTimeout) clearTimeout(syncTimeout);
  });

  function handleScroll() {
    const docEl = document.documentElement;
    const scrollTop = window.scrollY || docEl.scrollTop;
    const scrollHeight = docEl.scrollHeight - docEl.clientHeight;
    if (scrollHeight > 0) {
      scrollProgress = Math.min(100, Math.max(0, Math.round((scrollTop / scrollHeight) * 100)));
    }

    // Debounce progress sync to backend (5 seconds)
    if (syncTimeout) clearTimeout(syncTimeout);
    syncTimeout = setTimeout(syncProgress, 5000);
  }

  async function syncProgress() {
    try {
      const client = getBrowserClient();
      await client.updateReadingProgress(book.id, {
        chapterNumber: chapter.chapterNumber,
        percentage: scrollProgress
      });
    } catch {
      // Non-blocking sync
    }
  }

  function setFontSize(size: typeof fontSize) {
    fontSize = size;
    localStorage.setItem('arabicdiraco_reader_size', size);
  }

  function setReaderWidth(w: typeof readerWidth) {
    readerWidth = w;
    localStorage.setItem('arabicdiraco_reader_width', w);
  }

  function setReaderTheme(t: typeof readerTheme) {
    readerTheme = t;
    localStorage.setItem('arabicdiraco_reader_theme', t);
  }
</script>

<SeoHead
  title="{chapter.title} — {book.title} | Arabic Diraco Reader"
  description="Read Chapter {chapter.chapterNumber}: {chapter.title} of {book.title} by {book.author}."
  noIndex={true}
/>

<div class="reader-shell theme-{readerTheme}">
  <!-- Fixed Top Reading Progress Bar -->
  <div class="reading-progress-track" aria-hidden="true">
    <div class="reading-progress-bar" style="width: {scrollProgress}%"></div>
  </div>

  <!-- Reader Floating Header / Controls -->
  <header class="reader-header">
    <div class="header-inner">
      <div class="header-left">
        <a href="/books/{book.slug || book.id}" class="back-to-book" aria-label="Back to book overview">
          &larr; <span class="book-title-crumb">{book.title}</span>
        </a>
      </div>

      <!-- Control Toggles -->
      <div class="reader-controls">
        <!-- Table of Contents Toggle -->
        <div class="control-dropdown">
          <button
            type="button"
            class="control-btn"
            on:click={() => (isTocOpen = !isTocOpen)}
            aria-expanded={isTocOpen}
            aria-label="Table of Contents"
          >
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="3" y1="6" x2="21" y2="6"/>
              <line x1="3" y1="12" x2="21" y2="12"/>
              <line x1="3" y1="18" x2="21" y2="18"/>
            </svg>
            <span class="control-label">Ch. {chapter.chapterNumber}</span>
          </button>

          {#if isTocOpen}
            <div class="toc-menu" role="menu">
              <div class="toc-menu-header">Chapters</div>
              <div class="toc-scroll">
                {#each data.chapters as ch}
                  <a
                    href="/books/{book.slug || book.id}/read/{ch.id}"
                    class="toc-link"
                    class:active={ch.id === chapter.id}
                    on:click={() => (isTocOpen = false)}
                  >
                    <span class="toc-num">{ch.chapterNumber}.</span>
                    <span class="toc-name">{ch.title}</span>
                  </a>
                {/each}
              </div>
            </div>
          {/if}
        </div>

        <!-- Font Size Toggles -->
        <div class="button-group" role="group" aria-label="Font Size">
          <button
            type="button"
            class="btn-toggle"
            class:active={fontSize === 'sm'}
            on:click={() => setFontSize('sm')}
            aria-label="Small font size"
          >A-</button>
          <button
            type="button"
            class="btn-toggle"
            class:active={fontSize === 'md'}
            on:click={() => setFontSize('md')}
            aria-label="Medium font size"
          >A</button>
          <button
            type="button"
            class="btn-toggle"
            class:active={fontSize === 'lg'}
            on:click={() => setFontSize('lg')}
            aria-label="Large font size"
          >A+</button>
        </div>

        <!-- Theme Toggles -->
        <div class="button-group" role="group" aria-label="Reader Theme">
          <button
            type="button"
            class="theme-toggle theme-btn-white"
            class:active={readerTheme === 'default'}
            on:click={() => setReaderTheme('default')}
            aria-label="Default light theme"
          ></button>
          <button
            type="button"
            class="theme-toggle theme-btn-sepia"
            class:active={readerTheme === 'sepia'}
            on:click={() => setReaderTheme('sepia')}
            aria-label="Sepia reading theme"
          ></button>
          <button
            type="button"
            class="theme-toggle theme-btn-dark"
            class:active={readerTheme === 'dark'}
            on:click={() => setReaderTheme('dark')}
            aria-label="Dark reading theme"
          ></button>
        </div>
      </div>
    </div>
  </header>

  <!-- Main Reading Container -->
  <main class="reader-main width-{readerWidth} size-{fontSize}">
    <header class="chapter-header">
      <span class="chapter-label">Chapter {chapter.chapterNumber}</span>
      <h1 class="chapter-title">{chapter.title}</h1>
      {#if chapter.estimatedReadMinutes}
        <span class="read-estimate">{chapter.estimatedReadMinutes} min read</span>
      {/if}
    </header>

    <article class="chapter-body">
      {#if chapter.contentHtml}
        {@html chapter.contentHtml}
      {:else if chapter.contentMarkdown}
        <div class="prose-text">{chapter.contentMarkdown}</div>
      {:else if chapter.content}
        <div class="prose-text">{chapter.content}</div>
      {/if}
    </article>

    <!-- Chapter Navigation Footer -->
    <nav class="chapter-nav-footer" aria-label="Chapter Navigation">
      {#if prevChapter}
        <a href="/books/{book.slug || book.id}/read/{prevChapter.id}" class="nav-prev">
          <span class="nav-direction">&larr; Previous</span>
          <span class="nav-chapter-title">{prevChapter.title}</span>
        </a>
      {:else}
        <div></div>
      {/if}

      {#if nextChapter}
        <a href="/books/{book.slug || book.id}/read/{nextChapter.id}" class="nav-next">
          <span class="nav-direction">Next &rarr;</span>
          <span class="nav-chapter-title">{nextChapter.title}</span>
        </a>
      {:else}
        <a href="/books/{book.slug || book.id}" class="nav-complete">
          <span>Complete Book &rarr;</span>
        </a>
      {/if}
    </nav>
  </main>
</div>

<style>
  .reader-shell {
    min-height: 100vh;
    transition: background-color 0.2s ease, color 0.2s ease;
  }

  /* Reader Color Modes */
  .theme-default {
    background: var(--bg-primary);
    color: var(--text-primary);
  }

  .theme-sepia {
    background: #F8F1E3;
    color: #433422;
  }

  .theme-sepia :global(.reader-header) {
    background: #EFE7D5;
    border-color: #DFD5BF;
  }

  .theme-dark {
    background: #121212;
    color: #E2E2E2;
  }

  .theme-dark :global(.reader-header) {
    background: #1A1A1A;
    border-color: #2E2E2E;
  }

  /* Reading Progress Track */
  .reading-progress-track {
    position: fixed;
    top: 0;
    left: 0;
    right: 0;
    height: 3px;
    background: transparent;
    z-index: 1000;
  }

  .reading-progress-bar {
    height: 100%;
    background: var(--accent);
    transition: width 0.1s linear;
  }

  /* Header */
  .reader-header {
    position: sticky;
    top: 0;
    z-index: 90;
    background: var(--bg-primary);
    border-bottom: 1px solid var(--border-color);
    padding: 0.75rem 1.5rem;
    backdrop-filter: blur(8px);
  }

  .header-inner {
    max-width: 1000px;
    margin: 0 auto;
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 1rem;
  }

  .back-to-book {
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--accent);
    display: inline-flex;
    align-items: center;
    gap: 0.35rem;
  }

  .book-title-crumb {
    max-width: 200px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  /* Mobile: book title on its own line, controls underneath */
  @media (max-width: 640px) {
    .reader-header {
      padding: 0.625rem 1.25rem;
    }

    .header-inner {
      flex-wrap: wrap;
      gap: 0.5rem;
    }

    .header-left {
      flex: 1 1 100%;
      min-width: 0;
    }

    .reader-controls {
      flex: 1 1 100%;
      flex-wrap: wrap;
      gap: 0.5rem 0.85rem;
    }
  }

  .reader-controls {
    display: flex;
    align-items: center;
    gap: 0.85rem;
  }

  .control-dropdown {
    position: relative;
  }

  .control-btn {
    display: inline-flex;
    align-items: center;
    gap: 0.4rem;
    padding: 0.35rem 0.75rem;
    border-radius: var(--radius-md);
    background: var(--bg-secondary);
    color: var(--text-primary);
    font-size: 0.8125rem;
    font-weight: 600;
  }

  .toc-menu {
    position: absolute;
    top: calc(100% + 6px);
    right: 0;
    width: 260px;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    box-shadow: var(--shadow-xl);
    z-index: 200;
    padding: 0.5rem;
  }

  .toc-menu-header {
    font-size: 0.75rem;
    font-weight: 800;
    text-transform: uppercase;
    color: var(--text-muted);
    padding: 0.4rem 0.6rem;
  }

  .toc-scroll {
    max-height: 280px;
    overflow-y: auto;
  }

  .toc-link {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.45rem 0.6rem;
    font-size: 0.8125rem;
    border-radius: var(--radius-md);
    color: var(--text-primary);
  }

  .toc-link:hover {
    background: var(--bg-secondary);
  }

  .toc-link.active {
    background: var(--accent-subtle);
    color: var(--accent);
    font-weight: 700;
  }

  .button-group {
    display: flex;
    align-items: center;
    border: 1px solid var(--border-color);
    border-radius: var(--radius-md);
    overflow: hidden;
  }

  .btn-toggle {
    padding: 0.25rem 0.6rem;
    font-size: 0.75rem;
    font-weight: 700;
    color: var(--text-secondary);
    background: var(--bg-secondary);
  }

  .btn-toggle.active {
    background: var(--ad-palm);
    color: #ffffff;
  }

  .theme-toggle {
    width: 22px;
    height: 22px;
    border-radius: 50%;
    margin: 3px;
    border: 1px solid var(--border-color);
  }

  .theme-btn-white { background: #FFFFFF; }
  .theme-btn-sepia { background: #F8F1E3; }
  .theme-btn-dark { background: #121212; }

  /* Reader Widths */
  .width-narrow { max-width: 640px; }
  .width-normal { max-width: 760px; }
  .width-wide { max-width: 900px; }

  /* Font Sizes */
  .size-sm { font-size: 1rem; line-height: 1.7; }
  .size-md { font-size: 1.15rem; line-height: 1.8; }
  .size-lg { font-size: 1.3rem; line-height: 1.85; }
  .size-xl { font-size: 1.45rem; line-height: 1.9; }

  /* Main Reader Content */
  .reader-main {
    margin: 3rem auto 6rem;
    padding: 0 1.5rem;
    font-family: Georgia, Cambria, 'Times New Roman', Times, serif;
  }

  .chapter-header {
    margin-bottom: 3.5rem;
    text-align: center;
  }

  .chapter-label {
    font-size: 0.875rem;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.08em;
    color: var(--accent);
    display: block;
    margin-bottom: 0.5rem;
  }

  .chapter-title {
    font-size: 2.5rem;
    font-weight: 900;
    line-height: 1.2;
    letter-spacing: -0.02em;
    margin-bottom: 0.75rem;
  }

  .read-estimate {
    font-size: 0.8125rem;
    color: var(--text-muted);
  }

  .chapter-body {
    margin-bottom: 5rem;
  }

  .chapter-body :global(p) {
    margin-bottom: 1.8rem;
    text-indent: 1.5rem;
  }

  .chapter-body :global(p:first-of-type) {
    text-indent: 0;
  }

  .prose-text {
    white-space: pre-line;
  }

  .chapter-nav-footer {
    display: flex;
    justify-content: space-between;
    align-items: center;
    border-top: 1px solid var(--border-color);
    padding-top: 2rem;
    font-family: system-ui, -apple-system, sans-serif;
  }

  .nav-prev, .nav-next, .nav-complete {
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
    padding: 0.75rem 1.25rem;
    border-radius: var(--radius-lg);
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    transition: all 0.15s ease;
  }

  .nav-next {
    text-align: right;
  }

  .nav-prev:hover, .nav-next:hover, .nav-complete:hover {
    border-color: var(--accent);
    background: var(--bg-secondary);
  }

  .nav-direction {
    font-size: 0.75rem;
    font-weight: 700;
    text-transform: uppercase;
    color: var(--accent);
  }

  .nav-chapter-title {
    font-size: 0.9375rem;
    font-weight: 700;
    color: var(--text-primary);
  }
</style>
