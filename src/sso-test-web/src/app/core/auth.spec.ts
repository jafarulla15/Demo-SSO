import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot } from '@angular/router';

import { authGuard } from './auth.guard';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';
import { APP_CONFIG } from './config';

describe('SSO test site auth', () => {
  const login = vi.fn();
  let signedIn = false;

  beforeEach(() => {
    login.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiBaseUrl: 'https://api.test/api/v1' } },
        { provide: AuthService, useValue: { accessToken: () => 'tok', isAuthenticated: () => signedIn, login } },
      ],
    });
  });

  it('attaches the bearer token to API calls only', () => {
    const http = TestBed.inject(HttpClient);
    const ctl = TestBed.inject(HttpTestingController);

    http.get('https://api.test/api/v1/events/1').subscribe();
    http.get('https://other.example/x').subscribe();

    expect(ctl.expectOne('https://api.test/api/v1/events/1').request.headers.get('Authorization')).toBe('Bearer tok');
    expect(ctl.expectOne('https://other.example/x').request.headers.has('Authorization')).toBe(false);
  });

  it('guard starts sign-in for anonymous users and returns to the requested URL', () => {
    signedIn = false;
    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/private' } as RouterStateSnapshot),
    );

    expect(result).toBe(false);
    expect(login).toHaveBeenCalledWith('/private');
  });

  it('guard lets signed-in users through', () => {
    signedIn = true;
    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/private' } as RouterStateSnapshot),
    );

    expect(result).toBe(true);
    expect(login).not.toHaveBeenCalled();
  });
});
