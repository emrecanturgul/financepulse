import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ROLE_LABELS } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly auth = inject(AuthService);
  protected readonly roleLabels = ROLE_LABELS;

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
