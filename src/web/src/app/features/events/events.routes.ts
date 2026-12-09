import { Routes } from '@angular/router';

import { canWriteGuard } from '@core/auth/auth.guards';

import { EventFormComponent } from './event-form/event-form.component';
import { EventListComponent } from './event-list/event-list.component';
import { unsavedChangesGuard } from './event-form/unsaved-changes.guard';

export const EVENTS_ROUTES: Routes = [
  { path: '', component: EventListComponent, title: 'Events' },
  {
    path: 'new',
    component: EventFormComponent,
    canActivate: [canWriteGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'New event',
  },
  {
    path: ':id/edit',
    component: EventFormComponent,
    canActivate: [canWriteGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Edit event',
  },
];
