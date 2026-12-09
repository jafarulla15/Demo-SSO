/** Mirrors EventManagement.Domain.Events.EventStatus (serialised as string). */
export const EVENT_STATUSES = ['Draft', 'Published', 'Cancelled', 'Completed'] as const;
export type EventStatus = (typeof EVENT_STATUSES)[number];

export const SUGGESTED_CATEGORIES = ['Conference', 'Workshop', 'Meetup', 'Webinar', 'Training', 'Social'] as const;

/** Row returned by POST /events/search (no description). */
export interface EventListItem {
  id: string;
  title: string;
  category: string;
  venue: string;
  startsAt: string;
  endsAt: string;
  capacity: number;
  ticketPrice: number;
  status: EventStatus;
  updatedAt: string | null;
  updatedBy: string | null;
}

/** Full event returned by GET/POST/PUT. */
export interface EventDetail extends Omit<EventListItem, 'updatedAt' | 'updatedBy'> {
  description: string | null;
  createdAt: string;
  createdBy: string;
  updatedAt: string | null;
  updatedBy: string | null;
  /** Base64 SQL Server rowversion; send back unchanged on update for optimistic concurrency. */
  rowVersion: string;
}

export interface EventWriteModel {
  title: string;
  description: string | null;
  category: string;
  venue: string;
  startsAt: string;
  endsAt: string;
  capacity: number;
  ticketPrice: number;
  status: EventStatus;
}

export interface EventUpdateModel extends EventWriteModel {
  rowVersion: string;
}

/** AG Grid infinite-row-model block request, as accepted by the API. */
export interface GridRequest {
  startRow: number;
  endRow: number;
  sortModel: { colId: string; sort: 'asc' | 'desc' }[];
  filterModel: Record<string, unknown>;
  quickSearch: string | null;
}

export interface GridResult<T> {
  rows: T[];
  totalCount: number;
}
