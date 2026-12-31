import { act, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { MontageClip, startOf, startsOf } from './montage';
import { PlaybackClock, useClock } from './montagePlayback';

function fakeClock() {
  const listeners = new Set<() => void>();
  let now = 0;
  const clock: PlaybackClock = {
    subscribe: (l) => {
      listeners.add(l);
      return () => listeners.delete(l);
    },
    position: () => now,
    at: () => now,
  };
  const go = (time: number) =>
    act(() => {
      now = time;
      listeners.forEach((l) => l());
    });
  return { clock, go, listeners };
}

describe('the clock of the preview', () => {
  it('draws again only what is told something else', () => {
    const { clock, go, listeners } = fakeClock();
    let drawn = 0;
    const Late = () => {
      drawn++;
      return <p>{useClock(clock, (c) => c.position() > 5) ? 'late' : 'early'}</p>;
    };
    const { unmount } = render(<Late />);
    for (let time = 1; time <= 5; time++) go(time);
    expect(drawn).toBe(1);
    go(6);
    expect(screen.getByText('late')).toBeInTheDocument();
    expect(drawn).toBe(2);
    unmount();
    expect(listeners.size).toBe(0);
  });

  it('gives the starts of all the excerpts as one by one, dissolves included', () => {
    const clip = (key: string, end: number, fade = 0): MontageClip => ({ key, mediaId: key, start: 0, end, tracks: null, fade, crop: null });
    const clips = [clip('a', 4, 1), clip('b', 3), clip('c', 1, 2), clip('d', 6)];
    expect(startsOf(clips)).toEqual(clips.map((_, i) => startOf(clips, i)));
    expect(startsOf([])).toEqual([]);
  });
});
