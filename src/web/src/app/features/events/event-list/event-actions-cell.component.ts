import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatIconButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatTooltip } from '@angular/material/tooltip';
import { ICellRendererAngularComp } from 'ag-grid-angular';
import { ICellRendererParams } from 'ag-grid-community';

import { EventListItem } from '../data/event.models';

export interface EventActionsCellParams extends ICellRendererParams<EventListItem> {
  canWrite: () => boolean;
  onEdit: (row: EventListItem) => void;
  onDelete: (row: EventListItem) => void;
}

/**
 * Row action buttons. Implemented as an Angular component (never an HTML string renderer)
 * so values are always rendered through Angular's escaping.
 */
@Component({
  selector: 'app-event-actions-cell',
  imports: [MatIconButton, MatIcon, MatTooltip],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (row && params.canWrite()) {
      <button mat-icon-button matTooltip="Edit" [attr.aria-label]="'Edit ' + row.title" (click)="params.onEdit(row)">
        <mat-icon>edit</mat-icon>
      </button>
      <button mat-icon-button matTooltip="Delete" [attr.aria-label]="'Delete ' + row.title" (click)="params.onDelete(row)">
        <mat-icon>delete</mat-icon>
      </button>
    }
  `,
  styles: `:host { display: flex; align-items: center; height: 100%; } button { --mat-icon-button-state-layer-size: 34px; padding: 5px; }`,
})
export class EventActionsCellComponent implements ICellRendererAngularComp {
  protected params!: EventActionsCellParams;
  protected row: EventListItem | undefined;

  agInit(params: EventActionsCellParams): void {
    this.params = params;
    this.row = params.data;
  }

  refresh(params: EventActionsCellParams): boolean {
    this.agInit(params);
    return true;
  }
}
