import React, { useLayoutEffect, useRef, useState } from 'react';

import { onMenuKey } from '../helpers/menuKeys';

interface Props {
  // a new object each time the menu is asked for
  position?: ContextMenuPosition;
  items?: ContextMenuItem[];
}

const EDGE = 8;

// the menu of the right button. It opens where it is asked for, and goes when it loses the focus
export const ContextMenu: React.FC<Props> = ({ items, position }) => {
  const menu = useRef<HTMLDivElement>(null);
  const [at, setAt] = useState<ContextMenuPosition | null>(null);

  useLayoutEffect(() => {
    if (!menu.current || !position || position.x < 0) return;
    const { offsetWidth: width, offsetHeight: height } = menu.current;
    setAt({
      x: Math.max(EDGE, Math.min(position.x, window.innerWidth - width - EDGE)),
      // over the pointer where there is no room under it (most of the time: the timeline is at the bottom)
      y:
        position.y + height + EDGE > window.innerHeight
          ? Math.max(EDGE, position.y - height)
          : position.y,
    });
    menu.current.focus();
  }, [position]);

  const close = () => setAt(null);

  return (
    <div
      ref={menu}
      role='menu'
      tabIndex={-1}
      style={{ left: at?.x ?? 0, top: at?.y ?? 0, zIndex: 9999 }}
      // not `invisible` while it is closed: what cannot be seen cannot be given the focus either
      className={`menu fixed w-max outline-none ${at ? '' : 'pointer-events-none opacity-0'}`}
      aria-hidden={at === null}
      onKeyDown={(e) => onMenuKey(e, menu.current, close)}
      onBlur={(e) => !e.currentTarget.contains(e.relatedTarget as Node | null) && close()}
    >
      {items?.map((item) => (
        <button
          key={item.name}
          type='button'
          role='menuitem'
          tabIndex={-1}
          className='menu-item'
          onClick={() => {
            close();
            item.onClick?.();
          }}
        >
          {item.name}
        </button>
      ))}
    </div>
  );
};

export default ContextMenu;
