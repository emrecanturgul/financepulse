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
      {
        path: 'doviz-pozisyonu',
        loadComponent: () => import('./features/fx-position/fx-position-page').then((m) => m.FxPositionPage),
      },
      {
        path: 'nakit-takvimi',
        loadComponent: () =>
          import('./features/cash-calendar/cash-calendar-page').then((m) => m.CashCalendarPage),
      },
      {
        path: 'butce',
        loadComponent: () => import('./features/budget/budget-page').then((m) => m.BudgetPage),
      },
      {
        path: 'karsi-taraflar',
        loadComponent: () =>
          import('./features/counterparties/counterparties-page').then((m) => m.CounterpartiesPage),
      },
      {
        path: 'faturalar',
        loadComponent: () =>
          import('./features/counterparties/invoices-page').then((m) => m.InvoicesPage),
      },
      placeholder('Senaryolar', 'senaryolar'),
      placeholder('Anomaliler', 'anomaliler'),
      placeholder('Sohbet', 'sohbet'),
      {
        path: 'islemler',
        loadComponent: () =>
          import('./features/transactions/transactions-page').then((m) => m.TransactionsPage),
      },
      {
        path: 'ayarlar',
        children: [
          placeholder('Ayarlar', ''),
          {
            path: 'kategoriler',
            loadComponent: () =>
              import('./features/settings/categories-page').then((m) => m.CategoriesPage),
          },
          {
            path: 'nakit',
            loadComponent: () =>
              import('./features/settings/cash-settings-page').then((m) => m.CashSettingsPage),
          },
          {
            path: 'sirket',
            loadComponent: () => import('./features/settings/company-page').then((m) => m.CompanyPage),
          },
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
