import { act, fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import ActionMenu from './ActionMenu';
import ContextMenu from './ContextMenu';

const first = vi.fn();
const last = vi.fn();
const items = [
  { name: 'First', onClick: first },
  { name: 'Middle' },
  { name: 'Last', onClick: last },
];
const press = (key: string) => fireEvent.keyDown(document.activeElement!, { key });
const focused = () => document.activeElement?.textContent;

beforeEach(() => vi.clearAllMocks());

describe('the menu of a button', () => {
  const open = () => {
    vi.useFakeTimers();
    render(
      <ActionMenu label='More' items={items}>
        …
      </ActionMenu>,
    );
    const button = screen.getByRole('button', { name: 'More' });
    button.focus();
    // what the browser sends for Enter on a button
    fireEvent.click(button, { detail: 0 });
    act(() => void vi.runAllTimers());
    vi.useRealTimers();
    return button;
  };

  it('is used with the keyboard alone', () => {
    const button = open();
    expect(button).toHaveAttribute('aria-expanded', 'true');
    expect(focused()).toBe('First');
    press('ArrowDown');
    expect(focused()).toBe('Middle');
    press('End');
    expect(focused()).toBe('Last');
    press('ArrowDown');
    expect(focused()).toBe('First');
    press('ArrowUp');
    fireEvent.click(document.activeElement!);
    expect(last).toHaveBeenCalledTimes(1);
    expect(button).toHaveAttribute('aria-expanded', 'false');
    expect(button).toHaveFocus();
  });

  it('closes with Escape, and gives the focus back to the button', () => {
    const button = open();
    press('Escape');
    expect(button).toHaveAttribute('aria-expanded', 'false');
    expect(button).toHaveFocus();
    expect(first).not.toHaveBeenCalled();
  });
});

describe('the menu of the right button', () => {
  it('stays inside the window, and its keys do not reach the page', () => {
    const page = vi.fn();
    document.addEventListener('keydown', page);
    const { rerender } = render(<ContextMenu items={items} position={{ x: -100, y: -100 }} />);
    const menu = screen.getByRole('menu', { hidden: true });
    expect(menu).toHaveAttribute('aria-hidden', 'true');
    Object.defineProperty(menu, 'offsetWidth', { value: 200 });
    Object.defineProperty(menu, 'offsetHeight', { value: 100 });
    rerender(<ContextMenu items={items} position={{ x: 5000, y: window.innerHeight - 10 }} />);
    expect(menu).toHaveFocus();
    expect(menu.style.left).toBe(`${window.innerWidth - 208}px`);
    expect(menu.style.top).toBe(`${window.innerHeight - 110}px`);
    press('ArrowDown');
    expect(focused()).toBe('First');
    press('Escape');
    expect(menu).toHaveAttribute('aria-hidden', 'true');
    expect(page).not.toHaveBeenCalled();
    document.removeEventListener('keydown', page);
  });
});
