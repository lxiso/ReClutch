import { act, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const posted: string[] = [];
const listeners: ((e: Event) => void)[] = [];
vi.mock('./helpers/messenger', () => ({
  postMessage: (message: string) => posted.push(message),
  addEventListener: (_: string, handler: (e: Event) => void) => listeners.push(handler),
  removeEventListener: (_: string, handler: (e: Event) => void) => {
    const i = listeners.indexOf(handler);
    if (i >= 0) listeners.splice(i, 1);
  },
}));
vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key, i18n: { language: 'en' } }),
}));
vi.mock('./internationalization/i18n', () => ({ default: { changeLanguage: () => {} } }));
vi.mock('./logo.svg?react', () => ({ default: () => null }));
vi.mock('./pages/Player', () => ({ default: () => null }));
vi.mock('./pages/Settings', () => ({ default: () => null }));
vi.mock('./pages/VideosPage', async () => {
  const { KeybindSelector } = await import('./components/KeybindSelector');
  return {
    default: () => (
      <>
        <input aria-label='name' defaultValue='' />
        <KeybindSelector
          editId='Clip'
          label='Clip'
          keybind={{ disabled: false, keys: ['F9'] }}
          conflicts={[]}
          onToggleEnabled={() => {}}
        />
      </>
    ),
  };
});
vi.mock('./components/Modal', () => ({
  default: ({ open, onConfirm }: any) =>
    open ? <button onClick={onConfirm}>confirm</button> : null,
}));
vi.mock('./components/ContextMenu', () => ({ default: () => null }));
vi.mock('./components/Toast', () => ({
  default: ({ toastData }: any) => <div data-testid='toast'>{toastData.title}</div>,
}));

import App from './App';

const send = (message: string, body: unknown) =>
  act(() => {
    listeners
      .slice()
      .forEach((l) => l({ data: { message, data: JSON.stringify(body) } } as unknown as Event));
  });
const settings = {
  generalSettings: { language: 'en', theme: 'Light' },
  captureSettings: { rateControlCache: [], fileFormatsCache: [] },
};

beforeEach(() => {
  posted.length = 0;
  listeners.length = 0;
  document.querySelectorAll('initialized').forEach((e) => e.remove());
  vi.useFakeTimers();
  render(<App />);
  // it listens once it has initialized
  act(() => void vi.advanceTimersByTime(1100));
  send('UserSettings', settings);
});
afterEach(() => vi.useRealTimers());

describe('settings that arrive from the application', () => {
  it('leave the focus and the text in the field that somebody types in', () => {
    const field = screen.getByLabelText('name') as HTMLInputElement;
    field.focus();
    fireEvent.change(field, { target: { value: 'half a na' } });
    send('UserSettings', settings);
    expect(document.activeElement).toBe(field);
    expect(field.value).toBe('half a na');
  });

  it('end the wait for the keys of a shortcut', () => {
    const button = screen.getByTitle('componentKeybindSelectorItem02');
    act(() => button.focus());
    expect(posted).toContain('EnterEditKeybind');
    send('UserSettings', settings);
    expect(document.activeElement).not.toBe(button);
    expect(posted).toContain('ExitEditKeybind');
  });
});
