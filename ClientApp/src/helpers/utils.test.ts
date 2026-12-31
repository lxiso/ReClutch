import { afterEach, describe, expect, it } from 'vitest';

import { formatBytes, recordingName } from './utils';

afterEach(() => document.documentElement.removeAttribute('lang'));

describe('formatBytes', () => {
  it('writes a size in the language of the page', () => {
    document.documentElement.lang = 'pt';
    expect(formatBytes(56_704_305_438)).toBe('52,8 GB');
    document.documentElement.lang = 'en';
    expect(formatBytes(56_704_305_438)).toBe('52.8 GB');
  });

  it('has decimals only where they tell something', () => {
    document.documentElement.lang = 'en';
    expect(formatBytes(0)).toBe('0 B');
    expect(formatBytes(900_000_000)).toBe('858 MB');
    expect(formatBytes(2 * 1024 ** 3)).toBe('2 GB');
    expect(formatBytes(1020 * 1024 ** 2)).toBe('1 GB');
    expect(formatBytes(223.52 * 1024 ** 3)).toBe('224 GB');
  });
});

describe('recordingName', () => {
  it('says the game and the date, instead of the file name that is only a date', () => {
    expect(recordingName({ game: 'Deadlock', name: '2026_12_01_12_30_00-ses.mp4' }, 'pt-BR')).toBe(
      'Deadlock, 01/12/2026, 12:30',
    );
  });

  it('keeps a name that the user gave', () => {
    expect(recordingName({ game: 'Deadlock', name: 'ace.mp4' }, 'pt-BR')).toBe('Deadlock, ace.mp4');
    expect(recordingName({ name: 'ace.mp4' })).toBe('ace.mp4');
  });
});
