import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import { NotificationService } from '../notifications/notification.service';
import { asProblem } from './problem-details';

/**
 * Global handling for errors no component can do anything useful with (401/403/429/5xx/network).
 * 400/404/409/422 are re-thrown untouched for the calling feature to present in context.
 */
export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const notify = inject(NotificationService);

  return next(req).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse) {
        const traceId = asProblem(error)?.traceId;
        const ref = traceId ? ` (ref: ${traceId})` : '';
        switch (true) {
          case error.status === 0:
            notify.error('Cannot reach the server. Check your connection and try again.');
            break;
          case error.status === 401:
            auth.login();
            break;
          case error.status === 403:
            notify.error('You do not have permission to perform this action.');
            break;
          case error.status === 429:
            notify.error('Too many requests. Please wait a moment and try again.');
            break;
          case error.status >= 500:
            notify.error(`Something went wrong on our side${ref}.`);
            break;
        }
      }
      return throwError(() => error);
    }),
  );
};
