import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActionState, AsyncState } from '../core/async-state';
import { Auth } from '../core/auth';
import { DepartmentsApi, EmployeesApi } from '../core/api';
import { DepartmentResponse, EmployeeResponse } from '../core/types';
import { Empty, ErrorBox, Loading, PageHeader } from '../shared/ui';

@Component({
  selector: 'app-departments',
  imports: [FormsModule, PageHeader, ErrorBox, Loading, Empty],
  template: `
    <app-page-header title="Departments" description="Structure, managers and headcount." />

    <div class="content stack">
      <app-error-box [failure]="remove.error()" />

      <section class="card">
        <header class="card-head">
          <h2>{{ list.value() ? list.value()!.length + ' departments' : 'Departments' }}</h2>
          @if (auth.isPrivileged()) {
            <div class="row">
              <button type="button" class="btn btn-primary btn-sm" (click)="openNew()">
                Add department
              </button>
            </div>
          }
        </header>

        @if (list.initialising()) {
          <app-loading [count]="4" />
        } @else if (list.error()) {
          <div class="card-body"><app-error-box [failure]="list.error()" /></div>
        } @else if (!list.value()?.length) {
          <app-empty title="No departments yet" hint="Every employee belongs to one, so start here." />
        } @else {
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Manager</th>
                  <th class="num">Employees</th>
                  @if (auth.isPrivileged()) {
                    <th></th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (d of list.value()!; track d.id) {
                  <tr>
                    <td class="nowrap faint">{{ d.code }}</td>
                    <td>{{ d.name }}</td>
                    <td class="muted">
                      @if (d.managerName) {
                        {{ d.managerName }}
                      } @else {
                        <span class="faint">none assigned</span>
                      }
                    </td>
                    <td class="num">{{ d.employeeCount }}</td>
                    @if (auth.isPrivileged()) {
                      <td class="nowrap">
                        <div class="row" style="gap: 6px">
                          <button type="button" class="btn btn-sm" (click)="openManager(d)">
                            Manager
                          </button>
                          <!-- Admin only, and the API returns 409 while staff remain. -->
                          @if (auth.session()?.role === 'Admin') {
                            <button
                              type="button"
                              class="btn btn-sm btn-danger"
                              [disabled]="remove.busy()"
                              (click)="confirmDelete(d)"
                            >
                              Delete
                            </button>
                          }
                        </div>
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </section>
    </div>

    @if (mode() !== null) {
      <div class="backdrop" role="dialog" aria-modal="true" (click)="onBackdrop($event)">
        <div class="card dialog">
          <header class="card-head">
            <h2>{{ mode() === 'new' ? 'Add department' : 'Manager of ' + selected()!.name }}</h2>
            <button type="button" class="btn btn-sm" (click)="close()">Close</button>
          </header>

          <div class="card-body">
            @if (mode() === 'new') {
              <form class="stack" (ngSubmit)="create()">
                <app-error-box [failure]="saving.error()" />

                <div class="field">
                  <label for="departmentName">Name</label>
                  <input id="departmentName" name="departmentName" required [(ngModel)]="name" />
                </div>

                <div class="field">
                  <label for="departmentCode">Code</label>
                  <input
                    id="departmentCode"
                    name="departmentCode"
                    required
                    maxlength="16"
                    placeholder="ENG"
                    [(ngModel)]="code"
                  />
                  <div class="hint">Stored upper-cased and must be unique.</div>
                </div>

                <div class="row">
                  <button type="submit" class="btn btn-primary" [disabled]="saving.busy()">
                    {{ saving.busy() ? 'Creating…' : 'Create' }}
                  </button>
                  <button type="button" class="btn" (click)="close()">Cancel</button>
                </div>
              </form>
            } @else {
              <form class="stack" (ngSubmit)="assignManager()">
                <app-error-box [failure]="saving.error()" />

                @if (staff.initialising()) {
                  <app-loading [count]="2" />
                } @else if (!eligible().length) {
                  <app-empty
                    title="No eligible employees"
                    hint="A manager must belong to the department they manage and still be employed."
                  />
                } @else {
                  <div class="field">
                    <label for="manager">Employee</label>
                    <select id="manager" name="manager" required [(ngModel)]="managerId">
                      <option [ngValue]="null">Select…</option>
                      @for (e of eligible(); track e.id) {
                        <option [ngValue]="e.id">{{ e.fullName }} — {{ e.designation }}</option>
                      }
                    </select>
                  </div>
                }

                <div class="row">
                  <button
                    type="submit"
                    class="btn btn-primary"
                    [disabled]="saving.busy() || managerId === null || !eligible().length"
                  >
                    {{ saving.busy() ? 'Saving…' : 'Assign' }}
                  </button>
                  <button type="button" class="btn" (click)="close()">Cancel</button>
                </div>
              </form>
            }
          </div>
        </div>
      </div>
    }
  `,
})
export class Departments {
  protected readonly auth = inject(Auth);
  private readonly api = inject(DepartmentsApi);
  private readonly employeesApi = inject(EmployeesApi);

  protected readonly list = new AsyncState<DepartmentResponse[]>();
  protected readonly staff = new AsyncState<{ items: EmployeeResponse[] }>();
  protected readonly saving = new ActionState();
  protected readonly remove = new ActionState();

  protected readonly mode = signal<'new' | 'manager' | null>(null);
  protected readonly selected = signal<DepartmentResponse | null>(null);

  protected name = '';
  protected code = '';
  protected managerId: number | null = null;

  constructor() {
    this.reload();
  }

  reload(): void {
    this.list.load(this.api.list());
  }

  openNew(): void {
    this.name = '';
    this.code = '';
    this.saving.error.set(null);
    this.mode.set('new');
  }

  openManager(department: DepartmentResponse): void {
    this.selected.set(department);
    this.managerId = department.managerEmployeeId;
    this.saving.error.set(null);
    this.mode.set('manager');

    // Only this department's staff: the API rejects an outsider, so offering them is a trap.
    this.staff.load(this.employeesApi.search({ departmentId: department.id, pageSize: 100 }));
  }

  eligible(): EmployeeResponse[] {
    return (this.staff.value()?.items ?? []).filter(
      (e) => e.status === 'Active' || e.status === 'Probation',
    );
  }

  close(): void {
    this.mode.set(null);
  }

  onBackdrop(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.close();
  }

  create(): void {
    this.saving.run(this.api.create({ name: this.name, code: this.code }), () => {
      this.close();
      this.reload();
    });
  }

  assignManager(): void {
    const department = this.selected();
    if (!department || this.managerId === null) return;

    this.saving.run(this.api.assignManager(department.id, this.managerId), () => {
      this.close();
      this.reload();
    });
  }

  confirmDelete(department: DepartmentResponse): void {
    if (!confirm(`Delete ${department.name}?`)) return;
    this.remove.run(this.api.remove(department.id), () => this.reload());
  }
}
