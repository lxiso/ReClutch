import { useEffect, useRef, useState } from 'react';
import { addEventListener, removeEventListener } from './messenger';
import { requestVideos } from './retrieveVideos';

// what the host (Classes/Library/ProbeQueue.cs) says of its background work: the probes and the pictures of the library
export interface ProbeProgress {
  pending: number;
  paused: boolean;
  updated: number;
}

export interface ProbeStatus {
  pending: number;
  // waiting for a recording to end
  paused: boolean;
}

// the host tells of its progress four times a second, and each time the whole lists would be asked for again: with a large library
// that is megabytes at every notice. They are asked for at once, and then no more than once in this while
export const PROBE_REFRESH_MS = 1000;

export const NO_PROBE: ProbeStatus = { pending: 0, paused: false };

export function parseProbeProgress(event: Event): ProbeProgress | null {
  const data = (event as Webview2Event).data;
  if (data?.message !== 'LibraryProbeProgress') return null;
  try {
    const p = JSON.parse(data.data);
    return { pending: Number(p.pending) || 0, paused: p.paused === true, updated: Number(p.updated) || 0 };
  } catch (e) {
    console.error('bad probe progress', e);
    return null;
  }
}

// the lists the interface holds are the ones of the last RetrieveVideos: when the background work has made something
// (a picture, a duration) they are asked for again, in the game and order the user has chosen. The listing does not wait
// for that work, so this is how its results arrive
export function useLibraryProbe(listing: { game: string; sortBy: string }): ProbeStatus {
  const [status, setStatus] = useState<ProbeStatus>(NO_PROBE);
  const listingRef = useRef(listing);
  listingRef.current = listing;

  useEffect(() => {
    let timer: ReturnType<typeof setTimeout> | null = null;
    let waiting = false;
    const ask = () => {
      waiting = false;
      requestVideos(listingRef.current);
      timer = setTimeout(() => {
        timer = null;
        // what was made meanwhile is never left out: the last notice of the work is always followed by a list
        if (waiting) ask();
      }, PROBE_REFRESH_MS);
    };
    const handler = (event: Event) => {
      const progress = parseProbeProgress(event);
      if (progress === null) return;
      setStatus((current) =>
        current.pending === progress.pending && current.paused === progress.paused ? current : { pending: progress.pending, paused: progress.paused },
      );
      if (progress.updated <= 0) return;
      if (timer) waiting = true;
      else ask();
    };
    addEventListener('message', handler);
    return () => {
      removeEventListener('message', handler);
      if (timer) clearTimeout(timer);
    };
  }, []);

  return status;
}
