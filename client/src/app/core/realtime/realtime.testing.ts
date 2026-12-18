import { vi } from 'vitest';
import { Injectable, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { RealtimeHub } from './hub-factory';
import { LatencyStats } from './realtime.logic';
import { BudgetThresholdCrossedMessage, ConnectionState, RatesUpdatedMessage } from './realtime.models';

/** Scriptable stand-in for a SignalR connection: no socket, the test decides what happens and when. */
export class FakeHub implements RealtimeHub {
  startCalls = 0;
  /** How many upcoming start() calls reject. */
  failStarts = 0;
  readonly stop = vi.fn(() => Promise.resolve());
  private readonly handlers = new Map<string, (...args: unknown[]) => void>();
  private reconnecting: (error?: Error) => void = () => undefined;
  private reconnected: (id?: string) => void = () => undefined;
  private closed: (error?: Error) => void = () => undefined;

  start(): Promise<void> {
    this.startCalls++;
    if (this.failStarts > 0) {
      this.failStarts--;
      return Promise.reject(new Error('start failed'));
    }
    return Promise.resolve();
  }

  on(method: string, handler: (...args: unknown[]) => void): void {
    this.handlers.set(method, handler);
  }
  onreconnecting(callback: (error?: Error) => void): void {
    this.reconnecting = callback;
  }
  onreconnected(callback: (id?: string) => void): void {
    this.reconnected = callback;
  }
  onclose(callback: (error?: Error) => void): void {
    this.closed = callback;
  }

  receive(method: string, payload: unknown): void {
    this.handlers.get(method)?.(payload);
  }
  dropToReconnecting(): void {
    this.reconnecting(new Error('lost'));
  }
  recover(): void {
    this.reconnected('id-2');
  }
  closeFromServer(): void {
    this.closed(new Error('closed'));
  }
}

/** Replaces RealtimeService in screen tests; the test pushes messages through the subjects. */
@Injectable()
export class FakeRealtime {
  readonly state = signal<ConnectionState>('connected');
  readonly latency = signal<LatencyStats | null>(null);
  readonly rates = new Subject<RatesUpdatedMessage>();
  readonly budget = new Subject<BudgetThresholdCrossedMessage>();
  readonly reconnect = new Subject<void>();
  readonly ratesUpdated$ = this.rates.asObservable();
  readonly budgetThresholdCrossed$ = this.budget.asObservable();
  readonly reconnected$ = this.reconnect.asObservable();
}
