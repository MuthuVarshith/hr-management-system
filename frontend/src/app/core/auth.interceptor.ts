import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { Auth } from './auth';

/**
 * Attaches the bearer token and handles the one response every page would otherwise repeat:
 * a 401 means the token is gone or expired, so clear it and show the sign-in page.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(Auth);
  const router = inject(Router);

  const token = auth.currentToken();
  const request = token
    ? req.clone({ headers: req.headers.set('Authorization', `Bearer ${token}`) })
    : req;

  return next(request).pipe(
    catchError((error: unknown) => {
      // The login call's own 401 is a wrong password, not an expired session; leave it to the
      // sign-in page to report.
      const isLogin = req.url.endsWith('/api/auth/login');

      if (error instanceof HttpErrorResponse && error.status === 401 && !isLogin) {
        auth.signOut();
        router.navigate(['/login']);
      }

      return throwError(() => error);
    }),
  );
};
