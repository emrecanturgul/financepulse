import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  EMPTY,
  Observable,
  catchError,
  finalize,
  firstValueFrom,
  map,
  of,
  shareReplay,
  switchMap,
  tap,
} from 'rxjs';
import { AuthResponse, CurrentUser, LoginRequest, RegisterRequest } from './auth.models';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  // Memory only: a page reload drops it and the HttpOnly refresh cookie restores the session.
  private readonly token = signal<string | null>(null);
  private readonly user = signal<CurrentUser | null>(null);

  readonly accessToken = this.token.asReadonly();
  readonly currentUser = this.user.asReadonly();
  readonly isAuthenticated = computed(() => this.user() !== null);
  readonly isManager = computed(() => this.user()?.role === 'Manager');

  private refreshInFlight: Observable<string> | null = null;

  login(request: LoginRequest): Observable<CurrentUser> {
    return this.http.post<AuthResponse>('/api/auth/login', request).pipe(
      tap((response) => this.token.set(response.accessToken)),
      switchMap(() => this.loadCurrentUser()),
    );
  }

  register(request: RegisterRequest): Observable<CurrentUser> {
    return this.http.post<AuthResponse>('/api/auth/register', request).pipe(
      tap((response) => this.token.set(response.accessToken)),
      switchMap(() => this.loadCurrentUser()),
    );
  }

  /** Called once at app start; never rejects, a failure just means "not signed in". */
  restoreSession(): Promise<void> {
    const restore$ = this.refresh().pipe(
      switchMap(() => this.loadCurrentUser()),
      map(() => undefined),
      catchError(() => {
        this.clearSession();
        return of(undefined);
      }),
    );
    return firstValueFrom(restore$, { defaultValue: undefined });
  }

  /** Single-flight: concurrent callers share one request, because the refresh token rotates on use. */
  refresh(): Observable<string> {
    if (!this.refreshInFlight) {
      this.refreshInFlight = this.http.post<AuthResponse>('/api/auth/refresh', null).pipe(
        tap((response) => this.token.set(response.accessToken)),
        map((response) => response.accessToken),
        finalize(() => (this.refreshInFlight = null)),
        shareReplay({ bufferSize: 1, refCount: false }),
      );
    }
    return this.refreshInFlight;
  }

  logout(): Observable<never> {
    return this.http.post<void>('/api/auth/logout', null).pipe(
      // Local sign-out must happen even if the network call fails.
      catchError(() => EMPTY),
      finalize(() => {
        this.clearSession();
        void this.router.navigate(['/giris']);
      }),
      switchMap(() => EMPTY),
    );
  }

  clearSession(): void {
    this.token.set(null);
    this.user.set(null);
  }

  private loadCurrentUser(): Observable<CurrentUser> {
    return this.http.get<CurrentUser>('/api/auth/me').pipe(tap((user) => this.user.set(user)));
  }
}
