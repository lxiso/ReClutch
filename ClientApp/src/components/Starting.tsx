import React, { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';

// before the settings arrive there is no theme and no language to follow: the page is dark, as the window behind it. It only
// speaks when they take too long, so the user is not left with an empty window
export const SLOW_START_MS = 8000;

export const Starting: React.FC = () => {
  const { t } = useTranslation();
  const [slow, setSlow] = useState(false);
  useEffect(() => {
    const timer = setTimeout(() => setSlow(true), SLOW_START_MS);
    return () => clearTimeout(timer);
  }, []);
  return (
    <div className='dark flex h-screen w-screen flex-col items-center justify-center gap-3 bg-ground px-8 text-center text-ink'>
      {slow && (
        <div role='alert' className='flex max-w-md flex-col items-center gap-2'>
          <h1 className='text-xl font-semibold'>{t('startSlowTitle')}</h1>
          <p className='text-sm leading-6 text-muted'>{t('startSlow')}</p>
          <button type='button' className='btn mt-3' onClick={() => window.location.reload()}>
            {t('startAgain')}
          </button>
        </div>
      )}
    </div>
  );
};

export default Starting;
