import { Routes } from '@angular/router';

import { AuthCallbackComponent } from './core/auth/auth-callback.component';
import { authGuard } from './core/auth/auth.guards';
import { ShellComponent } from './core/layout/shell.component';

export const routes: Routes = [
  { path: 'auth/callback', component: AuthCallbackComponent },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'events' },
      // Feature routes are lazy-loaded so AG Grid lives in its own chunk.
      { path: 'events', loadChildren: () => import('./features/events/events.routes').then((m) => m.EVENTS_ROUTES) },
    ],
  },
  { path: '**', redirectTo: '' },
];
