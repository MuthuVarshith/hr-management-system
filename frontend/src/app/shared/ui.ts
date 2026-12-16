import { Component, Input, input } from '@angular/core';
import { ApiFailure } from '../core/errors';
import { AttendanceStatus, EmployeeStatus, LeaveStatus } from '../core/types';

/** Renders whatever the API said went wrong, including a 400's field errors and the trace id. */
@Component({
  selector: 'app-error-box',
  template: `
    @if (failure()) {
      <div class="alert alert-error" role="alert">
        <div>{{ failure()!.message }}</div>
        @if (failure()!.details.length > 1) {
          <ul>
            @for (line of failure()!.details; track line) {
              <li>{{ line }}</li>
            }
          </ul>
        }
        <!-- Quoting this back is what makes a bug report findable in the API logs. -->
        @if (failure()!.traceId) {
          <div class="alert-trace">Trace: {{ failure()!.traceId }}</div>
        }
      </div>
    }
  `,
})
export class ErrorBox {
  readonly failure = input<ApiFailure | null>(null);
}

@Component({
  selector: 'app-loading',
  template: `
    <div class="skeleton-rows" aria-busy="true" aria-label="Loading">
      @for (row of rows(); track $index) {
        <div class="skeleton" [style.width.%]="100 - $index * 8"></div>
      }
    </div>
  `,
})
export class Loading {
  readonly count = input(4);
  rows(): number[] {
    return Array.from({ length: this.count() }, (_, i) => i);
  }
}

@Component({
  selector: 'app-empty',
  template: `
    <div class="empty">
      <div class="empty-title">{{ title() }}</div>
      @if (hint()) {
        <div>{{ hint() }}</div>
      }
    </div>
  `,
})
export class Empty {
  readonly title = input.required<string>();
  readonly hint = input<string | undefined>(undefined);
}

@Component({
  selector: 'app-stat',
  template: `
    <div class="card stat">
      <div class="stat-label">{{ label() }}</div>
      <div class="stat-value">{{ value() }}</div>
      @if (note()) {
        <div class="stat-note">{{ note() }}</div>
      }
    </div>
  `,
})
export class Stat {
  readonly label = input.required<string>();
  readonly value = input.required<string | number>();
  readonly note = input<string | undefined>(undefined);
}

const TONES: Record<string, string> = {
  Approved: 'badge-ok',
  Pending: 'badge-warn',
  Rejected: 'badge-danger',
  Cancelled: 'badge-neutral',
  Active: 'badge-ok',
  Probation: 'badge-accent',
  Resigned: 'badge-neutral',
  Terminated: 'badge-danger',
  Present: 'badge-ok',
  Late: 'badge-warn',
  HalfDay: 'badge-accent',
  Absent: 'badge-danger',
};

@Component({
  selector: 'app-status',
  template: `<span class="badge" [class]="'badge ' + tone()">{{ label() }}</span>`,
})
export class StatusBadge {
  @Input({ required: true }) status!: LeaveStatus | EmployeeStatus | AttendanceStatus;

  tone(): string {
    return TONES[this.status] ?? 'badge-neutral';
  }

  /** "HalfDay" reads badly in a table; everything else is already one word. */
  label(): string {
    return this.status === 'HalfDay' ? 'Half day' : this.status;
  }
}

@Component({
  selector: 'app-page-header',
  template: `
    <header class="topbar">
      <h1>{{ title() }}</h1>
      @if (description()) {
        <p>{{ description() }}</p>
      }
    </header>
  `,
})
export class PageHeader {
  readonly title = input.required<string>();
  readonly description = input<string | undefined>(undefined);
}
