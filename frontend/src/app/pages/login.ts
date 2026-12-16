import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { ActionState } from '../core/async-state';
import { Auth } from '../core/auth';
import { ErrorBox } from '../shared/ui';

@Component({
  selector: 'app-login',
  imports: [FormsModule, ErrorBox],
  template: `
    <div class="login-page">
      <div class="card login-card">
        <div class="login-head">
          <h1>Sign in</h1>
          <p>HR Management</p>
        </div>

        <form class="login-body" (ngSubmit)="submit()">
          <app-error-box [failure]="state.error()" />

          <div class="field">
            <label for="email">Email</label>
            <input
              id="email"
              name="email"
              type="email"
              autocomplete="username"
              required
              [(ngModel)]="email"
            />
          </div>

          <div class="field">
            <label for="password">Password</label>
            <input
              id="password"
              name="password"
              type="password"
              autocomplete="current-password"
              required
              [(ngModel)]="password"
            />
          </div>

          <button type="submit" class="btn btn-primary" [disabled]="state.busy()">
            {{ state.busy() ? 'Signing in…' : 'Sign in' }}
          </button>

          <div class="login-tip">
            In Development the API prints a generated admin password once at startup, as
            <code>[dev] Seeded admin: …</code>. Copy it from the API console.
          </div>
        </form>
      </div>
    </div>
  `,
})
export class Login {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected email = '';
  protected password = '';
  protected readonly state = new ActionState();

  constructor() {
    // Already signed in: skip the form rather than letting someone log in twice.
    if (this.auth.isSignedIn()) this.router.navigate(['/']);
  }

  submit(): void {
    // The API returns the same message for an unknown email as for a wrong password, so it is
    // shown as-is rather than guessing which field was at fault.
    this.state.run(this.auth.signIn(this.email, this.password), () => {
      const next = this.route.snapshot.queryParamMap.get('next') ?? '/';
      this.router.navigateByUrl(next);
    });
  }
}
