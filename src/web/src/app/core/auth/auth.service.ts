import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthConfig, OAuthService } from 'angular-oauth2-oidc';

import { APP_CONFIG } from '../config/app-config';

export const ROLES = { admin: 'Admin', eventManager: 'EventManager' } as const;

export interface UserProfile {
  sub: string;
  name: string;
  email: string | null;
  roles: readonly string[];
}

/**
 * Wraps angular-oauth2-oidc: Authorization Code + PKCE against the Event Management IdP,
 * with refresh-token based renewal. Components consume signals, never OAuthService directly.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly oauth = inject(OAuthService);
  private readonly router = inject(Router);
  private readonly config = inject(APP_CONFIG);

  private readonly _profile = signal<UserProfile | null>(null);

  readonly profile = this._profile.asReadonly();
  readonly isAuthenticated = computed(() => this._profile() !== null);
  /** UI hint only. The API enforces authorization independently on every request. */
  readonly canWrite = computed(() => {
    const roles = this._profile()?.roles ?? [];
    return roles.includes(ROLES.admin) || roles.includes(ROLES.eventManager);
  });

  async initialize(): Promise<void> {
    this.oauth.configure(this.buildConfig());
    // sessionStorage: tokens are scoped to the tab and cleared when it closes (see docs/SECURITY.md).
    this.oauth.setStorage(sessionStorage);

    this.oauth.events.subscribe((event) => {
      switch (event.type) {
        case 'token_received':
        case 'token_refreshed':
          this.syncProfile();
          break;
        case 'token_refresh_error':
        case 'session_terminated':
        case 'session_error':
          this._profile.set(null);
          this.login();
          break;
        case 'logout':
          this._profile.set(null);
          break;
      }
    });

    try {
      await this.oauth.loadDiscoveryDocumentAndTryLogin();
    } catch (error) {
      console.error('OIDC initialisation failed', error);
    }

    this.oauth.setupAutomaticSilentRefresh();
    this.syncProfile();
  }

  /** Redirects to the IdP. `returnUrl` is restored after sign-in via the OAuth `state` parameter. */
  login(returnUrl: string = this.router.url): void {
    this.oauth.initCodeFlow(returnUrl);
  }

  /** Ends the local session and the SSO session at the IdP. */
  logout(): void {
    this.oauth.logOut();
  }

  accessToken(): string | null {
    return this.oauth.hasValidAccessToken() ? this.oauth.getAccessToken() : null;
  }

  /** The in-app URL the user was trying to reach before sign-in (from the OAuth `state`). */
  consumeReturnUrl(): string {
    const state = this.oauth.state ? decodeURIComponent(this.oauth.state) : '';
    this.oauth.state = '';
    // Only allow in-app relative paths to prevent open redirects.
    return state.startsWith('/') && !state.startsWith('//') ? state : '/';
  }

  private syncProfile(): void {
    if (!this.oauth.hasValidAccessToken()) {
      this._profile.set(null);
      return;
    }
    const claims = this.oauth.getIdentityClaims() as Record<string, unknown> | null;
    if (!claims) {
      this._profile.set(null);
      return;
    }
    const role = claims['role'];
    this._profile.set({
      sub: String(claims['sub']),
      name: String(claims['name'] ?? claims['preferred_username'] ?? claims['email'] ?? 'User'),
      email: typeof claims['email'] === 'string' ? claims['email'] : null,
      roles: Array.isArray(role) ? role.map(String) : typeof role === 'string' ? [role] : [],
    });
  }

  private buildConfig(): AuthConfig {
    const origin = window.location.origin;
    return {
      issuer: this.config.auth.issuer,
      clientId: this.config.auth.clientId,
      scope: this.config.auth.scope,
      responseType: 'code', // Authorization Code; PKCE is applied automatically
      redirectUri: `${origin}/auth/callback`,
      postLogoutRedirectUri: `${origin}/`,
      useSilentRefresh: false, // renew with the refresh token, not a hidden iframe
      timeoutFactor: 0.75,
      sessionChecksEnabled: false,
      strictDiscoveryDocumentValidation: true,
      requireHttps: 'remoteOnly',
      clearHashAfterLogin: true,
      showDebugInformation: false,
    };
  }
}
