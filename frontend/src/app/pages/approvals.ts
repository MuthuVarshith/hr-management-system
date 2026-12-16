import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActionState, AsyncState } from '../core/async-state';
import { Auth } from '../core/auth';
import { LeaveApi } from '../core/api';
import { LeaveRequestResponse, LeaveStatus } from '../core/types';
import { DayPipe } from '../shared/format';
import { Empty, ErrorBox, Loading, PageHeader } from '../shared/ui';

@Component({
  selector: 'app-approvals',
  imports: [FormsModule, PageHeader, ErrorBox, Loading, Empty, DayPipe],
  template: `
    <app-page-header
      title="Leave approvals"
      description="Requests awaiting a decision. Approving deducts the balance in the same transaction."
    />

    <div class="content stack">
      <app-error-box [failure]="deciding.error()" />

      <section class="card">
        <header class="card-head">
          <h2>
            {{ pending.value() ? pending.value()!.length + ' awaiting decision' : 'Pending requests' }}
          </h2>
        </header>

        @if (pending.initialising()) {
          <app-loading />
        } @else if (pending.error()) {
          <div class="card-body"><app-error-box [failure]="pending.error()" /></div>
        } @else if (!pending.value()?.length) {
          <app-empty title="Nothing awaiting approval" hint="New requests will appear here." />
        } @else {
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Employee</th>
                  <th>Type</th>
                  <th>From</th>
                  <th>To</th>
                  <th class="num">Days</th>
                  <th>Reason</th>
                  <th>Note</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                @for (r of pending.value()!; track r.id) {
                  <tr>
                    <td>
                      <div>{{ r.employeeName ?? '#' + r.employeeId }}</div>
                      @if (isOwn(r)) {
                        <div class="faint">your own request</div>
                      }
                    </td>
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
                      <input
                        [attr.aria-label]="'Note for request ' + r.id"
                        name="note-{{ r.id }}"
                        placeholder="Optional"
                        [ngModel]="noteFor(r.id)"
                        (ngModelChange)="setNote(r.id, $event)"
                      />
                    </td>
                    <td class="nowrap">
                      <div class="row" style="gap: 6px">
                        <!-- The API refuses this with 403; disabling says so before the click. -->
                        <button
                          type="button"
                          class="btn btn-sm btn-ok"
                          [disabled]="isOwn(r) || deciding.busy()"
                          [title]="isOwn(r) ? 'You cannot decide your own request' : ''"
                          (click)="decide(r, 'Approved')"
                        >
                          Approve
                        </button>
                        <button
                          type="button"
                          class="btn btn-sm btn-danger"
                          [disabled]="isOwn(r) || deciding.busy()"
                          [title]="isOwn(r) ? 'You cannot decide your own request' : ''"
                          (click)="decide(r, 'Rejected')"
                        >
                          Reject
                        </button>
                      </div>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </section>
    </div>
  `,
})
export class Approvals {
  private readonly auth = inject(Auth);
  private readonly api = inject(LeaveApi);

  protected readonly pending = new AsyncState<LeaveRequestResponse[]>();
  protected readonly deciding = new ActionState();

  private readonly notes = signal<Record<number, string>>({});

  constructor() {
    this.pending.load(this.api.pending());
  }

  isOwn(request: LeaveRequestResponse): boolean {
    return request.employeeId === this.auth.session()?.employeeId;
  }

  noteFor(id: number): string {
    return this.notes()[id] ?? '';
  }

  setNote(id: number, value: string): void {
    this.notes.update((current) => ({ ...current, [id]: value }));
  }

  decide(request: LeaveRequestResponse, decision: LeaveStatus): void {
    const note = this.noteFor(request.id).trim() || undefined;

    this.deciding.run(this.api.decide(request.id, decision, note), () => {
      this.notes.update((current) => {
        const next = { ...current };
        delete next[request.id];
        return next;
      });
      this.pending.load(this.api.pending());
    });
  }
}
