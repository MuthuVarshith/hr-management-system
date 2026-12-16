import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Auth } from './auth';
import { UserRole } from './types';

/**
 * Keeps anonymous users off a page. This is a convenience, not a security boundary: the API
 * authorises every request itself, so a guard only avoids landing on a page that would fail.
 */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(Auth);
  const router = inject(Router);

  if (auth.isSignedIn()) return true;

  // Remember where they were headed so sign-in can send them back.
  return router.createUrlTree(['/login'], { queryParams: { next: state.url } });
};

export function roleGuard(...roles: UserRole[]): CanActivateFn {
  return () => {
    const auth = inject(Auth);
    const router = inject(Router);

    const role = auth.session()?.role;
    if (role && roles.includes(role)) return true;

    return router.createUrlTree([auth.isSignedIn() ? '/' : '/login']);
  };
}
