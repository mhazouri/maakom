import { Injectable, inject, signal } from '@angular/core';
import { AuthConfig, OAuthService } from 'angular-oauth2-oidc';
import { filter } from 'rxjs';
import { RUNTIME_CONFIG, RuntimeConfig } from '../config/runtime-config';
import { I18nService } from '../i18n/i18n.service';

export const PORTAL_SCOPES = 'openid profile email roles offline_access Maakom';
const RETURN_URL_KEY = 'maakom.portal.returnUrl';
const LOGGED_OUT_KEY = 'maakom.portal.loggedOut';

/** Builds the angular-oauth2-oidc configuration (code flow + PKCE, refresh-token based renewal). Pure, unit tested. */
export function buildAuthConfig(cfg: RuntimeConfig, portalUrl: string): AuthConfig {
  return {
    issuer: cfg.issuer,
    clientId: cfg.clientId,
    redirectUri: portalUrl,
    postLogoutRedirectUri: portalUrl,
    responseType: 'code',
    scope: PORTAL_SCOPES,
    requireHttps: cfg.requireHttps,
    // OpenIddict publishes its issuer with a trailing slash; endpoint/issuer prefix checks are relaxed but the issuer itself is still verified.
    strictDiscoveryDocumentValidation: false,
    // Tokens come straight from the token endpoint over the back channel (code flow), so no at_hash validator is configured.
    disableAtHashCheck: true,
    useSilentRefresh: false,
    sessionChecksEnabled: false,
    clearHashAfterLogin: true,
    timeoutFactor: 0.75,
    showDebugInformation: false
  };
}

/** Wraps angular-oauth2-oidc: discovery, code exchange on return, refresh-token renewal and end-session logout. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly oauth = inject(OAuthService);
  private readonly cfg = inject(RUNTIME_CONFIG);
  private readonly i18n = inject(I18nService);

  readonly authenticated = signal(false);
  readonly initError = signal<string | null>(null);

  get portalUrl(): string {
    return new URL('./', document.baseURI).toString();
  }

  async init(): Promise<void> {
    this.oauth.configure(buildAuthConfig(this.cfg, this.portalUrl));
    this.oauth.events.pipe(filter((e) => e.type === 'token_received' || e.type === 'token_refreshed')).subscribe(() =>
      this.authenticated.set(this.oauth.hasValidAccessToken())
    );
    this.oauth.events.pipe(filter((e) => e.type === 'token_refresh_error' || e.type === 'session_terminated')).subscribe(() => {
      this.authenticated.set(false);
    });

    try {
      await this.oauth.loadDiscoveryDocumentAndTryLogin();
    } catch (error) {
      console.error('OIDC initialisation failed', error);
      this.initError.set(error instanceof Error ? error.message : String((error as { type?: string })?.type ?? error));
      return;
    }

    if (!this.oauth.hasValidAccessToken() && this.oauth.getRefreshToken()) {
      try {
        await this.oauth.refreshToken();
      } catch {
        /* refresh token expired – a new interactive sign-in is needed */
      }
    }
    const ok = this.oauth.hasValidAccessToken();
    this.authenticated.set(ok);
    if (ok) {
      sessionStorage.removeItem(LOGGED_OUT_KEY);
      this.oauth.setupAutomaticSilentRefresh();
    }
  }

  get accessToken(): string {
    return this.oauth.getAccessToken();
  }

  /** Called after a successful code exchange: the original deep link (if any). */
  consumeReturnUrl(): string | null {
    const url = sessionStorage.getItem(RETURN_URL_KEY);
    sessionStorage.removeItem(RETURN_URL_KEY);
    return url && url.startsWith('/') && !url.startsWith('//') ? url : null;
  }

  get justLoggedOut(): boolean {
    return sessionStorage.getItem(LOGGED_OUT_KEY) === '1';
  }

  /** Redirects to the server-rendered sign-in page (OIDC authorize endpoint). */
  login(returnUrl?: string): void {
    if (returnUrl && returnUrl !== '/' && !returnUrl.startsWith('/welcome')) sessionStorage.setItem(RETURN_URL_KEY, returnUrl);
    sessionStorage.removeItem(LOGGED_OUT_KEY);
    this.oauth.customQueryParams = { ui_locales: this.i18n.lang() };
    this.oauth.initCodeFlow();
  }

  async refresh(): Promise<boolean> {
    if (!this.oauth.getRefreshToken()) return false;
    try {
      await this.oauth.refreshToken();
      return this.oauth.hasValidAccessToken();
    } catch {
      return false;
    }
  }

  /** End-session logout (id_token_hint + post_logout_redirect_uri). */
  logout(): void {
    sessionStorage.setItem(LOGGED_OUT_KEY, '1');
    this.authenticated.set(false);
    this.oauth.logOut();
  }
}
