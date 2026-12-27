import React, { useLayoutEffect, useRef, useState } from 'react';

import { focusMenuItem, onMenuKey } from '../helpers/menuKeys';

interface Props {
  label: string;
  items: ContextMenuItem[];
  className?: string;
  children: React.ReactNode;
}

// a button that opens a list of actions
export const ActionMenu: React.FC<Props> = ({ label, items, className = '', children }) => {
  const [open, setOpen] = useState(false);
  // over the button, where there is no room under it
  const [above, setAbove] = useState(false);
  const button = useRef<HTMLButtonElement>(null);
  const menu = useRef<HTMLDivElement>(null);

  useLayoutEffect(() => {
    if (!open || !button.current || !menu.current) return;
    const { bottom, top } = button.current.getBoundingClientRect();
    const height = menu.current.offsetHeight + 16;
    setAbove(bottom + height > window.innerHeight && top > height);
  }, [open]);

  const close = () => {
    setOpen(false);
    button.current?.focus();
  };

  return (
    <div
      className={className}
      onBlur={(e) => !e.currentTarget.contains(e.relatedTarget as Node | null) && setOpen(false)}
      onKeyDown={(e) => open && onMenuKey(e, menu.current, close)}
    >
      <button
        ref={button}
        type='button'
        aria-label={label}
        title={label}
        aria-haspopup='menu'
        aria-expanded={open}
        className={`flex h-8 w-8 items-center justify-center rounded-md bg-[#121315]/80 text-white focus-visible:opacity-100 group-focus-within:opacity-100 group-hover:opacity-100 ${
          open ? '' : 'opacity-0'
        }`}
        onClick={(e) => {
          setOpen(!open);
          // pressed with the keyboard: the arrows have where to start
          if (!open && e.detail === 0) setTimeout(() => focusMenuItem(menu.current));
        }}
      >
        {children}
      </button>
      <div
        ref={menu}
        role='menu'
        aria-label={label}
        className={`menu absolute right-0 w-max transition-opacity duration-150 ${
          above ? 'bottom-full mb-2' : 'mt-2'
        } ${open ? '' : 'invisible opacity-0'}`}
      >
        {items.map((item) => (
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
    </div>
  );
};

export default ActionMenu;
