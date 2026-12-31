import { useCallback, useEffect, useReducer, useRef, useState } from 'react';
import { MontageClip, lengthOf, locate, overlapOf, previewVolume, startOf, totalOf } from './montage';

// The preview of a montage: two <video> elements that take turns. One plays an excerpt while the other waits, already on the
// first frame of the next one, so the cut has no gap to load. In a dissolve both play, the next one over the one that ends. An
// excerpt whose file is not there is stepped over.

const END_SLACK_SEC = 0.02;

type Slot = 0 | 1;

// the picture in the frame, by the same rule as the exported file (MontageArgs.Picture)
const frame = (el: HTMLVideoElement, clip: MontageClip) =>
  Object.assign(el.style, { objectFit: clip.crop === null ? 'contain' : 'cover', objectPosition: `${(clip.crop ?? 0.5) * 100}% ${(clip.crop ?? 0.5) * 100}%` });

// where the preview is, for who follows it. It moves with every frame while the preview plays, so it is not state of the page: only
// what shows it is drawn again
export interface PlaybackClock {
  subscribe: (listener: () => void) => () => void;
  // a moment of the montage, and the same one as a moment of the video of the excerpt
  position: () => number;
  at: () => number;
}

// something told from the clock: who uses it is drawn again only when the answer is another
export function useClock<T extends string | number | boolean>(clock: PlaybackClock, read: (clock: PlaybackClock) => T): T {
  const [, redraw] = useReducer((n: number) => n + 1, 0);
  const value = read(clock);
  const latest = useRef({ read, value });
  latest.current = { read, value };
  useEffect(() => {
    const check = () => {
      if (latest.current.read(clock) !== latest.current.value) redraw();
    };
    // it may have moved between the drawing and now
    check();
    return clock.subscribe(check);
  }, [clock]);
  return value;
}

export function usePlayback(clips: MontageClip[], addressOf: (clip: MontageClip) => string | null, master = 1) {
  const videos = [useRef<HTMLVideoElement>(null), useRef<HTMLVideoElement>(null)];
  const [slot, setSlot] = useState<Slot>(0);
  const [playing, setPlaying] = useState(false);
  // the excerpt the preview is on. The moment of its video is in the clock
  const [current, setCurrent] = useState<string | null>(null);
  // the excerpt whose file could not be played, until the preview is played again
  const [failed, setFailed] = useState<string | null>(null);
  // master: how loud the whole preview is, which changes nothing in the project. dissolving: the next excerpt already plays, over this one
  const live = useRef({ clips, addressOf, slot, cursor: null as { key: string; at: number } | null, playing, master, dissolving: false });
  live.current = { ...live.current, clips, addressOf, master };

  const [clock] = useState<PlaybackClock & { tell: () => void }>(() => {
    const listeners = new Set<() => void>();
    return {
      subscribe: (listener) => {
        listeners.add(listener);
        return () => listeners.delete(listener);
      },
      tell: () => listeners.forEach((listener) => listener()),
      at: () => live.current.cursor?.at ?? 0,
      position: () => {
        const { clips, cursor } = live.current;
        const index = clips.findIndex((c) => c.key === cursor?.key);
        if (index < 0) return 0;
        // the length is in whole frames, a little more or less than what is between the two ends: the end is the end
        const into = cursor!.at >= clips[index].end ? Infinity : Math.max(0, cursor!.at - clips[index].start);
        return startOf(clips, index) + Math.min(lengthOf(clips[index]), into);
      },
    };
  });

  const element = (which: Slot) => videos[which].current;

  // puts an element on a moment of the video of an excerpt; false when there is nothing to show
  const load = useCallback((which: Slot, clip: MontageClip | undefined, at: number): boolean => {
    const el = element(which);
    const address = clip ? live.current.addressOf(clip) : null;
    if (!el || !clip || !address) return false;
    frame(el, clip);
    if (el.dataset.address !== address) {
      el.dataset.address = address;
      el.src = address;
    }
    if (el.readyState > 0) {
      if (Math.abs(el.currentTime - at) > 0.001) el.currentTime = at;
    } else el.onloadedmetadata = () => (el.currentTime = at);
    return true;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // one picture and its own sound again
  const settle = () => {
    const { clips, cursor, slot, dissolving } = live.current;
    if (dissolving) element(slot === 0 ? 1 : 0)?.pause();
    live.current.dissolving = false;
    videos.forEach((v) => v.current && Object.assign(v.current.style, { visibility: '', opacity: '', zIndex: '' }));
    const clip = clips.find((c) => c.key === cursor?.key);
    const el = element(slot);
    if (clip && el) {
      el.volume = previewVolume(clip) * live.current.master;
      frame(el, clip);
    }
  };

  const playable = (from: number) => {
    const { clips, addressOf } = live.current;
    for (let i = from; i < clips.length; i++) if (addressOf(clips[i])) return i;
    return -1;
  };

  const prepareNext = (index: number) => {
    const next = playable(index + 1);
    if (next >= 0) load(live.current.slot === 0 ? 1 : 0, live.current.clips[next], live.current.clips[next].start);
  };

  const move = (key: string, at: number) => {
    live.current.cursor = { key, at };
    setCurrent(key);
    clock.tell();
  };

  const stop = useCallback(() => {
    live.current.playing = false;
    setPlaying(false);
    settle();
    videos.forEach((v) => v.current?.pause());
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const fail = (key: string) => {
    stop();
    // the next time the files are opened again: they may be right by then
    videos.forEach((v) => v.current && delete v.current.dataset.address);
    setFailed(key);
  };

  const start = (el: HTMLVideoElement | null, clip: MontageClip) => {
    const address = el?.dataset.address;
    el?.play()?.catch?.((e: unknown) => {
      // a play that the next pause or the next file interrupts is not a failure
      if ((e as DOMException | null)?.name === 'AbortError') return;
      if (live.current.playing && el.dataset.address === address) fail(clip.key);
    });
  };

  // shows a moment of the video of an excerpt (it may be the very end, to see where it stops)
  const show = useCallback((key: string, at: number) => {
    const index = live.current.clips.findIndex((c) => c.key === key);
    if (index < 0) return;
    const clip = live.current.clips[index];
    move(key, at);
    settle();
    // the last frame of an excerpt is the one before its end
    const shown = load(live.current.slot, clip, Math.max(clip.start, Math.min(at, clip.end - END_SLACK_SEC)));
    if (!shown) element(live.current.slot)?.pause();
    if (live.current.playing) {
      if (shown) start(element(live.current.slot), clip);
      prepareNext(index);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [load]);

  const seek = useCallback((time: number) => {
    const found = locate(live.current.clips, time);
    if (found) show(live.current.clips[found.index].key, found.at);
  }, [show]);

  // what is shown when the list changes under the cursor: the same moment when it is still there, else the nearest
  useEffect(() => {
    const now = live.current.cursor;
    if (clips.length === 0) {
      if (now) {
        stop();
        live.current.cursor = null;
        setCurrent(null);
        clock.tell();
      }
      return;
    }
    const clip = clips.find((c) => c.key === now?.key);
    if (!clip) show(clips[0].key, clips[0].start);
    else if (now!.at < clip.start || now!.at > clip.end) show(clip.key, Math.max(clip.start, Math.min(clip.end, now!.at)));
    else if (!live.current.playing) show(clip.key, now!.at);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [clips, addressOf]);

  const step = useCallback(() => {
    const { cursor, clips } = live.current;
    const index = clips.findIndex((c) => c.key === cursor?.key);
    if (index < 0) return stop();
    const clip = clips[index];
    const el = element(live.current.slot);
    const there = live.current.addressOf(clip) !== null;
    // the file broke while it played: the clock would wait for it for ever
    if (there && el?.error) return fail(clip.key);
    if (there && el && !el.ended && el.currentTime < clip.end - END_SLACK_SEC) {
      if (el.seeking || el.readyState === 0) return;
      move(clip.key, Math.max(clip.start, el.currentTime));
      const overlap = overlapOf(clips, index);
      const into = el.currentTime - (clip.end - overlap);
      const next = clips[index + 1];
      if (overlap <= 0 || into < 0 || live.current.addressOf(next) === null) return;
      const over = element(live.current.slot === 0 ? 1 : 0)!;
      if (!live.current.dissolving) {
        live.current.dissolving = true;
        load(live.current.slot === 0 ? 1 : 0, next, next.start + into);
        Object.assign(over.style, { visibility: 'visible', zIndex: '1' });
        start(over, next);
      }
      if (over.error) return fail(next.key);
      const part = Math.min(1, into / overlap);
      over.style.opacity = String(part);
      el.volume = previewVolume(clip) * live.current.master * Math.cos((part * Math.PI) / 2);
      over.volume = previewVolume(next) * live.current.master * Math.sin((part * Math.PI) / 2);
      return;
    }
    const next = playable(index + 1);
    if (next < 0) {
      stop();
      move(clip.key, clip.end);
      return;
    }
    el?.pause();
    const other: Slot = live.current.slot === 0 ? 1 : 0;
    // after a dissolve it already plays: it goes on from where it is
    const already = live.current.dissolving && next === index + 1;
    live.current.dissolving = false;
    if (!already) load(other, clips[next], clips[next].start);
    live.current.slot = other;
    setSlot(other);
    move(clips[next].key, already ? Math.max(clips[next].start, element(other)!.currentTime) : clips[next].start);
    settle();
    if (!already) start(element(other), clips[next]);
    prepareNext(next);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [load, stop]);

  useEffect(() => {
    if (!playing) return;
    let request = requestAnimationFrame(function tick() {
      step();
      if (live.current.playing) request = requestAnimationFrame(tick);
    });
    return () => cancelAnimationFrame(request);
  }, [playing, step]);

  // no frame is drawn while the window is hidden, so nothing would stop an excerpt at its end
  useEffect(() => {
    const onHide = () => document.hidden && stop();
    document.addEventListener('visibilitychange', onHide);
    return () => document.removeEventListener('visibilitychange', onHide);
  }, [stop]);

  const toggle = useCallback(() => {
    const { clips, cursor, playing } = live.current;
    if (playing) return stop();
    const at = clips.findIndex((c) => c.key === cursor?.key);
    if (at < 0 || playable(0) < 0) return;
    live.current.playing = true;
    setFailed(null);
    setPlaying(true);
    // at the end it begins again
    const over = at === clips.length - 1 && cursor!.at >= clips[at].end - 0.05;
    if (over) seek(0);
    else show(cursor!.key, cursor!.at);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [seek, show, stop]);

  // the volume that is being changed is heard at once
  useEffect(() => {
    if (!live.current.dissolving) settle();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [clips, master]);

  const index = clips.findIndex((c) => c.key === current);
  return { videos, slot, playing, failed, index, clock, total: totalOf(clips), toggle, seek, show, stop };
}
