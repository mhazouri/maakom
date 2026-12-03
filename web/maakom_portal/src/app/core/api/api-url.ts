import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { RUNTIME_CONFIG } from '../config/runtime-config';

export type QueryValue = string | number | boolean | null | undefined;

/** Builds absolute API URLs from the runtime configuration and strips empty query values. */
@Injectable({ providedIn: 'root' })
export class ApiUrl {
  private readonly cfg = inject(RUNTIME_CONFIG);

  get base(): string {
    return this.cfg.apiBaseUrl;
  }

  url(path: string): string {
    return `${this.cfg.apiBaseUrl}${path.startsWith('/') ? path : `/${path}`}`;
  }

  /**
   * True when a request targets our application API (`/api/…`). The bearer header is only ever sent there – never to the
   * OIDC endpoints (`/connect/*`, `/.well-known/*`) or third parties (map tiles).
   */
  isApiRequest(url: string): boolean {
    if (url.startsWith('/api/')) return true;
    return url.startsWith(`${this.cfg.apiBaseUrl}/api/`);
  }
}

export function toParams(query: Record<string, QueryValue> | object | null | undefined): HttpParams {
  let params = new HttpParams();
  if (!query) return params;
  for (const [key, value] of Object.entries(query as Record<string, QueryValue>)) {
    if (value === null || value === undefined || value === '') continue;
    params = params.set(key, String(value));
  }
  return params;
}
