import { DatePipe, JsonPipe, KeyValuePipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';

import { AuthService } from '../core/auth.service';
import { APP_CONFIG } from '../core/config';

type ApiResult = { ok: true; total: number } | { ok: false; status: number };

@Component({
  selector: 'app-private-content',
  imports: [DatePipe, JsonPipe, KeyValuePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Private content 🔒</h1>
    <p class="lead">Only signed-in users reach this page (route guard → OIDC sign-in at the IdP).</p>

    @if (auth.profile(); as user) {
      <section class="card">
        <h2>👤 Who the IdP says you are</h2>
        <dl class="grid">
          <dt>Name</dt><dd>{{ user.name }}</dd>
          <dt>Email</dt><dd>{{ user.email ?? '—' }}</dd>
          <dt>Subject (sub)</dt><dd><code>{{ user.sub }}</code></dd>
          <dt>Roles</dt><dd>{{ user.roles.length ? user.roles.join(', ') : 'none (read-only)' }}</dd>
          <dt>Access token expires</dt><dd>{{ user.accessTokenExpiresAt | date: 'mediumTime' }} (auto-refreshed)</dd>
        </dl>
        <p class="muted">
          Same <code>sub</code> as in Event Management ⇒ it is the same IdP account, i.e. single sign-on.
        </p>
      </section>

      <section class="card">
        <h2>🔑 Prove the token works against the API</h2>
        <p>Calls <code>POST /api/v1/events/search</code> on the Event Management API with this app's access token.</p>
        <button type="button" class="btn primary" (click)="callApi()" [disabled]="calling()">
          {{ calling() ? 'Calling…' : 'Call Events API' }}
        </button>
        <button type="button" class="btn" (click)="refresh()">Refresh token now</button>
        @if (apiResult(); as r) {
          @if (r.ok) {
            <p class="status ok">✔ API accepted the token — {{ r.total }} events visible.</p>
          } @else {
            <p class="status warn">✖ API answered HTTP {{ r.status }}</p>
          }
        }
      </section>

      <section class="card">
        <h2>🪪 ID token claims <span class="muted">(for this client app)</span></h2>
        <table class="claims">
          <tbody>
            @for (c of user.idTokenClaims | keyvalue; track c.key) {
              <tr><th>{{ c.key }}</th><td><code>{{ c.value | json }}</code></td></tr>
            }
          </tbody>
        </table>
      </section>

      <section class="card">
        <h2>🎟️ Access token claims <span class="muted">(sent to the API)</span></h2>
        <table class="claims">
          <tbody>
            @for (c of user.accessTokenClaims | keyvalue; track c.key) {
              <tr><th>{{ c.key }}</th><td><code>{{ c.value | json }}</code></td></tr>
            }
          </tbody>
        </table>
        <p class="muted">Decoded for display only. The raw token is never shown or logged.</p>
      </section>
    }
  `,
})
export class PrivateContent {
  protected readonly auth = inject(AuthService);
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(APP_CONFIG).apiBaseUrl;

  protected readonly calling = signal(false);
  protected readonly apiResult = signal<ApiResult | null>(null);

  protected callApi(): void {
    this.calling.set(true);
    this.http
      .post<{ totalCount: number }>(`${this.apiBaseUrl}/events/search`, { startRow: 0, endRow: 1 })
      .subscribe({
        next: (r) => {
          this.apiResult.set({ ok: true, total: r.totalCount });
          this.calling.set(false);
        },
        error: (e: HttpErrorResponse) => {
          this.apiResult.set({ ok: false, status: e.status });
          this.calling.set(false);
        },
      });
  }

  protected async refresh(): Promise<void> {
    await this.auth.refreshNow();
  }
}
