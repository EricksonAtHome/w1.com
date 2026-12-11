<script lang="ts">
  import type { ChatPerson } from '$lib/chat/types';

  export let person: Pick<ChatPerson, 'displayName' | 'avatarUrl'>;
  export let size = 56;

  $: initials =
    person.displayName
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((w) => w[0]?.toUpperCase() ?? '')
      .join('') || '?';
  // stable tint per name so people are easy to tell apart without photos
  const tints = ['#4d74a4', '#6295d1', '#0e2a3f', '#2f7d6d', '#a2603a', '#7b5ea7'];
  $: tint = tints[[...person.displayName].reduce((n, c) => n + c.charCodeAt(0), 0) % tints.length];
</script>

<span class="cav" style="--s:{size}px; --t:{tint}" aria-hidden="true">
  {#if person.avatarUrl}
    <img src={person.avatarUrl} alt="" loading="lazy" />
  {:else}
    {initials}
  {/if}
</span>

<style>
  .cav {
    flex: none;
    display: inline-grid;
    place-items: center;
    width: var(--s);
    height: var(--s);
    border-radius: 50%;
    overflow: hidden;
    background: var(--t);
    color: #fff;
    font-weight: 700;
    font-size: calc(var(--s) * 0.36);
    line-height: 1;
  }

  img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }
</style>
