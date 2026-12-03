import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Subject, catchError, throwError } from 'rxjs';
import { ApiUrl } from '../api/api-url';
import { AuthService } from '../auth/auth.service';
import { I18nService } from '../i18n/i18n.service';
import { ToastService } from '../ui/toast.service';

/** Set to true on a request to suppress the global error toast (the caller renders the error itself). */
export const SILENT_ERRORS = new HttpContextToken<boolean>(() => false);

/** Emits when the server answers 409 (stale data / invalid transition) so open views can reload. */
@Injectable({ providedIn: 'root' })
export class ConflictBus {
  readonly conflicts$ = new Subject<string>();
}

/** Adds `Authorization: Bearer …` (only for our API) and `Accept-Language`. */
export const authHeadersInterceptor: HttpInterceptorFn = (req, next) => {
  const api = inject(ApiUrl);
  if (!api.isApiRequest(req.url)) return next(req);
  const auth = inject(AuthService);
  const i18n = inject(I18nService);
  const headers: Record<string, string> = { 'Accept-Language': i18n.lang() };
  const token = auth.accessToken;
  if (token) headers['Authorization'] = `Bearer ${token}`;
  return next(req.clone({ setHeaders: headers }));
};

interface AbpErrorBody {
  error?: { code?: string; message?: string; details?: string; validationErrors?: { message?: string; members?: string[] }[] };
}

/** Extracts the localised ABP error message (supports Blob bodies from file downloads). Pure, unit tested. */
export function abpErrorMessage(error: unknown): string | null {
  const body = (error as HttpErrorResponse)?.error as AbpErrorBody | string | null | undefined;
  if (!body) return null;
  if (typeof body === 'string') {
    try {
      return abpErrorMessage({ error: JSON.parse(body) });
    } catch {
      return null;
    }
  }
  const e = body.error;
  if (!e) return null;
  const validation = (e.validationErrors ?? []).map((v) => v.message).filter(Boolean);
  if (validation.length) return `${e.message ?? ''}${e.message ? ' ' : ''}${validation.join(' ')}`.trim();
  return e.message ?? e.details ?? null;
}

/** Global error handling: toast with the ABP message; 409 → "data changed" + reload broadcast; 401 → re-authenticate. */
export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const api = inject(ApiUrl);
  const toasts = inject(ToastService);
  const i18n = inject(I18nService);
  const auth = inject(AuthService);
  const conflicts = inject(ConflictBus);
  const silent = req.context.get(SILENT_ERRORS);

  return next(req).pipe(
    catchError((err: unknown) => {
      if (!(err instanceof HttpErrorResponse) || !api.isApiRequest(req.url)) return throwError(() => err);
      const message = abpErrorMessage(err);
      if (err.status === 409) {
        conflicts.conflicts$.next(req.url);
        if (!silent) toasts.warning(i18n.t('errors.conflictTitle'), i18n.t('errors.conflict'));
      } else if (err.status === 401) {
        if (!silent) toasts.warning(i18n.t('errors.sessionExpired'));
        void auth.refresh().then((ok) => {
          if (!ok) auth.login(window.location.pathname.replace(/^\/portal/, '') || '/');
        });
      } else if (err.status === 404 && req.method === 'GET') {
        // Not found (or outside the caller's scope): views render a dedicated empty state.
      } else if (!silent) {
        const title =
          err.status === 0
            ? i18n.t('errors.network')
            : err.status === 403
              ? i18n.t('errors.forbidden')
              : err.status === 429
                ? i18n.t('errors.rateLimited')
                : err.status >= 500
                  ? i18n.t('errors.server')
                  : i18n.t('errors.requestFailed');
        toasts.error(title, message ?? undefined);
      }
      return throwError(() => err);
    })
  );
};
