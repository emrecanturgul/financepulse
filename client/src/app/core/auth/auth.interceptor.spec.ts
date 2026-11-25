import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

const fresh = (accessToken: string) => ({ accessToken, expiresAt: '2030-01-01' });

describe('authInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  let auth: AuthService;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => http.verify());

  // Gives the service a token through the public API.
  function signIn(token: string): void {
    auth.refresh().subscribe();
    http.expectOne('/api/auth/refresh').flush(fresh(token));
  }

  it('adds the bearer header to /api calls', () => {
    signIn('t1');
    client.get('/api/things').subscribe();

    const req = http.expectOne('/api/things');
    expect(req.request.headers.get('Authorization')).toBe('Bearer t1');
    req.flush({});
  });

  it('does not add the header to anonymous auth endpoints or other hosts', () => {
    signIn('t1');
    client.post('/api/auth/login', {}).subscribe();
    client.get('https://example.com/data').subscribe();

    expect(http.expectOne('/api/auth/login').request.headers.has('Authorization')).toBe(false);
    expect(http.expectOne('https://example.com/data').request.headers.has('Authorization')).toBe(
      false,
    );
  });

  it('refreshes once on 401 and retries the request with the new token', () => {
    signIn('old');
    let result: unknown;
    client.get('/api/things').subscribe((r) => (result = r));

    http.expectOne('/api/things').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne('/api/auth/refresh').flush(fresh('new'));

    const retry = http.expectOne('/api/things');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
    retry.flush({ ok: true });
    expect(result).toEqual({ ok: true });
  });

  it('shares one refresh between concurrent 401s', () => {
    signIn('old');
    client.get('/api/a').subscribe();
    client.get('/api/b').subscribe();

    http.expectOne('/api/a').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne('/api/b').flush(null, { status: 401, statusText: 'Unauthorized' });

    const refreshes = http.match('/api/auth/refresh');
    expect(refreshes.length).toBe(1);
    refreshes[0].flush(fresh('new'));

    for (const url of ['/api/a', '/api/b']) {
      const retry = http.expectOne(url);
      expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
      retry.flush({});
    }
  });

  it('retries only once: a second 401 reaches the caller', () => {
    signIn('old');
    let status = 0;
    client.get('/api/things').subscribe({ error: (e) => (status = e.status) });

    http.expectOne('/api/things').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne('/api/auth/refresh').flush(fresh('new'));
    http.expectOne('/api/things').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(status).toBe(401);
    expect(http.match('/api/auth/refresh').length).toBe(0);
  });

  it('clears the session and goes to /giris when the refresh fails', () => {
    signIn('old');
    let failed = false;
    client.get('/api/things').subscribe({ error: () => (failed = true) });

    http.expectOne('/api/things').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne('/api/auth/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toBe(true);
    expect(auth.accessToken()).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/giris']);
  });

  it('does not touch non-401 errors', () => {
    signIn('t1');
    let status = 0;
    client.get('/api/things').subscribe({ error: (e) => (status = e.status) });

    http.expectOne('/api/things').flush(null, { status: 403, statusText: 'Forbidden' });

    expect(status).toBe(403);
    expect(navigate).not.toHaveBeenCalled();
  });
});
