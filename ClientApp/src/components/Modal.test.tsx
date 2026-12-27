import { fireEvent, render, screen } from '@testing-library/react';
import { beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';

vi.mock('react-i18next', () => ({ useTranslation: () => ({ t: (key: string) => key }) }));

import Modal from './Modal';

const setOpen = vi.fn();
const onConfirm = vi.fn();
const show = (modalData: ModalData) =>
  render(<Modal modalData={modalData} open setOpen={setOpen} onConfirm={onConfirm} />);
const button = (name: string) => screen.queryByRole('button', { name });

beforeAll(() => {
  // the dialog watches its size, and jsdom has nothing for that
  class Observer {
    observe() {}
    unobserve() {}
    disconnect() {}
  }
  vi.stubGlobal('ResizeObserver', Observer);
  vi.stubGlobal('IntersectionObserver', Observer);
});
beforeEach(() => vi.clearAllMocks());

describe('Modal', () => {
  it('has only a way to close a notice, and a choice when it asks', () => {
    show({ title: 'Error', icon: 'warning' });
    expect(button('modalClose')).toBeInTheDocument();
    expect(button('componentModalItem01')).toBeNull();
    expect(button('componentModalItem02')).toBeNull();
  });

  it('asks with confirm and cancel', () => {
    show({ title: 'Delete', icon: 'question' });
    expect(button('modalClose')).toBeNull();
    fireEvent.click(button('componentModalItem02')!);
    expect(onConfirm).not.toHaveBeenCalled();
    fireEvent.click(button('componentModalItem01')!);
    expect(onConfirm).toHaveBeenCalledTimes(1);
  });

  it('is cancelled, not confirmed, with Escape', () => {
    show({ title: 'Delete', icon: 'question' });
    fireEvent.keyDown(document.activeElement ?? document.body, { key: 'Escape' });
    expect(setOpen).toHaveBeenCalledWith(false);
    expect(onConfirm).not.toHaveBeenCalled();
  });

  it('stays while something is downloaded', () => {
    show({ title: 'Downloading' });
    fireEvent.keyDown(document.body, { key: 'Escape' });
    expect(setOpen).not.toHaveBeenCalled();
  });
});
