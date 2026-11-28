import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { FakeRealtime } from '../../core/realtime/realtime.testing';
import { BudgetThresholdCrossedMessage } from '../../core/realtime/realtime.models';
import { Shell } from './shell';

const crossed = (threshold: 80 | 100): BudgetThresholdCrossedMessage => ({
  publishedAt: new Date().toISOString(),
  budgetId: 'b1',
  categoryId: 'c1',
  categoryName: 'Kira',
  month: '2026-11',
  threshold,
  budget: 10000,
  spent: threshold * 100,
  usage: threshold / 100,
});

describe('Shell realtime pieces', () => {
  let realtime: FakeRealtime;

  function create() {
    realtime = new FakeRealtime();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: RealtimeService, useValue: realtime },
        {
          provide: AuthService,
          useValue: {
            currentUser: signal({ fullName: 'Ada', role: 'Manager', companyName: 'Test Ltd.' }),
            isManager: signal(true),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  it('shows the connection state as text with an icon, not colour alone', () => {
    const { fixture, root } = create();
    const badge = () => root.querySelector('app-connection-badge .badge')!;
    expect(badge().textContent).toContain('Bağlı');
    expect(badge().querySelector('[aria-hidden="true"]')).not.toBeNull();

    realtime.state.set('reconnecting');
    fixture.detectChanges();
    expect(badge().textContent).toContain('Yeniden bağlanıyor…');

    realtime.state.set('disconnected');
    fixture.detectChanges();
    expect(badge().textContent).toContain('Bağlantı yok');
  });

  it('describes the latency in a tooltip tied to the badge', () => {
    const { fixture, root } = create();
    const tip = () => root.querySelector('[role="tooltip"]')!;
    expect(root.querySelector('.badge')!.getAttribute('aria-describedby')).toBe(tip().id);
    expect(tip().textContent).toContain('henüz ölçüm yok');

    realtime.latency.set({ latest: 120, median: 95, count: 7 });
    fixture.detectChanges();
    expect(tip().textContent).toContain('son 120 ms');
    expect(tip().textContent).toContain('ortanca 95 ms');
  });

  it('turns budgetThresholdCrossed into a toast', () => {
    const { fixture, root } = create();
    realtime.budget.next(crossed(80));
    realtime.budget.next(crossed(100));
    fixture.detectChanges();
    const text = root.querySelector('app-toast-host [role="status"]')!.textContent!;
    expect(text).toContain("Kira bütçesinin %80'ine ulaşıldı");
    expect(text).toContain('Kira bütçesi aşıldı');
  });
});
