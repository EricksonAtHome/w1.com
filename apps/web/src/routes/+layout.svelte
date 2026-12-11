<script lang="ts">
  import { onMount } from 'svelte';
  import { invalidate, invalidateAll } from '$app/navigation';
  import { page } from '$app/stores';
  import Header from '$components/navigation/Header.svelte';
  import Footer from '$components/navigation/Footer.svelte';
  import MobileNav from '$components/navigation/MobileNav.svelte';
  import AudioPlayer from '$components/media/AudioPlayer.svelte';
  import { themeStore } from '$lib/stores/theme';
  import { createContentHub } from '$lib/services/signalr';
  import {
    playerStore,
    registerAudioElement,
    onTimeUpdate,
    onEnded,
    onLoadedMetadata,
    onProgress,
    onError
  } from '$lib/stores/player';
  import '../app.css';

  export let data;

  let audioRef: HTMLAudioElement;

  // Sign-in screens get the narrow 640px layout with only a lock in the navbar.
  const secureRoutes = ['/auth'];
  // the chat has its own message bar at the bottom, so no floating dock there
  $: inChat = $page.url.pathname === '/messages' || $page.url.pathname.startsWith('/messages/');
  $: secure = secureRoutes.some((r) => $page.url.pathname === r || $page.url.pathname.startsWith(`${r}/`));

  onMount(() => {
    if (typeof window !== 'undefined') {
      (window as any).__ARABICDIRACO_API_URL__ = data.apiUrl;
    }
    themeStore.init();
    if (audioRef) {
      registerAudioElement(audioRef);
    }

    let refreshTimer: ReturnType<typeof setTimeout> | undefined;
    const hub = createContentHub(() => {
      clearTimeout(refreshTimer);
      refreshTimer = setTimeout(() => {
        invalidateAll();
      }, 300);
    });

    // new chat messages light up the chat icon without a page reload
    const chatTimer = setInterval(() => {
      if (data.user && document.visibilityState === 'visible') invalidate('chat:unread');
    }, 30000);

    return () => {
      clearInterval(chatTimer);
      clearTimeout(refreshTimer);
      hub?.disconnect();
    };
  });
</script>

<a href="#main-content" class="skip-link">Skip to main content</a>

<div class="app-shell" class:has-player={!!$playerStore.currentTrack}>
  <Header user={data.user} unreadCount={data.unreadCount} chatUnread={data.chatUnread} {secure} navigation={data.navigation} />

  <main id="main-content" class="app-content">
    <slot />
  </main>

  {#if !inChat}
    <Footer narrow={secure} navigation={data.navigation} />
  {/if}

  <!-- Floating bottom navigation (not on the sign-in screens) -->
  {#if !secure && !inChat}
    <MobileNav user={data.user} />
  {/if}

  <!-- Persistent Global Audio Player -->
  <AudioPlayer />

  <!-- Underlying Persistent HTML5 Audio Element -->
  <audio
    bind:this={audioRef}
    on:timeupdate={onTimeUpdate}
    on:ended={onEnded}
    on:loadedmetadata={onLoadedMetadata}
    on:progress={onProgress}
    on:error={onError}
    preload="metadata"
  ></audio>
</div>

<style>
  .app-shell {
    min-height: 100vh;
    display: flex;
    flex-direction: column;
    position: relative;
    background: #ffffff;
  }

  .app-shell.has-player {
    padding-bottom: calc(var(--player-height) + env(safe-area-inset-bottom, 0px));
  }

  .app-content {
    flex: 1 0 auto;
    width: 100%;
    background: #ffffff;
  }
</style>
