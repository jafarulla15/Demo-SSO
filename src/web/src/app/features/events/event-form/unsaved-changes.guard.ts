import { inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { CanDeactivateFn } from '@angular/router';

import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';

import { EventFormComponent } from './event-form.component';

export const unsavedChangesGuard: CanDeactivateFn<EventFormComponent> = (component) =>
  !component.hasUnsavedChanges() ||
  confirm(inject(MatDialog), {
    title: 'Discard changes?',
    message: 'You have unsaved changes. Leave this page and discard them?',
    confirmText: 'Discard',
    destructive: true,
  });
