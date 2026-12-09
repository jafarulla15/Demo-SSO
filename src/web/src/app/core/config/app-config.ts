import { InjectionToken } from '@angular/core';

/**
 * Runtime configuration loaded from `/config.json` before bootstrap (see main.ts).
 * Build once, deploy anywhere: each environment serves its own config.json. Never put secrets here —
 * the file is public.
 */
export interface AppConfig {
  /** Base URL of the Event Management API including version, e.g. https://api.example.com/api/v1 */
  apiBaseUrl: string;
  auth: {
    /** OIDC issuer. Must match the IdP's `issuer` exactly, including the trailing slash. */
    issuer: string;
    clientId: string;
    scope: string;
  };
  /** ISO 4217 code used to display ticket prices. */
  currency: string;
}

export const APP_CONFIG = new InjectionToken<AppConfig>('APP_CONFIG');

export async function loadAppConfig(): Promise<AppConfig> {
  const response = await fetch('config.json', { cache: 'no-store' });
  if (!response.ok) {
    throw new Error(`Unable to load config.json (HTTP ${response.status}).`);
  }
  const config = (await response.json()) as AppConfig;
  if (!config.apiBaseUrl || !config.auth?.issuer || !config.auth?.clientId) {
    throw new Error('config.json is missing required settings (apiBaseUrl, auth.issuer, auth.clientId).');
  }
  return config;
}
