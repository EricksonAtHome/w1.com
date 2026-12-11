<script lang="ts">
  /** Grey title band under the navbar: optional back link, kicker, navy title, subtitle and extra content (e.g. steps or chips). */
  export let title: string;
  export let kicker = '';
  export let subtitle = '';
  export let backHref = '';
  export let backLabel = '';
  export let narrow = false;
</script>

<div class="ad-band" class:ad-band--narrow={narrow}>
  <div class="ad-band-inner">
    {#if backHref}
      <a href={backHref} class="ad-back">{backLabel}</a>
    {/if}
    {#if kicker}
      <p class="ad-kicker">{kicker}</p>
    {/if}
    <h1 class="ad-title">{title}</h1>
    {#if subtitle}
      <p class="ad-subtitle">{subtitle}</p>
    {/if}
    <slot />
  </div>
</div>
