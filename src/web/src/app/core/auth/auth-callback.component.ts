import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { MatProgressSpinner } from '@angular/material/progress-spinner';
import { Router } from '@angular/router';

import { AuthService } from './auth.service';

/**
 * Landing route for the IdP redirect. The code exchange already happened in AuthService.initialize()
 * (app initializer); this just forwards the user to where they were going.
 */
@Component({
  selector: 'app-auth-callback',
  imports: [MatProgressSpinner],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div class="center"><mat-spinner diameter="40" /><p>Signing you in…</p></div>`,
  styles: `.center { display: grid; place-items: center; gap: 12px; padding-top: 20vh; }`,
})
export class AuthCallbackComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  ngOnInit(): void {
    if (this.auth.isAuthenticated()) {
      void this.router.navigateByUrl(this.auth.consumeReturnUrl(), { replaceUrl: true });
    } else {
      this.auth.login('/');
    }
  }
}
