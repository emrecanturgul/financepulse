import { KIND_LABELS, formatSigned, tryValueText } from './fx-position.logic';

const flat = (text: string) => text.replace(/\s/g, ' ');

describe('fx position logic', () => {
  it('names kinds in plain Turkish', () => {
    expect(KIND_LABELS).toEqual({ Liability: 'Borç', Asset: 'Alacak' });
  });

  it('signs the net amount explicitly', () => {
    expect(flat(formatSigned(-200000, 'USD'))).toContain('−');
    expect(flat(formatSigned(-200000, 'USD'))).toContain('200.000');
    expect(formatSigned(50, 'EUR')).toContain('+');
    expect(formatSigned(0, 'EUR')).not.toMatch(/[+−]/);
  });

  it('shows Kur yok for a null valuation', () => {
    expect(tryValueText(null)).toBe('Kur yok');
    expect(flat(tryValueText(1234.5))).toContain('1.234,50');
  });
});
