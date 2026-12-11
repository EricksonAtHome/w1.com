<script lang="ts">
  export let loggedIn = false;
  export let eyebrow = '';
  export let title = 'Your Gift Will Change and Improve Lives';
  export let description =
    'We are improving awareness of needs and creating opportunities for the future of Children in the Tropics.';
  export let ctaText = 'Donate Now';
  export let ctaHref = '/donate';
  export let videoText = 'Watch the video';
  export let videoHref = '#video';

  let isVideoOpen = false;
  let closeBtn: HTMLButtonElement;

  $: href = loggedIn ? (ctaHref === '/donate' ? '/donate' : '/news') : ctaHref;

  function openVideo(e: MouseEvent) {
    if (videoHref === '#video' || videoHref === '') {
      e.preventDefault();
      isVideoOpen = true;
      setTimeout(() => closeBtn?.focus(), 0);
    }
  }

  function closeVideo() {
    isVideoOpen = false;
  }

  function handleKeydown(e: KeyboardEvent) {
    if (e.key === 'Escape' && isVideoOpen) {
      closeVideo();
    }
  }
</script>

<svelte:window on:keydown={handleKeydown} />

<section class="ad-band hero" aria-labelledby="hero-title">
  <div class="ad-band-inner hero-inner">
    {#if eyebrow}
      <p class="ad-kicker">{eyebrow}</p>
    {/if}
    <h1 id="hero-title" class="hero-title">{title}</h1>
    <p class="hero-description">{description}</p>
    <div class="hero-actions">
      <a class="ad-btn ad-btn--auto" {href}>{ctaText}</a>
      {#if videoText}
        <a class="ad-link" href={videoHref} on:click={openVideo}>{videoText}</a>
      {/if}
    </div>
  </div>
</section>

{#if isVideoOpen}
  <div class="modal-backdrop" role="presentation" on:click={closeVideo}>
    <div class="modal" role="dialog" aria-modal="true" aria-labelledby="video-title" tabindex="-1" on:click|stopPropagation on:keydown|stopPropagation>
      <div class="modal-head">
        <h2 id="video-title">Foundation presentation</h2>
        <button bind:this={closeBtn} type="button" class="modal-close" on:click={closeVideo} aria-label="Close video">
          <svg viewBox="0 0 24 24" width="20" height="20" stroke="currentColor" stroke-width="2" fill="none" aria-hidden="true">
            <line x1="18" y1="6" x2="6" y2="18"></line>
            <line x1="6" y1="6" x2="18" y2="18"></line>
          </svg>
        </button>
      </div>
      <div class="video-placeholder">
        <span class="ad-icon" aria-hidden="true">
          <svg viewBox="0 0 24 24" fill="currentColor"><path d="M8 5v14l11-7z" /></svg>
        </span>
        <p>Improving awareness and creating opportunities for children in the tropics.</p>
      </div>
    </div>
  </div>
{/if}

<style>
  .hero-inner {
    padding-top: 3rem;
    padding-bottom: 3rem;
  }

  .hero-title {
    margin: 0;
    max-width: 40rem;
    font-family: var(--ad-heading-font);
    font-weight: 800;
    font-size: clamp(2rem, 4.5vw, 2.75rem);
    line-height: 1.12;
    letter-spacing: -0.01em;
    color: var(--ad-navy);
  }

  .hero-description {
    margin: 1rem 0 0;
    max-width: 36rem;
    font-size: 1.0625rem;
    line-height: 1.6;
    color: var(--ad-muted);
  }

  .hero-actions {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 1.25rem 1.5rem;
    margin-top: 1.75rem;
  }

  .modal-backdrop {
    position: fixed;
    inset: 0;
    z-index: 100;
    background: rgba(16, 18, 24, 0.55);
    display: flex;
    align-items: center;
    justify-content: center;
    padding: 1.25rem;
  }

  .modal {
    width: 100%;
    max-width: 40rem;
    background: #ffffff;
    border-radius: 12px;
    box-shadow: var(--shadow-lg);
    overflow: hidden;
  }

  .modal-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 0.75rem 1rem 0.75rem 1.25rem;
    border-bottom: 1px solid var(--ad-line);
  }

  .modal-head h2 {
    margin: 0;
    font-size: 1.125rem;
  }

  .modal-close {
    width: 2.5rem;
    height: 2.5rem;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    border-radius: var(--radius-md);
    color: var(--ad-navy);
  }

  .modal-close:hover {
    background: var(--ad-band);
  }

  .video-placeholder {
    aspect-ratio: 16 / 9;
    background: var(--ad-band);
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 1rem;
    padding: 1.5rem;
    text-align: center;
    color: var(--ad-muted);
    font-size: 0.9375rem;
  }

  @media (max-width: 640px) {
    .hero-inner {
      padding-top: 2rem;
      padding-bottom: 2rem;
    }

    .hero-actions .ad-btn {
      width: 100%;
    }

    .hero-actions {
      flex-direction: column;
      align-items: stretch;
      text-align: center;
    }
  }
</style>
