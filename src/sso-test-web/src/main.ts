import { bootstrapApplication } from '@angular/platform-browser';

import { App } from './app/app';
import { buildAppConfig } from './app/app.config';
import { loadAppConfig } from './app/core/config';

loadAppConfig()
  .then((config) => bootstrapApplication(App, buildAppConfig(config)))
  .catch((err: unknown) => {
    console.error(err);
    document.body.textContent = 'The application failed to start.';
  });
