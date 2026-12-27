import React from 'react';
import { useTranslation } from 'react-i18next';

import { postMessage } from '../helpers/messenger';

// what the notice about damaged videos says. Components, not texts: the notice can come before the language of the settings does

export const CorruptedTitle: React.FC<{ count: number }> = ({ count }) => {
  const { t } = useTranslation();
  return <>{t('componentCorruptedVideoItem01').replace('$n', String(count))}</>;
};

export const CorruptedVideos: React.FC<{ videos: Video[] }> = ({ videos }) => {
  const { t } = useTranslation();
  return (
    <>
      <p className='pb-2'>{t('componentCorruptedVideoItem02')}</p>
      <div className='max-h-40 overflow-y-auto p-1'>
        {videos.map((video) => {
          const filePath = `${video.game}/${video.fileName}`;
          return (
            <button
              key={filePath}
              type='button'
              className='block w-full break-all rounded px-1 py-1 text-left font-semibold text-ink hover:underline'
              title={t('componentsCardItem02')}
              onClick={() => postMessage('ShowInFolder', { filePath })}
            >
              {filePath}
            </button>
          );
        })}
      </div>
    </>
  );
};
