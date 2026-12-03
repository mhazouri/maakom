import { InjectionToken } from '@angular/core';

/** Shape of `assets/config.json` (empty strings mean "same origin as the portal"). */
export interface RawRuntimeConfig {
  apiBaseUrl?: string;
  authority?: string;
  clientId?: string;
  /** Optional explicit issuer (defaults to `authority + '/'`, matching OpenIddict's issuer format). */
  issuer?: string;
  /** Optional override; by default HTTPS is required except for localhost. */
  requireHttps?: boolean;
}

export interface RuntimeConfig {
  apiBaseUrl: string;
  authority: string;
  issuer: string;
  clientId: string;
  requireHttps: boolean | 'remoteOnly';
}

export const RUNTIME_CONFIG = new InjectionToken<RuntimeConfig>('RUNTIME_CONFIG');

const stripTrailingSlash = (value: string): string => value.replace(/\/+$/, '');

/** Normalises the raw runtime configuration. Pure function (unit tested). */
export function resolveRuntimeConfig(raw: RawRuntimeConfig | null | undefined, origin: string): RuntimeConfig {
  const cfg = raw ?? {};
  const apiBaseUrl = stripTrailingSlash((cfg.apiBaseUrl ?? '').trim() || origin);
  const authority = stripTrailingSlash((cfg.authority ?? '').trim() || origin);
  const issuer = (cfg.issuer ?? '').trim() || `${authority}/`;
  return {
    apiBaseUrl,
    authority,
    issuer,
    clientId: (cfg.clientId ?? '').trim() || 'Maakom_Portal',
    requireHttps: typeof cfg.requireHttps === 'boolean' ? cfg.requireHttps : 'remoteOnly'
  };
}

/** Loads `assets/config.json` relative to the document base (works under `/portal/`). */
export async function loadRuntimeConfig(
  fetchFn: typeof fetch = fetch,
  baseUri: string = document.baseURI,
  origin: string = window.location.origin
): Promise<RuntimeConfig> {
  const url = new URL('assets/config.json', baseUri).toString();
  const response = await fetchFn(url, { cache: 'no-store' });
  if (!response.ok) {
    throw new Error(`Unable to load runtime configuration (${response.status}) from ${url}`);
  }
  const raw = (await response.json()) as RawRuntimeConfig;
  return resolveRuntimeConfig(raw, origin);
}
