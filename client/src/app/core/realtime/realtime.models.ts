import { ExchangeRate } from '../api/rates-api.service';

/** Every server message carries the moment the server handed it to SignalR (ISO 8601 UTC). */
export interface RatesUpdatedMessage {
  publishedAt: string;
  rates: ExchangeRate[];
}

export interface BudgetThresholdCrossedMessage {
  publishedAt: string;
  budgetId: string;
  categoryId: string;
  categoryName: string;
  /** YYYY-MM */
  month: string;
  threshold: 80 | 100;
  budget: number;
  spent: number;
  /** spent / budget as a ratio (1 = 100%). */
  usage: number;
}

export type ConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

export const CONNECTION_TEXT: Record<ConnectionState, { icon: string; label: string }> = {
  connected: { icon: '●', label: 'Bağlı' },
  connecting: { icon: '◌', label: 'Bağlanıyor…' },
  reconnecting: { icon: '↻', label: 'Yeniden bağlanıyor…' },
  disconnected: { icon: '✕', label: 'Bağlantı yok' },
};

export function thresholdToastText(message: BudgetThresholdCrossedMessage): string {
  return message.threshold >= 100
    ? `${message.categoryName} bütçesi aşıldı`
    : `${message.categoryName} bütçesinin %${message.threshold}'ine ulaşıldı`;
}
