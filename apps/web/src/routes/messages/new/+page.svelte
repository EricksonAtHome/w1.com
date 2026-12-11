<script lang="ts">
  import { onMount } from 'svelte';
  import { enhance } from '$app/forms';
  import SeoHead from '$components/common/SeoHead.svelte';
  import ChatAvatar from '$components/chat/ChatAvatar.svelte';
  import type { ChatPerson } from '$lib/chat/types';

  export let form;

  let query = '';
  let people: ChatPerson[] = [];
  let searching = false;
  let searched = '';
  let input: HTMLInputElement;
  let timer: ReturnType<typeof setTimeout>;
  let seq = 0;

  $: schedule(query);

  function schedule(q: string) {
    clearTimeout(timer);
    if (!q.trim()) {
      people = [];
      searched = '';
      return;
    }
    timer = setTimeout(() => search(q), 200);
  }

  async function search(q: string) {
    const mine = ++seq;
    searching = true;
    try {
      const res = await fetch(`/api/chat/people?q=${encodeURIComponent(q.trim())}`);
      const body = res.ok ? await res.json() : { people: [] };
      if (mine === seq) {
        people = body.people;
        searched = q.trim();
      }
    } finally {
      if (mine === seq) searching = false;
    }
  }

  onMount(() => input?.focus());
</script>

<SeoHead title="New message — Arabic Diraco" description="Start a conversation with another member." />

<header class="nm-head">
  <a class="back" href="/messages" aria-label="Back to chats">
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M15 5l-7 7 7 7" /></svg>
  </a>
  <h2>New message</h2>
</header>

<label class="to">
  <span>To:</span>
  <input bind:this={input} bind:value={query} type="search" placeholder="Name or @username" autocomplete="off" />
</label>

{#if form?.error}
  <p class="err" role="alert">{form.error}</p>
{/if}

<div class="results">
  {#if !query.trim()}
    <p class="hint">Search for a member by their name or @username.</p>
  {:else if people.length}
    <ul>
      {#each people as p (p.username)}
        <li>
          <form method="POST" use:enhance>
            <input type="hidden" name="to" value={p.username} />
            <button type="submit" class="person">
              <ChatAvatar person={p} size={44} />
              <span class="pm">
                <strong>{p.displayName}</strong>
                <span>@{p.username}{p.location ? ` · ${p.location}` : ''}</span>
              </span>
            </button>
          </form>
        </li>
      {/each}
    </ul>
  {:else if searching || searched !== query.trim()}
    <p class="hint">Searching…</p>
  {:else}
    <p class="hint">No members found for “{query}”.</p>
  {/if}
</div>

<style>
  .nm-head {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.85rem 1rem;
  }

  .nm-head h2 {
    margin: 0;
    font-size: 1.05rem;
    color: var(--ad-text);
  }

  .back {
    display: none;
    place-items: center;
    width: 2.25rem;
    height: 2.25rem;
    border-radius: 50%;
    color: var(--ad-palm);
  }

  .back svg {
    width: 1.4rem;
    height: 1.4rem;
  }

  .to {
    display: flex;
    margin: 0 1rem;
    border-radius: 999px;
    background: #f0f2f5;
    align-items: center;
    gap: 0.6rem;
    padding: 0.7rem 1rem;
    color: var(--ad-muted);
  }

  .to input {
    flex: 1;
    min-width: 0;
    border: 0;
    outline: none;
    font: inherit;
    font-size: 1rem;
    color: var(--ad-text);
    background: none;
  }

  .err {
    margin: 0.75rem 1rem 0;
    color: var(--ad-error);
    font-size: 0.88rem;
  }

  .results {
    flex: 1;
    overflow-y: auto;
    padding: 0.5rem;
  }

  ul {
    list-style: none;
    margin: 0;
    padding: 0;
  }

  .person {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    width: 100%;
    padding: 0.5rem;
    border: 0;
    border-radius: 0.6rem;
    background: none;
    font: inherit;
    text-align: left;
    color: var(--ad-text);
    cursor: pointer;
  }

  .person:hover,
  .person:focus-visible {
    background: #f2f2f2;
  }

  .pm {
    display: grid;
    min-width: 0;
  }

  .pm strong,
  .pm span {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .pm span {
    font-size: 0.82rem;
    color: var(--ad-muted);
  }

  .hint {
    padding: 1rem 0.5rem;
    margin: 0;
    color: var(--ad-muted);
    font-size: 0.9rem;
  }

  @media (max-width: 760px) {
    .back {
      display: grid;
    }

    .nm-head {
      padding: calc(0.5rem + env(safe-area-inset-top)) 0.5rem 0.5rem;
    }
  }
</style>
