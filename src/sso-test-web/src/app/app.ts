import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from './core/auth.service';
import { APP_CONFIG } from './core/config';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header class="topbar">
      <a class="brand" routerLink="/">🔐 {{ config.appName }}</a>
      <nav aria-label="Main">
        <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Home</a>
        <a routerLink="/public" routerLinkActive="active">Public content</a>
        <a routerLink="/private" routerLinkActive="active">Private content 🔒</a>
      </nav>
      <span class="spacer"></span>
      @if (auth.profile(); as user) {
        <span class="badge ok" [title]="user.email ?? ''">● {{ user.name }}</span>
        <button type="button" class="btn ghost" (click)="auth.logoutLocalOnly()" title="Forget tokens in this app only">
          Sign out (this app)
        </button>
        <button type="button" class="btn" (click)="auth.logout()" title="End the SSO session at the IdP">Sign out everywhere</button>
      } @else {
        <span class="badge">○ Not signed in</span>
        <button type="button" class="btn primary" (click)="auth.login()">Sign in</button>
      }
    </header>
    <main class="page">
      <router-outlet />
    </main>
    <footer class="footer">
      Client <code>{{ config.auth.clientId }}</code> · IdP <code>{{ config.auth.issuer }}</code>
    </footer>
  `,
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly config = inject(APP_CONFIG);
}
