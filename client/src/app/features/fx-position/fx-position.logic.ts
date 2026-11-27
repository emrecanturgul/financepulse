import { FxPositionKind } from '../../core/api/fx-positions-api.service';
import { FxCurrency } from '../../core/api/rates-api.service';
import { formatMoney } from '../transactions/transactions.logic';

export const FX_CURRENCIES: FxCurrency[] = ['USD', 'EUR'];

/** Plain words for a manager: a liability is a debt, an asset is a receivable. */
export const KIND_LABELS: Record<FxPositionKind, string> = { Liability: 'Borç', Asset: 'Alacak' };

/** Net amount of one currency with an explicit sign, so "−200.000 $" cannot be misread. */
export function formatSigned(value: number, currency: string): string {
  const text = formatMoney(Math.abs(value), currency);
  return value < 0 ? `−${text}` : value > 0 ? `+${text}` : text;
}

/** Null valuation (no rate for the currency yet) shows as "Kur yok". */
export function tryValueText(value: number | null): string {
  return value === null ? 'Kur yok' : formatMoney(value, 'TRY');
}
