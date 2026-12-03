import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { NotificationCenter } from '../realtime/notification-center.service';
import { RealtimeService } from '../realtime/realtime.service';
import { AuthService } from './auth.service';
import { authGuard } from './guards';
import { SessionService } from './session.service';

/**
 * Regression: the guard awaits the profile and then starts the real-time services. Resolving those services with
 * inject() after the await threw NG0203 in the browser and left the portal blank after sign-in.
 */
describe('authGuard', () => {
  const realtimeStart = vi.fn(async () => undefined);
  const notificationsStart = vi.fn();

  function setup(opts: { authenticated: boolean; profile: object | null; returnUrl?: string | null }) {
    const login = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            initError: signal<string | null>(null),
            authenticated: signal(opts.authenticated),
            justLoggedOut: false,
            login,
            consumeReturnUrl: () => opts.returnUrl ?? null
          }
        },
        // A real asynchronous boundary, as in the browser (profile loaded over HTTP).
        { provide: SessionService, useValue: { ensureLoaded: () => new Promise((r) => setTimeout(() => r(opts.profile), 1)) } },
        { provide: RealtimeService, useValue: { start: realtimeStart } },
        { provide: NotificationCenter, useValue: { start: notificationsStart } }
      ]
    });
    return { login };
  }

  const run = (url = '/operations') =>
    TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot)
    ) as Promise<boolean | UrlTree>;

  beforeEach(() => {
    realtimeStart.mockClear();
    notificationsStart.mockClear();
  });

  it('allows a signed-in user after the profile loads and starts real-time services (no NG0203)', async () => {
    setup({ authenticated: true, profile: { userName: 'ops.officer' } });
    await expect(run()).resolves.toBe(true);
    expect(realtimeStart).toHaveBeenCalledTimes(1);
    expect(notificationsStart).toHaveBeenCalledTimes(1);
  });

  it('redirects to the stored return URL after sign-in', async () => {
    setup({ authenticated: true, profile: { userName: 'ops.officer' }, returnUrl: '/operations/inbox' });
    const result = await run('/');
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/operations/inbox');
  });

  it('starts the sign-in flow when not authenticated', async () => {
    const { login } = setup({ authenticated: false, profile: null });
    await expect(run('/governance')).resolves.toBe(false);
    expect(login).toHaveBeenCalledWith('/governance');
    expect(realtimeStart).not.toHaveBeenCalled();
  });

  it('sends the user to the welcome page when the profile cannot be loaded', async () => {
    setup({ authenticated: true, profile: null });
    const result = await run();
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/welcome?error=profile');
  });
});
