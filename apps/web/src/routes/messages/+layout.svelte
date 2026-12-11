<script lang="ts">
  import { onMount } from 'svelte';
  import { invalidate } from '$app/navigation';
  import { page } from '$app/stores';
  import ChatAvatar from '$components/chat/ChatAvatar.svelte';
  import { shortAge } from '$lib/chat/format';

  export let data;

  let filter = '';
  let now = new Date();

  $: activeId = $page.params.id ?? null;
  $: inThread = !!activeId || $page.url.pathname === '/messages/new';
  // a chat without messages only shows up for the person who opened it, while it is open
  $: visible = data.conversations.filter((c) => c.lastMessage || c.id === activeId);
  $: needle = filter.trim().toLowerCase().replace(/^@/, '');
  $: shown = needle
    ? visible.filter((c) => c.other.displayName.toLowerCase().includes(needle) || c.other.username.includes(needle))
    : visible;

  // keep the list (and the chat icon dot) fresh while the page is open
  $: unreadTotal = data.conversations.filter((c) => c.unread > 0).length;
  let lastUnread = -1;
  $: if (unreadTotal !== lastUnread) {
    if (lastUnread !== -1) invalidate('chat:unread');
    lastUnread = unreadTotal;
  }

  let shell: HTMLElement;

  onMount(() => {
    // the chat box fills the window under the site header
    const topbar = document.querySelector<HTMLElement>('.ad-topbar');
    const size = () => shell?.style.setProperty('--chat-top', `${topbar?.offsetHeight ?? 0}px`);
    size();
    const ro = topbar ? new ResizeObserver(size) : null;
    if (topbar) ro?.observe(topbar);

    const timer = setInterval(() => {
      now = new Date();
      if (document.visibilityState === 'visible') invalidate('chat:list');
    }, 5000);
    return () => {
      clearInterval(timer);
      ro?.disconnect();
    };
  });
</script>

<div class="chat-shell" class:in-thread={inThread} bind:this={shell}>
  <aside class="chat-side" aria-label="Chats">
    <div class="side-head">
      <h1>Chats</h1>
      <a class="round-btn" href="/messages/new" aria-label="New message" title="New message">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <path d="M12 20h8" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z" />
        </svg>
      </a>
    </div>

    <label class="side-search">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
        <circle cx="11" cy="11" r="7" /><path d="m20 20-3.5-3.5" />
      </svg>
      <span class="sr-only">Search chats</span>
      <input type="search" placeholder="Search Messenger" bind:value={filter} autocomplete="off" />
    </label>

    {#if !data.available}
      <p class="side-empty">Chat is not available right now. Please try again later.</p>
    {:else if shown.length === 0}
      <div class="side-empty">
        {#if needle}
          <p>No chats match “{filter}”.</p>
          <a href="/messages/new">Find people to message</a>
        {:else}
          <p><strong>No chats yet</strong></p>
          <p>Start a conversation with another member.</p>
          <a class="start" href="/messages/new">New message</a>
        {/if}
      </div>
    {:else}
      <ul class="chat-list">
        {#each shown as c (c.id)}
          <li>
            <a href="/messages/{c.id}" class="chat-item" class:active={c.id === activeId} class:unread={c.unread > 0 && c.id !== activeId}>
              <ChatAvatar person={c.other} size={56} />
              <span class="ci-main">
                <span class="ci-name">{c.other.displayName}</span>
                <span class="ci-last">
                  {#if c.lastMessage}
                    <span class="ci-text">{c.lastMessage.mine ? 'You: ' : ''}{c.lastMessage.body}</span>
                    <span class="ci-age">· {shortAge(c.lastMessage.createdAt, now)}</span>
                  {:else}
                    <span class="ci-text">Say hi to {c.other.displayName.split(' ')[0]}</span>
                  {/if}
                </span>
              </span>
              {#if c.unread > 0 && c.id !== activeId}
                <span class="ci-dot"><span class="sr-only">{c.unread} unread</span></span>
              {/if}
            </a>
          </li>
        {/each}
      </ul>
    {/if}
  </aside>

  <section class="chat-main">
    <slot />
  </section>
</div>

<style>
  .chat-shell {
    --chat-top: 4.5rem;
    max-width: 72rem;
    margin: 1rem auto 1.5rem;
    padding: 0 1.25rem;
    display: grid;
    grid-template-columns: 22.5rem minmax(0, 1fr);
    height: calc(100dvh - var(--chat-top) - 2.5rem);
    min-height: 30rem;
  }

  .chat-side,
  .chat-main {
    min-height: 0;
    background: #fff;
  }

  .chat-side {
    display: flex;
    flex-direction: column;
  }

  .chat-main {
    position: relative;
    display: flex;
    flex-direction: column;
    overflow: hidden;
  }

  .side-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 0.5rem 0.5rem 0.5rem 0;
  }

  h1 {
    margin: 0;
    font-size: 1.5rem;
    font-weight: 800;
    color: var(--ad-text);
  }

  .round-btn {
    display: grid;
    place-items: center;
    width: 2.25rem;
    height: 2.25rem;
    border-radius: 50%;
    background: #f0f2f5;
    color: var(--ad-text);
  }

  .round-btn:hover {
    background: #e4e6eb;
  }

  .round-btn svg {
    width: 1.15rem;
    height: 1.15rem;
  }

  .side-search {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    margin: 0.25rem 0.5rem 0.5rem 0;
    padding: 0 0.85rem;
    height: 2.5rem;
    border-radius: 999px;
    background: #f0f2f5;
    color: var(--ad-muted);
  }

  .side-search svg {
    width: 1rem;
    height: 1rem;
    flex: none;
  }

  .side-search input {
    flex: 1;
    min-width: 0;
    border: 0;
    background: none;
    outline: none;
    font: inherit;
    font-size: 0.95rem;
    color: var(--ad-text);
  }

  .side-search:focus-within {
    box-shadow: 0 0 0 2px var(--ad-sky);
  }

  .chat-list {
    list-style: none;
    margin: 0;
    padding: 0.25rem 0.5rem 0.75rem 0;
    overflow-y: auto;
    flex: 1;
  }

  .chat-item {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    padding: 0.5rem;
    border-radius: 0.6rem;
    color: var(--ad-text);
    text-decoration: none;
  }

  .chat-item:hover {
    background: #f2f2f2;
  }

  .chat-item.active {
    background: #ebf2fb;
  }

  .ci-main {
    flex: 1;
    min-width: 0;
    display: grid;
    gap: 0.15rem;
  }

  .ci-name {
    font-weight: 500;
    font-size: 0.97rem;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .ci-last {
    display: flex;
    gap: 0.3rem;
    font-size: 0.82rem;
    color: var(--ad-muted);
    min-width: 0;
  }

  .ci-text {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .ci-age {
    flex: none;
  }

  .unread .ci-name,
  .unread .ci-last {
    font-weight: 700;
    color: var(--ad-text);
  }

  .ci-dot {
    flex: none;
    width: 0.75rem;
    height: 0.75rem;
    border-radius: 50%;
    background: var(--ad-palm);
  }

  .side-empty {
    padding: 1.5rem 1rem;
    color: var(--ad-muted);
    font-size: 0.92rem;
    text-align: center;
  }

  .side-empty p {
    margin: 0 0 0.35rem;
  }

  .side-empty strong {
    color: var(--ad-text);
  }

  .side-empty a {
    color: var(--ad-palm);
    font-weight: 600;
  }

  .side-empty .start {
    display: inline-block;
    margin-top: 0.75rem;
    padding: 0.55rem 1.1rem;
    border-radius: 999px;
    background: var(--ad-palm);
    color: #fff;
    text-decoration: none;
  }

  .sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
    white-space: nowrap;
  }

  /* phones and small tablets: one panel at a time, like the Messenger app */
  @media (max-width: 760px) {
    .side-head {
      padding: 1rem 1rem 0.5rem;
    }

    .side-search {
      margin: 0.25rem 1rem 0.5rem;
    }

    .chat-list {
      padding: 0.25rem 0.5rem 0.75rem;
    }

    .chat-shell {
      display: block;
      height: auto;
      min-height: 0;
      margin: 0;
      padding: 0;
    }

    .chat-side {
      border: 0;
      border-radius: 0;
      min-height: calc(100dvh - var(--chat-top));
    }

    .chat-list {
      overflow: visible;
    }

    .chat-main {
      display: none;
    }

    /* an open chat covers the whole screen, with its own back button */
    .in-thread .chat-side {
      display: none;
    }

    .in-thread .chat-main {
      display: flex;
      position: fixed;
      inset: 0;
      z-index: 60;
      border: 0;
      border-radius: 0;
      height: 100dvh;
    }
  }
</style>
