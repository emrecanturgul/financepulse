import {
  HttpErrorResponse,
  HttpHandlerFn,
  HttpInterceptorFn,
  HttpRequest,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

// These work without an access token (the cookie or the body is the credential).
const ANONYMOUS_AUTH_PATHS = [
  '/api/auth/login',
  '/api/auth/register',
  '/api/auth/refresh',
  '/api/auth/logout',
];

function needsBearer(url: string): boolean {
  if (!url.startsWith('/api/')) return false;
  const path = url.split('?')[0];
  return !ANONYMOUS_AUTH_PATHS.includes(path);
}

function withToken(request: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
}

export const authInterceptor: HttpInterceptorFn = (request, next: HttpHandlerFn) => {
  if (!needsBearer(request.url)) return next(request);

  const auth = inject(AuthService);
  const router = inject(Router);

  return next(withToken(request, auth.accessToken())).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }
      return auth.refresh().pipe(
        // Only a failed refresh ends the session; a failed retry is the caller's problem.
        catchError((refreshError: unknown) => {
          auth.clearSession();
          void router.navigate(['/giris']);
          return throwError(() => refreshError);
        }),
        switchMap((token) => next(withToken(request, token))),
      );
    }),
  );
};
