import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { Counterparty, CounterpartiesApi } from '../../core/api/counterparties-api.service';
import { Invoice, InvoicePage, InvoiceStatus, InvoicesApi } from '../../core/api/invoices-api.service';
import { problemMessage } from '../../core/api/problem-details';
import { toIsoDate } from '../../core/api/rates-api.service';
import { AuthService } from '../../core/auth/auth.service';
import { FieldError } from '../../shared/field-error/field-error';
import { notFutureDate } from '../../shared/validators';
import { WidgetState } from '../../shared/widget-state';
import { formatCount, formatMoney, formatShortDate, totalPages } from '../transactions/transactions.logic';
import { INVOICE_PAGE_SIZE, KIND_LABELS, STATUS_LABELS, invoiceStatus, paidNote } from './counterparties.logic';
import { InvoiceForm } from './invoice-form';

@Component({
  selector: 'app-invoices-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, FieldError, InvoiceForm],
  templateUrl: './invoices-page.html',
})
export class InvoicesPage implements OnInit {
  private readonly api = inject(InvoicesApi);
  private readonly counterpartiesApi = inject(CounterpartiesApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly kindLabels = KIND_LABELS;
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly invoiceStatus = invoiceStatus;
  protected readonly paidNote = paidNote;
  protected readonly formatMoney = formatMoney;
  protected readonly formatShortDate = formatShortDate;
  protected readonly formatCount = formatCount;

  protected readonly statusFilter = signal<InvoiceStatus | ''>('');
  protected readonly counterpartyFilter = signal('');
  protected readonly page = signal(1);
  protected readonly result = signal<InvoicePage | null>(null);
  protected readonly state = signal<WidgetState>('loading');
  protected readonly pages = computed(() => totalPages(this.result()?.totalCount ?? 0, INVOICE_PAGE_SIZE));
  protected readonly counterparties = signal<Counterparty[]>([]);
  protected readonly counterpartiesLoaded = signal(false);

  protected readonly showForm = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly confirmingId = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);

  protected readonly payingId = signal<string | null>(null);
  protected readonly payBusy = signal(false);
  protected payingIssueDate = '';
  protected readonly today = toIsoDate(new Date());
  protected readonly payDate = new FormControl('', {
    nonNullable: true,
    validators: [
      Validators.required,
      notFutureDate(),
      (control) => (control.value && this.payingIssueDate && control.value < this.payingIssueDate ? { paidBeforeIssue: true } : null),
    ],
  });

  ngOnInit(): void {
    this.counterpartiesApi
      .list()
      .pipe(
        catchError(() => of<Counterparty[]>([])),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((list) => {
        this.counterparties.set(list);
        this.counterpartiesLoaded.set(true);
      });
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    this.api
      .list({
        counterpartyId: this.counterpartyFilter() || undefined,
        status: this.statusFilter() || undefined,
        page: this.page(),
        pageSize: INVOICE_PAGE_SIZE,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          if (result.items.length === 0 && result.totalCount > 0 && this.page() > 1) {
            // Stale page number after deletes: step back to the last existing page.
            this.page.set(totalPages(result.totalCount, INVOICE_PAGE_SIZE));
            this.load();
            return;
          }
          this.result.set(result);
          this.state.set(result.items.length === 0 ? 'empty' : 'ready');
        },
        error: () => this.state.set('error'),
      });
  }

  protected onStatusFilter(event: Event): void {
    this.statusFilter.set((event.target as HTMLSelectElement).value as InvoiceStatus | '');
    this.refilter();
  }

  protected onCounterpartyFilter(event: Event): void {
    this.counterpartyFilter.set((event.target as HTMLSelectElement).value);
    this.refilter();
  }

  private refilter(): void {
    this.page.set(1);
    this.notice.set(null);
    this.load();
  }

  protected goToPage(page: number): void {
    this.page.set(Math.min(Math.max(1, page), this.pages()));
    this.load();
  }

  protected openForm(): void {
    this.notice.set(null);
    this.showForm.set(true);
  }

  protected onCreated(): void {
    this.showForm.set(false);
    this.notice.set('Fatura eklendi.');
    this.load();
  }

  // ---- mark as paid ----

  protected askPay(invoice: Invoice): void {
    this.cancelDelete();
    this.actionError.set(null);
    this.notice.set(null);
    this.payingIssueDate = invoice.issueDate;
    this.payDate.reset(this.today);
    this.payingId.set(invoice.id);
  }

  protected cancelPay(): void {
    this.payingId.set(null);
  }

  protected confirmPay(invoice: Invoice): void {
    if (this.payDate.invalid) {
      this.payDate.markAsTouched();
      return;
    }
    this.payBusy.set(true);
    this.api.pay(invoice.id, this.payDate.value).subscribe({
      next: () => {
        this.payBusy.set(false);
        this.payingId.set(null);
        this.notice.set('Fatura ödendi olarak işaretlendi.');
        this.load();
      },
      error: (error: unknown) => {
        this.payBusy.set(false);
        this.payingId.set(null);
        this.actionError.set(problemMessage(error, 'Fatura güncellenemedi.'));
        // 409 means someone else already marked it paid; show the fresh state.
        this.load();
      },
    });
  }

  // ---- delete ----

  protected askDelete(id: string): void {
    this.payingId.set(null);
    this.actionError.set(null);
    this.notice.set(null);
    this.confirmingId.set(id);
  }

  protected cancelDelete(): void {
    this.confirmingId.set(null);
  }

  protected confirmDelete(invoice: Invoice): void {
    this.deletingId.set(invoice.id);
    this.actionError.set(null);
    this.api.delete(invoice.id).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.notice.set('Fatura silindi.');
        this.load();
      },
      error: (error: unknown) => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.actionError.set(problemMessage(error, 'Fatura silinemedi.'));
      },
    });
  }
}
