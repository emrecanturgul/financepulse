import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FxPosition, FxPositionsApi, FxSummary } from '../../core/api/fx-positions-api.service';
import { problemMessage } from '../../core/api/problem-details';
import { toIsoDate } from '../../core/api/rates-api.service';
import { AuthService } from '../../core/auth/auth.service';
import { formatRate } from '../rates/rates.logic';
import { dueText, formatTry } from '../summary/summary.logic';
import { formatMoney, formatShortDate } from '../transactions/transactions.logic';
import { FxPositionForm } from './fx-position-form';
import { KIND_LABELS, formatSigned, tryValueText } from './fx-position.logic';

type Load<T> = { status: 'loading' } | { status: 'error' } | { status: 'ready'; data: T };

@Component({
  selector: 'app-fx-position-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FxPositionForm],
  templateUrl: './fx-position-page.html',
  styleUrl: './fx-position-page.scss',
})
export class FxPositionPage implements OnInit {
  private readonly api = inject(FxPositionsApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly kindLabels = KIND_LABELS;
  protected readonly formatMoney = formatMoney;
  protected readonly formatSigned = formatSigned;
  protected readonly formatShortDate = formatShortDate;
  protected readonly formatRate = formatRate;
  protected readonly formatTry = formatTry;
  protected readonly tryValueText = tryValueText;

  protected readonly summary = signal<Load<FxSummary>>({ status: 'loading' });
  protected readonly positions = signal<Load<FxPosition[]>>({ status: 'loading' });

  protected readonly showForm = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly confirmingId = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly deleteError = signal<string | null>(null);

  ngOnInit(): void {
    this.loadSummary();
    this.loadPositions();
  }

  protected loadSummary(): void {
    this.summary.set({ status: 'loading' });
    this.api
      .summary()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (data) => this.summary.set({ status: 'ready', data }),
        error: () => this.summary.set({ status: 'error' }),
      });
  }

  protected loadPositions(): void {
    this.positions.set({ status: 'loading' });
    this.api
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (data) => this.positions.set({ status: 'ready', data }),
        error: () => this.positions.set({ status: 'error' }),
      });
  }

  /** Evaluated per render so "x gün kaldı" follows the clock, not the page load. */
  protected due(position: FxPosition) {
    return dueText(position.dueDate, toIsoDate(new Date()));
  }

  protected openForm(): void {
    this.notice.set(null);
    this.showForm.set(true);
  }

  protected onCreated(): void {
    this.showForm.set(false);
    this.notice.set('Döviz kaydı eklendi.');
    this.loadSummary();
    this.loadPositions();
  }

  protected askDelete(id: string): void {
    this.deleteError.set(null);
    this.notice.set(null);
    this.confirmingId.set(id);
  }

  protected cancelDelete(): void {
    this.confirmingId.set(null);
  }

  protected confirmDelete(position: FxPosition): void {
    this.deletingId.set(position.id);
    this.deleteError.set(null);
    this.api.delete(position.id).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.notice.set('Döviz kaydı silindi.');
        this.loadSummary();
        this.loadPositions();
      },
      error: (error: unknown) => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.deleteError.set(problemMessage(error, 'Kayıt silinemedi.'));
      },
    });
  }
}
