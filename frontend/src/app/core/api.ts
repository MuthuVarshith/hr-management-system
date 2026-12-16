import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AttendanceResponse,
  CreateEmployeeRequest,
  CreateLeaveRequest,
  DepartmentResponse,
  EmployeeQuery,
  EmployeeResponse,
  EmployeeStatisticsResponse,
  LeaveBalanceResponse,
  LeaveReportResponse,
  LeaveRequestResponse,
  LeaveStatus,
  MonthlyAttendanceReport,
  PagedResult,
  UpdateEmployeeRequest,
} from './types';

/** Drops null, undefined and empty values so the API sees its own defaults. */
function params(source: Record<string, string | number | boolean | null | undefined>): HttpParams {
  let result = new HttpParams();
  for (const [key, value] of Object.entries(source)) {
    if (value !== null && value !== undefined && value !== '') {
      result = result.set(key, String(value));
    }
  }
  return result;
}

@Injectable({ providedIn: 'root' })
export class EmployeesApi {
  private readonly http = inject(HttpClient);

  search(query: EmployeeQuery): Observable<PagedResult<EmployeeResponse>> {
    return this.http.get<PagedResult<EmployeeResponse>>('/api/employees', {
      params: params({ ...query }),
    });
  }

  get(id: number): Observable<EmployeeResponse> {
    return this.http.get<EmployeeResponse>(`/api/employees/${id}`);
  }

  create(body: CreateEmployeeRequest): Observable<EmployeeResponse> {
    return this.http.post<EmployeeResponse>('/api/employees', body);
  }

  update(id: number, body: UpdateEmployeeRequest): Observable<EmployeeResponse> {
    return this.http.put<EmployeeResponse>(`/api/employees/${id}`, body);
  }

  remove(id: number): Observable<void> {
    return this.http.delete<void>(`/api/employees/${id}`);
  }
}

@Injectable({ providedIn: 'root' })
export class DepartmentsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<DepartmentResponse[]> {
    return this.http.get<DepartmentResponse[]>('/api/departments');
  }

  create(body: { name: string; code: string }): Observable<DepartmentResponse> {
    return this.http.post<DepartmentResponse>('/api/departments', body);
  }

  update(id: number, body: { name: string }): Observable<DepartmentResponse> {
    return this.http.put<DepartmentResponse>(`/api/departments/${id}`, body);
  }

  assignManager(id: number, employeeId: number): Observable<DepartmentResponse> {
    return this.http.put<DepartmentResponse>(`/api/departments/${id}/manager`, { employeeId });
  }

  remove(id: number): Observable<void> {
    return this.http.delete<void>(`/api/departments/${id}`);
  }
}

@Injectable({ providedIn: 'root' })
export class LeaveApi {
  private readonly http = inject(HttpClient);

  apply(body: CreateLeaveRequest, employeeId?: number): Observable<LeaveRequestResponse> {
    return this.http.post<LeaveRequestResponse>('/api/leave/requests', body, {
      params: params({ employeeId }),
    });
  }

  decide(id: number, decision: LeaveStatus, note?: string): Observable<LeaveRequestResponse> {
    return this.http.post<LeaveRequestResponse>(`/api/leave/requests/${id}/decision`, {
      decision,
      note,
    });
  }

  cancel(id: number): Observable<LeaveRequestResponse> {
    return this.http.post<LeaveRequestResponse>(`/api/leave/requests/${id}/cancel`, {});
  }

  history(employeeId?: number): Observable<LeaveRequestResponse[]> {
    return this.http.get<LeaveRequestResponse[]>('/api/leave/requests', {
      params: params({ employeeId }),
    });
  }

  pending(): Observable<LeaveRequestResponse[]> {
    return this.http.get<LeaveRequestResponse[]>('/api/leave/requests/pending');
  }

  balances(employeeId?: number, year?: number): Observable<LeaveBalanceResponse[]> {
    return this.http.get<LeaveBalanceResponse[]>('/api/leave/balances', {
      params: params({ employeeId, year }),
    });
  }
}

@Injectable({ providedIn: 'root' })
export class AttendanceApi {
  private readonly http = inject(HttpClient);

  checkIn(employeeId?: number): Observable<AttendanceResponse> {
    return this.http.post<AttendanceResponse>(
      '/api/attendance/check-in',
      {},
      { params: params({ employeeId }) },
    );
  }

  checkOut(employeeId?: number): Observable<AttendanceResponse> {
    return this.http.post<AttendanceResponse>(
      '/api/attendance/check-out',
      {},
      { params: params({ employeeId }) },
    );
  }

  records(from: string, to: string, employeeId?: number): Observable<AttendanceResponse[]> {
    return this.http.get<AttendanceResponse[]>('/api/attendance/records', {
      params: params({ from, to, employeeId }),
    });
  }

  monthly(year: number, month: number, employeeId?: number): Observable<MonthlyAttendanceReport> {
    return this.http.get<MonthlyAttendanceReport>('/api/attendance/reports/monthly', {
      params: params({ year, month, employeeId }),
    });
  }
}

@Injectable({ providedIn: 'root' })
export class ReportsApi {
  private readonly http = inject(HttpClient);

  employeeStatistics(): Observable<EmployeeStatisticsResponse> {
    return this.http.get<EmployeeStatisticsResponse>('/api/reports/employees');
  }

  leave(from: string, to: string): Observable<LeaveReportResponse> {
    return this.http.get<LeaveReportResponse>('/api/reports/leave', { params: params({ from, to }) });
  }
}
