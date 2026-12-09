import { InjectionToken } from '@angular/core';

/** Runtime settings from /config.json (public file: never put secrets here). */
export interface AppConfig {
  appName: string;
  apiBaseUrl: string;
  /** The other SSO client (Event Management) used to demonstrate cross-app single sign-on. */
  otherAppUrl: string;
  auth: { issuer: string; clientId: string; scope: string };
}

export const APP_CONFIG = new InjectionToken<AppConfig>('APP_CONFIG');

export async function loadAppConfig(): Promise<AppConfig> {
  const response = await fetch('config.json', { cache: 'no-store' });
  if (!response.ok) {
    throw new Error(`Unable to load config.json (HTTP ${response.status}).`);
  }
  return (await response.json()) as AppConfig;
}
