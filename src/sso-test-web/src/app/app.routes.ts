import { Routes } from '@angular/router';

import { authGuard } from './core/auth.guard';
import { Callback } from './pages/callback';
import { Home } from './pages/home';
import { PrivateContent } from './pages/private-content';
import { PublicContent } from './pages/public-content';

export const routes: Routes = [
  { path: '', component: Home, title: 'SSO Test · Home' },
  { path: 'public', component: PublicContent, title: 'SSO Test · Public content' },
  { path: 'private', component: PrivateContent, canActivate: [authGuard], title: 'SSO Test · Private content' },
  { path: 'auth/callback', component: Callback },
  { path: '**', redirectTo: '' },
];
