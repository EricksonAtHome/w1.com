import { writable, get } from 'svelte/store';
import { browser } from '$app/environment';
import { getBrowserClient } from '$lib/api';

export interface PlayableTrack {
  id: string;
  title: string;
  creator: string;
  artworkUrl?: string;
  streamUrl: string;
  type: 'podcast' | 'audio' | 'radio';
  durationSeconds: number;
  episodeNumber?: number;
  podcastSlug?: string;
  contentId?: string;
}

export type RepeatMode = 'off' | 'all' | 'one';

export interface PlayerState {
  currentTrack: PlayableTrack | null;
  isPlaying: boolean;
  currentTime: number;
  duration: number;
  volume: number;
  isMuted: boolean;
  playbackRate: number;
  buffered: number;
  isLoading: boolean;
  error: string | null;
  repeatMode: RepeatMode;
  isShuffled: boolean;
  queue: PlayableTrack[];
  queueIndex: number;
}

const initialState: PlayerState = {
  currentTrack: null,
  isPlaying: false,
  currentTime: 0,
  duration: 0,
  volume: 1.0,
  isMuted: false,
  playbackRate: 1.0,
  buffered: 0,
  isLoading: false,
  error: null,
  repeatMode: 'off',
  isShuffled: false,
  queue: [],
  queueIndex: -1
};

export const playerStore = writable<PlayerState>(initialState);

// Reference to the active audio DOM element in the root layout
let audioElement: HTMLAudioElement | null = null;
let lastHeartbeatTime = 0;

export function registerAudioElement(el: HTMLAudioElement) {
  audioElement = el;

  if (browser) {
    // Restore persisted volume / speed preference
    const savedVol = localStorage.getItem('arabicdiraco_player_volume');
    if (savedVol) {
      const vol = parseFloat(savedVol);
      if (!isNaN(vol)) {
        audioElement.volume = vol;
        playerStore.update(s => ({ ...s, volume: vol }));
      }
    }

    const savedSpeed = localStorage.getItem('arabicdiraco_player_speed');
    if (savedSpeed) {
      const speed = parseFloat(savedSpeed);
      if (!isNaN(speed)) {
        audioElement.playbackRate = speed;
        playerStore.update(s => ({ ...s, playbackRate: speed }));
      }
    }
  }
}

// ==========================================
// PLAYBACK CONTROLLER
// ==========================================

export const playbackController = {
  async playTrack(track: PlayableTrack, newQueue?: PlayableTrack[]) {
    if (!browser) return;

    let q = get(playerStore).queue;
    let idx = -1;

    if (newQueue && newQueue.length > 0) {
      q = [...newQueue];
      idx = q.findIndex(t => t.id === track.id);
      if (idx === -1) {
        q.unshift(track);
        idx = 0;
      }
    } else {
      idx = q.findIndex(t => t.id === track.id);
      if (idx === -1) {
        q = [...q, track];
        idx = q.length - 1;
      }
    }

    playerStore.update(s => ({
      ...s,
      currentTrack: track,
      queue: q,
      queueIndex: idx,
      isLoading: true,
      error: null,
      currentTime: 0,
      duration: track.durationSeconds || 0
    }));

    if (audioElement) {
      audioElement.src = track.streamUrl;
      audioElement.currentTime = 0;
      try {
        await audioElement.play();
        playerStore.update(s => ({ ...s, isPlaying: true, isLoading: false }));
        updateMediaSession(track);
      } catch (err: any) {
        if (err.name !== 'AbortError') {
          playerStore.update(s => ({ ...s, isPlaying: false, isLoading: false, error: 'Playback failed.' }));
        }
      }
    }
  },

  async togglePlay() {
    if (!audioElement) return;
    const { isPlaying, currentTrack } = get(playerStore);

    if (!currentTrack) return;

    if (isPlaying) {
      audioElement.pause();
      playerStore.update(s => ({ ...s, isPlaying: false }));
      syncHeartbeat(currentTrack, audioElement.currentTime, audioElement.duration);
    } else {
      try {
        await audioElement.play();
        playerStore.update(s => ({ ...s, isPlaying: true }));
      } catch (err: any) {
        if (err.name !== 'AbortError') {
          playerStore.update(s => ({ ...s, isPlaying: false, error: 'Playback could not be resumed.' }));
        }
      }
    }
  },

  seek(seconds: number) {
    if (!audioElement) return;
    const target = Math.max(0, Math.min(seconds, audioElement.duration || 0));
    audioElement.currentTime = target;
    playerStore.update(s => ({ ...s, currentTime: target }));
  },

  skip(seconds: number) {
    if (!audioElement) return;
    this.seek(audioElement.currentTime + seconds);
  },

  setVolume(vol: number) {
    const clamped = Math.max(0, Math.min(1, vol));
    if (audioElement) audioElement.volume = clamped;
    playerStore.update(s => ({ ...s, volume: clamped, isMuted: clamped === 0 }));
    if (browser) localStorage.setItem('arabicdiraco_player_volume', clamped.toString());
  },

  toggleMute() {
    if (!audioElement) return;
    const { isMuted, volume } = get(playerStore);
    if (isMuted) {
      audioElement.muted = false;
      playerStore.update(s => ({ ...s, isMuted: false }));
    } else {
      audioElement.muted = true;
      playerStore.update(s => ({ ...s, isMuted: true }));
    }
  },

  setPlaybackRate(rate: number) {
    if (audioElement) audioElement.playbackRate = rate;
    playerStore.update(s => ({ ...s, playbackRate: rate }));
    if (browser) localStorage.setItem('arabicdiraco_player_speed', rate.toString());
  },

  next() {
    const { queue, queueIndex, repeatMode, isShuffled } = get(playerStore);
    if (queue.length === 0) return;

    if (repeatMode === 'one' && audioElement) {
      audioElement.currentTime = 0;
      audioElement.play();
      return;
    }

    let nextIndex = queueIndex + 1;
    if (nextIndex >= queue.length) {
      if (repeatMode === 'all') {
        nextIndex = 0;
      } else {
        return;
      }
    }

    this.playTrack(queue[nextIndex]);
  },

  previous() {
    const { queue, queueIndex } = get(playerStore);
    if (queue.length === 0) return;

    if (audioElement && audioElement.currentTime > 3) {
      audioElement.currentTime = 0;
      playerStore.update(s => ({ ...s, currentTime: 0 }));
      return;
    }

    let prevIndex = queueIndex - 1;
    if (prevIndex < 0) {
      prevIndex = queue.length - 1;
    }

    this.playTrack(queue[prevIndex]);
  },

  toggleRepeat() {
    playerStore.update(s => {
      const nextMode: RepeatMode = s.repeatMode === 'off' ? 'all' : s.repeatMode === 'all' ? 'one' : 'off';
      return { ...s, repeatMode: nextMode };
    });
  },

  cycleRepeat() {
    this.toggleRepeat();
  },

  prev() {
    this.previous();
  },

  toggleShuffle() {
    playerStore.update(s => {
      const nextShuffled = !s.isShuffled;
      let newQueue = [...s.queue];
      if (nextShuffled) {
        newQueue = shuffleArray(newQueue);
      }
      return { ...s, isShuffled: nextShuffled, queue: newQueue };
    });
  },

  addToQueue(track: PlayableTrack) {
    playerStore.update(s => ({ ...s, queue: [...s.queue, track] }));
  },

  removeFromQueue(index: number) {
    playerStore.update(s => {
      const newQueue = s.queue.filter((_, i) => i !== index);
      let newIdx = s.queueIndex;
      if (index < s.queueIndex) newIdx--;
      return { ...s, queue: newQueue, queueIndex: newIdx };
    });
  },

  clearQueue() {
    playerStore.update(s => ({ ...s, queue: s.currentTrack ? [s.currentTrack] : [], queueIndex: s.currentTrack ? 0 : -1 }));
  }
};

// ==========================================
// EVENT HANDLERS FOR AUDIO ELEMENT
// ==========================================

export function onTimeUpdate(e: Event) {
  const el = e.target as HTMLAudioElement;
  const curr = el.currentTime;
  const dur = el.duration || 0;

  playerStore.update(s => ({
    ...s,
    currentTime: curr,
    duration: isNaN(dur) ? s.duration : dur
  }));

  // Throttle playback heartbeat to backend (every 10 seconds)
  const now = Date.now();
  if (now - lastHeartbeatTime > 10000) {
    lastHeartbeatTime = now;
    const { currentTrack } = get(playerStore);
    if (currentTrack) {
      syncHeartbeat(currentTrack, curr, dur);
    }
  }
}

export function onEnded() {
  const { currentTrack } = get(playerStore);
  if (currentTrack && audioElement) {
    syncHeartbeat(currentTrack, audioElement.duration, audioElement.duration, true);
  }
  playbackController.next();
}

export function onLoadedMetadata(e: Event) {
  const el = e.target as HTMLAudioElement;
  playerStore.update(s => ({
    ...s,
    duration: el.duration || s.duration,
    isLoading: false
  }));
}

export function onProgress(e: Event) {
  const el = e.target as HTMLAudioElement;
  if (el.buffered.length > 0) {
    const end = el.buffered.end(el.buffered.length - 1);
    const dur = el.duration || 1;
    playerStore.update(s => ({ ...s, buffered: (end / dur) * 100 }));
  }
}

export function onError(e: Event) {
  playerStore.update(s => ({ ...s, isPlaying: false, isLoading: false, error: 'Media stream playback failed.' }));
}

// ==========================================
// HELPERS & INTEGRATIONS
// ==========================================

function updateMediaSession(track: PlayableTrack) {
  if (browser && 'mediaSession' in navigator) {
    navigator.mediaSession.metadata = new MediaMetadata({
      title: track.title,
      artist: track.creator,
      album: track.type === 'podcast' ? 'Arabic Diraco Podcasts' : 'Arabic Diraco Media',
      artwork: track.artworkUrl
        ? [
            { src: track.artworkUrl, sizes: '96x96', type: 'image/png' },
            { src: track.artworkUrl, sizes: '192x192', type: 'image/png' },
            { src: track.artworkUrl, sizes: '512x512', type: 'image/png' }
          ]
        : []
    });

    navigator.mediaSession.setActionHandler('play', () => playbackController.togglePlay());
    navigator.mediaSession.setActionHandler('pause', () => playbackController.togglePlay());
    navigator.mediaSession.setActionHandler('seekbackward', (d) => playbackController.skip(-(d.seekOffset || 15)));
    navigator.mediaSession.setActionHandler('seekforward', (d) => playbackController.skip(d.seekOffset || 15));
    navigator.mediaSession.setActionHandler('previoustrack', () => playbackController.previous());
    navigator.mediaSession.setActionHandler('nexttrack', () => playbackController.next());
  }
}

async function syncHeartbeat(track: PlayableTrack, position: number, duration: number, isCompleted = false) {
  try {
    const client = getBrowserClient();
    await client.sendPlaybackHeartbeat({
      mediaId: track.id,
      positionSeconds: Math.floor(position),
      durationSeconds: Math.floor(duration),
      isCompleted
    });
  } catch {
    // Non-blocking telemetry
  }
}

function shuffleArray<T>(array: T[]): T[] {
  const arr = [...array];
  for (let i = arr.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [arr[i], arr[j]] = [arr[j], arr[i]];
  }
  return arr;
}
