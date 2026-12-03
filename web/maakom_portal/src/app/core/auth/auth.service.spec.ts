import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { OAuthService } from 'angular-oauth2-oidc';
import { Subject } from 'rxjs';
import { RUNTIME_CONFIG, resolveRuntimeConfig } from '../config/runtime-config';
import { I18nService } from '../i18n/i18n.service';
import { AuthService, PORTAL_SCOPES, buildAuthConfig } from './auth.service';
import { SessionService } from './session.service';
import { isNavItemVisible, visibleNavigation } from '../nav/navigation';

describe('buildAuthConfig', () => {
  const cfg = resolveRuntimeConfig({ apiBaseUrl: 'http://localhost:5080', authority: 'http://localhost:5080' }, 'http://localhost:4200');
  const auth = buildAuthConfig(cfg, 'http://localhost:4200/portal/');

  it('uses the authorization code flow with PKCE against the OpenIddict issuer', () => {
    expect(auth.responseType).toBe('code');
    expect(auth.issuer).toBe('http://localhost:5080/');
    expect(auth.clientId).toBe('Maakom_Portal');
  });

  it('requests the API scope and offline_access (refresh-token based silent renewal)', () => {
    expect(PORTAL_SCOPES.split(' ')).toEqual(expect.arrayContaining(['openid', 'profile', 'roles', 'offline_access', 'Maakom']));
    expect(auth.scope).toBe(PORTAL_SCOPES);
    expect(auth.useSilentRefresh).toBe(false);
  });

  it('redirects back to (and logs out to) the registered /portal/ URI and allows http only for localhost', () => {
    expect(auth.redirectUri).toBe('http://localhost:4200/portal/');
    expect(auth.postLogoutRedirectUri).toBe('http://localhost:4200/portal/');
    expect(auth.requireHttps).toBe('remoteOnly');
    expect(auth.strictDiscoveryDocumentValidation).toBe(false);
  });
});

describe('AuthService', () => {
  let oauth: { initCodeFlow: ReturnType<typeof vi.fn>; customQueryParams: object; logOut: ReturnType<typeof vi.fn>; events: Subject<unknown>; getAccessToken: () => string };

  beforeEach(() => {
    sessionStorage.clear();
    oauth = { initCodeFlow: vi.fn(), customQueryParams: {}, logOut: vi.fn(), events: new Subject(), getAccessToken: () => 'abc' };
    TestBed.configureTestingModule({
      providers: [
        { provide: OAuthService, useValue: oauth },
        { provide: RUNTIME_CONFIG, useValue: resolveRuntimeConfig({}, 'http://localhost:4200') }
      ]
    });
  });

  it('starts the code flow with the current UI language and remembers the deep link', () => {
    const i18n = TestBed.inject(I18nService);
    i18n.lang.set('ar');
    const auth = TestBed.inject(AuthService);
    auth.login('/cases/123');
    expect(oauth.customQueryParams).toEqual({ ui_locales: 'ar' });
    expect(oauth.initCodeFlow).toHaveBeenCalled();
    expect(auth.consumeReturnUrl()).toBe('/cases/123');
    expect(auth.consumeReturnUrl()).toBeNull();
  });

  it('never returns an off-site (protocol-relative) return URL', () => {
    sessionStorage.setItem('maakom.portal.returnUrl', '//evil.example/x');
    expect(TestBed.inject(AuthService).consumeReturnUrl()).toBeNull();
  });

  it('logs out through the end-session endpoint and lands on the welcome page next time', () => {
    const auth = TestBed.inject(AuthService);
    auth.logout();
    expect(oauth.logOut).toHaveBeenCalled();
    expect(auth.justLoggedOut).toBe(true);
    expect(auth.accessToken).toBe('abc');
  });
});

describe('navigation filtering by granted permissions', () => {
  const access = (perms: string[], roles: string[]) => ({
    hasAny: (p?: readonly string[] | null) => !p || p.length === 0 || p.some((x) => perms.includes(x)),
    hasRole: (...r: string[]) => r.some((x) => roles.includes(x))
  });

  it('shows only the operations workspace to an operations officer', () => {
    const nav = visibleNavigation(
      access(['Maakom.Cases', 'Maakom.Cases.Create', 'Maakom.Cases.Acknowledge', 'Maakom.Cases.ViewInternal', 'Maakom.Dashboards.Operations', 'Maakom.Evacuation'], ['OperationsOfficer'])
    );
    expect(nav.map((s) => s.id)).toEqual(['operations', 'evacuation']);
    expect(nav[0]!.items.map((i) => i.route)).toEqual(['/operations', '/operations/inbox', '/operations/new-case']);
  });

  it('hides administration and simulator from everyone except the system administrator', () => {
    const insurer = visibleNavigation(access(['Maakom.Cases', 'Maakom.Insurance', 'Maakom.Dashboards.Insurance'], ['InsuranceOfficer']));
    expect(insurer.map((s) => s.id)).toEqual(['insurance']);
    const admin = visibleNavigation(access(['Maakom.Admin', 'Maakom.Admin.Users', 'Maakom.Simulator'], ['SystemAdministrator']));
    expect(admin.map((s) => s.id)).toEqual(['admin', 'demo']);
  });

  it('requires both permission and role filters when an item declares them', () => {
    const item = { label: 'x', icon: 'x', route: '/x', permissions: ['A'], roles: ['R'] };
    expect(isNavItemVisible(item, access(['A'], []))).toBe(false);
    expect(isNavItemVisible(item, access(['A'], ['R']))).toBe(true);
  });
});

describe('SessionService', () => {
  it('maps the primary workspace to its home route and checks permissions', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), { provide: RUNTIME_CONFIG, useValue: resolveRuntimeConfig({}, 'http://h') }] });
    const s = TestBed.inject(SessionService);
    s.me.set({
      userId: 'u',
      name: 'Reem Al-Otaibi',
      roles: ['OperationsOfficer'],
      grantedPermissions: ['Maakom.Cases', 'Maakom.Cases.Acknowledge'],
      jurisdictionCountries: [],
      primaryWorkspace: 'insurance',
      demoMode: true
    });
    expect(s.home()).toBe('/insurance');
    expect(s.has('Maakom.Cases.Acknowledge')).toBe(true);
    expect(s.hasAny(['Maakom.Admin', 'Maakom.Cases'])).toBe(true);
    expect(s.hasAny(['Maakom.Admin'])).toBe(false);
    expect(s.hasRole('OperationsOfficer')).toBe(true);
    expect(s.initials()).toBe('RA');
  });
});
