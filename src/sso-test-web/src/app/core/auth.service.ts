import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { OAuthErrorEvent, OAuthService } from 'angular-oauth2-oidc';

import { APP_CONFIG } from './config';

export interface UserProfile {
  sub: string;
  name: string;
  email: string | null;
  roles: readonly string[];
  idTokenClaims: Record<string, unknown>;
  accessTokenClaims: Record<string, unknown>;
  accessTokenExpiresAt: Date | null;
}

/**
 * OIDC Authorization Code + PKCE client for the SSO test site. Same IdP and pattern as the Event
 * Management app, but a different client_id — which is exactly what makes it an SSO test.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly oauth = inject(OAuthService);
  private readonly router = inject(Router);
  private readonly config = inject(APP_CONFIG);

  private readonly _profile = signal<UserProfile | null>(null);
  private readonly _lastError = signal<string | null>(null);

  readonly profile = this._profile.asReadonly();
  readonly isAuthenticated = computed(() => this._profile() !== null);
  /** Last protocol error returned by the IdP (e.g. login_required after a prompt=none check). */
  readonly lastError = this._lastError.asReadonly();

  async initialize(): Promise<void> {
    const origin = window.location.origin;
    this.oauth.configure({
      issuer: this.config.auth.issuer,
      clientId: this.config.auth.clientId,
      scope: this.config.auth.scope,
      responseType: 'code',
      redirectUri: `${origin}/auth/callback`,
      postLogoutRedirectUri: `${origin}/`,
      useSilentRefresh: false,
      timeoutFactor: 0.75,
      sessionChecksEnabled: false,
      strictDiscoveryDocumentValidation: true,
      requireHttps: 'remoteOnly',
      clearHashAfterLogin: true,
    });
    this.oauth.setStorage(sessionStorage);

    this.oauth.events.subscribe((event) => {
      if (event instanceof OAuthErrorEvent) {
        const params = event.params as Record<string, string> | null;
        this._lastError.set(params?.['error'] ?? event.type);
      }
      if (event.type === 'token_received' || event.type === 'token_refreshed') {
        this._lastError.set(null);
        this.sync();
      }
      if (event.type === 'logout' || event.type === 'session_terminated') {
        this._profile.set(null);
      }
    });

    try {
      await this.oauth.loadDiscoveryDocumentAndTryLogin();
    } catch (error) {
      console.error('OIDC initialisation failed', error);
    }
    this.oauth.setupAutomaticSilentRefresh();
    this.sync();
  }

  /** Normal sign-in. If the IdP already has a session (SSO), no password is asked. */
  login(returnUrl = this.router.url): void {
    this.oauth.initCodeFlow(returnUrl);
  }

  /** Forces the IdP to ask for credentials even if an SSO session exists. */
  loginForceCredentials(returnUrl = this.router.url): void {
    this.oauth.initCodeFlow(returnUrl, { prompt: 'login' });
  }

  /**
   * Asks the IdP "is there already a session?" without showing any UI (prompt=none).
   * Comes back signed in, or with error=login_required.
   */
  checkSsoSession(returnUrl = this.router.url): void {
    this.oauth.initCodeFlow(returnUrl, { prompt: 'none' });
  }

  /** Local + IdP sign-out (ends SSO for every client app). */
  logout(): void {
    this.oauth.logOut();
  }

  /** Forget tokens in THIS app only; the IdP session (SSO) stays alive. */
  logoutLocalOnly(): void {
    this.oauth.logOut(true);
    this._profile.set(null);
  }

  async refreshNow(): Promise<void> {
    await this.oauth.refreshToken();
  }

  accessToken(): string | null {
    return this.oauth.hasValidAccessToken() ? this.oauth.getAccessToken() : null;
  }

  consumeReturnUrl(): string {
    const state = this.oauth.state ? decodeURIComponent(this.oauth.state) : '';
    this.oauth.state = '';
    return state.startsWith('/') && !state.startsWith('//') ? state : '/';
  }

  private sync(): void {
    if (!this.oauth.hasValidAccessToken()) {
      this._profile.set(null);
      return;
    }
    const id = (this.oauth.getIdentityClaims() ?? {}) as Record<string, unknown>;
    const access = decodeJwt(this.oauth.getAccessToken());
    const role = id['role'] ?? access['role'];
    const expires = this.oauth.getAccessTokenExpiration();
    this._profile.set({
      sub: String(id['sub']),
      name: String(id['name'] ?? id['email'] ?? 'User'),
      email: typeof id['email'] === 'string' ? id['email'] : null,
      roles: Array.isArray(role) ? role.map(String) : typeof role === 'string' ? [role] : [],
      idTokenClaims: id,
      accessTokenClaims: access,
      accessTokenExpiresAt: expires ? new Date(expires) : null,
    });
  }
}

/** Decodes a JWT payload for DISPLAY only. Never use client-side decoding for authorization decisions. */
function decodeJwt(token: string): Record<string, unknown> {
  try {
    const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const bytes = Uint8Array.from(atob(payload), (c) => c.charCodeAt(0));
    return JSON.parse(new TextDecoder().decode(bytes)) as Record<string, unknown>;
  } catch {
    return {};
  }
}
