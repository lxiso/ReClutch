import { afterEach, expect, it, vi } from 'vitest';
import { postMessage } from './messenger';

afterEach(() => vi.unstubAllGlobals());

it('sends the settings whole and keeps their passwords out of the console', () => {
  const sent = vi.fn();
  vi.stubGlobal('chrome', { webview: { postMessage: sent } });
  const log = vi.spyOn(console, 'log').mockImplementation(() => {});
  postMessage('UpdateSettings', { uploadSettings: { streamableSettings: { password: 'secret' } } });
  expect(sent.mock.calls[0][0].data).toContain('secret');
  expect(JSON.stringify(log.mock.calls)).toContain('UpdateSettings');
  expect(JSON.stringify(log.mock.calls)).not.toContain('secret');
  log.mockRestore();
});
