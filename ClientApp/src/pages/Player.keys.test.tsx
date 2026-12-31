import { act, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const posted: { message: string; data: any }[] = [];
const listeners: ((event: Event) => void)[] = [];
vi.mock('../helpers/messenger', () => ({
  postMessage: (message: string, data?: any) => posted.push({ message, data }),
  addEventListener: (_: string, handler: (event: Event) => void) => listeners.push(handler),
  removeEventListener: (_: string, handler: (event: Event) => void) => {
    const i = listeners.indexOf(handler);
    if (i >= 0) listeners.splice(i, 1);
  },
}));
vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key, i18n: { language: 'en' } }),
}));

import Player from './Player';
import { ModalContext } from '../Contexts';
import { resetDraftsForTests } from '../helpers/libraryDraft';
import { resetExportsForTests } from '../helpers/libraryExport';

const modal = { setData: vi.fn(), setOpen: vi.fn(), setConfirm: vi.fn(), isOpen: false };
const saved = {
  id: 'a',
  game: 'G',
  fileName: 'x.mp4',
  size: 1,
  date: '2026-01-01T00:00:00',
  thumbnail: '',
  folder: 'http://srv/media',
  metadata: {
    duration: 100,
    fps: 30,
    bookmarks: [
      { type: 1, time: 20 },
      { type: 1, time: 60 },
    ],
  },
} as Video;

function open(videos: Video[] = [saved]) {
  render(
    <ModalContext.Provider value={modal}>
      <MemoryRouter initialEntries={['/player/G/x.mp4/Sessions?id=a']}>
        <Route exact path='/player/:game/:video/:videoType'>
          <Player videos={videos} />
        </Route>
      </MemoryRouter>
    </ModalContext.Provider>,
  );
  const video = document.querySelector('video')!;
  fireEvent.loadedMetadata(video);
  const request = posted.find((p) => p.message === 'EditDraftGet')?.data;
  if (request)
    act(() =>
      listeners.slice().forEach((l) =>
        l({
          data: {
            message: 'EditDraft',
            data: JSON.stringify({
              requestId: request.requestId,
              mediaId: 'a',
              ok: true,
              draft: null,
            }),
          },
        } as unknown as Event),
      ),
    );
  return video;
}
const press = (key: string, more: object = {}, on: Element = document.body) =>
  fireEvent.keyDown(on, { key, ...more });
const markers = () => posted.filter((p) => p.message === 'UpdateBookmarks');
let paused = true;

beforeEach(() => {
  posted.length = 0;
  listeners.length = 0;
  paused = true;
  vi.clearAllMocks();
  resetDraftsForTests();
  resetExportsForTests();
  Object.defineProperty(HTMLMediaElement.prototype, 'duration', {
    configurable: true,
    get: () => 100,
  });
  Object.defineProperty(HTMLMediaElement.prototype, 'paused', {
    configurable: true,
    get: () => paused,
  });
  HTMLMediaElement.prototype.play = vi.fn(() => ((paused = false), Promise.resolve()));
  HTMLMediaElement.prototype.pause = vi.fn(() => void (paused = true));
});
afterEach(() => {
  resetDraftsForTests();
  resetExportsForTests();
  localStorage.clear();
});

describe('the keys of the player', () => {
  it('plays and pauses with the space after a button was clicked, without pressing that button again', () => {
    open();
    const mark = screen.getByRole('button', { name: 'playerMark' });
    mark.focus();
    fireEvent.click(mark, { detail: 1 });
    expect(markers()).toHaveLength(1);
    expect(document.activeElement).toBe(document.body);
    const was = paused;
    expect(press(' ')).toBe(false);
    expect(paused).toBe(!was);
    expect(markers()).toHaveLength(1);
  });

  it('leaves the space to a button that was reached with the Tab key', () => {
    open();
    const was = paused;
    const mark = screen.getByRole('button', { name: 'playerMark' });
    mark.focus();
    // not prevented: the browser presses the button
    expect(press(' ', {}, mark)).toBe(true);
    expect(paused).toBe(was);
  });

  it('marks, cuts, and goes through the video and its markers', () => {
    const video = open();
    press('m');
    expect(markers()).toHaveLength(1);
    press('C');
    expect(document.querySelectorAll('[data-cut]')).toHaveLength(1);
    press('End');
    expect(video.currentTime).toBe(100);
    press('Home');
    expect(video.currentTime).toBe(0);
    press('ArrowRight');
    expect(video.currentTime).toBe(5);
    press('ArrowRight', { ctrlKey: true });
    expect(video.currentTime).toBe(20);
    press('ArrowRight', { ctrlKey: true });
    expect(video.currentTime).toBe(60);
    press('ArrowLeft', { ctrlKey: true });
    expect(video.currentTime).toBe(20);
  });

  it('does not repeat an action while its key is held, only the ones that move', () => {
    const video = open();
    press('m');
    press('m', { repeat: true });
    expect(markers()).toHaveLength(1);
    press('ArrowRight');
    press('ArrowRight', { repeat: true });
    expect(video.currentTime).toBe(10);
  });

  it('changes and keeps the volume, within its limits', () => {
    const video = open();
    press('ArrowUp');
    expect(video.volume).toBeCloseTo(0.55);
    expect(localStorage.getItem('playerVolume')).toBe('55');
    for (let i = 0; i < 20; i++) press('ArrowUp');
    expect(video.volume).toBe(1);
  });

  it('lists the shortcuts', () => {
    open();
    press('?', { shiftKey: true });
    expect(modal.setData.mock.calls[0][0].title).toBe('shortcutsTitle');
    expect(modal.setOpen).toHaveBeenCalledWith(true);
  });
});

describe('a video that does not play', () => {
  it('says so, tries again and shows the file', () => {
    const video = open();
    video.load = vi.fn();
    fireEvent.error(video);
    expect(screen.getByRole('alert')).toHaveTextContent('playerFailedTitle');
    fireEvent.click(screen.getAllByRole('button', { name: 'componentsCardItem02' })[0]);
    expect(posted.at(-1)).toMatchObject({ message: 'LibraryShowInFolder', data: { id: 'a' } });
    fireEvent.click(screen.getByText('playerTryAgain'));
    expect(video.load).toHaveBeenCalled();
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('says that it is not in the list any more, but not while the list is on its way', () => {
    open([]);
    expect(screen.queryByText('playerGoneTitle')).toBeNull();
  });

  it('leads back to the list when the video is not in it', () => {
    open([{ ...saved, id: 'b', fileName: 'other.mp4' }]);
    expect(screen.getByText('playerGoneTitle')).toBeInTheDocument();
  });

  it('does not open another video with the same name, or one like it, in place of the one that was asked for', () => {
    const video = open([
      { ...saved, id: 'b', game: 'Other', folder: 'http://srv/other' },
      { ...saved, id: 'c', fileName: 'xx.mp4' },
    ]);
    expect(screen.getByText('playerGoneTitle')).toBeInTheDocument();
    expect(video.getAttribute('src')).not.toContain('http://srv');
    expect(screen.queryByRole('button', { name: 'libraryFavorite' })).toBeNull();
    fireEvent.keyDown(document.body, { key: 'c' });
    expect(localStorage.getItem('videoMetadata')).toBeNull();
  });
});

describe('full screen', () => {
  let full: Element | null = null;
  const change = (to: Element | null) => {
    full = to;
    act(() => void document.dispatchEvent(new Event('fullscreenchange')));
  };
  beforeEach(() => {
    full = null;
    Object.defineProperty(document, 'fullscreenElement', { configurable: true, get: () => full });
    HTMLElement.prototype.requestFullscreen = vi.fn(function (this: HTMLElement) {
      change(this);
      return Promise.resolve();
    });
    document.exitFullscreen = vi.fn(() => (change(null), Promise.resolve()));
  });
  const controls = () => screen.queryByTestId('full-screen-controls');

  it('is entered and left with Alt + F, not with F, AltGr + F or a held key', () => {
    open();
    press('f');
    press('f', { altKey: true, ctrlKey: true });
    press('f', { altKey: true, repeat: true });
    expect(controls()).toBeNull();
    press('f', { altKey: true });
    expect(full).toBe(screen.getByTestId('player-video'));
    expect(controls()).toBeInTheDocument();
    press('F', { altKey: true });
    expect(controls()).toBeNull();
  });

  it('is entered with two clicks on the video and with its button, and follows the browser out of it', () => {
    open();
    fireEvent.doubleClick(screen.getByTestId('player-video'));
    expect(controls()).toBeInTheDocument();
    // Escape is taken by the browser, which only tells what came of it
    change(null);
    expect(controls()).toBeNull();
    fireEvent.click(screen.getByRole('button', { name: 'playerFullScreen' }));
    expect(controls()).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'playerExitFullScreen' }));
    expect(controls()).toBeNull();
  });

  it('marks and says so, but does not touch the cuts, which are not in view', () => {
    open();
    press('f', { altKey: true });
    press('c');
    press('s');
    expect(document.querySelectorAll('[data-cut]')).toHaveLength(0);
    press('m');
    expect(markers()).toHaveLength(1);
    expect(screen.getByText('playerMarked')).toBeInTheDocument();
    press('ArrowUp');
    expect(screen.getByText('playerItem05 55%')).toBeInTheDocument();
  });

  it('is left for the list of shortcuts, which would open under the video', () => {
    open();
    press('f', { altKey: true });
    press('?', { shiftKey: true });
    expect(controls()).toBeNull();
    expect(modal.setOpen).toHaveBeenCalledWith(true);
  });
});
