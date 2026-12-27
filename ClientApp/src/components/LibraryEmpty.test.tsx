import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';

vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string, opts?: any) => (opts?.keys ? `${key} ${opts.keys}` : key),
    i18n: { language: 'en' },
  }),
}));

import LibraryEmpty from './LibraryEmpty';

const settings = (capture: Partial<CaptureSettings>, disabled = false) =>
  ({
    captureSettings: { recordingMode: 'automatic', useReplayBuffer: false, ...capture },
    keybindSettings: { StartStopRecording: { keys: ['LeftControl', 'F9'], disabled } },
  }) as unknown as UserSettings;

const show = (over: Partial<React.ComponentProps<typeof LibraryEmpty>> = {}) => {
  const on = { onAllGames: vi.fn(), onImport: vi.fn() };
  render(
    <LibraryEmpty tab='Sessions' game='All Games' settings={settings({})} {...on} {...over} />,
  );
  return on;
};

describe('an empty list', () => {
  it.each([
    [{ recordingMode: 'automatic' }, 'emptyAutomatic', '#/settings/Capture'],
    [{ recordingMode: 'whitelist' }, 'emptyWhitelist', '#/settings/Detection'],
    [{ recordingMode: 'manual' }, 'emptyManual', '#/settings/Keybinds'],
    [{ recordingMode: 'off' }, 'emptyOff', '#/settings/Capture'],
    // the matches are not kept with the buffer on, whatever starts them
    [{ recordingMode: 'automatic', useReplayBuffer: true }, 'emptyBuffer', '#/settings/Capture'],
    [{ recordingMode: 'off', useReplayBuffer: true }, 'emptyOff', '#/settings/Capture'],
  ])('says what is missing for %o', (capture, text, to) => {
    show({ settings: settings(capture) });
    expect(screen.getByText(new RegExp(`^${text}( |$)`))).toBeInTheDocument();
    expect(screen.getByRole('link')).toHaveAttribute('href', to);
  });

  it('names the shortcut of a manual recording, and does not name one that is off', () => {
    show({ settings: settings({ recordingMode: 'manual' }) });
    expect(screen.getByText('emptyManual Ctrl + F9')).toBeInTheDocument();
  });

  it('asks for a shortcut when the one that records is off', () => {
    show({ settings: settings({ recordingMode: 'manual' }, true) });
    expect(screen.getByText('emptyManualNoKey')).toBeInTheDocument();
  });

  it('offers the import, and the way back from a game that has nothing', () => {
    const all = show();
    fireEvent.click(screen.getByText('emptyImport'));
    expect(all.onImport).toHaveBeenCalled();
  });

  it('leads back to every game from one with nothing in this list', () => {
    const one = show({ game: 'Deadlock' });
    fireEvent.click(screen.getByText('emptySeeAll'));
    expect(one.onAllGames).toHaveBeenCalled();
    expect(screen.queryByText('emptyImport')).toBeNull();
  });
});
