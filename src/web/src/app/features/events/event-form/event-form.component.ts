import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatAutocomplete, MatAutocompleteTrigger, MatOption } from '@angular/material/autocomplete';
import { MatAnchor, MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatHint, MatLabel, MatPrefix } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatSelect } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';

import { asProblem } from '@core/http/problem-details';
import { NotificationService } from '@core/notifications/notification.service';

import { EVENT_STATUSES, EventDetail, EventStatus, EventWriteModel, SUGGESTED_CATEGORIES } from '../data/event.models';
import { EventsApiService } from '../data/events-api.service';

/** Field limits mirror EventManagement.Domain.Events.Event constants. Server validation remains authoritative. */
export const EVENT_LIMITS = { title: 200, description: 4000, category: 100, venue: 300, capacity: 1_000_000 } as const;

const endsAfterStart: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const start = group.get('startsAt')?.value as string;
  const end = group.get('endsAt')?.value as string;
  return start && end && new Date(end) <= new Date(start) ? { endBeforeStart: true } : null;
};

@Component({
  selector: 'app-event-form',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    RouterLink,
    MatAnchor,
    MatFormField,
    MatLabel,
    MatError,
    MatHint,
    MatPrefix,
    MatInput,
    MatSelect,
    MatOption,
    MatAutocomplete,
    MatAutocompleteTrigger,
    MatButton,
    MatIcon,
    MatProgressBar,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-form.component.html',
  styleUrl: './event-form.component.scss',
})
export class EventFormComponent implements OnInit {
  private readonly api = inject(EventsApiService);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  private readonly destroyRef = inject(DestroyRef);

  /** Bound from the `:id` route parameter (withComponentInputBinding). Undefined on /events/new. */
  readonly id = input<string>();

  protected readonly statuses = EVENT_STATUSES;
  protected readonly categories = SUGGESTED_CATEGORIES;
  protected readonly limits = EVENT_LIMITS;

  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly conflict = signal(false);
  protected readonly audit = signal<Pick<EventDetail, 'createdAt' | 'createdBy' | 'updatedAt' | 'updatedBy'> | null>(null);

  private rowVersion = '';
  private saved = false;

  protected readonly form = new FormGroup(
    {
      title: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(EVENT_LIMITS.title)] }),
      description: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(EVENT_LIMITS.description)] }),
      category: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(EVENT_LIMITS.category)] }),
      venue: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(EVENT_LIMITS.venue)] }),
      startsAt: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      endsAt: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      capacity: new FormControl<number | null>(0, [Validators.required, Validators.min(0), Validators.max(EVENT_LIMITS.capacity)]),
      ticketPrice: new FormControl<number | null>(0, [Validators.required, Validators.min(0)]),
      status: new FormControl<EventStatus>('Draft', { nonNullable: true, validators: [Validators.required] }),
    },
    { validators: endsAfterStart },
  );

  get isEdit(): boolean {
    return !!this.id();
  }

  ngOnInit(): void {
    if (this.isEdit) {
      this.load();
    } else {
      const start = new Date();
      start.setHours(start.getHours() + 1, 0, 0, 0);
      const end = new Date(start.getTime() + 2 * 60 * 60 * 1000);
      this.form.patchValue({ startsAt: toLocalInput(start.toISOString()), endsAt: toLocalInput(end.toISOString()) });
      this.form.markAsPristine();
    }
  }

  /** Used by unsavedChangesGuard. */
  hasUnsavedChanges(): boolean {
    return this.form.dirty && !this.saved;
  }

  protected load(): void {
    const id = this.id();
    if (!id) {
      return;
    }
    this.loading.set(true);
    this.conflict.set(false);
    this.formError.set(null);
    this.api
      .get(id)
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (event) => this.populate(event),
        error: (err: unknown) => {
          if (err instanceof HttpErrorResponse && err.status === 404) {
            this.notify.error('That event no longer exists.');
            void this.router.navigateByUrl('/events');
          }
        },
      });
  }

  protected submit(): void {
    this.formError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const model = this.toWriteModel();
    const id = this.id();
    const request$ = id ? this.api.update(id, { ...model, rowVersion: this.rowVersion }) : this.api.create(model);

    this.saving.set(true);
    request$
      .pipe(
        finalize(() => this.saving.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          this.saved = true;
          this.notify.success(id ? 'Event updated.' : 'Event created.');
          void this.router.navigateByUrl('/events');
        },
        error: (err: unknown) => this.handleSaveError(err),
      });
  }

  protected hasError(control: keyof typeof this.form.controls, error: string): boolean {
    const c = this.form.controls[control];
    return c.hasError(error) && (c.touched || c.dirty);
  }

  private populate(event: EventDetail): void {
    this.rowVersion = event.rowVersion;
    this.audit.set({ createdAt: event.createdAt, createdBy: event.createdBy, updatedAt: event.updatedAt, updatedBy: event.updatedBy });
    this.form.reset({
      title: event.title,
      description: event.description ?? '',
      category: event.category,
      venue: event.venue,
      startsAt: toLocalInput(event.startsAt),
      endsAt: toLocalInput(event.endsAt),
      capacity: event.capacity,
      ticketPrice: event.ticketPrice,
      status: event.status,
    });
  }

  private toWriteModel(): EventWriteModel {
    const v = this.form.getRawValue();
    return {
      title: v.title.trim(),
      description: v.description.trim() || null,
      category: v.category.trim(),
      venue: v.venue.trim(),
      startsAt: new Date(v.startsAt).toISOString(),
      endsAt: new Date(v.endsAt).toISOString(),
      capacity: v.capacity ?? 0,
      ticketPrice: v.ticketPrice ?? 0,
      status: v.status,
    };
  }

  private handleSaveError(err: unknown): void {
    if (!(err instanceof HttpErrorResponse)) {
      this.formError.set('The event could not be saved.');
      return;
    }
    const problem = asProblem(err);
    switch (err.status) {
      case 400:
        // Map server validation messages onto matching controls; anything left over is shown at form level.
        for (const [field, messages] of Object.entries(problem?.errors ?? {})) {
          const control = this.form.get(field);
          if (control) {
            control.setErrors({ server: messages[0] });
            control.markAsTouched();
          } else {
            this.formError.set(messages[0] ?? 'Please correct the highlighted fields.');
          }
        }
        break;
      case 409:
        this.conflict.set(true);
        break;
      case 404:
        this.notify.error('That event no longer exists.');
        void this.router.navigateByUrl('/events');
        break;
      case 422:
        this.formError.set(problem?.detail ?? 'The event violates a business rule.');
        break;
      default:
        // 401/403/5xx/network are already reported by the global error interceptor.
        break;
    }
  }
}

/** ISO-8601 → value for <input type="datetime-local"> in the user's local time zone. */
function toLocalInput(iso: string): string {
  const d = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}
