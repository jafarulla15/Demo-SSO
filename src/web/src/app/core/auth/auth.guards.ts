import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { NotificationService } from '../notifications/notification.service';
import { AuthService } from './auth.service';

/** Requires a signed-in user; otherwise starts the OIDC login and returns to the requested URL afterwards. */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  if (auth.isAuthenticated()) {
    return true;
  }
  auth.login(state.url);
  return false;
};

/** Requires the Admin or EventManager role (UI convenience; the API enforces the same rule). */
export const canWriteGuard: CanActivateFn = () => {
  if (inject(AuthService).canWrite()) {
    return true;
  }
  inject(NotificationService).error('You do not have permission to change events.');
  return inject(Router).parseUrl('/events');
};
