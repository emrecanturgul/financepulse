import { Routes } from '@angular/router';
import { authGuard, managerGuard } from './core/auth/auth.guards';

const placeholder = (title: string, path: string) => ({
  path,
  data: { title },
  loadComponent: () => import('./shared/placeholder/placeholder-page').then((m) => m.PlaceholderPage),
});

export const routes: Routes = [
  {
    path: 'giris',
    loadComponent: () => import('./features/auth/login/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'kayit',
    loadComponent: () => import('./features/auth/register/register-page').then((m) => m.RegisterPage),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./features/layout/shell').then((m) => m.Shell),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'ozet' },
      {
        path: 'ozet',
        loadComponent: () => import('./features/summary/summary-page').then((m) => m.SummaryPage),
      },
      {
        path: 'kurlar',
        loadComponent: () => import('./features/rates/rates-page').then((m) => m.RatesPage),
      },
      placeholder('Döviz Pozisyonu', 'doviz-pozisyonu'),
      placeholder('Nakit Takvimi', 'nakit-takvimi'),
      placeholder('Bütçe', 'butce'),
      placeholder('Senaryolar', 'senaryolar'),
      placeholder('Anomaliler', 'anomaliler'),
      placeholder('Sohbet', 'sohbet'),
      placeholder('İşlemler', 'islemler'),
      {
        path: 'ayarlar',
        children: [
          placeholder('Ayarlar', ''),
          {
            path: 'kullanicilar',
            canActivate: [managerGuard],
            loadComponent: () =>
              import('./features/settings/users-page').then((m) => m.UsersPage),
          },
        ],
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
