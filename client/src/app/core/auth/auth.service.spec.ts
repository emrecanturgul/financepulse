import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AuthService } from './auth.service';
import { CurrentUser } from './auth.models';

const manager: CurrentUser = {
  id: '1',
  email: 'a@finpulse.local',
  fullName: 'Ada Yönetici',
  role: 'Manager',
  companyId: 'c1',
  companyName: 'Test Ltd.',
};

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('login keeps the token in memory and loads the current user', () => {
    auth.login({ email: 'a@finpulse.local', password: 'x' }).subscribe();

    http.expectOne('/api/auth/login').flush({ accessToken: 'tok', expiresAt: '2030-01-01' });
    expect(auth.accessToken()).toBe('tok');
    http.expectOne('/api/auth/me').flush(manager);

    expect(auth.currentUser()).toEqual(manager);
    expect(auth.isAuthenticated()).toBe(true);
    expect(auth.isManager()).toBe(true);
    expect(localStorage.length).toBe(0);
    expect(sessionStorage.length).toBe(0);
  });

  it('restoreSession refreshes once and loads the user', async () => {
    const done = auth.restoreSession();

    http.expectOne('/api/auth/refresh').flush({ accessToken: 'new', expiresAt: '2030-01-01' });
    http.expectOne('/api/auth/me').flush(manager);
    await done;

    expect(auth.accessToken()).toBe('new');
    expect(auth.isAuthenticated()).toBe(true);
  });

  it('restoreSession resolves and stays signed out when refresh fails', async () => {
    const done = auth.restoreSession();

    http.expectOne('/api/auth/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });
    await done;

    expect(auth.accessToken()).toBeNull();
    expect(auth.isAuthenticated()).toBe(false);
  });

  it('concurrent refresh calls share one request', () => {
    const tokens: string[] = [];
    auth.refresh().subscribe((t) => tokens.push(t));
    auth.refresh().subscribe((t) => tokens.push(t));

    http.expectOne('/api/auth/refresh').flush({ accessToken: 'shared', expiresAt: '2030-01-01' });

    expect(tokens).toEqual(['shared', 'shared']);

    // After completion a new call starts a new request.
    auth.refresh().subscribe();
    http.expectOne('/api/auth/refresh').flush({ accessToken: 'again', expiresAt: '2030-01-01' });
  });

  it('logout clears the session even when the call fails', () => {
    auth.login({ email: 'a@finpulse.local', password: 'x' }).subscribe();
    http.expectOne('/api/auth/login').flush({ accessToken: 'tok', expiresAt: '2030-01-01' });
    http.expectOne('/api/auth/me').flush(manager);

    auth.logout().subscribe();
    http.expectOne('/api/auth/logout').flush(null, { status: 500, statusText: 'Server Error' });

    expect(auth.accessToken()).toBeNull();
    expect(auth.currentUser()).toBeNull();
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/giris']);
  });
});
