<script lang="ts">
  /**
   * The one search box of the site. While you type it suggests coins and stocks (logo,
   * name, price, change), stories, meetings and sections; Enter on nothing selected opens
   * the full results page. Keyboard: ↑ ↓ to move, Enter to open, Esc to close.
   */
  import { goto } from '$app/navigation';
  import { page } from '$app/stores';
  import { onDestroy } from 'svelte';
  import AssetMark from '$components/markets/AssetMark.svelte';
  import { formatPercent, formatPrice, trend } from '$lib/markets/format';
  import { shortDate } from '$lib/news/articleView';
  import { EMPTY_SUGGESTIONS, type Suggestions } from '$lib/search/types';

  let value = $page.url.pathname === '/search' ? ($page.url.searchParams.get('q') ?? '') : '';
  let results: Suggestions = EMPTY_SUGGESTIONS;
  let open = false;
  let loading = false;
  let active = -1;
  let input: HTMLInputElement;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let controller: AbortController | undefined;
  const uid = 'ss-' + Math.random().toString(36).slice(2, 8);

  // keep the box in step with the results page, and close the list after any navigation
  $: if ($page.url) {
    open = false;
    if ($page.url.pathname === '/search') value = $page.url.searchParams.get('q') ?? value;
  }

  interface Option {
    href: string;
    external: boolean;
  }

  $: options = [
    ...results.assets.map((a) => ({ href: a.href, external: false })),
    ...results.stories.map((s) => ({ href: s.href, external: s.external })),
    ...results.meetings.map((m) => ({ href: m.href, external: false })),
    ...results.pages.map((p) => ({ href: p.href, external: false })),
    ...(value.trim() ? [{ href: `/search?q=${encodeURIComponent(value.trim())}`, external: false }] : [])
  ] as Option[];
  $: storyStart = results.assets.length;
  $: meetingStart = storyStart + results.stories.length;
  $: pageStart = meetingStart + results.meetings.length;
  $: allIndex = pageStart + results.pages.length;
  $: hasAny = results.assets.length + results.stories.length + results.meetings.length + results.pages.length > 0;
  $: showPanel = open && value.trim().length > 0 && (hasAny || !loading);

  function schedule() {
    active = -1;
    open = true;
    clearTimeout(timer);
    const q = value.trim();
    if (!q) {
      controller?.abort();
      results = EMPTY_SUGGESTIONS;
      loading = false;
      return;
    }
    loading = true;
    timer = setTimeout(() => load(q), 180);
  }

  async function load(q: string) {
    controller?.abort();
    controller = new AbortController();
    try {
      const res = await fetch(`/api/search?q=${encodeURIComponent(q)}`, { signal: controller.signal });
      if (!res.ok) throw new Error(String(res.status));
      const data = (await res.json()) as Suggestions;
      if (data.q === value.trim().slice(0, 60)) results = data;
    } catch (err) {
      if ((err as Error).name === 'AbortError') return;
      results = { ...EMPTY_SUGGESTIONS, q };
    }
    loading = false;
  }

  function follow(opt: Option | undefined) {
    if (!opt) return;
    open = false;
    if (opt.external) {
      window.open(opt.href, '_blank', 'noopener,noreferrer');
      return;
    }
    input?.blur();
    goto(opt.href);
  }

  function onKey(e: KeyboardEvent) {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      if (!options.length) return;
      e.preventDefault();
      open = true;
      const step = e.key === 'ArrowDown' ? 1 : -1;
      active = (active + step + options.length + 1) % (options.length + 1);
      if (active === options.length) active = -1;
    } else if (e.key === 'Escape') {
      if (open) {
        e.preventDefault();
        open = false;
        active = -1;
      } else {
        input.blur();
      }
    } else if (e.key === 'Enter' && active >= 0 && showPanel) {
      e.preventDefault();
      follow(options[active]);
    }
  }

  function onSubmit(e: SubmitEvent) {
    const q = value.trim();
    if (!q) {
      e.preventDefault();
      return;
    }
    // a ticker typed exactly ("btc", "AAPL") goes straight to its page
    const exact = results.q === q.slice(0, 60) && results.assets.find((a) => a.symbol.toLowerCase() === q.toLowerCase());
    e.preventDefault();
    open = false;
    input.blur();
    goto(exact ? exact.href : `/search?q=${encodeURIComponent(q)}`);
  }

  function optId(i: number) {
    return `${uid}-o${i}`;
  }

  function closeLater() {
    // let a click on an option land first
    setTimeout(() => (open = false), 150);
  }

  onDestroy(() => {
    clearTimeout(timer);
    controller?.abort();
  });
</script>

<form class="ss" action="/search" method="GET" role="search" on:submit={onSubmit}>
  <svg class="ss-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><circle cx="11" cy="11" r="7" /><line x1="20" y1="20" x2="16.2" y2="16.2" /></svg>
  <input
    bind:this={input}
    bind:value
    type="search"
    name="q"
    autocomplete="off"
    spellcheck="false"
    placeholder="Search stocks, crypto, news…"
    aria-label="Search"
    role="combobox"
    aria-autocomplete="list"
    aria-expanded={showPanel}
    aria-controls="{uid}-list"
    aria-activedescendant={active >= 0 && showPanel ? optId(active) : undefined}
    on:input={schedule}
    on:focus={() => value.trim() && (open = true)}
    on:blur={closeLater}
    on:keydown={onKey}
  />
  {#if loading && open && value.trim()}<span class="ss-spin" aria-hidden="true"></span>{/if}

  {#if showPanel}
    <div class="ss-panel" id="{uid}-list" role="listbox" aria-label="Suggestions">
      {#if results.assets.length}
        <p class="ss-head" role="presentation">Markets</p>
        {#each results.assets as a, i (a.kind + a.id)}
          <a id={optId(i)} role="option" aria-selected={active === i} class="ss-row asset" class:active={active === i} href={a.href} on:mousedown|preventDefault on:click|preventDefault={() => follow(options[i])} on:mousemove={() => (active = i)}>
            <AssetMark symbol={a.symbol} kind={a.kind} image={a.image} size={36} />
            <span class="ss-main">
              <span class="ss-title">{a.name}</span>
              <span class="ss-sub">{a.symbol} · {a.kind === 'crypto' ? 'Crypto' : 'Stock'}</span>
            </span>
            {#if a.price !== null}
              <span class="ss-price">
                <strong>{formatPrice(a.price)}</strong>
                {#if a.changePercent !== null}<span class="mk-{trend(a.changePercent)}">{formatPercent(a.changePercent)}</span>{/if}
              </span>
            {/if}
          </a>
        {/each}
      {/if}

      {#if results.stories.length}
        <p class="ss-head" role="presentation">News</p>
        {#each results.stories as s, j (s.href)}
          {@const i = storyStart + j}
          <a id={optId(i)} role="option" aria-selected={active === i} class="ss-row" class:active={active === i} href={s.href} target={s.external ? '_blank' : undefined} rel={s.external ? 'noopener noreferrer' : undefined} on:mousedown|preventDefault on:click|preventDefault={() => follow(options[i])} on:mousemove={() => (active = i)}>
            <span class="ss-thumb" aria-hidden="true">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="4" y="4" width="16" height="16" rx="3" /><path d="M8 9h8M8 13h8M8 17h5" /></svg>
              {#if s.image}<img src={s.image} alt="" loading="lazy" on:error={(e) => ((e.currentTarget as HTMLImageElement).style.display = 'none')} />{/if}
            </span>
            <span class="ss-main">
              <span class="ss-title two">{s.title}</span>
              <span class="ss-sub">{s.source}{s.external ? ' ↗' : ''} · {shortDate(s.date)}</span>
            </span>
          </a>
        {/each}
      {/if}

      {#if results.meetings.length}
        <p class="ss-head" role="presentation">Meetings</p>
        {#each results.meetings as m, j (m.href)}
          {@const i = meetingStart + j}
          <a id={optId(i)} role="option" aria-selected={active === i} class="ss-row" class:active={active === i} href={m.href} on:mousedown|preventDefault on:click|preventDefault={() => follow(options[i])} on:mousemove={() => (active = i)}>
            <span class="ss-thumb" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="5" width="18" height="16" rx="3" /><path d="M3 10h18M8 3v4M16 3v4" /></svg></span>
            <span class="ss-main">
              <span class="ss-title">{m.name}</span>
              <span class="ss-sub">{m.date} · {m.place}</span>
            </span>
          </a>
        {/each}
      {/if}

      {#if results.pages.length}
        <p class="ss-head" role="presentation">Go to</p>
        {#each results.pages as p, j (p.href)}
          {@const i = pageStart + j}
          <a id={optId(i)} role="option" aria-selected={active === i} class="ss-row" class:active={active === i} href={p.href} on:mousedown|preventDefault on:click|preventDefault={() => follow(options[i])} on:mousemove={() => (active = i)}>
            <span class="ss-thumb" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12h14M13 6l6 6-6 6" /></svg></span>
            <span class="ss-main">
              <span class="ss-title">{p.label}</span>
              <span class="ss-sub">{p.hint}</span>
            </span>
          </a>
        {/each}
      {/if}

      {#if !hasAny && !loading}
        <p class="ss-none">No quick matches</p>
      {/if}

      <a id={optId(allIndex)} role="option" aria-selected={active === allIndex} class="ss-all" class:active={active === allIndex} href="/search?q={encodeURIComponent(value.trim())}" on:mousedown|preventDefault on:click|preventDefault={() => follow(options[allIndex])} on:mousemove={() => (active = allIndex)}>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><circle cx="11" cy="11" r="7" /><line x1="20" y1="20" x2="16.2" y2="16.2" /></svg>
        Search everything for “{value.trim()}”
      </a>
    </div>
  {/if}
</form>

<style>
  .ss {
    position: relative;
    width: 100%;
    display: flex;
    align-items: center;
  }

  .ss-icon {
    position: absolute;
    left: 0.875rem;
    width: 1.125rem;
    height: 1.125rem;
    color: var(--ad-muted);
    pointer-events: none;
  }

  input {
    width: 100%;
    height: 2.75rem;
    padding: 0 2.5rem 0 2.625rem;
    border: 1px solid transparent;
    border-radius: 0.375rem;
    background: var(--ad-band);
    color: var(--ad-text);
    font: inherit;
    font-size: 0.9375rem;
    appearance: none;
    -webkit-appearance: none;
  }

  input::placeholder {
    color: var(--ad-muted);
  }

  input:focus {
    outline: none;
    background: #ffffff;
    border-color: var(--ad-palm);
    box-shadow: 0 0 0 3px rgba(77, 116, 164, 0.18);
  }

  input::-webkit-search-decoration,
  input::-webkit-search-cancel-button {
    -webkit-appearance: none;
  }

  .ss-spin {
    position: absolute;
    right: 0.875rem;
    width: 1rem;
    height: 1rem;
    border: 2px solid var(--ad-line, #dfe3e8);
    border-top-color: var(--ad-navy);
    border-radius: 50%;
    animation: ss-spin 0.7s linear infinite;
  }

  @keyframes ss-spin {
    to {
      transform: rotate(360deg);
    }
  }

  .ss-panel {
    position: absolute;
    top: calc(100% + 0.5rem);
    left: 0;
    right: 0;
    z-index: 60;
    max-height: min(32rem, calc(100dvh - 9rem));
    overflow-y: auto;
    overscroll-behavior: contain;
    padding: 0.5rem;
    border-radius: 1rem;
    background: #ffffff;
    box-shadow: 0 18px 48px rgba(16, 18, 24, 0.18), 0 2px 6px rgba(16, 18, 24, 0.08);
  }

  .ss-head {
    margin: 0.5rem 0.625rem 0.25rem;
    font-size: 0.6875rem;
    font-weight: 700;
    letter-spacing: 0.08em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .ss-row,
  .ss-all {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    padding: 0.5rem 0.625rem;
    border-radius: 0.75rem;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .ss-row.active,
  .ss-all.active {
    background: var(--ad-band, #f1f3f5);
  }

  .ss-main {
    flex: 1;
    min-width: 0;
    display: grid;
  }

  .ss-title {
    font-weight: 600;
    font-size: 0.9375rem;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .ss-title.two {
    white-space: normal;
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    line-height: 1.3;
  }

  .ss-sub {
    font-size: 0.8125rem;
    color: var(--ad-muted);
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .ss-price {
    flex: none;
    display: grid;
    justify-items: end;
    font-size: 0.8125rem;
    font-variant-numeric: tabular-nums;
  }

  .ss-price strong {
    font-size: 0.9375rem;
    color: var(--ad-navy);
  }

  .ss-thumb {
    flex: none;
    display: grid;
    place-items: center;
    width: 2.25rem;
    height: 2.25rem;
    border-radius: 0.625rem;
    background: var(--ad-band, #f1f3f5);
    color: var(--ad-navy);
    overflow: hidden;
  }

  .ss-thumb {
    position: relative;
  }

  .ss-thumb img {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .ss-thumb svg {
    width: 1.125rem;
    height: 1.125rem;
  }

  .ss-none {
    margin: 0.5rem 0.625rem;
    color: var(--ad-muted);
    font-size: 0.875rem;
  }

  .ss-all {
    margin-top: 0.25rem;
    font-weight: 600;
    font-size: 0.875rem;
  }

  .ss-all svg {
    width: 1rem;
    height: 1rem;
    flex: none;
    margin: 0 0.625rem;
    color: var(--ad-muted);
  }
</style>
