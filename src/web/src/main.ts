import { bootstrapApplication } from '@angular/platform-browser';

import { AppComponent } from './app/app.component';
import { buildAppConfig } from './app/app.config';
import { loadAppConfig } from './app/core/config/app-config';

loadAppConfig()
  .then((config) => bootstrapApplication(AppComponent, buildAppConfig(config)))
  .catch((err: unknown) => {
    console.error(err);
    document.body.textContent = 'The application failed to start. Please try again later.';
  });
