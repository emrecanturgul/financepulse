import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { RateCards } from '../rates/rate-cards';

@Component({
  selector: 'app-summary-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RateCards, RouterLink],
  template: `
    <h1>Özet</h1>
    <app-rate-cards [compact]="true" />
    <p><a routerLink="/kurlar">Kur geçmişini gör</a></p>
  `,
})
export class SummaryPage {}
