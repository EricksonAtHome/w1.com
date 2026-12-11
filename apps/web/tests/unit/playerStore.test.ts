import { describe, it, expect, beforeEach, vi } from 'vitest';
import { get } from 'svelte/store';
import {
  playerStore,
  playbackController,
  registerAudioElement,
  type PlayableTrack
} from '../../src/lib/stores/player';

const sampleTrack1: PlayableTrack = {
  id: 'track-1',
  title: 'Morning Intelligence Briefing',
  creator: 'Arabic Diraco Global News',
  streamUrl: 'https://cdn.diraco.com/audio/track1.mp3',
  type: 'podcast',
  durationSeconds: 300
};

const sampleTrack2: PlayableTrack = {
  id: 'track-2',
  title: 'Tech Horizon: AI Frontiers',
  creator: 'Arabic Diraco Tech Lab',
  streamUrl: 'https://cdn.diraco.com/audio/track2.mp3',
  type: 'audio',
  durationSeconds: 240
};

describe('PlayerStore & PlaybackController', () => {
  let mockAudio: any;

  beforeEach(() => {
    // Reset store to initial state
    playerStore.set({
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
    });

    mockAudio = {
      src: '',
      currentTime: 0,
      duration: 300,
      volume: 1.0,
      muted: false,
      playbackRate: 1.0,
      play: vi.fn().mockResolvedValue(undefined),
      pause: vi.fn()
    };

    registerAudioElement(mockAudio as any);
  });

  it('has clean initial state', () => {
    const state = get(playerStore);
    expect(state.currentTrack).toBeNull();
    expect(state.isPlaying).toBe(false);
    expect(state.volume).toBe(1.0);
    expect(state.isMuted).toBe(false);
    expect(state.queue).toEqual([]);
    expect(state.repeatMode).toBe('off');
  });

  it('updates state and loads audio on playTrack', async () => {
    await playbackController.playTrack(sampleTrack1, [sampleTrack1, sampleTrack2]);
    const state = get(playerStore);

    expect(state.currentTrack?.id).toBe('track-1');
    expect(state.queue.length).toBe(2);
    expect(state.queueIndex).toBe(0);
    expect(state.isPlaying).toBe(true);
    expect(mockAudio.src).toBe(sampleTrack1.streamUrl);
    expect(mockAudio.play).toHaveBeenCalled();
  });

  it('toggles pause and resume correctly', async () => {
    await playbackController.playTrack(sampleTrack1);
    expect(get(playerStore).isPlaying).toBe(true);

    await playbackController.togglePlay();
    expect(get(playerStore).isPlaying).toBe(false);
    expect(mockAudio.pause).toHaveBeenCalled();

    await playbackController.togglePlay();
    expect(get(playerStore).isPlaying).toBe(true);
    expect(mockAudio.play).toHaveBeenCalled();
  });

  it('seeks within valid bounds', () => {
    playbackController.seek(150);
    expect(mockAudio.currentTime).toBe(150);
    expect(get(playerStore).currentTime).toBe(150);

    // Negative clamp to 0
    playbackController.seek(-20);
    expect(mockAudio.currentTime).toBe(0);
    expect(get(playerStore).currentTime).toBe(0);

    // Duration limit clamp
    playbackController.seek(400);
    expect(mockAudio.currentTime).toBe(300);
    expect(get(playerStore).currentTime).toBe(300);
  });

  it('sets and clamps volume correctly', () => {
    playbackController.setVolume(0.5);
    expect(get(playerStore).volume).toBe(0.5);
    expect(get(playerStore).isMuted).toBe(false);
    expect(mockAudio.volume).toBe(0.5);

    // Muted at 0
    playbackController.setVolume(0);
    expect(get(playerStore).volume).toBe(0);
    expect(get(playerStore).isMuted).toBe(true);

    // Max clamp to 1.0
    playbackController.setVolume(1.5);
    expect(get(playerStore).volume).toBe(1.0);
  });

  it('cycles repeat modes: off -> all -> one -> off', () => {
    expect(get(playerStore).repeatMode).toBe('off');

    playbackController.cycleRepeat();
    expect(get(playerStore).repeatMode).toBe('all');

    playbackController.cycleRepeat();
    expect(get(playerStore).repeatMode).toBe('one');

    playbackController.cycleRepeat();
    expect(get(playerStore).repeatMode).toBe('off');
  });

  it('manages queue operations: add, remove, and clear', () => {
    playbackController.addToQueue(sampleTrack1);
    playbackController.addToQueue(sampleTrack2);
    expect(get(playerStore).queue.length).toBe(2);

    playbackController.removeFromQueue(0);
    expect(get(playerStore).queue.length).toBe(1);
    expect(get(playerStore).queue[0].id).toBe('track-2');

    playbackController.clearQueue();
    expect(get(playerStore).queue.length).toBe(0);
  });

  it('advances through queue on next and prev', async () => {
    await playbackController.playTrack(sampleTrack1, [sampleTrack1, sampleTrack2]);
    expect(get(playerStore).queueIndex).toBe(0);

    await playbackController.next();
    expect(get(playerStore).queueIndex).toBe(1);
    expect(get(playerStore).currentTrack?.id).toBe('track-2');

    mockAudio.currentTime = 1; // within initial 3s window
    await playbackController.prev();
    expect(get(playerStore).queueIndex).toBe(0);
    expect(get(playerStore).currentTrack?.id).toBe('track-1');
  });
});
