import { Injectable, signal } from '@angular/core';

export interface Toast {
  id: number;
  message: string;
}

export const TOAST_DURATION_MS = 8000;

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly list = signal<Toast[]>([]);
  private readonly timers = new Map<number, ReturnType<typeof setTimeout>>();
  private nextId = 1;

  readonly toasts = this.list.asReadonly();

  show(message: string, durationMs = TOAST_DURATION_MS): number {
    const id = this.nextId++;
    this.list.update((current) => [...current, { id, message }]);
    this.timers.set(
      id,
      setTimeout(() => this.dismiss(id), durationMs),
    );
    return id;
  }

  dismiss(id: number): void {
    const timer = this.timers.get(id);
    if (timer) clearTimeout(timer);
    this.timers.delete(id);
    this.list.update((current) => current.filter((toast) => toast.id !== id));
  }
}
