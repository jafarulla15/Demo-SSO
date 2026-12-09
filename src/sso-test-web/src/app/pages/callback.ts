import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';

import { AuthService } from '../core/auth.service';

/** IdP redirect target. The code exchange already ran in the app initializer; just route onwards. */
@Component({
  selector: 'app-callback',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<p class="lead">Completing sign-in…</p>`,
})
export class Callback implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  ngOnInit(): void {
    // Signed in → go where the user was heading. Not signed in (e.g. prompt=none → login_required) → home shows why.
    const target = this.auth.isAuthenticated() ? this.auth.consumeReturnUrl() : '/';
    void this.router.navigateByUrl(target, { replaceUrl: true });
  }
}
