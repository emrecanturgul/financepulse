import { delayText, invoiceStatus, openCountText, paidNote } from './counterparties.logic';

describe('counterparties logic', () => {
  describe('delayText', () => {
    it('says there are no payments yet when nothing was paid', () => {
      expect(delayText(null)).toBe('henüz ödeme yok');
    });

    it('says on time for zero or negative delay', () => {
      expect(delayText(0)).toBe('zamanında ödüyor');
      expect(delayText(-3.5)).toBe('zamanında ödüyor');
    });

    it('states the average delay with a Turkish decimal comma', () => {
      expect(delayText(12)).toBe('ortalama 12 gün gecikmeli ödüyor');
      expect(delayText(12.5)).toBe('ortalama 12,5 gün gecikmeli ödüyor');
    });

    it('uses the first person for suppliers, because we are the payer', () => {
      expect(delayText(4, 'Supplier')).toBe('ortalama 4 gün gecikmeli ödüyoruz');
      expect(delayText(0, 'Supplier')).toBe('zamanında ödüyoruz');
    });
  });

  it('derives the invoice status from paidDate and isOverdue', () => {
    expect(invoiceStatus({ paidDate: '2026-11-20', isOverdue: false })).toBe('paid');
    expect(invoiceStatus({ paidDate: null, isOverdue: true })).toBe('overdue');
    expect(invoiceStatus({ paidDate: null, isOverdue: false })).toBe('open');
  });

  it('describes how late a paid invoice was settled', () => {
    expect(paidNote(null)).toBe('');
    expect(paidNote(-2)).toBe('zamanında ödendi');
    expect(paidNote(0)).toBe('zamanında ödendi');
    expect(paidNote(7)).toBe('7 gün gecikmeli ödendi');
  });

  it('words the open invoice count', () => {
    expect(openCountText(0)).toBe('açık fatura yok');
    expect(openCountText(3)).toBe('3 açık fatura');
  });
});
