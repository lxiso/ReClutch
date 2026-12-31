import { act, fireEvent, render, screen } from '@testing-library/react';
import { useContext } from 'react';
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
vi.mock('./components/Modal', () => ({
  default: ({ open, setOpen, onConfirm }: any) =>
    open ? (
      <>
        <button onClick={() => (setOpen(false), onConfirm())}>confirm</button>
        <button onClick={() => setOpen(false)}>cancel</button>
      </>
    ) : null,
}));
const remove = vi.hoisted(() => vi.fn());
vi.mock('./pages/VideosPage', () => ({
  default: function Page() {
    const modal = useContext(ModalContext)!;
    const ask = (title: string, confirm?: () => void) => {
      modal.setData({ title });
      if (confirm) modal.setConfirm(confirm);
      modal.setOpen(true);
    };
    return (
      <>
        <button onClick={() => ask('Delete project?', remove)}>ask</button>
        <button onClick={() => ask('A screenshot')}>show</button>
      </>
    );
  },
}));

import App from './App';
import { ModalContext } from './Contexts';

beforeEach(() => {
  listeners.length = 0;
  vi.useFakeTimers();
  vi.stubGlobal('matchMedia', () => ({ matches: false }));
  document.querySelectorAll('initialized').forEach((e) => e.remove());
});
afterEach(() => vi.useRealTimers());

it('does not run in a dialog what another one, cancelled before it, would have done', () => {
  render(<App />);
  act(() => void vi.advanceTimersByTime(1100));
  act(() =>
    listeners.slice().forEach((l) =>
      l({
        data: {
          message: 'UserSettings',
          data: JSON.stringify({
            generalSettings: { language: 'en', theme: 'Dark' },
            captureSettings: { rateControlCache: [], fileFormatsCache: [] },
          }),
        },
      } as unknown as Event),
    ),
  );
  const press = (name: string) => fireEvent.click(screen.getByText(name));
  press('ask');
  press('cancel');
  press('show');
  press('confirm');
  expect(remove).not.toHaveBeenCalled();
  press('ask');
  press('confirm');
  expect(remove).toHaveBeenCalledTimes(1);
});
