<script lang="ts">
  import { page } from '$app/stores';
  import type { Language } from '$lib/language';
  import { lang, t } from '$lib/i18n';

  /** EN | عربي: remembers the choice in a cookie (see /language) and reloads the same page. */
  const options: { value: Language; label: string; name: string }[] = [
    { value: 'en', label: 'English', name: 'English' },
    { value: 'ar', label: 'العربية', name: 'العربية' }
  ];
</script>

<form method="POST" action="/language" class="language" aria-label={$t('language')}>
  <input type="hidden" name="redirectTo" value={$page.url.pathname + $page.url.search} />
  <svg class="globe" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" aria-hidden="true">
    <circle cx="12" cy="12" r="9" /><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18" />
  </svg>
  {#each options as option}
    <button type="submit" name="lang" value={option.value} lang={option.value} aria-pressed={$lang === option.value} class:current={$lang === option.value}>
      {option.label}
    </button>
  {/each}
</form>

<style>
  .language {
    display: inline-flex;
    align-items: center;
    gap: 0.25rem;
    padding: 0.25rem;
    border: 1px solid var(--ad-line);
    border-radius: 999px;
    background: #ffffff;
  }

  .globe {
    width: 1.125rem;
    height: 1.125rem;
    margin-inline: 0.375rem 0.125rem;
    color: var(--ad-palm);
  }

  button {
    min-height: 2.25rem;
    padding: 0 0.875rem;
    border: 0;
    border-radius: 999px;
    background: none;
    font-family: var(--ad-heading-font);
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--ad-navy);
    cursor: pointer;
  }

  button[lang='ar'] {
    font-family: var(--ad-arabic-font);
    font-weight: 700;
  }

  button:hover {
    color: var(--ad-palm);
  }

  button.current {
    background: var(--ad-navy);
    color: #ffffff;
  }
</style>
