<script lang="ts">
  import { onMount, tick } from 'svelte';
  import { invalidate } from '$app/navigation';
  import ChatAvatar from './ChatAvatar.svelte';
  import { layoutMessages } from '$lib/chat/format';
  import { MESSAGE_MAX, type ChatMessage, type ChatPerson } from '$lib/chat/types';

  export let conversationId: string;
  export let other: ChatPerson;
  export let initial: ChatMessage[];
  export let initialReadAt: string | null;
  export let initialHasOlder = false;

  // props are only the starting point: the list refresh in the layout re-sends them,
  // so the live values are kept here
  let otherReadAt = initialReadAt;
  let hasOlder = initialHasOlder;

  type Local = ChatMessage & { state?: 'sending' | 'failed' };

  let messages: ChatMessage[] = [...initial];
  let outbox: Local[] = [];
  let draft = '';
  let error = '';
  let loadingOlder = false;
  let now = new Date();

  let scroller: HTMLElement;
  let input: HTMLTextAreaElement;

  const api = `/api/chat/conversations/${conversationId}`;

  $: all = [...messages, ...outbox] as Local[];
  $: rows = layoutMessages(all, now);
  $: lastMineIndex = all.map((m) => m.mine).lastIndexOf(true);
  $: lastMine = lastMineIndex >= 0 ? all[lastMineIndex] : null;
  $: seen = !!lastMine && !lastMine.state && !!otherReadAt && otherReadAt >= lastMine.createdAt;
  $: firstName = other.displayName.split(' ')[0];
  $: canSend = draft.trim().length > 0 && draft.length <= MESSAGE_MAX;

  function merge(list: ChatMessage[], extra: ChatMessage[]): ChatMessage[] {
    const byId = new Map(list.map((m) => [m.id, m]));
    for (const m of extra) byId.set(m.id, m);
    return [...byId.values()].sort((a, b) => (a.createdAt < b.createdAt ? -1 : a.createdAt > b.createdAt ? 1 : 0));
  }

  function nearBottom() {
    return !scroller || scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < 120;
  }

  async function toBottom(force = false) {
    const stick = force || nearBottom();
    await tick();
    if (stick && scroller) scroller.scrollTop = scroller.scrollHeight;
  }

  async function poll() {
    const after = messages.at(-1)?.createdAt;
    try {
      const res = await fetch(after ? `${api}/messages?after=${encodeURIComponent(after)}` : `${api}/messages`);
      if (!res.ok) return;
      const body: { messages: ChatMessage[]; otherReadAt: string | null } = await res.json();
      otherReadAt = body.otherReadAt;
      if (body.messages.length) {
        const stick = nearBottom();
        messages = merge(messages, body.messages);
        await toBottom(stick);
        invalidate('chat:list');
      }
    } catch {
      /* offline for a moment: the next poll tries again */
    }
  }

  async function loadOlder() {
    if (loadingOlder || !messages.length) return;
    loadingOlder = true;
    const before = messages[0].createdAt;
    const height = scroller.scrollHeight;
    try {
      const res = await fetch(`${api}/messages?before=${encodeURIComponent(before)}`);
      if (res.ok) {
        const body: { messages: ChatMessage[] } = await res.json();
        hasOlder = body.messages.length >= 50;
        messages = merge(messages, body.messages);
        await tick();
        // keep the message you were reading in place
        scroller.scrollTop += scroller.scrollHeight - height;
      }
    } finally {
      loadingOlder = false;
    }
  }

  async function deliver(local: Local) {
    outbox = outbox.map((m) => (m.id === local.id ? { ...m, state: 'sending' } : m));
    try {
      const res = await fetch(`${api}/messages`, {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ body: local.body })
      });
      const body = await res.json().catch(() => ({}));
      if (!res.ok) throw new Error(body?.error || 'Message not sent.');
      outbox = outbox.filter((m) => m.id !== local.id);
      messages = merge(messages, [body.message]);
      error = '';
      invalidate('chat:list');
    } catch (err) {
      error = err instanceof Error ? err.message : 'Message not sent.';
      outbox = outbox.map((m) => (m.id === local.id ? { ...m, state: 'failed' } : m));
    }
    toBottom(true);
  }

  function send(text: string) {
    const body = text.trim();
    if (!body || body.length > MESSAGE_MAX) return;
    const local: Local = {
      id: `local-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
      conversationId,
      mine: true,
      body,
      createdAt: new Date().toISOString(),
      state: 'sending'
    };
    outbox = [...outbox, local];
    toBottom(true);
    deliver(local);
  }

  function submit() {
    if (!canSend) return;
    send(draft);
    draft = '';
    resize();
    input?.focus();
  }

  function onKey(e: KeyboardEvent) {
    // Enter sends, Shift+Enter adds a line (not while an IME is composing)
    if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) {
      e.preventDefault();
      submit();
    }
  }

  function resize() {
    if (!input) return;
    input.style.height = 'auto';
    input.style.height = `${Math.min(input.scrollHeight, 120)}px`;
  }

  /** Splits a message into text and web links so links are clickable without any HTML injection. */
  function parts(text: string): { text: string; href?: string }[] {
    const out: { text: string; href?: string }[] = [];
    const re = /\bhttps?:\/\/[^\s<]+[^\s<.,;:!?)"']/g;
    let last = 0;
    for (const m of text.matchAll(re)) {
      if (m.index! > last) out.push({ text: text.slice(last, m.index) });
      out.push({ text: m[0], href: m[0] });
      last = m.index! + m[0].length;
    }
    if (last < text.length) out.push({ text: text.slice(last) });
    return out;
  }

  // one to three emoji on their own are shown big, without a bubble
  const emojiOnly = (text: string) => /^(\p{Extended_Pictographic}(️|‍\p{Extended_Pictographic}|\p{Emoji_Modifier})*\s*){1,3}$/u.test(text);

  const time = (iso: string) => new Date(iso).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });

  onMount(() => {
    toBottom(true);
    if (window.matchMedia('(min-width: 761px)').matches) input?.focus();
    const timer = setInterval(() => {
      if (document.visibilityState === 'visible') poll();
    }, 2500);
    const clock = setInterval(() => (now = new Date()), 60000);
    const wake = () => document.visibilityState === 'visible' && poll();
    document.addEventListener('visibilitychange', wake);
    return () => {
      clearInterval(timer);
      clearInterval(clock);
      document.removeEventListener('visibilitychange', wake);
    };
  });
</script>

<header class="th-head">
  <a class="icon-btn back" href="/messages" aria-label="Back to chats">
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M15 5l-7 7 7 7" /></svg>
  </a>
  <a class="who" href="/p/{other.username}">
    <ChatAvatar person={other} size={40} />
    <span class="who-text">
      <strong>{other.displayName}</strong>
      <span>@{other.username}</span>
    </span>
  </a>
  <a class="icon-btn info" href="/p/{other.username}" aria-label="View {other.displayName}'s profile" title="Profile">
    <svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
      <path d="M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm1.1 15h-2.2v-6.5h2.2zM12 8.9a1.35 1.35 0 1 1 0-2.7 1.35 1.35 0 0 1 0 2.7z" />
    </svg>
  </a>
</header>

<div class="th-scroll" bind:this={scroller}>
  {#if hasOlder}
    <div class="older">
      <button type="button" on:click={loadOlder} disabled={loadingOlder}>{loadingOlder ? 'Loading…' : 'Load earlier messages'}</button>
    </div>
  {:else}
    <div class="intro">
      <ChatAvatar person={other} size={88} />
      <h2>{other.displayName}</h2>
      <p>@{other.username}{other.location ? ` · ${other.location}` : ''}</p>
      <p class="intro-note">You're both members of Arabic Diraco</p>
      <a href="/p/{other.username}">View profile</a>
    </div>
  {/if}

  <ol class="msgs">
    {#each rows as row, i (row.message.id)}
      {@const m = row.message}
      {@const local = all[i]}
      {#if row.divider}
        <li class="divider">{row.divider}</li>
      {/if}
      <li class="row {row.pos}" class:mine={m.mine} class:theirs={!m.mine}>
        {#if !m.mine}
          <span class="row-av">
            {#if row.pos === 'last' || row.pos === 'single'}<ChatAvatar person={other} size={28} />{/if}
          </span>
        {/if}
        <div class="bubble" class:emoji={emojiOnly(m.body)} class:failed={local?.state === 'failed'} title={time(m.createdAt)}>
          {#each parts(m.body) as part}{#if part.href}<a href={part.href} target="_blank" rel="noopener noreferrer nofollow">{part.text}</a>{:else}{part.text}{/if}{/each}
        </div>
      </li>
      {#if i === lastMineIndex}
        <li class="status" class:fail={local?.state === 'failed'}>
          {#if local?.state === 'sending'}
            Sending…
          {:else if local?.state === 'failed'}
            Not sent · <button type="button" on:click={() => deliver(local)}>Retry</button>
          {:else if seen && i === all.length - 1}
            <span class="seen"><ChatAvatar person={other} size={14} /><span class="sr-only">Seen by {firstName}</span></span>
          {:else if !seen}
            Sent
          {/if}
        </li>
      {/if}
    {/each}
  </ol>
</div>

{#if error}
  <p class="th-error" role="alert">{error}</p>
{/if}

<form class="composer" on:submit|preventDefault={submit}>
  <label class="field">
    <span class="sr-only">Message {other.displayName}</span>
    <textarea
      bind:this={input}
      bind:value={draft}
      on:input={resize}
      on:keydown={onKey}
      rows="1"
      maxlength={MESSAGE_MAX}
      placeholder="Aa"
    ></textarea>
  </label>
  {#if canSend}
    <button class="send" type="submit" aria-label="Send">
      <svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
        <path d="M3.4 20.4 21 12 3.4 3.6a.6.6 0 0 0-.84.7L4.9 11 13 12l-8.1 1-2.34 6.7a.6.6 0 0 0 .84.7z" />
      </svg>
    </button>
  {:else}
    <button class="send like" type="button" aria-label="Send a thumbs up" on:click={() => send('👍')}>👍</button>
  {/if}
</form>

<style>
  .th-head {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.6rem 0.75rem;
    background: #fff;
    z-index: 1;
  }

  .who {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 0.65rem;
    padding: 0.25rem 0.4rem;
    border-radius: 0.5rem;
    color: var(--ad-text);
    text-decoration: none;
  }

  .who:hover {
    background: #f2f2f2;
  }

  .who-text {
    display: grid;
    min-width: 0;
    line-height: 1.25;
  }

  .who-text strong,
  .who-text span {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .who-text strong {
    font-size: 1rem;
  }

  .who-text span {
    font-size: 0.8rem;
    color: var(--ad-muted);
  }

  .icon-btn {
    flex: none;
    display: grid;
    place-items: center;
    width: 2.25rem;
    height: 2.25rem;
    border-radius: 50%;
    color: var(--ad-palm);
  }

  .icon-btn:hover {
    background: #f0f2f5;
  }

  .icon-btn svg {
    width: 1.4rem;
    height: 1.4rem;
  }

  .back {
    display: none;
  }

  .th-scroll {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding: 1rem 1rem 0.5rem;
    overscroll-behavior: contain;
  }

  .older {
    text-align: center;
    margin-bottom: 0.75rem;
  }

  .older button {
    border: 0;
    background: #f0f2f5;
    color: var(--ad-text);
    font: inherit;
    font-size: 0.85rem;
    font-weight: 600;
    padding: 0.45rem 0.9rem;
    border-radius: 999px;
    cursor: pointer;
  }

  .intro {
    display: grid;
    justify-items: center;
    text-align: center;
    padding: 1.5rem 0 2rem;
  }

  .intro h2 {
    margin: 0.75rem 0 0.15rem;
    font-size: 1.2rem;
    color: var(--ad-text);
  }

  .intro p {
    margin: 0;
    color: var(--ad-muted);
    font-size: 0.88rem;
  }

  .intro .intro-note {
    margin-top: 0.35rem;
  }

  .intro a {
    margin-top: 0.85rem;
    padding: 0.45rem 1rem;
    border-radius: 0.5rem;
    background: #f0f2f5;
    color: var(--ad-text);
    font-weight: 600;
    font-size: 0.88rem;
    text-decoration: none;
  }

  .msgs {
    list-style: none;
    margin: 0;
    padding: 0;
    display: flex;
    flex-direction: column;
  }

  .divider {
    align-self: center;
    margin: 1rem 0 0.6rem;
    font-size: 0.75rem;
    font-weight: 600;
    color: var(--ad-muted);
  }

  .row {
    display: flex;
    align-items: flex-end;
    gap: 0.5rem;
    margin-top: 2px;
  }

  .row.first,
  .row.single {
    margin-top: 0.5rem;
  }

  .row.mine {
    justify-content: flex-end;
  }

  .row-av {
    flex: none;
    width: 28px;
    height: 28px;
  }

  .bubble {
    max-width: min(70%, 34rem);
    padding: 0.5rem 0.8rem;
    border-radius: 18px;
    font-size: 0.95rem;
    line-height: 1.35;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
  }

  .theirs .bubble {
    background: #f0f2f5;
    color: #050505;
  }

  .mine .bubble {
    background: var(--ad-palm);
    color: #fff;
  }

  .bubble a {
    color: inherit;
    text-decoration: underline;
  }

  /* joined corners for messages sent in a row, like Messenger */
  .theirs.first .bubble {
    border-bottom-left-radius: 4px;
  }
  .theirs.middle .bubble {
    border-top-left-radius: 4px;
    border-bottom-left-radius: 4px;
  }
  .theirs.last .bubble {
    border-top-left-radius: 4px;
  }
  .mine.first .bubble {
    border-bottom-right-radius: 4px;
  }
  .mine.middle .bubble {
    border-top-right-radius: 4px;
    border-bottom-right-radius: 4px;
  }
  .mine.last .bubble {
    border-top-right-radius: 4px;
  }

  .bubble.emoji {
    background: none !important;
    padding: 0 0.1rem;
    font-size: 2.4rem;
    line-height: 1.15;
  }

  .bubble.failed {
    opacity: 0.55;
  }

  .status {
    align-self: flex-end;
    margin: 0.2rem 0.15rem 0;
    font-size: 0.72rem;
    color: var(--ad-muted);
  }

  .status.fail {
    color: var(--ad-error);
  }

  .status button {
    border: 0;
    background: none;
    padding: 0;
    font: inherit;
    font-weight: 700;
    color: var(--ad-palm);
    cursor: pointer;
  }

  .seen {
    display: inline-flex;
  }

  .th-error {
    margin: 0 1rem;
    font-size: 0.82rem;
    color: var(--ad-error);
  }

  .composer {
    display: flex;
    align-items: flex-end;
    gap: 0.5rem;
    padding: 0.6rem 0.75rem 0.75rem;
    background: #fff;
  }

  .field {
    flex: 1;
    display: flex;
    min-width: 0;
    background: #f0f2f5;
    border-radius: 1.25rem;
    padding: 0.5rem 0.9rem;
  }

  textarea {
    flex: 1;
    min-width: 0;
    border: 0;
    background: none;
    outline: none;
    resize: none;
    font: inherit;
    font-size: 0.95rem;
    line-height: 1.35;
    color: var(--ad-text);
    max-height: 120px;
    padding: 0;
  }

  .field:focus-within {
    box-shadow: 0 0 0 2px var(--ad-sky);
  }

  .send {
    flex: none;
    display: grid;
    place-items: center;
    width: 2.4rem;
    height: 2.4rem;
    border: 0;
    border-radius: 50%;
    background: none;
    color: var(--ad-palm);
    cursor: pointer;
  }

  .send:hover {
    background: #f0f2f5;
  }

  .send svg {
    width: 1.4rem;
    height: 1.4rem;
  }

  .send.like {
    font-size: 1.45rem;
    line-height: 1;
  }

  .sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
    white-space: nowrap;
  }

  @media (max-width: 760px) {
    .back {
      display: grid;
    }

    .th-head {
      padding: calc(0.5rem + env(safe-area-inset-top)) 0.5rem 0.5rem;
    }

    .bubble {
      max-width: 78%;
    }

    .composer {
      padding-bottom: calc(0.75rem + env(safe-area-inset-bottom));
    }

    /* 16px stops iOS from zooming in on the message field */
    textarea {
      font-size: 1rem;
    }
  }
</style>
