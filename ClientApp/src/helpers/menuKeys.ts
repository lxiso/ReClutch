import React from 'react';

const itemsOf = (menu: Element | null) =>
  Array.from(menu?.querySelectorAll<HTMLElement>('[role=menuitem]:not([disabled])') ?? []);

export const focusMenuItem = (menu: Element | null, at: 'first' | 'last' = 'first') => {
  const items = itemsOf(menu);
  items[at === 'first' ? 0 : items.length - 1]?.focus();
};

// the keys of an open menu: the arrows go around its items, Home and End to its ends, Escape closes it. They are for the menu
// alone: the page under it (the player, with its own arrows) does not see them
export function onMenuKey(e: React.KeyboardEvent, menu: Element | null, close: () => void) {
  const items = itemsOf(menu);
  const at = items.indexOf(document.activeElement as HTMLElement);
  const to: Record<string, number> = {
    ArrowDown: (at + 1) % items.length,
    ArrowUp: at <= 0 ? items.length - 1 : at - 1,
    Home: 0,
    End: items.length - 1,
  };
  if (e.key === 'Escape') close();
  else if (e.key in to) items[to[e.key]]?.focus();
  else return;
  e.preventDefault();
  e.stopPropagation();
  e.nativeEvent.stopImmediatePropagation();
}
