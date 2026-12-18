import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, Subject, firstValueFrom } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { HUB_FACTORY, RealtimeHub } from './hub-factory';
import { latencyFrom, latencyStats, pushLatency, retryDelayMs, tokenExpiresWithin } from './realtime.logic';
import { BudgetThresholdCrossedMessage, ConnectionState, RatesUpdatedMessage } from './realtime.models';

export const HUB_URL = '/hubs/finance';
// Refresh a little early so the token cannot expire between the check and the server's validation.
const TOKEN_SKEW_MS = 30_000;

@Injectable({ providedIn: 'root' })
export class RealtimeService {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly createHub = inject(HUB_FACTORY);

  private readonly stateSignal = signal<ConnectionState>('disconnected');
  private readonly samples = signal<number[]>([]);
  private readonly ratesSubject = new Subject<RatesUpdatedMessage>();
  private readonly budgetSubject = new Subject<BudgetThresholdCrossedMessage>();
  private readonly reconnectedSubject = new Subject<void>();

  readonly state = this.stateSignal.asReadonly();
  readonly latency = computed(() => latencyStats(this.samples()));
  readonly ratesUpdated$: Observable<RatesUpdatedMessage> = this.ratesSubject.asObservable();
  readonly budgetThresholdCrossed$: Observable<BudgetThresholdCrossedMessage> = this.budgetSubject.asObservable();
  /** Fires when a connection came back (or was first established after trouble); messages sent meanwhile are lost, so refetch. */
  readonly reconnected$: Observable<void> = this.reconnectedSubject.asObservable();

  // Bumped on every connect/disconnect so late results of an older session are ignored.
  private generation = 0;
  private hub: RealtimeHub | null = null;
  private retryTimer: ReturnType<typeof setTimeout> | null = null;
  private wakeRetry: (() => void) | null = null;

  constructor() {
    effect(() => {
      const signedIn = this.auth.isAuthenticated();
      untracked(() => (signedIn ? this.connect() : this.disconnect()));
    });
  }

  /** Always resolves to a token the server will accept, reusing the auth service's single-flight refresh. */
  async accessToken(): Promise<string> {
    const current = this.auth.accessToken();
    if (current && !tokenExpiresWithin(current, TOKEN_SKEW_MS, Date.now())) return current;
    try {
      return await firstValueFrom(this.auth.refresh());
    } catch (error) {
      // Same outcome as the HTTP interceptor: a rejected refresh means the session is over.
      if (error instanceof HttpErrorResponse && error.status === 401) {
        this.auth.clearSession();
        void this.router.navigate(['/giris']);
      }
      throw error;
    }
  }

  private connect(): void {
    this.disconnect();
    const generation = ++this.generation;
    const hub = this.createHub({
      url: HUB_URL,
      accessTokenFactory: () => this.accessToken(),
      retryDelayMs,
    });
    this.hub = hub;

    hub.on('ratesUpdated', (message: RatesUpdatedMessage) => {
      if (generation !== this.generation) return;
      this.recordLatency(message);
      this.ratesSubject.next(message);
    });
    hub.on('budgetThresholdCrossed', (message: BudgetThresholdCrossedMessage) => {
      if (generation !== this.generation) return;
      this.recordLatency(message);
      this.budgetSubject.next(message);
    });
    hub.onreconnecting(() => this.setState(generation, 'reconnecting'));
    hub.onreconnected(() => {
      if (generation !== this.generation) return;
      this.stateSignal.set('connected');
      this.reconnectedSubject.next();
    });
    // Automatic reconnect never gives up, so a close while signed in means the server dropped us or refused a token.
    hub.onclose(() => {
      if (generation !== this.generation) return;
      this.stateSignal.set('reconnecting');
      void this.startLoop(hub, generation, true);
    });

    this.stateSignal.set('connecting');
    void this.startLoop(hub, generation, false);
  }

  /** start() only retries by itself after a first success, so the initial connect needs its own loop. */
  private async startLoop(hub: RealtimeHub, generation: number, hadTrouble: boolean): Promise<void> {
    let attempt = 0;
    while (generation === this.generation) {
      try {
        await hub.start();
      } catch {
        if (generation !== this.generation) return;
        this.stateSignal.set('reconnecting');
        hadTrouble = true;
        await this.sleep(retryDelayMs(attempt++));
        continue;
      }
      if (generation !== this.generation) return;
      this.stateSignal.set('connected');
      if (hadTrouble) this.reconnectedSubject.next();
      return;
    }
  }

  private disconnect(): void {
    this.generation++;
    this.wakeRetry?.();
    const hub = this.hub;
    this.hub = null;
    this.samples.set([]);
    this.stateSignal.set('disconnected');
    // A failing stop on an already dead socket is not worth surfacing.
    hub?.stop().catch(() => undefined);
  }

  private setState(generation: number, state: ConnectionState): void {
    if (generation === this.generation) this.stateSignal.set(state);
  }

  private sleep(ms: number): Promise<void> {
    return new Promise((resolve) => {
      this.wakeRetry = () => {
        if (this.retryTimer) clearTimeout(this.retryTimer);
        this.retryTimer = null;
        this.wakeRetry = null;
        resolve();
      };
      this.retryTimer = setTimeout(() => this.wakeRetry?.(), ms);
    });
  }

  private recordLatency(message: { publishedAt?: unknown } | null): void {
    const ms = latencyFrom(message?.publishedAt, Date.now());
    if (ms === null) return;
    this.samples.update((current) => pushLatency(current, ms));
    console.debug(`[realtime] latency ${ms} ms`);
  }
}
