import { act, render } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';

const listeners: ((e: Event) => void)[] = [];
vi.mock('./helpers/messenger', () => ({
  postMessage: () => {},
  addEventListener: (_: string, handler: (e: Event) => void) => listeners.push(handler),
  removeEventListener: () => {},
}));
vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key, i18n: { language: 'en' } }),
}));
vi.mock('./internationalization/i18n', () => ({ default: { changeLanguage: () => {} } }));
vi.mock('./logo.svg?react', () => ({ default: () => null }));
vi.mock('./pages/Player', () => ({ default: () => null }));
vi.mock('./pages/Settings', () => ({ default: () => null }));
vi.mock('./pages/VideosPage', () => ({ default: () => null }));

import App from './App';

beforeEach(() => {
  listeners.length = 0;
  vi.useFakeTimers();
  vi.stubGlobal('matchMedia', () => ({ matches: false }));
});
afterEach(() => vi.useRealTimers());

it('keeps what the settings hold out of the console', () => {
  const log = vi.spyOn(console, 'log').mockImplementation(() => {});
  render(<App />);
  act(() => void vi.advanceTimersByTime(1100));
  const data = JSON.stringify({
    generalSettings: { language: 'en', theme: 'Dark' },
    captureSettings: { rateControlCache: [], fileFormatsCache: [] },
    uploadSettings: {
      customUploaderSettings: { headers: [{ Key: 'Authorization', Value: 'secret' }] },
    },
  });
  act(() =>
    listeners
      .slice()
      .forEach((l) => l({ data: { message: 'UserSettings', data } } as unknown as Event)),
  );
  expect(JSON.stringify(log.mock.calls)).toContain('UserSettings');
  expect(JSON.stringify(log.mock.calls)).not.toContain('secret');
  log.mockRestore();
});
