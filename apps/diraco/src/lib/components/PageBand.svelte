<script lang="ts">
  import { link } from '$lib/i18n';
  export let title: string;
  export let kicker: string | null | undefined = null;
  export let subtitle: string | null | undefined = null;
  export let backHref: string | null | undefined = null;
  export let backLabel: string | null | undefined = null;
</script>

<section class="ad-band">
  <div class="ad-band-inner">
    {#if backHref}
      <a href={$link(backHref)} class="ad-back">{backLabel || 'Back'}</a>
    {/if}
    <slot>
      {#if kicker}<p class="ad-kicker">{kicker}</p>{/if}
      <h1 class="ad-title">{title}</h1>
      {#if subtitle}<p class="ad-subtitle">{subtitle}</p>{/if}
    </slot>
  </div>
</section>
