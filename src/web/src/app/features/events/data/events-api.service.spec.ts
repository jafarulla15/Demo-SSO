import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { APP_CONFIG, AppConfig } from '@core/config/app-config';

import { EventsApiService } from './events-api.service';

describe('EventsApiService', () => {
  const config: AppConfig = {
    apiBaseUrl: 'https://api.test/api/v1',
    auth: { issuer: 'https://id.test/', clientId: 'spa', scope: 'openid' },
    currency: 'USD',
  };
  let service: EventsApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting(), { provide: APP_CONFIG, useValue: config }],
    });
    service = TestBed.inject(EventsApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('posts the grid block request to /events/search', () => {
    const request = { startRow: 0, endRow: 100, sortModel: [], filterModel: {}, quickSearch: 'summit' };

    service.search(request).subscribe((result) => expect(result.totalCount).toBe(0));

    const req = http.expectOne('https://api.test/api/v1/events/search');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush({ rows: [], totalCount: 0 });
  });

  it('encodes the id in item URLs', () => {
    service.delete('a/b').subscribe();

    const req = http.expectOne('https://api.test/api/v1/events/a%2Fb');
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });
});
