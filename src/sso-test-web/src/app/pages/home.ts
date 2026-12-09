import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

import { AuthService } from '../core/auth.service';
import { APP_CONFIG } from '../core/config';

@Component({
  selector: 'app-home',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Single Sign-On test site</h1>
    <p class="lead">
      This app is a <strong>separate OIDC client</strong> (<code>{{ config.auth.clientId }}</code>) of the same
      Identity Provider used by Event Management. If SSO works, signing in to one app signs you in to the other
      <strong>without a password prompt</strong>.
    </p>

    <section class="card">
      <h2>Current status</h2>
      @if (auth.profile(); as user) {
        <p class="status ok">✔ Signed in to this app as <strong>{{ user.name }}</strong></p>
        <a class="btn primary" routerLink="/private">Open private content</a>
      } @else {
        <p class="status">○ Not signed in to this app</p>
      }
      @if (auth.lastError(); as error) {
        <p class="status warn">
          IdP answered <code>{{ error }}</code>
          @if (error === 'login_required') { — there is <strong>no SSO session</strong> at the IdP right now. }
        </p>
      }
    </section>

    <section class="card">
      <h2>How to test SSO</h2>
      <ol class="steps">
        <li>
          Open <a [href]="config.otherAppUrl" target="_blank" rel="noopener">Event Management</a> and sign in
          (password, Google or Microsoft).
        </li>
        <li>
          Come back here and click <button type="button" class="btn small" (click)="auth.checkSsoSession('/private')">
            Check SSO session (prompt=none)</button>.
          The IdP is asked <em>“is someone already signed in?”</em> without showing any page.
          <br /><span class="muted">Expected: you land on Private content, signed in, with no password prompt.</span>
        </li>
        <li>
          Or just open <a routerLink="/private">Private content</a> — the sign-in redirect returns immediately
          because the IdP already knows you.
        </li>
        <li>
          Click <strong>Sign out (this app)</strong>, then <strong>Sign in</strong>: still no password (the IdP session lives on).
        </li>
        <li>
          Click <strong>Sign out everywhere</strong>: the IdP session ends. Open Event Management in a <em>new tab</em> — it now asks you to sign in.
          (A tab that was already open keeps its own access token until it expires, at most 15 minutes.)
        </li>
        <li>
          <button type="button" class="btn small" (click)="auth.loginForceCredentials('/private')">Sign in with prompt=login</button>
          forces the credential screen even when an SSO session exists (useful to switch user).
        </li>
      </ol>
    </section>
  `,
})
export class Home {
  protected readonly auth = inject(AuthService);
  protected readonly config = inject(APP_CONFIG);
}
