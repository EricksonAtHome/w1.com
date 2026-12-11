<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
</script>

<SeoHead title="Chats — Arabic Diraco" description="Your private messages on Arabic Diraco." />

<div class="pick">
  <span class="pick-icon" aria-hidden="true">
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">
      <path d="M3 6.5a3 3 0 0 1 3-3h12a3 3 0 0 1 3 3v8a3 3 0 0 1-3 3h-6.6l-4.8 3.6a.6.6 0 0 1-1-.5v-3.1A3 3 0 0 1 3 14.5z" />
      <circle cx="8.5" cy="10.5" r="0.5" fill="currentColor" /><circle cx="12" cy="10.5" r="0.5" fill="currentColor" /><circle cx="15.5" cy="10.5" r="0.5" fill="currentColor" />
    </svg>
  </span>
  <h2>Select a chat</h2>
  <p>Pick a conversation on the left, or start a new one.</p>
  <a href="/messages/new">New message</a>
</div>

<style>
  .pick {
    margin: auto;
    padding: 2rem;
    text-align: center;
    color: var(--ad-muted);
  }

  .pick-icon {
    display: inline-grid;
    place-items: center;
    width: 5rem;
    height: 5rem;
    border-radius: 50%;
    background: #ebf2fb;
    color: var(--ad-palm);
    margin-bottom: 1rem;
  }

  .pick-icon svg {
    width: 2.4rem;
    height: 2.4rem;
  }

  h2 {
    margin: 0 0 0.35rem;
    font-size: 1.25rem;
    color: var(--ad-text);
  }

  p {
    margin: 0 0 1.1rem;
  }

  a {
    display: inline-block;
    padding: 0.55rem 1.2rem;
    border-radius: 999px;
    background: var(--ad-palm);
    color: #fff;
    font-weight: 600;
    text-decoration: none;
  }
</style>
