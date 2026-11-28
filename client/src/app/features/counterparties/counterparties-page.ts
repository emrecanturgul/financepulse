import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Counterparty, CounterpartiesApi, CounterpartyKind } from '../../core/api/counterparties-api.service';
import { applyProblemDetails, problemMessage } from '../../core/api/problem-details';
import { AuthService } from '../../core/auth/auth.service';
import { FieldError } from '../../shared/field-error/field-error';
import { taxNumber } from '../../shared/validators';
import { WidgetState } from '../../shared/widget-state';
import { KIND_LABELS, delayText, openCountText } from './counterparties.logic';

@Component({
  selector: 'app-counterparties-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, FieldError],
  templateUrl: './counterparties-page.html',
})
export class CounterpartiesPage implements OnInit {
  private readonly api = inject(CounterpartiesApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly kindLabels = KIND_LABELS;
  protected readonly delayText = delayText;
  protected readonly openCountText = openCountText;

  protected readonly kindFilter = signal<CounterpartyKind | ''>('');
  protected readonly items = signal<Counterparty[]>([]);
  protected readonly state = signal<WidgetState>('loading');

  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    kind: ['Customer' as CounterpartyKind, Validators.required],
    taxNumber: ['', taxNumber],
  });
  protected readonly showForm = signal(false);
  protected readonly busy = signal(false);
  protected readonly formMessage = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly deleteError = signal<string | null>(null);
  protected readonly confirmingId = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    const kind = this.kindFilter();
    this.api
      .list(kind || undefined)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          this.items.set(list);
          this.state.set(list.length === 0 ? 'empty' : 'ready');
        },
        error: () => this.state.set('error'),
      });
  }

  protected onKindFilter(event: Event): void {
    this.kindFilter.set((event.target as HTMLSelectElement).value as CounterpartyKind | '');
    this.notice.set(null);
    this.load();
  }

  protected openForm(): void {
    this.notice.set(null);
    this.showForm.set(true);
  }

  protected closeForm(): void {
    this.showForm.set(false);
    this.formMessage.set(null);
    this.form.reset({ name: '', kind: 'Customer', taxNumber: '' });
  }

  protected submit(): void {
    if (!this.auth.isManager()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.formMessage.set(null);
    const value = this.form.getRawValue();
    this.api
      .create({ name: value.name.trim(), kind: value.kind, taxNumber: value.taxNumber.trim() || null })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.closeForm();
          this.notice.set('Kayıt eklendi.');
          this.load();
        },
        error: (error: unknown) => {
          this.busy.set(false);
          // 409 (same name) arrives as a page-level Turkish message from the API.
          this.formMessage.set(applyProblemDetails(this.form, error));
        },
      });
  }

  protected askDelete(id: string): void {
    this.deleteError.set(null);
    this.notice.set(null);
    this.confirmingId.set(id);
  }

  protected cancelDelete(): void {
    this.confirmingId.set(null);
  }

  protected confirmDelete(item: Counterparty): void {
    this.deletingId.set(item.id);
    this.deleteError.set(null);
    this.api.delete(item.id).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.notice.set('Kayıt silindi.');
        this.load();
      },
      error: (error: unknown) => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.deleteError.set(problemMessage(error, 'Kayıt silinemedi.'));
      },
    });
  }
}
