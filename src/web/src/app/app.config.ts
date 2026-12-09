import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideZoneChangeDetection,
} from '@angular/core';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideOAuthClient } from 'angular-oauth2-oidc';

import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { AuthService } from './core/auth/auth.service';
import { APP_CONFIG, AppConfig } from './core/config/app-config';
import { errorInterceptor } from './core/http/error.interceptor';

export function buildAppConfig(config: AppConfig): ApplicationConfig {
  return {
    providers: [
      { provide: APP_CONFIG, useValue: config },
      provideZoneChangeDetection({ eventCoalescing: true }),
      provideRouter(routes, withComponentInputBinding()),
      // Order matters: auth attaches the token first, error handling sees the final response.
      provideHttpClient(withXhr(), withInterceptors([authInterceptor, errorInterceptor])),
      provideOAuthClient(),
      provideAnimationsAsync(),
      { provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: { appearance: 'outline', subscriptSizing: 'dynamic' } },
      // Completes the OIDC code exchange (if returning from the IdP) before the first navigation.
      provideAppInitializer(() => inject(AuthService).initialize()),
    ],
  };
}
