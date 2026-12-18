import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ROLE_LABELS } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';
import { thresholdToastText } from '../../core/realtime/realtime.models';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { ToastHost } from '../../shared/toast/toast-host';
import { ToastService } from '../../shared/toast/toast.service';
import { ConnectionBadge } from './connection-badge';

@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ConnectionBadge, ToastHost],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly auth = inject(AuthService);
  protected readonly roleLabels = ROLE_LABELS;

  constructor() {
    // Alerts show on every screen, so the shell owns the subscription, not the budget page.
    const toasts = inject(ToastService);
    inject(RealtimeService)
      .budgetThresholdCrossed$.pipe(takeUntilDestroyed())
      .subscribe((message) => toasts.show(thresholdToastText(message)));
  }

  protected readonly menu = [
    { label: 'Özet', path: '/ozet' },
    { label: 'Kurlar', path: '/kurlar' },
    { label: 'Döviz Pozisyonu', path: '/doviz-pozisyonu' },
    { label: 'Nakit Takvimi', path: '/nakit-takvimi' },
    { label: 'Bütçe', path: '/butce' },
    { label: 'Müşteri ve Tedarikçi', path: '/karsi-taraflar' },
    { label: 'Faturalar', path: '/faturalar' },
    { label: 'Senaryolar', path: '/senaryolar' },
    { label: 'Anomaliler', path: '/anomaliler' },
    { label: 'Sohbet', path: '/sohbet' },
    { label: 'İşlemler', path: '/islemler' },
  ];

  protected logout(): void {
    this.auth.logout().subscribe();
  }
}
