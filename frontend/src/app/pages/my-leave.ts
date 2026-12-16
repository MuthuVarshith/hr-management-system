import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActionState, AsyncState } from '../core/async-state';
import { Auth } from '../core/auth';
import { LeaveApi } from '../core/api';
import { LeaveBalanceResponse, LeaveRequestResponse, LeaveType } from '../core/types';
import { DayPipe, today } from '../shared/format';
import { Empty, ErrorBox, Loading, PageHeader, Stat, StatusBadge } from '../shared/ui';

const LEAVE_TYPES: LeaveType[] = ['Annual', 'Sick', 'Casual', 'Unpaid'];

/** Mirrors LeaveRequest.WorkingDays so the form can show the cost before anything is submitted. */
function workingDaysBetween(start: string, end: string, isHalfDay: boolean): number {
  if (isHalfDay) return 0.5;
  if (!start || !end) return 0;

  const from = new Date(`${start}T00:00:00`);
  const to = new Date(`${end}T00:00:00`);
  if (Number.isNaN(from.getTime()) || Number.isNaN(to.getTime()) || to < from) return 0;

  let days = 0;
  for (const d = new Date(from); d <= to; d.setDate(d.getDate() + 1)) {
    if (d.getDay() !== 0 && d.getDay() !== 6) days++;
  }
  return days;
}

@Component({
  selector: 'app-my-leave',
  imports: [FormsModule, PageHeader, Stat, StatusBadge, ErrorBox, Loading, Empty, DayPipe],
  template: `
    <app-page-header title="My leave" description="Apply for leave and track your balances." />

    <div class="content stack">
      @if (!linked) {
        <section class="card">
          <header class="card-head"><h2>No employee record</h2></header>
          <app-empty
            title="This account is not linked to an employee"
            hint="Only accounts tied to a personnel record can apply for leave."
          />
        </section>
      } @else {
        <div class="grid grid-stats">
          @if (balances.initialising()) {
            <div class="card"><app-loading [count]="2" /></div>
          } @else {
            @for (b of balances.value() ?? []; track b.leaveType) {
              <app-stat
                [label]="b.leaveType + ' leave'"
                [value]="b.remainingDays"
                [note]="b.usedDays + ' of ' + b.entitledDays + ' days used'"
              />
            }
          }
        </div>

        <section class="card">
          <header class="card-head"><h2>Apply for leave</h2></header>
          <form class="card-body stack" (ngSubmit)="apply()">
            <app-error-box [failure]="applying.error()" />
            @if (applying.succeeded()) {
              <div class="alert alert-ok">Request submitted and awaiting approval.</div>
            }

            <div class="row" style="align-items: flex-start">
              <div class="field field-inline">
                <label for="leaveType">Type</label>
                <select id="leaveType" name="leaveType" [(ngModel)]="leaveType">
                  @for (t of types; track t) {
                    <option [ngValue]="t">{{ t }}</option>
                  }
                </select>
                @if (leaveType === 'Unpaid') {
                  <div class="hint">Unpaid leave is not checked against a balance.</div>
                }
              </div>

              <div class="field field-inline">
                <label for="startDate">From</label>
                <input
                  id="startDate"
                  name="startDate"
                  type="date"
                  required
                  [ngModel]="startDate"
                  (ngModelChange)="onStartChange($event)"
                />
              </div>

              <div class="field field-inline">
                <label for="endDate">To</label>
                <input
                  id="endDate"
                  name="endDate"
                  type="date"
                  required
                  [disabled]="isHalfDay"
                  [min]="startDate"
                  [(ngModel)]="endDate"
                />
              </div>
            </div>

            <div class="checkbox-row">
              <input
                id="isHalfDay"
                name="isHalfDay"
                type="checkbox"
                [ngModel]="isHalfDay"
                (ngModelChange)="onHalfDayChange($event)"
              />
              <label for="isHalfDay">Half day</label>
            </div>

            <div class="field">
              <label for="reason">Reason</label>
              <textarea
                id="reason"
                name="reason"
                required
                maxlength="500"
                [(ngModel)]="reason"
              ></textarea>
            </div>

            <div class="row">
              <button type="submit" class="btn btn-primary" [disabled]="applying.busy()">
                {{ applying.busy() ? 'Submitting…' : 'Apply' }}
              </button>
              <span class="hint">
                {{
                  cost() === 0
                    ? 'No working days in that range — weekends are not deducted.'
                    : 'Costs ' + cost() + ' working day' + (cost() === 1 ? '' : 's') + '.'
                }}
                @if (overBalance()) {
                  <strong> Only {{ remainingFor(leaveType) }} remaining.</strong>
                }
              </span>
            </div>
          </form>
        </section>

        <section class="card">
          <header class="card-head"><h2>History</h2></header>
          @if (cancelling.error()) {
            <div class="card-body"><app-error-box [failure]="cancelling.error()" /></div>
          }

          @if (history.initialising()) {
            <app-loading />
          } @else if (history.error()) {
            <div class="card-body"><app-error-box [failure]="history.error()" /></div>
          } @else if (!history.value()?.length) {
            <app-empty title="No leave requests yet" />
          } @else {
            <div class="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Type</th>
                    <th>From</th>
                    <th>To</th>
                    <th class="num">Days</th>
                    <th>Reason</th>
                    <th>Status</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (r of history.value()!; track r.id) {
                    <tr>
                      <td class="nowrap">
                        {{ r.leaveType }}
                        @if (r.isHalfDay) {
                          <span class="faint"> · half</span>
                        }
                      </td>
                      <td class="nowrap">{{ r.startDate | day }}</td>
                      <td class="nowrap">{{ r.endDate | day }}</td>
                      <td class="num">{{ r.workingDays }}</td>
                      <td class="muted">{{ r.reason }}</td>
                      <td>
                        <app-status [status]="r.status" />
                        @if (r.decisionNote) {
                          <div class="faint">{{ r.decisionNote }}</div>
                        }
                      </td>
                      <td class="nowrap">
                        <!-- Rejected and already-cancelled requests cannot be cancelled. -->
                        @if (r.status === 'Pending' || r.status === 'Approved') {
                          <button
                            type="button"
                            class="btn btn-sm btn-danger"
                            [disabled]="cancelling.busy()"
                            (click)="cancel(r)"
                          >
                            Cancel
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      }
    </div>
  `,
})
export class MyLeave {
  private readonly auth = inject(Auth);
  private readonly api = inject(LeaveApi);

  protected readonly types = LEAVE_TYPES;
  protected readonly linked = this.auth.session()?.employeeId != null;
  private readonly year = new Date().getFullYear();

  protected readonly balances = new AsyncState<LeaveBalanceResponse[]>();
  protected readonly history = new AsyncState<LeaveRequestResponse[]>();
  protected readonly applying = new ActionState();
  protected readonly cancelling = new ActionState();

  protected leaveType: LeaveType = 'Annual';
  protected startDate = today();
  protected endDate = today();
  protected isHalfDay = false;
  protected reason = '';

  // Recomputed from the form rather than stored, so it cannot drift out of step.
  protected readonly costSignal = signal(1);

  constructor() {
    if (this.linked) this.refresh();
  }

  cost(): number {
    return workingDaysBetween(this.startDate, this.endDate, this.isHalfDay);
  }

  remainingFor(type: LeaveType): number {
    return this.balances.value()?.find((b) => b.leaveType === type)?.remainingDays ?? 0;
  }

  overBalance(): boolean {
    return this.leaveType !== 'Unpaid' && this.cost() > this.remainingFor(this.leaveType);
  }

  onStartChange(value: string): void {
    this.startDate = value;
    // A half day is one date, and an end before the start is never valid.
    if (this.isHalfDay || value > this.endDate) this.endDate = value;
  }

  onHalfDayChange(value: boolean): void {
    this.isHalfDay = value;
    if (value) this.endDate = this.startDate;
  }

  apply(): void {
    this.applying.run(
      this.api.apply({
        leaveType: this.leaveType,
        startDate: this.startDate,
        endDate: this.endDate,
        isHalfDay: this.isHalfDay,
        reason: this.reason,
      }),
      () => {
        this.reason = '';
        this.isHalfDay = false;
        this.refresh();
      },
    );
  }

  cancel(request: LeaveRequestResponse): void {
    this.cancelling.run(this.api.cancel(request.id), () => this.refresh());
  }

  private refresh(): void {
    this.balances.load(this.api.balances(undefined, this.year));
    this.history.load(this.api.history());
  }
}
