// Mirrors the DTOs in HRManagement.Application. Enums cross the wire as strings because the
// API registers JsonStringEnumConverter.

export type UserRole = 'Admin' | 'HR' | 'Employee';
export type EmployeeStatus = 'Active' | 'Probation' | 'Resigned' | 'Terminated';
export type LeaveType = 'Annual' | 'Sick' | 'Casual' | 'Unpaid';
export type LeaveStatus = 'Pending' | 'Approved' | 'Rejected' | 'Cancelled';
export type AttendanceStatus = 'Present' | 'Late' | 'HalfDay' | 'Absent';

export interface AuthResponse {
  token: string;
  expiresAtUtc: string;
  email: string;
  role: UserRole;
  employeeId: number | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNext: boolean;
  hasPrevious: boolean;
}

export interface EmployeeResponse {
  id: number;
  employeeNumber: string;
  fullName: string;
  email: string;
  phone: string | null;
  dateOfJoining: string;
  designation: string;
  status: EmployeeStatus;
  departmentId: number;
  departmentName: string | null;
}

export interface CreateEmployeeRequest {
  employeeNumber: string;
  firstName: string;
  lastName: string;
  email: string;
  phone?: string | null;
  dateOfJoining: string;
  designation: string;
  departmentId: number;
  status: EmployeeStatus;
}

export interface UpdateEmployeeRequest {
  firstName: string;
  lastName: string;
  email: string;
  phone?: string | null;
  designation: string;
  departmentId: number;
  status: EmployeeStatus;
}

export interface EmployeeQuery {
  search?: string;
  departmentId?: number | null;
  status?: EmployeeStatus | null;
  page?: number;
  pageSize?: number;
}

export interface DepartmentResponse {
  id: number;
  name: string;
  code: string;
  managerEmployeeId: number | null;
  managerName: string | null;
  employeeCount: number;
}

export interface LeaveRequestResponse {
  id: number;
  employeeId: number;
  employeeName: string | null;
  leaveType: LeaveType;
  startDate: string;
  endDate: string;
  isHalfDay: boolean;
  workingDays: number;
  reason: string;
  status: LeaveStatus;
  decidedByEmployeeId: number | null;
  decidedAtUtc: string | null;
  decisionNote: string | null;
  requestedAtUtc: string;
}

export interface CreateLeaveRequest {
  leaveType: LeaveType;
  startDate: string;
  endDate: string;
  isHalfDay: boolean;
  reason: string;
}

export interface LeaveBalanceResponse {
  leaveType: LeaveType;
  year: number;
  entitledDays: number;
  usedDays: number;
  remainingDays: number;
}

export interface AttendanceResponse {
  id: number;
  employeeId: number;
  employeeName: string | null;
  workDate: string;
  checkInUtc: string;
  checkOutUtc: string | null;
  hoursWorked: number | null;
  status: AttendanceStatus;
}

export interface MonthlyAttendanceReport {
  employeeId: number;
  employeeName: string | null;
  year: number;
  month: number;
  daysPresent: number;
  daysLate: number;
  halfDays: number;
  workingDaysInMonth: number;
  daysAbsent: number;
  daysOnApprovedLeave: number;
  totalHours: number;
  attendanceRate: number;
}

export interface HeadcountByDepartment {
  departmentId: number;
  departmentName: string;
  employeeCount: number;
}

export interface EmployeeStatisticsResponse {
  totalEmployees: number;
  activeEmployees: number;
  onProbation: number;
  departed: number;
  departmentCount: number;
  averageTenureYears: number;
  headcount: HeadcountByDepartment[];
}

export interface LeaveCountByType {
  leaveType: LeaveType;
  requestCount: number;
  approvedDays: number;
}

export interface LeaveReportResponse {
  from: string;
  to: string;
  totalRequests: number;
  approved: number;
  rejected: number;
  pending: number;
  cancelled: number;
  approvedWorkingDays: number;
  byType: LeaveCountByType[];
}

/** RFC 7807, as the API's exception middleware writes it. */
export interface ProblemDetails {
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}
