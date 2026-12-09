import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatAnchor, MatButton, MatIconButton } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormField, MatLabel, MatPrefix, MatSuffix } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatTooltip } from '@angular/material/tooltip';
import { Router, RouterLink } from '@angular/router';
import { AgGridAngular } from 'ag-grid-angular';
import {
  AllCommunityModule,
  ColDef,
  GetRowIdParams,
  GridApi,
  GridReadyEvent,
  GridState,
  IDatasource,
  IGetRowsParams,
  ModuleRegistry,
  RowDoubleClickedEvent,
  StateUpdatedEvent,
  ValueFormatterParams,
  themeQuartz,
} from 'ag-grid-community';
import { debounceTime, distinctUntilChanged, filter, switchMap } from 'rxjs';

import { AuthService } from '@core/auth/auth.service';
import { APP_CONFIG } from '@core/config/app-config';
import { NotificationService } from '@core/notifications/notification.service';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';

import { EventListItem } from '../data/event.models';
import { EventsApiService } from '../data/events-api.service';
import { EventActionsCellComponent, EventActionsCellParams } from './event-actions-cell.component';

// Registered here (not in main.ts) so AG Grid is bundled into this lazy-loaded chunk only.
ModuleRegistry.registerModules([AllCommunityModule]);

const LAYOUT_STORAGE_KEY = 'events-grid-layout-v1';
const BLOCK_SIZE = 100;

@Component({
  selector: 'app-event-list',
  imports: [
    AgGridAngular,
    ReactiveFormsModule,
    RouterLink,
    MatAnchor,
    MatButton,
    MatIconButton,
    MatIcon,
    MatFormField,
    MatLabel,
    MatInput,
    MatPrefix,
    MatSuffix,
    MatTooltip,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-list.component.html',
  styleUrl: './event-list.component.scss',
})
export class EventListComponent {
  private readonly api = inject(EventsApiService);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly notify = inject(NotificationService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly currency = inject(APP_CONFIG).currency;
  protected readonly auth = inject(AuthService);

  private gridApi: GridApi<EventListItem> | undefined;

  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly totalCount = signal<number | null>(null);

  // ---- Grid configuration ------------------------------------------------------------------
  protected readonly theme = themeQuartz.withParams({
    headerFontWeight: 600,
    rowHeight: 44,
    headerHeight: 44,
    fontFamily: 'inherit',
  });

  protected readonly initialState = loadLayout();

  private readonly dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });
  private readonly moneyFormat = new Intl.NumberFormat(undefined, { style: 'currency', currency: this.currency });

  private readonly formatDate = (p: ValueFormatterParams<EventListItem, string | null>): string =>
    p.value ? this.dateFormat.format(new Date(p.value)) : '';

  /** Text filters offered for every text column (all supported by the API). */
  private readonly textFilterParams = {
    filterOptions: ['contains', 'notContains', 'equals', 'notEqual', 'startsWith', 'endsWith', 'blank', 'notBlank'],
    maxNumConditions: 2,
    debounceMs: 400,
    buttons: ['reset'],
    trimInput: true,
  };

  private readonly numberFilterParams = {
    filterOptions: ['equals', 'notEqual', 'lessThan', 'lessThanOrEqual', 'greaterThan', 'greaterThanOrEqual', 'inRange'],
    maxNumConditions: 2,
    debounceMs: 400,
    buttons: ['reset'],
  };

  private readonly dateFilterParams = {
    filterOptions: ['equals', 'notEqual', 'lessThan', 'greaterThan', 'inRange'],
    maxNumConditions: 2,
    buttons: ['reset'],
    inRangeInclusive: true,
  };

  protected readonly columnDefs: ColDef<EventListItem>[] = [
    {
      field: 'title',
      headerName: 'Title',
      pinned: 'left',
      minWidth: 220,
      flex: 2,
      tooltipField: 'title',
      filter: 'agTextColumnFilter',
      filterParams: this.textFilterParams,
    },
    { field: 'category', headerName: 'Category', filter: 'agTextColumnFilter', filterParams: this.textFilterParams },
    { field: 'venue', headerName: 'Venue', flex: 1, minWidth: 160, tooltipField: 'venue', filter: 'agTextColumnFilter', filterParams: this.textFilterParams },
    { field: 'startsAt', headerName: 'Starts', minWidth: 180, sort: 'desc', valueFormatter: this.formatDate, filter: 'agDateColumnFilter', filterParams: this.dateFilterParams },
    { field: 'endsAt', headerName: 'Ends', minWidth: 180, valueFormatter: this.formatDate, filter: 'agDateColumnFilter', filterParams: this.dateFilterParams },
    { field: 'capacity', headerName: 'Capacity', type: 'numericColumn', width: 130, filter: 'agNumberColumnFilter', filterParams: this.numberFilterParams },
    {
      field: 'ticketPrice',
      headerName: 'Price',
      type: 'numericColumn',
      width: 130,
      valueFormatter: (p) => (p.value == null ? '' : this.moneyFormat.format(p.value)),
      filter: 'agNumberColumnFilter',
      filterParams: this.numberFilterParams,
    },
    {
      field: 'status',
      headerName: 'Status',
      width: 140,
      cellClass: (p) => (p.value ? ['status-cell', `status-${String(p.value).toLowerCase()}`] : []),
      filter: 'agTextColumnFilter',
      filterParams: { ...this.textFilterParams, filterOptions: ['equals', 'notEqual', 'contains'] },
    },
    { field: 'updatedAt', headerName: 'Last updated', minWidth: 180, hide: true, valueFormatter: this.formatDate, filter: 'agDateColumnFilter', filterParams: this.dateFilterParams },
    { field: 'updatedBy', headerName: 'Updated by', hide: true, filter: 'agTextColumnFilter', filterParams: this.textFilterParams },
    {
      colId: 'actions',
      headerName: '',
      pinned: 'right',
      width: 104,
      sortable: false,
      filter: false,
      resizable: false,
      suppressMovable: true,
      cellRenderer: EventActionsCellComponent,
      cellRendererParams: {
        canWrite: () => this.auth.canWrite(),
        onEdit: (row: EventListItem) => this.edit(row),
        onDelete: (row: EventListItem) => this.remove(row),
      } satisfies Partial<EventActionsCellParams>,
    },
  ];

  protected readonly defaultColDef: ColDef<EventListItem> = {
    sortable: true,
    resizable: true,
    floatingFilter: true,
    minWidth: 110,
    // Infinite row model: sorting and filtering happen on the server, never on the loaded block.
    suppressHeaderMenuButton: false,
  };

  protected readonly blockSize = BLOCK_SIZE;
  protected readonly getRowId = (p: GetRowIdParams<EventListItem>): string => p.data.id;

  private readonly datasource: IDatasource = {
    rowCount: undefined,
    getRows: (params: IGetRowsParams) => {
      this.api
        .search({
          startRow: params.startRow,
          endRow: params.endRow,
          sortModel: params.sortModel.map((s) => ({ colId: s.colId, sort: s.sort })),
          filterModel: params.filterModel as Record<string, unknown>,
          quickSearch: this.search.value.trim() || null,
        })
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (result) => {
            this.totalCount.set(result.totalCount);
            params.successCallback(result.rows, result.totalCount);
          },
          error: () => params.failCallback(),
        });
    },
  };

  constructor() {
    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe(() => this.reload());
  }

  // ---- Grid events ---------------------------------------------------------------------------
  protected onGridReady(event: GridReadyEvent<EventListItem>): void {
    this.gridApi = event.api;
    event.api.setGridOption('datasource', this.datasource);
  }

  protected onStateUpdated(event: StateUpdatedEvent<EventListItem>): void {
    saveLayout(event.state);
  }

  protected onRowDoubleClicked(event: RowDoubleClickedEvent<EventListItem>): void {
    if (event.data && this.auth.canWrite()) {
      this.edit(event.data);
    }
  }

  // ---- Toolbar actions -----------------------------------------------------------------------
  protected reload(): void {
    this.gridApi?.purgeInfiniteCache();
  }

  protected clearSearch(): void {
    this.search.setValue('');
  }

  protected clearFilters(): void {
    this.gridApi?.setFilterModel(null);
    this.search.setValue('');
  }

  protected resetLayout(): void {
    try {
      localStorage.removeItem(LAYOUT_STORAGE_KEY);
    } catch {
      /* storage unavailable: nothing to clear */
    }
    this.gridApi?.resetColumnState();
  }

  private edit(row: EventListItem): void {
    void this.router.navigate(['/events', row.id, 'edit']);
  }

  private remove(row: EventListItem): void {
    confirm(this.dialog, {
      title: 'Delete event?',
      message: `"${row.title}" will be removed from the list. This cannot be undone from the app.`,
      confirmText: 'Delete',
      destructive: true,
    })
      .pipe(
        filter(Boolean),
        switchMap(() => this.api.delete(row.id)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          this.notify.success('Event deleted.');
          this.reload();
        },
        error: () => this.notify.error('The event could not be deleted.'),
      });
  }
}

/** Only layout is persisted (not filters/scroll), per browser. */
function saveLayout(state: GridState): void {
  const { columnOrder, columnSizing, columnPinning, columnVisibility, sort } = state;
  try {
    localStorage.setItem(LAYOUT_STORAGE_KEY, JSON.stringify({ columnOrder, columnSizing, columnPinning, columnVisibility, sort }));
  } catch {
    /* storage full or blocked: layout persistence is best-effort */
  }
}

function loadLayout(): GridState | undefined {
  try {
    const raw = localStorage.getItem(LAYOUT_STORAGE_KEY);
    return raw ? (JSON.parse(raw) as GridState) : undefined;
  } catch {
    return undefined;
  }
}
