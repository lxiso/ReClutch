import React, { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';

import { secondsToHHMMSS } from '../helpers/utils';
import { IconButton } from './Icon';

const IDLE_MS = 2500;

interface Props {
  paused: boolean;
  muted: boolean;
  time: number;
  length: number;
  // what a key did, for a moment
  said?: string;
  onPlay: () => void;
  onMute: () => void;
  onSeek: (time: number) => void;
  onExit: () => void;
}

// what is over the video in full screen. It goes, and the pointer with it, when the mouse rests while the video plays
export const FullScreenControls: React.FC<Props> = ({
  paused,
  muted,
  time,
  length,
  said,
  onPlay,
  onMute,
  onSeek,
  onExit,
}) => {
  const { t } = useTranslation();
  const [idle, setIdle] = useState(false);

  useEffect(() => {
    let timer: ReturnType<typeof setTimeout>;
    const wake = () => {
      setIdle(false);
      clearTimeout(timer);
      timer = setTimeout(() => setIdle(true), IDLE_MS);
    };
    wake();
    document.addEventListener('mousemove', wake);
    document.addEventListener('keydown', wake);
    return () => {
      clearTimeout(timer);
      document.removeEventListener('mousemove', wake);
      document.removeEventListener('keydown', wake);
    };
  }, []);

  const hidden = idle && !paused;
  return (
    <div
      data-testid='full-screen-controls'
      className={`dark absolute inset-0 text-white ${hidden ? 'cursor-none' : ''}`}
    >
      {said && (
        <div
          role='status'
          className='absolute left-1/2 top-10 -translate-x-1/2 rounded-lg bg-black/75 px-4 py-2 text-base font-semibold'
        >
          {said}
        </div>
      )}
      <div
        className={`absolute inset-x-0 bottom-0 flex cursor-default items-center gap-2 bg-gradient-to-t from-black/85 to-transparent px-6 pb-5 pt-16 transition-opacity duration-200 focus-within:opacity-100 ${
          hidden ? 'pointer-events-none opacity-0' : ''
        }`}
        // a click between the buttons is not one on the video
        onClick={(e) => e.stopPropagation()}
        onDoubleClick={(e) => e.stopPropagation()}
      >
        <IconButton
          icon={paused ? 'play' : 'pause'}
          label={t(paused ? 'playerItem01' : 'playerItem02')}
          className='hover:!bg-white/15'
          onClick={onPlay}
        />
        <IconButton
          icon={muted ? 'muted' : 'volume'}
          label={t(muted ? 'playerUnmute' : 'playerMute')}
          className='hover:!bg-white/15'
          onClick={onMute}
        />
        <span className='flex-none px-1 text-base font-semibold'>{secondsToHHMMSS(time)}</span>
        <input
          type='range'
          aria-label={t('playerSeek')}
          className='min-w-0 flex-1 cursor-pointer'
          min={0}
          max={length || 1}
          step='any'
          value={Math.min(time, length || 1)}
          onChange={(e) => onSeek(Number(e.target.value))}
          // the keys go back to the video
          onPointerUp={(e) => e.currentTarget.blur()}
        />
        <span className='flex-none px-1 text-base'>{secondsToHHMMSS(length)}</span>
        <IconButton
          icon='exitFullScreen'
          label={t('playerExitFullScreen')}
          title={`${t('playerExitFullScreen')} (Esc)`}
          className='hover:!bg-white/15'
          onClick={onExit}
        />
      </div>
    </div>
  );
};

export default FullScreenControls;
