import { CounterpartyKind } from '../../core/api/counterparties-api.service';
import { Invoice, InvoiceStatus } from '../../core/api/invoices-api.service';

export const KIND_LABELS: Record<CounterpartyKind, string> = {
  Customer: 'Müşteri',
  Supplier: 'Tedarikçi',
};

export const STATUS_LABELS: Record<InvoiceStatus, string> = {
  open: 'Açık',
  paid: 'Ödendi',
  overdue: 'Gecikmiş',
};

const daysFormat = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 1 });

/** Plain-language payment behaviour; positive average delay means late, zero or less means on time. */
export function delayText(averageDelayDays: number | null, kind: CounterpartyKind = 'Customer'): string {
  if (averageDelayDays === null) return 'henüz ödeme yok';
  const verb = kind === 'Customer' ? 'ödüyor' : 'ödüyoruz';
  if (averageDelayDays <= 0) return `zamanında ${verb}`;
  return `ortalama ${daysFormat.format(averageDelayDays)} gün gecikmeli ${verb}`;
}

/** An unpaid invoice is "overdue" only when the server says so; the client never compares dates itself. */
export function invoiceStatus(invoice: Pick<Invoice, 'paidDate' | 'isOverdue'>): InvoiceStatus {
  if (invoice.paidDate) return 'paid';
  return invoice.isOverdue ? 'overdue' : 'open';
}

/** Short note under a paid invoice: how late (or early) it was settled. */
export function paidNote(delayDays: number | null): string {
  if (delayDays === null) return '';
  if (delayDays <= 0) return 'zamanında ödendi';
  return `${daysFormat.format(delayDays)} gün gecikmeli ödendi`;
}

export function openCountText(count: number): string {
  return count === 0 ? 'açık fatura yok' : `${count} açık fatura`;
}

export const INVOICE_PAGE_SIZE = 25;
