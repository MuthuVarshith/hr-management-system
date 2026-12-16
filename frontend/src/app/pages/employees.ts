import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActionState, AsyncState } from '../core/async-state';
import { Auth } from '../core/auth';
import { DepartmentsApi, EmployeesApi } from '../core/api';
import {
  DepartmentResponse,
  EmployeeResponse,
  EmployeeStatus,
  PagedResult,
} from '../core/types';
import { DayPipe, today } from '../shared/format';
import { Empty, ErrorBox, Loading, PageHeader, StatusBadge } from '../shared/ui';

const STATUSES: EmployeeStatus[] = ['Active', 'Probation', 'Resigned', 'Terminated'];
const PAGE_SIZE = 10;

@Component({
  selector: 'app-employees',
  imports: [FormsModule, PageHeader, StatusBadge, ErrorBox, Loading, Empty, DayPipe],
  template: `
    <app-page-header title="Employees" description="Search, filter and manage staff records." />

    <div class="content stack">
      <app-error-box [failure]="remove.error()" />

      <section class="card">
        <header class="card-head">
          <h2>
            {{ list.value() ? list.value()!.totalCount + ' employees' : 'Employees' }}
          </h2>
          @if (auth.isPrivileged()) {
            <div class="row">
              <button type="button" class="btn btn-primary btn-sm" (click)="openNew()">
                Add employee
              </button>
            </div>
          }
        </header>

        <div class="card-body row">
          <div class="field field-inline">
            <label for="search">Search</label>
            <input
              id="search"
              name="search"
              placeholder="Name, email or number"
              [ngModel]="search()"
              (ngModelChange)="onSearch($event)"
            />
          </div>

          <div class="field field-inline">
            <label for="department">Department</label>
            <select
              id="department"
              name="department"
              [ngModel]="departmentId()"
              (ngModelChange)="departmentId.set($event); reload(1)"
            >
              <option [ngValue]="null">All</option>
              @for (d of departments.value() ?? []; track d.id) {
                <option [ngValue]="d.id">{{ d.name }}</option>
              }
            </select>
          </div>

          <div class="field field-inline">
            <label for="status">Status</label>
            <select
              id="status"
              name="status"
              [ngModel]="status()"
              (ngModelChange)="status.set($event); reload(1)"
            >
              <option [ngValue]="null">All</option>
              @for (s of statuses; track s) {
                <option [ngValue]="s">{{ s }}</option>
              }
            </select>
          </div>
        </div>

        @if (list.initialising()) {
          <app-loading [count]="5" />
        } @else if (list.error()) {
          <div class="card-body"><app-error-box [failure]="list.error()" /></div>
        } @else if (!list.value()?.items?.length) {
          <app-empty title="No employees match" hint="Try clearing the filters." />
        } @else {
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Number</th>
                  <th>Name</th>
                  <th>Designation</th>
                  <th>Department</th>
                  <th>Joined</th>
                  <th>Status</th>
                  @if (auth.isPrivileged()) {
                    <th></th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (e of list.value()!.items; track e.id) {
                  <tr>
                    <td class="nowrap faint">{{ e.employeeNumber }}</td>
                    <td>
                      <div>{{ e.fullName }}</div>
                      <div class="faint">{{ e.email }}</div>
                    </td>
                    <td>{{ e.designation }}</td>
                    <td class="muted">{{ e.departmentName ?? '—' }}</td>
                    <td class="nowrap muted">{{ e.dateOfJoining | day }}</td>
                    <td><app-status [status]="e.status" /></td>
                    @if (auth.isPrivileged()) {
                      <td class="nowrap">
                        <div class="row" style="gap: 6px">
                          <button type="button" class="btn btn-sm" (click)="openEdit(e)">Edit</button>
                          <button
                            type="button"
                            class="btn btn-sm btn-danger"
                            [disabled]="remove.busy()"
                            (click)="confirmDelete(e)"
                          >
                            Delete
                          </button>
                        </div>
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>

          <div class="pager">
            <button
              type="button"
              class="btn btn-sm"
              [disabled]="!list.value()!.hasPrevious"
              (click)="reload(page() - 1)"
            >
              Previous
            </button>
            <span>Page {{ list.value()!.page }} of {{ list.value()!.totalPages || 1 }}</span>
            <button
              type="button"
              class="btn btn-sm"
              [disabled]="!list.value()!.hasNext"
              (click)="reload(page() + 1)"
            >
              Next
            </button>
            @if (list.loading()) {
              <span class="faint row-end">Updating…</span>
            }
          </div>
        }
      </section>
    </div>

    @if (editing() !== null) {
      <div class="backdrop" role="dialog" aria-modal="true" (click)="onBackdrop($event)">
        <div class="card dialog">
          <header class="card-head">
            <h2>{{ editing() === 'new' ? 'Add employee' : 'Edit ' + asEmployee()!.fullName }}</h2>
            <button type="button" class="btn btn-sm" (click)="close()">Close</button>
          </header>

          <div class="card-body">
            <form class="stack" (ngSubmit)="save()">
              <app-error-box [failure]="saving.error()" />

              @if (editing() === 'new') {
                <div class="field">
                  <label for="employeeNumber">Employee number</label>
                  <input
                    id="employeeNumber"
                    name="employeeNumber"
                    required
                    placeholder="EMP-0001"
                    [(ngModel)]="form.employeeNumber"
                  />
                  <div class="hint">Stored upper-cased and must be unique across the company.</div>
                </div>
              }

              <div class="row" style="align-items: flex-start">
                <div class="field" style="flex: 1">
                  <label for="firstName">First name</label>
                  <input id="firstName" name="firstName" required [(ngModel)]="form.firstName" />
                </div>
                <div class="field" style="flex: 1">
                  <label for="lastName">Last name</label>
                  <input id="lastName" name="lastName" required [(ngModel)]="form.lastName" />
                </div>
              </div>

              <div class="field">
                <label for="employeeEmail">Email</label>
                <input
                  id="employeeEmail"
                  name="employeeEmail"
                  type="email"
                  required
                  [(ngModel)]="form.email"
                />
              </div>

              <div class="field">
                <label for="phone">Phone</label>
                <input id="phone" name="phone" [(ngModel)]="form.phone" />
              </div>

              <div class="field">
                <label for="designation">Designation</label>
                <input id="designation" name="designation" required [(ngModel)]="form.designation" />
              </div>

              @if (editing() === 'new') {
                <div class="field">
                  <label for="dateOfJoining">Date of joining</label>
                  <input
                    id="dateOfJoining"
                    name="dateOfJoining"
                    type="date"
                    required
                    [(ngModel)]="form.dateOfJoining"
                  />
                  <div class="hint">Creating an employee also seeds their leave balances for the year.</div>
                </div>
              }

              <div class="row" style="align-items: flex-start">
                <div class="field" style="flex: 1">
                  <label for="employeeDepartment">Department</label>
                  <select
                    id="employeeDepartment"
                    name="employeeDepartment"
                    required
                    [(ngModel)]="form.departmentId"
                  >
                    @for (d of departments.value() ?? []; track d.id) {
                      <option [ngValue]="d.id">{{ d.name }}</option>
                    }
                  </select>
                </div>

                <div class="field" style="flex: 1">
                  <label for="employeeStatus">Status</label>
                  <select id="employeeStatus" name="employeeStatus" [(ngModel)]="form.status">
                    @for (s of statuses; track s) {
                      <option [ngValue]="s">{{ s }}</option>
                    }
                  </select>
                </div>
              </div>

              <div class="row">
                <button type="submit" class="btn btn-primary" [disabled]="saving.busy()">
                  {{ saving.busy() ? 'Saving…' : editing() === 'new' ? 'Create' : 'Save changes' }}
                </button>
                <button type="button" class="btn" (click)="close()">Cancel</button>
              </div>
            </form>
          </div>
        </div>
      </div>
    }
  `,
})
export class Employees {
  protected readonly auth = inject(Auth);
  private readonly api = inject(EmployeesApi);
  private readonly departmentsApi = inject(DepartmentsApi);

  protected readonly statuses = STATUSES;

  protected readonly list = new AsyncState<PagedResult<EmployeeResponse>>();
  protected readonly departments = new AsyncState<DepartmentResponse[]>();
  protected readonly saving = new ActionState();
  protected readonly remove = new ActionState();

  protected readonly search = signal('');
  protected readonly departmentId = signal<number | null>(null);
  protected readonly status = signal<EmployeeStatus | null>(null);
  protected readonly page = signal(1);
  protected readonly editing = signal<EmployeeResponse | 'new' | null>(null);

  protected form = blankForm();

  private searchTimer?: ReturnType<typeof setTimeout>;

  constructor() {
    this.departments.load(this.departmentsApi.list());
    this.reload(1);
  }

  /** Debounced so typing a name does not fire a request per keystroke. */
  onSearch(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.reload(1), 300);
  }

  reload(page: number): void {
    this.page.set(Math.max(1, page));
    this.list.load(
      this.api.search({
        search: this.search(),
        departmentId: this.departmentId(),
        status: this.status(),
        page: this.page(),
        pageSize: PAGE_SIZE,
      }),
    );
  }

  asEmployee(): EmployeeResponse | null {
    const value = this.editing();
    return value === 'new' || value === null ? null : value;
  }

  openNew(): void {
    this.form = blankForm();
    this.form.departmentId = this.departments.value()?.[0]?.id ?? 0;
    this.saving.error.set(null);
    this.editing.set('new');
  }

  openEdit(employee: EmployeeResponse): void {
    // The list exposes only a full name, so it is split for the two inputs. The last word is
    // taken as the surname - a guess, but the field is editable so it is correctable.
    const parts = employee.fullName.split(' ');

    this.form = {
      employeeNumber: employee.employeeNumber,
      firstName: parts.slice(0, -1).join(' ') || parts[0] || '',
      lastName: parts.length > 1 ? parts[parts.length - 1] : '',
      email: employee.email,
      phone: employee.phone ?? '',
      designation: employee.designation,
      dateOfJoining: employee.dateOfJoining.slice(0, 10),
      departmentId: employee.departmentId,
      status: employee.status,
    };

    this.saving.error.set(null);
    this.editing.set(employee);
  }

  close(): void {
    this.editing.set(null);
  }

  onBackdrop(event: MouseEvent): void {
    // Only a click on the backdrop itself closes; one inside the card must not.
    if (event.target === event.currentTarget) this.close();
  }

  save(): void {
    const existing = this.asEmployee();
    const body = {
      firstName: this.form.firstName,
      lastName: this.form.lastName,
      email: this.form.email,
      phone: this.form.phone || null,
      designation: this.form.designation,
      departmentId: this.form.departmentId,
      status: this.form.status,
    };

    const request = existing
      ? this.api.update(existing.id, body)
      : this.api.create({
          ...body,
          employeeNumber: this.form.employeeNumber,
          dateOfJoining: this.form.dateOfJoining,
        });

    this.saving.run(request, () => {
      this.close();
      this.departments.load(this.departmentsApi.list());
      this.reload(this.page());
    });
  }

  confirmDelete(employee: EmployeeResponse): void {
    if (!confirm(`Delete ${employee.fullName}? This cannot be undone.`)) return;

    this.remove.run(this.api.remove(employee.id), () => {
      this.departments.load(this.departmentsApi.list());
      this.reload(this.page());
    });
  }
}

function blankForm() {
  return {
    employeeNumber: '',
    firstName: '',
    lastName: '',
    email: '',
    phone: '',
    designation: '',
    dateOfJoining: today(),
    departmentId: 0,
    status: 'Probation' as EmployeeStatus,
  };
}
