import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatAnchor, MatIconButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatMenu, MatMenuItem, MatMenuTrigger } from '@angular/material/menu';
import { MatToolbar } from '@angular/material/toolbar';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from '../auth/auth.service';

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbar,
    MatAnchor,
    MatIconButton,
    MatIcon,
    MatMenu,
    MatMenuItem,
    MatMenuTrigger,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <mat-toolbar class="toolbar" role="banner">
      <a class="brand" routerLink="/events">
        <mat-icon aria-hidden="true">event</mat-icon>
        <span>Event Management</span>
      </a>
      <nav class="nav" aria-label="Main">
        <a mat-button routerLink="/events" routerLinkActive="active">Events</a>
      </nav>
      <span class="spacer"></span>
      @if (auth.profile(); as user) {
        <button mat-icon-button [matMenuTriggerFor]="userMenu" [attr.aria-label]="'Account menu for ' + user.name">
          <mat-icon>account_circle</mat-icon>
        </button>
        <mat-menu #userMenu="matMenu">
          <div class="user-info" role="presentation">
            <strong>{{ user.name }}</strong>
            <small>{{ user.roles.join(', ') || 'Read only' }}</small>
          </div>
          <button mat-menu-item (click)="auth.logout()">
            <mat-icon>logout</mat-icon>
            <span>Sign out</span>
          </button>
        </mat-menu>
      }
    </mat-toolbar>
    <main class="content">
      <router-outlet />
    </main>
  `,
  styles: `
    :host { display: flex; flex-direction: column; height: 100vh; }
    .toolbar { gap: 8px; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .brand { display: flex; align-items: center; gap: 8px; color: inherit; text-decoration: none; font-weight: 500; }
    .nav { margin-left: 16px; }
    .nav .active { background: var(--mat-sys-secondary-container); }
    .spacer { flex: 1; }
    .user-info { display: flex; flex-direction: column; padding: 8px 16px 12px; }
    .content { flex: 1; min-height: 0; padding: 16px 24px; overflow: auto; }
  `,
})
export class ShellComponent {
  protected readonly auth = inject(AuthService);
}
