import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { APP_CONFIG } from '@core/config/app-config';

import {
  EventDetail,
  EventListItem,
  EventUpdateModel,
  EventWriteModel,
  GridRequest,
  GridResult,
} from './event.models';

/** Typed client for /api/v1/events. The only place in the app that knows these URLs. */
@Injectable({ providedIn: 'root' })
export class EventsApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${inject(APP_CONFIG).apiBaseUrl}/events`;

  search(request: GridRequest): Observable<GridResult<EventListItem>> {
    return this.http.post<GridResult<EventListItem>>(`${this.baseUrl}/search`, request);
  }

  get(id: string): Observable<EventDetail> {
    return this.http.get<EventDetail>(`${this.baseUrl}/${encodeURIComponent(id)}`);
  }

  create(model: EventWriteModel): Observable<EventDetail> {
    return this.http.post<EventDetail>(this.baseUrl, model);
  }

  update(id: string, model: EventUpdateModel): Observable<EventDetail> {
    return this.http.put<EventDetail>(`${this.baseUrl}/${encodeURIComponent(id)}`, model);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${encodeURIComponent(id)}`);
  }
}
