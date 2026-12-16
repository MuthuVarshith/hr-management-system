import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActionState, AsyncState } from '../core/async-state';
import { Auth } from '../core/auth';
import { AttendanceApi } from '../core/api';
import { AttendanceResponse, MonthlyAttendanceReport } from '../core/types';
import { DayPipe, MomentPipe } from '../shared/format';
import { Empty, ErrorBox, Loading, PageHeader, Stat, StatusBadge } from '../shared/ui';

@Component({
  selector: 'app-attendance',
  imports: [
    FormsModule,
    PageHeader,
    Stat,
    StatusBadge,
    ErrorBox,
    Loading,
    Empty,
    DayPipe,
    MomentPipe,
  ],
  template: `
    <app-page-header title="Attendance" description="Record your day and review the month." />

    <div class="content stack">
      @if (!linked) {
        <section class="card">
          <header class="card-head"><h2>No employee record</h2></header>
          <app-empty
            title="This account is not linked to an employee"
            hint="Only accounts tied to a personnel record can record attendance."
          />
        </section>
      } @else {
        <section class="card">
          <header class="card-head"><h2>Today</h2></header>
          <div class="card-body stack">
            <app-error-box [failure]="checkIn.error() ?? checkOut.error()" />

            <div class="row">
              <button
                type="button"
                class="btn btn-primary"
                [disabled]="checkIn.busy() || todayRecord() !== null"
                (click)="doCheckIn()"
              >
                {{ checkIn.busy() ? 'Checking in…' : 'Check in' }}
              </button>

              <button
                type="button"
                class="btn"
                [disabled]="checkOut.busy() || todayRecord() === null || todayRecord()?.checkOutUtc"
                (click)="doCheckOut()"
              >
                {{ checkOut.busy() ? 'Checking out…' : 'Check out' }}
              </button>

              <span class="hint">
                @if (todayRecord() === null) {
                  Not checked in yet. Arriving after 09:30 UTC is recorded as late.
                } @else if (!todayRecord()!.checkOutUtc) {
                  Checked in at {{ todayRecord()!.checkInUtc | moment }}. Still open.
                } @else {
                  Done — {{ todayRecord()!.hoursWorked ?? 0 }} hours recorded.
                }
              </span>
            </div>
          </div>
        </section>

        <section class="card">
          <header class="card-head">
            <h2>Monthly summary</h2>
            <div class="row">
              <select
                aria-label="Month"
                name="month"
                style="width: auto"
                [ngModel]="month()"
                (ngModelChange)="month.set($event); refresh()"
              >
                @for (m of months; track m.value) {
                  <option [ngValue]="m.value">{{ m.label }}</option>
                }
              </select>
              <select
                aria-label="Year"
                name="year"
                style="width: auto"
                [ngModel]="year()"
                (ngModelChange)="year.set($event); refresh()"
              >
                @for (y of years; track y) {
                  <option [ngValue]="y">{{ y }}</option>
                }
              </select>
            </div>
          </header>

          @if (report.initialising()) {
            <app-loading [count]="2" />
          } @else if (report.error()) {
            <div class="card-body"><app-error-box [failure]="report.error()" /></div>
          } @else if (report.value(); as r) {
            <div class="card-body grid grid-stats">
              <app-stat label="Present" [value]="r.daysPresent" />
              <app-stat label="Late" [value]="r.daysLate" />
              <app-stat label="Half days" [value]="r.halfDays" />
              <app-stat
                label="On approved leave"
                [value]="r.daysOnApprovedLeave"
                note="Not counted as absence"
              />
              <app-stat
                label="Absent"
                [value]="r.daysAbsent"
                [note]="'of ' + r.workingDaysInMonth + ' working days'"
              />
              <app-stat
                label="Hours"
                [value]="r.totalHours"
                [note]="r.attendanceRate + '% recorded'"
              />
            </div>
          }
        </section>

        <section class="card">
          <header class="card-head"><h2>Records</h2></header>
          @if (records.initialising()) {
            <app-loading />
          } @else if (records.error()) {
            <div class="card-body"><app-error-box [failure]="records.error()" /></div>
          } @else if (!records.value()?.length) {
            <app-empty title="No attendance recorded for this month" />
          } @else {
            <div class="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Date</th>
                    <th>In</th>
                    <th>Out</th>
                    <th class="num">Hours</th>
                    <th>Status</th>
                  </tr>
                </thead>
                <tbody>
                  @for (r of records.value()!; track r.id) {
                    <tr>
                      <td class="nowrap">{{ r.workDate | day }}</td>
                      <td class="nowrap muted">{{ r.checkInUtc | moment }}</td>
                      <td class="nowrap muted">
                        @if (r.checkOutUtc) {
                          {{ r.checkOutUtc | moment }}
                        } @else {
                          <span class="faint">still open</span>
                        }
                      </td>
                      <td class="num">{{ r.hoursWorked ?? '—' }}</td>
                      <td><app-status [status]="r.status" /></td>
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
export class Attendance {
  private readonly auth = inject(Auth);
  private readonly api = inject(AttendanceApi);

  protected readonly linked = this.auth.session()?.employeeId != null;

  private readonly now = new Date();
  protected readonly year = signal(this.now.getFullYear());
  protected readonly month = signal(this.now.getMonth() + 1);

  protected readonly years = [this.now.getFullYear(), this.now.getFullYear() - 1];
  protected readonly months = Array.from({ length: 12 }, (_, i) => ({
    value: i + 1,
    label: new Date(2000, i, 1).toLocaleString(undefined, { month: 'long' }),
  }));

  protected readonly records = new AsyncState<AttendanceResponse[]>();
  protected readonly report = new AsyncState<MonthlyAttendanceReport>();
  protected readonly checkIn = new ActionState();
  protected readonly checkOut = new ActionState();

  constructor() {
    if (this.linked) this.refresh();
  }

  todayRecord(): AttendanceResponse | null {
    const key = new Date().toISOString().slice(0, 10);
    return (this.records.value() ?? []).find((r) => r.workDate.slice(0, 10) === key) ?? null;
  }

  refresh(): void {
    const y = this.year();
    const m = this.month();
    const start = `${y}-${String(m).padStart(2, '0')}-01`;
    // Day 0 of the next month is the last day of this one.
    const end = new Date(y, m, 0).toISOString().slice(0, 10);

    this.records.load(this.api.records(start, end));
    this.report.load(this.api.monthly(y, m));
  }

  doCheckIn(): void {
    this.checkIn.run(this.api.checkIn(), () => this.refresh());
  }

  doCheckOut(): void {
    this.checkOut.run(this.api.checkOut(), () => this.refresh());
  }
}
