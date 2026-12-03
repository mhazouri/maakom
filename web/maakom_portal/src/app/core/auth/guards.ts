import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivateFn, Router } from '@angular/router';
import { NotificationCenter } from '../realtime/notification-center.service';
import { RealtimeService } from '../realtime/realtime.service';
import { AuthService } from './auth.service';
import { SessionService } from './session.service';

/** Requires an authenticated session and a loaded profile; starts real-time services once. */
export const authGuard: CanActivateFn = async (_route, state) => {
  // inject() is only valid synchronously, before the first await (NG0203 otherwise).
  const auth = inject(AuthService);
  const router = inject(Router);
  const session = inject(SessionService);
  const realtime = inject(RealtimeService);
  const notifications = inject(NotificationCenter);

  if (auth.initError()) return router.createUrlTree(['/welcome'], { queryParams: { error: 'auth' } });
  if (!auth.authenticated()) {
    if (auth.justLoggedOut) return router.createUrlTree(['/welcome']);
    auth.login(state.url);
    return false;
  }
  const me = await session.ensureLoaded();
  if (!me) return router.createUrlTree(['/welcome'], { queryParams: { error: 'profile' } });

  void realtime.start();
  notifications.start();

  const returnUrl = auth.consumeReturnUrl();
  if (returnUrl && returnUrl !== state.url) return router.parseUrl(returnUrl);
  return true;
};

/** Route data: `permissions` (any of) and/or `roles` (any of). */
export function isRouteAllowed(route: ActivatedRouteSnapshot, session: SessionService): boolean {
  const permissions = route.data['permissions'] as string[] | undefined;
  const roles = route.data['roles'] as string[] | undefined;
  if (permissions?.length && !session.hasAny(permissions)) return false;
  if (roles?.length && !session.hasRole(...roles)) return false;
  return true;
}

export const permissionGuard: CanActivateFn = (route) => {
  const session = inject(SessionService);
  return isRouteAllowed(route, session) ? true : inject(Router).createUrlTree(['/forbidden']);
};

/** `/` → the user's primary workspace. */
export const homeRedirectGuard: CanActivateFn = () => {
  const session = inject(SessionService);
  return inject(Router).parseUrl(session.home());
};
