import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { AuthResponse, UserRole } from './types';

const TOKEN_KEY = 'hr.token';

export interface Session {
  email: string;
  role: UserRole;
  employeeId: number | null;
}

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly http = inject(HttpClient);

  /**
   * sessionStorage, not localStorage: the token dies with the tab. Either is readable by
   * injected script, so neither is proof against XSS - this is the narrower blast radius of
   * the two. An httpOnly cookie would be the real fix.
   */
  private readonly token = signal<string | null>(sessionStorage.getItem(TOKEN_KEY));

  /** Derived from the token, so the two can never disagree. */
  readonly session = computed<Session | null>(() => {
    const value = this.token();
    return value ? readSession(value) : null;
  });

  readonly isSignedIn = computed(() => this.session() !== null);

  /** HR and Admin are the roles allowed to act on other people's records. */
  readonly isPrivileged = computed(() => {
    const role = this.session()?.role;
    return role === 'HR' || role === 'Admin';
  });

  currentToken(): string | null {
    return this.token();
  }

  signIn(email: string, password: string): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>('/api/auth/login', { email, password })
      .pipe(tap((response) => this.setToken(response.token)));
  }

  signOut(): void {
    sessionStorage.removeItem(TOKEN_KEY);
    this.token.set(null);
  }

  private setToken(value: string): void {
    sessionStorage.setItem(TOKEN_KEY, value);
    this.token.set(value);
  }
}

/**
 * Reads the claims out of a JWT payload without verifying it. That is safe here because nothing
 * is trusted on the strength of it: the claims only decide what to render. The API verifies the
 * signature on every request and is the real authority.
 */
function readSession(token: string): Session | null {
  try {
    const payload = token.split('.')[1];
    if (!payload) return null;

    const claims = JSON.parse(
      atob(payload.replace(/-/g, '+').replace(/_/g, '/')),
    ) as Record<string, string>;

    const role =
      claims['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] ?? claims['role'];
    const email =
      claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress'] ??
      claims['email'];

    if (!role || !email) return null;

    // exp is in seconds; a token already past it counts as absent rather than signed in.
    const exp = Number(claims['exp']);
    if (Number.isFinite(exp) && exp * 1000 < Date.now()) return null;

    const employeeId = claims['employeeId'];

    return {
      email,
      role: role as UserRole,
      employeeId: employeeId ? Number(employeeId) : null,
    };
  } catch {
    return null;
  }
}
