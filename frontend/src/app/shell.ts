import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Auth } from './core/auth';

/** The signed-in frame: sidebar, role-aware navigation, and the routed page. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="shell">
      <aside class="sidebar">
        <div class="brand">
          <div class="brand-name">HR Management</div>
          <div class="brand-sub">ASP.NET Core 8 · Angular</div>
        </div>

        <nav class="nav">
          <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">
            Dashboard
          </a>
          <a routerLink="/employees" routerLinkActive="active">Employees</a>
          <a routerLink="/departments" routerLinkActive="active">Departments</a>

          <div class="nav-group-label">Me</div>
          <a routerLink="/leave" routerLinkActive="active">My leave</a>
          <a routerLink="/attendance" routerLinkActive="active">Attendance</a>

          <!-- Hidden for an Employee because the API would return 403 anyway. -->
          @if (auth.isPrivileged()) {
            <div class="nav-group-label">HR</div>
            <a routerLink="/approvals" routerLinkActive="active">Leave approvals</a>
          }
        </nav>

        <div class="sidebar-foot">
          <div class="who">
            <div class="who-email">{{ auth.session()?.email }}</div>
            <div>
              {{ auth.session()?.role }}
              @if (auth.session()?.employeeId) {
                · employee #{{ auth.session()!.employeeId }}
              }
            </div>
          </div>
          <button type="button" class="btn btn-sm" (click)="signOut()">Sign out</button>
        </div>
      </aside>

      <div class="main">
        <router-outlet />
      </div>
    </div>
  `,
})
export class Shell {
  protected readonly auth = inject(Auth);
  private readonly router = inject(Router);

  signOut(): void {
    this.auth.signOut();
    this.router.navigate(['/login']);
  }
}
