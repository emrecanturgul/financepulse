import { TestBed } from '@angular/core/testing';
import { ToastHost } from './toast-host';
import { TOAST_DURATION_MS, ToastService } from './toast.service';

describe('Toast', () => {
  let toasts: ToastService;

  function create() {
    const fixture = TestBed.createComponent(ToastHost);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    return { fixture, root, items: () => Array.from(root.querySelectorAll('.toast')) };
  }

  beforeEach(() => {
    vi.useFakeTimers();
    toasts = TestBed.inject(ToastService);
  });

  afterEach(() => vi.useRealTimers());

  it('keeps a polite live region in the page even when empty', () => {
    const { root, items } = create();
    const region = root.querySelector('[role="status"]');
    expect(region).not.toBeNull();
    expect(region!.getAttribute('aria-live')).toBe('polite');
    expect(items()).toHaveLength(0);
  });

  it('shows the message inside the live region', () => {
    const { fixture, root } = create();
    toasts.show("Kira bütçesinin %80'ine ulaşıldı");
    fixture.detectChanges();
    expect(root.querySelector('[role="status"]')!.textContent).toContain("Kira bütçesinin %80'ine ulaşıldı");
  });

  it('dismisses itself after the duration', () => {
    const { fixture, items } = create();
    toasts.show('Merhaba');
    fixture.detectChanges();
    expect(items()).toHaveLength(1);

    vi.advanceTimersByTime(TOAST_DURATION_MS - 1);
    fixture.detectChanges();
    expect(items()).toHaveLength(1);
    vi.advanceTimersByTime(1);
    fixture.detectChanges();
    expect(items()).toHaveLength(0);
  });

  it('can be closed with a labelled button, and only that one goes', () => {
    const { fixture, root, items } = create();
    toasts.show('Birinci');
    toasts.show('İkinci');
    fixture.detectChanges();

    const close = root.querySelector('button.close') as HTMLButtonElement;
    expect(close.getAttribute('aria-label')).toBe('Bildirimi kapat');
    close.click();
    fixture.detectChanges();

    expect(items()).toHaveLength(1);
    expect(items()[0].textContent).toContain('İkinci');
  });

  it('does not leave a timer behind for a toast that was closed by hand', () => {
    const id = toasts.show('Birinci');
    toasts.dismiss(id);
    expect(vi.getTimerCount()).toBe(0);
  });
});
