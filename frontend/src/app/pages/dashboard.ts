import { Component, inject } from '@angular/core';
import { AsyncState } from '../core/async-state';
import { Auth } from '../core/auth';
import { LeaveApi, ReportsApi } from '../core/api';
import {
  EmployeeStatisticsResponse,
  LeaveBalanceResponse,
  LeaveReportResponse,
  LeaveRequestResponse,
} from '../core/types';
import { DayPipe } from '../shared/format';
import { Empty, ErrorBox, Loading, PageHeader, Stat, StatusBadge } from '../shared/ui';

@Component({
  selector: 'app-dashboard',
  imports: [PageHeader, Stat, StatusBadge, ErrorBox, Loading, Empty, DayPipe],
  template: `
    <app-page-header
      title="Dashboard"
      [description]="
        auth.isPrivileged() ? 'Headcount and leave across the company.' : 'Your leave and balances.'
      "
    />

    <div class="content stack">
      @if (auth.isPrivileged()) {
        <app-error-box [failure]="stats.error()" />

        <div class="grid grid-stats">
          @if (stats.initialising()) {
            <div class="card"><app-loading [count]="2" /></div>
          } @else if (stats.value(); as s) {
            <app-stat label="Employees" [value]="s.totalEmployees" [note]="s.departmentCount + ' departments'" />
            <app-stat label="Active" [value]="s.activeEmployees" [note]="s.onProbation + ' on probation'" />
            <app-stat label="Average tenure" [value]="s.averageTenureYears + ' yrs'" />
            <app-stat
              label="Awaiting approval"
              [value]="pending.value()?.length ?? '—'"
              [note]="pending.value()?.length ? 'Needs a decision' : undefined"
            />
          }
        </div>

        <div class="grid grid-2">
          <section class="card">
            <header class="card-head"><h2>Headcount by department</h2></header>
            @if (stats.initialising()) {
              <app-loading [count]="3" />
            } @else if (!stats.value()?.headcount?.length) {
              <app-empty title="No departments yet" />
            } @else {
              <div class="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Department</th>
                      <th class="num">Employees</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (h of stats.value()!.headcount; track h.departmentId) {
                      <tr>
                        <td>{{ h.departmentName }}</td>
                        <td class="num">{{ h.employeeCount }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>

          <section class="card">
            <header class="card-head"><h2>Leave in {{ year }}</h2></header>
            @if (leaveReport.initialising()) {
              <app-loading [count]="3" />
            } @else if (leaveReport.error()) {
              <div class="card-body"><app-error-box [failure]="leaveReport.error()" /></div>
            } @else if (leaveReport.value(); as r) {
              <div class="card-body row" style="gap: 24px">
                <div>
                  <div class="stat-label">Approved</div>
                  <div class="dash-figure">{{ r.approved }}</div>
                </div>
                <div>
                  <div class="stat-label">Pending</div>
                  <div class="dash-figure">{{ r.pending }}</div>
                </div>
                <div>
                  <div class="stat-label">Rejected</div>
                  <div class="dash-figure">{{ r.rejected }}</div>
                </div>
                <div>
                  <div class="stat-label">Days approved</div>
                  <div class="dash-figure">{{ r.approvedWorkingDays }}</div>
                </div>
              </div>

              @if (r.byType.length) {
                <div class="table-wrap">
                  <table>
                    <thead>
                      <tr>
                        <th>Type</th>
                        <th class="num">Requests</th>
                        <th class="num">Days approved</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (t of r.byType; track t.leaveType) {
                        <tr>
                          <td>{{ t.leaveType }}</td>
                          <td class="num">{{ t.requestCount }}</td>
                          <td class="num">{{ t.approvedDays }}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            }
          </section>
        </div>
      } @else if (!auth.session()?.employeeId) {
        <!-- An Admin login has no personnel record, so there is nothing personal to show it. -->
        <section class="card">
          <header class="card-head"><h2>No employee record</h2></header>
          <app-empty
            title="This account is not linked to an employee"
            hint="Admin logins administer the system rather than belonging to staff, so there is no leave or attendance to show."
          />
        </section>
      } @else {
        <app-error-box [failure]="balances.error()" />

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
          <header class="card-head"><h2>Recent requests</h2></header>
          @if (history.initialising()) {
            <app-loading />
          } @else if (history.error()) {
            <div class="card-body"><app-error-box [failure]="history.error()" /></div>
          } @else if (!history.value()?.length) {
            <app-empty title="No leave requests yet" hint="Apply from the My leave page." />
          } @else {
            <div class="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Type</th>
                    <th>From</th>
                    <th>To</th>
                    <th class="num">Days</th>
                    <th>Status</th>
                  </tr>
                </thead>
                <tbody>
                  @for (r of recent(); track r.id) {
                    <tr>
                      <td>{{ r.leaveType }}</td>
                      <td class="nowrap">{{ r.startDate | day }}</td>
                      <td class="nowrap">{{ r.endDate | day }}</td>
                      <td class="num">{{ r.workingDays }}</td>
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
export class Dashboard {
  protected readonly auth = inject(Auth);
  private readonly reports = inject(ReportsApi);
  private readonly leave = inject(LeaveApi);

  protected readonly year = new Date().getFullYear();

  protected readonly stats = new AsyncState<EmployeeStatisticsResponse>();
  protected readonly leaveReport = new AsyncState<LeaveReportResponse>();
  protected readonly pending = new AsyncState<LeaveRequestResponse[]>();
  protected readonly balances = new AsyncState<LeaveBalanceResponse[]>();
  protected readonly history = new AsyncState<LeaveRequestResponse[]>();

  constructor() {
    if (this.auth.isPrivileged()) {
      this.stats.load(this.reports.employeeStatistics());
      this.leaveReport.load(this.reports.leave(`${this.year}-01-01`, `${this.year}-12-31`));
      this.pending.load(this.leave.pending());
    } else if (this.auth.session()?.employeeId != null) {
      this.balances.load(this.leave.balances(undefined, this.year));
      this.history.load(this.leave.history());
    }
  }

  recent(): LeaveRequestResponse[] {
    return (this.history.value() ?? []).slice(0, 5);
  }
}
