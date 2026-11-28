import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { HUB_FACTORY, HubOptions } from './hub-factory';
import { RealtimeService } from './realtime.service';
import { FakeHub } from './realtime.testing';

const jwt = (expSeconds: number) => `h.${btoa(JSON.stringify({ exp: expSeconds }))}.s`;
const inMinutes = (m: number) => Math.floor(Date.now() / 1000) + m * 60;

describe('RealtimeService', () => {
  let hubs: FakeHub[];
  let options: HubOptions[];
  // start() is called synchronously on login, so failures must be queued before it.
  let failStartsOfNextHub = 0;
  let isAuthenticated: ReturnType<typeof signal<boolean>>;
  let accessToken: ReturnType<typeof signal<string | null>>;
  const auth = { refresh: vi.fn(), clearSession: vi.fn() };
  let service: RealtimeService;

  const tick = () => TestBed.tick();
  const login = () => {
    isAuthenticated.set(true);
    tick();
  };
  const logout = () => {
    isAuthenticated.set(false);
    tick();
  };

  beforeEach(() => {
    vi.useFakeTimers();
    hubs = [];
    options = [];
    failStartsOfNextHub = 0;
    isAuthenticated = signal(false);
    accessToken = signal<string | null>(jwt(inMinutes(10)));
    auth.refresh.mockReset().mockReturnValue(of('fresh-token'));
    auth.clearSession.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isAuthenticated, accessToken, ...auth } },
        {
          provide: HUB_FACTORY,
          useValue: (o: HubOptions) => {
            options.push(o);
            const hub = new FakeHub();
            hub.failStarts = failStartsOfNextHub;
            failStartsOfNextHub = 0;
            hubs.push(hub);
            return hub;
          },
        },
      ],
    });
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    service = TestBed.inject(RealtimeService);
  });

  afterEach(() => vi.useRealTimers());

  describe('lifecycle', () => {
    it('stays idle while signed out', () => {
      tick();
      expect(hubs).toHaveLength(0);
      expect(service.state()).toBe('disconnected');
    });

    it('connects on login and reports connected once start resolves', async () => {
      login();
      expect(hubs).toHaveLength(1);
      expect(options[0].url).toBe('/hubs/finance');
      expect(service.state()).toBe('connecting');
      await vi.advanceTimersByTimeAsync(0);
      expect(service.state()).toBe('connected');
    });

    it('stops the hub and clears state on logout', async () => {
      login();
      await vi.advanceTimersByTimeAsync(0);
      hubs[0].receive('ratesUpdated', { publishedAt: new Date().toISOString(), rates: [] });
      expect(service.latency()).not.toBeNull();

      logout();
      expect(hubs[0].stop).toHaveBeenCalledOnce();
      expect(service.state()).toBe('disconnected');
      expect(service.latency()).toBeNull();
    });

    it('opens a new connection when the user signs in again', async () => {
      login();
      logout();
      login();
      expect(hubs).toHaveLength(2);
      await vi.advanceTimersByTimeAsync(0);
      expect(service.state()).toBe('connected');
    });

    it('ignores messages from a connection that was already replaced', async () => {
      const seen: unknown[] = [];
      service.ratesUpdated$.subscribe((m) => seen.push(m));
      login();
      logout();
      hubs[0].receive('ratesUpdated', { publishedAt: new Date().toISOString(), rates: [] });
      expect(seen).toHaveLength(0);
    });
  });

  describe('accessTokenFactory', () => {
    it('hands out the current token while it is still valid', async () => {
      login();
      await expect(options[0].accessTokenFactory()).resolves.toBe(accessToken());
      expect(auth.refresh).not.toHaveBeenCalled();
    });

    it('refreshes through the auth service when the token is about to expire', async () => {
      accessToken.set(jwt(inMinutes(0.2)));
      login();
      await expect(options[0].accessTokenFactory()).resolves.toBe('fresh-token');
      expect(auth.refresh).toHaveBeenCalledOnce();
    });

    it('refreshes when there is no token at all', async () => {
      accessToken.set(null);
      login();
      await expect(options[0].accessTokenFactory()).resolves.toBe('fresh-token');
    });

    it('ends the session like the interceptor when the refresh is rejected with 401', async () => {
      accessToken.set(null);
      auth.refresh.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 401 })));
      login();
      await expect(options[0].accessTokenFactory()).rejects.toBeInstanceOf(HttpErrorResponse);
      expect(auth.clearSession).toHaveBeenCalledOnce();
      expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/giris']);
    });

    it('keeps the session when the refresh only failed on the network', async () => {
      accessToken.set(null);
      auth.refresh.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      login();
      await expect(options[0].accessTokenFactory()).rejects.toBeInstanceOf(HttpErrorResponse);
      expect(auth.clearSession).not.toHaveBeenCalled();
    });
  });

  describe('retry policy', () => {
    it('gives the hub a policy that never stops: 0, 2, 5, 10, 30, 30 seconds', () => {
      login();
      const delays = [0, 1, 2, 3, 4, 5, 50].map((n) => options[0].retryDelayMs(n));
      expect(delays).toEqual([0, 2000, 5000, 10000, 30000, 30000, 30000]);
    });

    it('retries a failing first connect on the same schedule and then announces a reconnect', async () => {
      const reconnected = vi.fn();
      service.reconnected$.subscribe(reconnected);
      failStartsOfNextHub = 3;
      login();

      expect(hubs[0].startCalls).toBe(1); // attempt 1 starts right at login and fails; the next wait is 0 ms
      await vi.advanceTimersByTimeAsync(0);
      expect(hubs[0].startCalls).toBe(2); // attempt 2 fails; the next wait is 2 s
      expect(service.state()).toBe('reconnecting');
      await vi.advanceTimersByTimeAsync(1999);
      expect(hubs[0].startCalls).toBe(2);
      await vi.advanceTimersByTimeAsync(1); // attempt 3 fails; the next wait is 5 s
      expect(hubs[0].startCalls).toBe(3);
      await vi.advanceTimersByTimeAsync(5000); // attempt 4 succeeds
      expect(hubs[0].startCalls).toBe(4);
      expect(service.state()).toBe('connected');
      expect(reconnected).toHaveBeenCalledOnce();
    });

    it('does not announce a reconnect when the very first connect works', async () => {
      const reconnected = vi.fn();
      service.reconnected$.subscribe(reconnected);
      login();
      await vi.advanceTimersByTimeAsync(0);
      expect(reconnected).not.toHaveBeenCalled();
    });

    it('stops retrying after logout', async () => {
      failStartsOfNextHub = 100;
      login();
      await vi.advanceTimersByTimeAsync(0);
      expect(hubs[0].startCalls).toBe(2);
      logout();
      await vi.advanceTimersByTimeAsync(120_000);
      expect(hubs[0].startCalls).toBe(2);
      expect(service.state()).toBe('disconnected');
    });
  });

  describe('state transitions', () => {
    beforeEach(async () => {
      login();
      await vi.advanceTimersByTimeAsync(0);
    });

    it('follows reconnecting and reconnected, and emits the reconnect event once', () => {
      const reconnected = vi.fn();
      service.reconnected$.subscribe(reconnected);

      hubs[0].dropToReconnecting();
      expect(service.state()).toBe('reconnecting');
      hubs[0].recover();
      expect(service.state()).toBe('connected');
      expect(reconnected).toHaveBeenCalledOnce();
    });

    it('starts over when the server closes the connection', async () => {
      const reconnected = vi.fn();
      service.reconnected$.subscribe(reconnected);

      hubs[0].closeFromServer();
      expect(service.state()).toBe('reconnecting');
      await vi.advanceTimersByTimeAsync(0);
      expect(hubs[0].startCalls).toBe(2);
      expect(service.state()).toBe('connected');
      expect(reconnected).toHaveBeenCalledOnce();
    });
  });

  describe('messages', () => {
    beforeEach(async () => {
      login();
      await vi.advanceTimersByTimeAsync(0);
    });

    it('dispatches ratesUpdated and budgetThresholdCrossed to their own streams', () => {
      const rates = vi.fn();
      const budgets = vi.fn();
      service.ratesUpdated$.subscribe(rates);
      service.budgetThresholdCrossed$.subscribe(budgets);
      const ratesMessage = { publishedAt: new Date().toISOString(), rates: [] };
      const budgetMessage = { publishedAt: new Date().toISOString(), month: '2026-11', threshold: 80 };

      hubs[0].receive('ratesUpdated', ratesMessage);
      expect(rates).toHaveBeenCalledWith(ratesMessage);
      expect(budgets).not.toHaveBeenCalled();

      hubs[0].receive('budgetThresholdCrossed', budgetMessage);
      expect(budgets).toHaveBeenCalledWith(budgetMessage);
      expect(rates).toHaveBeenCalledOnce();
    });

    it('measures latency from publishedAt and keeps latest and median of the last 20', () => {
      vi.setSystemTime(new Date('2026-11-28T10:00:10.000Z'));
      const send = (ms: number) =>
        hubs[0].receive('ratesUpdated', { publishedAt: new Date(Date.now() - ms).toISOString(), rates: [] });

      send(100);
      send(300);
      send(200);
      expect(service.latency()).toEqual({ latest: 200, median: 200, count: 3 });

      for (let i = 0; i < 20; i++) send(50);
      expect(service.latency()).toEqual({ latest: 50, median: 50, count: 20 });
    });

    it('still delivers a message whose stamp is missing, without a latency sample', () => {
      const rates = vi.fn();
      service.ratesUpdated$.subscribe(rates);
      hubs[0].receive('ratesUpdated', { rates: [] });
      expect(rates).toHaveBeenCalledOnce();
      expect(service.latency()).toBeNull();
    });
  });
});
