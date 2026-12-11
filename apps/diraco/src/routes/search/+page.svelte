<script lang="ts">
  import { lang, link, resultCount, t } from '$lib/i18n';
  import PageBand from '$lib/components/PageBand.svelte';
  import { isExternal } from '$lib/content';
  import { searchAreas } from '$lib/search';
  import type { PageData } from './$types';

  export let data: PageData;
</script>

<svelte:head>
  <title>{data.query ? `${$t('searchTitle')}: ${data.query}` : $t('searchTitle')} | {data.site.name}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageBand title={$t('searchTitle')} subtitle={$t('searchIntro')} />

<div class="ad-main">
  <section class="ad-section">
    <form class="search-form" method="GET" action={$link('/search')} role="search">
      <label class="visually-hidden" for="search-q">{$t('search')}</label>
      <input id="search-q" name="q" type="search" value={data.query} placeholder={$t('search')} class="search-input" autocomplete="off" />
      {#if data.area}<input type="hidden" name="in" value={data.area} />{/if}
      <button type="submit" class="ad-btn">{$t('search')}</button>
    </form>

    {#if data.query}
      <p class="ad-meta result-count">
        {resultCount($lang, data.results.length)} {$t('resultsFor', { query: data.query })}{#if data.area} {$t('resultsIn', { area: $t(searchAreas[data.area].label) })}{/if}
      </p>

      {#if data.results.length}
        <ul class="ad-rows">
          {#each data.results as result}
            <li>
              <svelte:element
                this={result.href ? 'a' : 'div'}
                class="ad-row"
                href={$link(result.href) ?? undefined}
                rel={isExternal(result.href) ? 'noopener' : undefined}
                target={isExternal(result.href) ? '_blank' : undefined}
              >
                <div class="ad-row-body">
                  {#if result.kicker}<p class="ad-kicker">{result.kicker}</p>{/if}
                  <h3>{result.title}</h3>
                  {#if result.summary}<p>{result.summary}</p>{/if}
                </div>
                {#if result.href}<span class="ad-row-arrow" aria-hidden="true">{isExternal(result.href) ? $t('visit') : $t('readMore')}</span>{/if}
              </svelte:element>
            </li>
          {/each}
        </ul>
      {:else}
        <p class="ad-empty">{$t('noResults')}</p>
      {/if}
    {/if}
  </section>
</div>

<style>
  .search-form {
    display: flex;
    gap: 0.75rem;
    max-width: 40rem;
  }

  .search-input {
    flex: 1;
    min-width: 0;
    height: 2.875rem;
    padding: 0 1rem;
    border: 1px solid var(--ad-line);
    border-radius: 4px;
    background: #ffffff;
    font: inherit;
    font-size: 1rem;
    color: var(--ad-text);
  }

  .search-input:focus {
    outline: 2px solid var(--ad-palm);
    outline-offset: 1px;
    border-color: var(--ad-palm);
  }

  .result-count {
    margin: 1.5rem 0 1rem;
  }

  .visually-hidden {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
    white-space: nowrap;
  }
</style>
