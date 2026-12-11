<script lang="ts">
  import type { Site } from '@arabicdiraco/sdk';
  import LanguageSwitch from './LanguageSwitch.svelte';
  import { link, t } from '$lib/i18n';

  export let site: Site;

  const year = new Date().getFullYear();
</script>

<footer class="footer">
  <div class="footer-inner">
    {#if site.footerText || site.footerLinks.length || site.socialLinks.length}
      <div class="footer-top">
        {#if site.footerText}
          <p class="footer-text">{site.footerText}</p>
        {/if}
        {#if site.footerLinks.length}
          <nav aria-label={$t('footerMenu')}>
            <ul class="footer-links">
              {#each site.footerLinks as item}
                <li><a href={$link(item.href)}>{item.label}</a></li>
              {/each}
            </ul>
          </nav>
        {/if}
        {#if site.socialLinks.length}
          <ul class="footer-links">
            {#each site.socialLinks as link}
              <li><a href={link.href} rel="noopener" target="_blank">{link.label}</a></li>
            {/each}
          </ul>
        {/if}
      </div>
    {/if}
    {#if site.legalNotice}<p class="legal">{site.legalNotice}</p>{/if}
    <div class="footer-bottom">
      <p class="copyright">© {year} {site.name}</p>
      <LanguageSwitch />
    </div>
  </div>
</footer>

<style>
  .footer {
    margin-top: auto;
    background: var(--ad-navy);
    border-top: 2px solid var(--ad-gold);
    color: rgba(255, 255, 255, 0.72);
  }

  .footer-inner {
    max-width: var(--ad-wide);
    margin: 0 auto;
    padding: 2.5rem 1.25rem 2rem;
  }

  .footer-top {
    display: flex;
    flex-wrap: wrap;
    justify-content: space-between;
    gap: 1rem 2rem;
    padding-bottom: 1.25rem;
    margin-bottom: 1.25rem;
    border-bottom: 1px solid rgba(255, 255, 255, 0.14);
  }

  .footer-text {
    max-width: 30rem;
    font-size: 0.875rem;
    color: rgba(255, 255, 255, 0.78);
  }

  .footer-links {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem 1.5rem;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .footer-links a {
    font-size: 0.875rem;
    color: #ffffff;
    text-decoration: none;
  }

  .footer-links a:hover {
    color: var(--ad-gold-light);
    text-decoration: underline;
  }

  .footer-links a:focus-visible {
    outline-color: var(--ad-gold-light);
  }

  .legal {
    max-width: 52rem;
    margin-bottom: 0.75rem;
    font-size: 0.8125rem;
    line-height: 1.55;
    color: rgba(255, 255, 255, 0.6);
  }

  .footer-bottom {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: 0.75rem 1.5rem;
  }

  .copyright {
    font-size: 0.875rem;
    color: rgba(255, 255, 255, 0.6);
  }
</style>
