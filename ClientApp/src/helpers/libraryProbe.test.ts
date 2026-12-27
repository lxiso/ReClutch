import { act, renderHook } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

const posted: { message: string; data: any }[] = [];
const listeners: ((e: Event) => void)[] = [];
vi.mock('./messenger', () => ({
  postMessage: (message: string, data?: any) => posted.push({ message, data: JSON.parse(JSON.stringify(data ?? null)) }),
  addEventListener: (_: string, handler: (e: Event) => void) => listeners.push(handler),
  removeEventListener: (_: string, handler: (e: Event) => void) => {
    const i = listeners.indexOf(handler);
    if (i >= 0) listeners.splice(i, 1);
  },
}));

import { NO_PROBE, PROBE_REFRESH_MS, parseProbeProgress, useLibraryProbe } from './libraryProbe';

const send = (message: string, payload: unknown) =>
  act(() => {
    listeners.slice().forEach((l) => l({ data: { message, data: typeof payload === 'string' ? payload : JSON.stringify(payload) } } as unknown as Event));
  });

beforeEach(() => {
  posted.length = 0;
  listeners.length = 0;
});

describe('the background work of the library, as the interface sees it', () => {
  it('reads the progress the host sends and nothing else', () => {
    const ev = (message: string, data: string) => ({ data: { message, data } }) as unknown as Event;
    expect(parseProbeProgress(ev('LibraryProbeProgress', '{"pending":3,"paused":true,"updated":2}'))).toEqual({ pending: 3, paused: true, updated: 2 });
    expect(parseProbeProgress(ev('LibraryPage', '{}'))).toBeNull();
    expect(parseProbeProgress(ev('LibraryProbeProgress', 'not json'))).toBeNull();
  });

  it('shows how much is waiting and that it waits for a recording', () => {
    const { result } = renderHook(() => useLibraryProbe({ game: 'All Games', sortBy: 'Latest' }));
    expect(result.current).toEqual(NO_PROBE);
    send('LibraryProbeProgress', { pending: 12, paused: false, updated: 0 });
    expect(result.current).toEqual({ pending: 12, paused: false });
    send('LibraryProbeProgress', { pending: 12, paused: true, updated: 0 });
    expect(result.current).toEqual({ pending: 12, paused: true });
    send('LibraryProbeProgress', { pending: 0, paused: false, updated: 0 });
    expect(result.current).toEqual(NO_PROBE);
    // nothing was made: the lists are not asked for again
    expect(posted).toEqual([]);
  });

  it('asks for the lists again, in the game and order chosen now, when something was made', () => {
    const { rerender } = renderHook(({ game, sortBy }) => useLibraryProbe({ game, sortBy }), { initialProps: { game: 'All Games', sortBy: 'Latest' } });
    rerender({ game: 'CS2', sortBy: 'Largest' });
    send('LibraryProbeProgress', { pending: 4, paused: false, updated: 3 });
    expect(posted).toEqual([{ message: 'RetrieveVideos', data: { game: 'CS2', sortBy: 'Largest', requestId: expect.stringMatching(/^rv\d+$/) } }]);
  });

  it('asks once in a while when the notices come in a row, and always after the last one', () => {
    vi.useFakeTimers();
    try {
      const { unmount } = renderHook(() => useLibraryProbe({ game: 'G', sortBy: 'Latest' }));
      for (let i = 0; i < 4; i++) send('LibraryProbeProgress', { pending: 4 - i, paused: false, updated: 1 });
      expect(posted.length).toBe(1);
      act(() => vi.advanceTimersByTime(PROBE_REFRESH_MS));
      expect(posted.length).toBe(2);
      // nothing else was made: nothing else is asked for
      act(() => vi.advanceTimersByTime(PROBE_REFRESH_MS * 3));
      expect(posted.length).toBe(2);
      send('LibraryProbeProgress', { pending: 2, paused: false, updated: 1 });
      send('LibraryProbeProgress', { pending: 1, paused: false, updated: 1 });
      unmount();
      vi.advanceTimersByTime(PROBE_REFRESH_MS * 3);
      expect(posted.length).toBe(3);
    } finally {
      vi.useRealTimers();
    }
  });

  it('stops listening when it is unmounted', () => {
    const { unmount } = renderHook(() => useLibraryProbe({ game: 'G', sortBy: 'Latest' }));
    expect(listeners.length).toBe(1);
    unmount();
    expect(listeners.length).toBe(0);
  });
});
