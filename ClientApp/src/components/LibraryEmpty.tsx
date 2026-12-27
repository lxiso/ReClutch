import React from 'react';
import { useTranslation } from 'react-i18next';

import { gameLabel } from '../helpers/libraryImport';
import { CARD_GAP, CARD_MIN_WIDTH } from '../helpers/libraryRows';
import { showKeys } from '../helpers/hotkeys';
import { Icon } from './Icon';

interface Props {
  // Sessions | Clips | Screenshots
  tab: string;
  // "All Games" or a game
  game: string;
  // how the user has it recording, to say what makes the first video appear
  settings?: UserSettings;
  onAllGames: () => void;
  onImport: () => void;
}

interface Say {
  title: string;
  text: string;
  to?: string;
  action?: string;
}

function whatToDo(tab: string, settings?: UserSettings): Say {
  if (tab === 'Screenshots')
    return {
      title: 'emptyScreenshotsTitle',
      text: 'emptyScreenshots',
      to: 'Keybinds',
      action: 'emptySeeKeybinds',
    };
  if (tab === 'Clips') return { title: 'emptyClipsTitle', text: 'emptyClips' };
  const capture = settings?.captureSettings;
  const title = 'emptySessionsTitle';
  if (capture?.recordingMode === 'off')
    return { title: 'emptyOffTitle', text: 'emptyOff', to: 'Capture', action: 'emptyTurnOn' };
  // what is saved from the replay buffer are clips: this list stays empty
  if (capture?.useReplayBuffer)
    return { title, text: 'emptyBuffer', to: 'Capture', action: 'emptySeeCapture' };
  if (capture?.recordingMode === 'manual')
    return { title, text: 'emptyManual', to: 'Keybinds', action: 'emptySeeKeybinds' };
  if (capture?.recordingMode === 'whitelist')
    return { title, text: 'emptyWhitelist', to: 'Detection', action: 'emptySeeGames' };
  return { title, text: 'emptyAutomatic', to: 'Capture', action: 'emptySeeCapture' };
}

// a list with nothing in it: why, and what makes the first video appear
export const LibraryEmpty: React.FC<Props> = ({ tab, game, settings, onAllGames, onImport }) => {
  const { t } = useTranslation();
  const ofOneGame = game !== 'All Games';
  const say = whatToDo(tab, settings);
  const shortcut = settings?.keybindSettings?.StartStopRecording;
  const keys = shortcut && !shortcut.disabled ? showKeys(shortcut.keys) : '';
  const text = say.text === 'emptyManual' && !keys ? 'emptyManualNoKey' : say.text;

  return (
    <div className='flex min-h-0 flex-auto flex-col items-center overflow-y-auto px-8 pb-10 text-center'>
      <div className='my-auto flex max-w-md flex-col items-center gap-2'>
        {/* the mark of the app, empty: nothing was recorded yet */}
        <svg
          aria-hidden
          width='72'
          height='72'
          viewBox='0 0 24 24'
          fill='none'
          className='mb-2 text-muted'
        >
          <path d='M8 4H4v16h4M16 4h4v16h-4' stroke='currentColor' strokeWidth='1.75' />
          <circle cx='12' cy='12' r='3.25' stroke='rgb(var(--accent))' strokeWidth='1.75' />
        </svg>
        <h2 className='text-xl font-semibold'>
          {ofOneGame ? t('emptyGameTitle', { game: gameLabel(t, game) }) : t(say.title)}
        </h2>
        <p
          className='text-sm leading-6 text-muted'
          style={{ textWrap: 'balance' } as React.CSSProperties}
        >
          {ofOneGame ? t('emptyGame') : t(text, { keys })}
        </p>
        <div className='mt-3 flex flex-wrap justify-center gap-2'>
          {ofOneGame ? (
            <button type='button' className='btn' onClick={onAllGames}>
              {t('emptySeeAll')}
            </button>
          ) : (
            <>
              {say.to && (
                <a
                  href={`#/settings/${say.to}`}
                  className={`btn ${text === 'emptyOff' ? 'btn-accent' : ''}`}
                >
                  {t(say.action!)}
                </a>
              )}
              {tab !== 'Screenshots' && (
                <button type='button' className='btn btn-quiet' onClick={onImport}>
                  <Icon name='download' size={18} />
                  {t('emptyImport')}
                </button>
              )}
            </>
          )}
        </div>
      </div>
    </div>
  );
};

// the shape of the list while it is on its way
export const LibraryLoading: React.FC = () => {
  const { t } = useTranslation();
  return (
    <div
      role='status'
      aria-label={t('libraryLoading')}
      className='min-h-0 flex-auto overflow-hidden px-8 pt-px'
    >
      <div aria-hidden className='motion-safe:animate-pulse'>
        <div className='mb-4 mt-2 h-4 w-40 rounded bg-raised' />
        <div
          className='grid'
          style={{
            gap: CARD_GAP,
            gridTemplateColumns: `repeat(auto-fill, minmax(${CARD_MIN_WIDTH}px, 1fr))`,
          }}
        >
          {Array.from({ length: 8 }, (_, i) => (
            <div key={i} className='rounded-[10px] bg-panel ring-1 ring-line/60'>
              <div className='aspect-video rounded-t-[10px] bg-raised' />
              <div className='flex flex-col gap-2.5 px-3.5 py-4'>
                <div className='h-3.5 w-1/2 rounded bg-raised' />
                <div className='h-3 w-3/4 rounded bg-raised' />
              </div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
};

export default LibraryEmpty;
