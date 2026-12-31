import React from 'react';
import { useTranslation } from 'react-i18next';

const GROUPS: { title: string; keys: [string[], string][] }[] = [
  {
    title: 'shortcutsVideo',
    keys: [
      [['shortcutSpace'], 'shortcutPlay'],
      [['←', '→'], 'shortcutSkip'],
      [[',', '.'], 'shortcutFrame'],
      [['Shift + ,', 'Shift + .'], 'shortcutSpeed'],
      [['↑', '↓'], 'shortcutVolume'],
      [['Home', 'End'], 'shortcutEnds'],
      [['Alt + F'], 'playerFullScreen'],
    ],
  },
  {
    title: 'shortcutsCuts',
    keys: [
      [['C'], 'playerNewCut'],
      [['S'], 'cutSplit'],
      [['Delete'], 'shortcutDeleteCut'],
      [['Ctrl + Z'], 'cutUndo'],
      [['Ctrl + Shift + Z'], 'cutRedo'],
      [['M'], 'playerMark'],
      [['Ctrl + ←', 'Ctrl + →'], 'shortcutMarkers'],
    ],
  },
];

// the keys of the player, to be found without a manual
export const ShortcutList: React.FC = () => {
  const { t } = useTranslation();
  return (
    <div className='grid gap-x-8 gap-y-4 pt-2 text-ink sm:grid-cols-2'>
      {GROUPS.map((group) => (
        <section key={group.title}>
          <h4 className='pb-1 font-semibold'>{t(group.title)}</h4>
          <dl className='divide-y divide-line'>
            {group.keys.map(([keys, does]) => (
              <div key={does} className='flex items-center justify-between gap-4 py-1.5'>
                <dt className='text-muted'>{t(does)}</dt>
                <dd className='m-0 flex flex-none gap-1.5'>
                  {keys.map((key) => (
                    <kbd
                      key={key}
                      className='rounded-md border border-line bg-raised px-2 py-0.5 font-sans text-[13px]'
                    >
                      {t(key, { defaultValue: key, nsSeparator: false, keySeparator: false })}
                    </kbd>
                  ))}
                </dd>
              </div>
            ))}
          </dl>
        </section>
      ))}
    </div>
  );
};

export default ShortcutList;
