# API endpoints

Base path `/api`. Every endpoint except `POST /api/auth/login` requires
`Authorization: Bearer <token>`. Enums are accepted and returned as names (`"Approved"`), and
the numeric form is also accepted.

Roles: **Admin**, **HR**, **Employee**.

## Auth

| Method | Path | Roles | Notes |
|---|---|---|---|
| POST | `/auth/login` | anonymous | 200 with a token, 403 on bad credentials |
| POST | `/auth/register` | Admin | 201. Staff do not self-register into an HR system |

`register` requires `employeeId` for the HR and Employee roles; Admin may omit it.

**Request**
```json
{ "email": "asha@example.com", "password": "Asha-Pass1!", "role": "Employee", "employeeId": 1 }
```

**Response**
```json
{
  "token": "eyJhbGciOi...",
  "expiresAtUtc": "2026-12-16T07:00:00Z",
  "email": "asha@example.com",
  "role": "Employee",
  "employeeId": 1
}
```

## Departments

| Method | Path | Roles |
|---|---|---|
| GET | `/departments` | any authenticated |
| GET | `/departments/{id}` | any authenticated |
| POST | `/departments` | Admin, HR |
| PUT | `/departments/{id}` | Admin, HR |
| PUT | `/departments/{id}/manager` | Admin, HR |
| DELETE | `/departments/{id}` | Admin |

`DELETE` returns **409** while the department still has staff. The manager must belong to the
department being managed, else **422**.

## Employees

| Method | Path | Roles |
|---|---|---|
| GET | `/employees` | any authenticated |
| GET | `/employees/{id}` | any authenticated |
| POST | `/employees` | Admin, HR |
| PUT | `/employees/{id}` | Admin, HR |
| DELETE | `/employees/{id}` | Admin |

**Search parameters** — `search` (matches first name, last name, email or employee number),
`departmentId`, `status`, `page` (default 1), `pageSize` (default 20, **clamped to 100**).

```
GET /api/employees?search=asha&departmentId=1&status=Active&page=1&pageSize=20
```

```json
{
  "items": [ { "id": 1, "employeeNumber": "EMP-0001", "fullName": "Asha Rao", "...": "..." } ],
  "page": 1, "pageSize": 20, "totalCount": 1, "totalPages": 1,
  "hasNext": false, "hasPrevious": false
}
```

Creating an employee also seeds their Annual (18), Sick (12) and Casual (6) balances for the
current year. Without that a new joiner could not apply for leave at all.

## Leave

| Method | Path | Roles |
|---|---|---|
| POST | `/leave/requests` | any authenticated (HR/Admin may pass `?employeeId=`) |
| POST | `/leave/requests/{id}/decision` | Admin, HR |
| POST | `/leave/requests/{id}/cancel` | owner, or Admin/HR |
| GET | `/leave/requests` | own records; Admin/HR may pass `?employeeId=` |
| GET | `/leave/requests/pending` | Admin, HR |
| GET | `/leave/balances` | own records; Admin/HR may pass `?employeeId=` |

**Apply**
```json
{
  "leaveType": "Annual",
  "startDate": "2026-03-02",
  "endDate": "2026-03-03",
  "isHalfDay": false,
  "reason": "Personal"
}
```

**Decide**
```json
{ "decision": "Approved", "note": "Fine" }
```

Only `Approved` and `Rejected` are decisions; `Pending` or `Cancelled` returns **422**.

### Status codes worth knowing

| Situation | Status |
|---|---|
| Dates already covered by another open request | 409 |
| More days than the balance has left | 422 |
| Weekend-only request (no working days) | 422 |
| Half day spanning two dates | 422 |
| Approver deciding their own request | 403 |
| Request already decided | 422 |
| Employee reading someone else's records | 403 |

Unpaid leave is never balance-checked — it has no entitlement to exhaust.

## Attendance

| Method | Path | Roles |
|---|---|---|
| POST | `/attendance/check-in` | own; Admin/HR may pass `?employeeId=` |
| POST | `/attendance/check-out` | own; Admin/HR may pass `?employeeId=` |
| GET | `/attendance/records?from=&to=` | own; Admin/HR may pass `?employeeId=` |
| GET | `/attendance/reports/monthly?year=&month=` | own; Admin/HR may pass `?employeeId=` |

Arrival after **09:30 UTC** is recorded as `Late`. A day under **4 hours** becomes `HalfDay`,
except that an already-late day stays `Late` so the lateness is not lost.

A second check-in on the same day is **409** — allowing it would reset the arrival time and
erase a `Late` status. Checking out without checking in is **422**; a second check-out is 409.

**Monthly report**
```json
{
  "employeeId": 1, "employeeName": "Asha Rao", "year": 2026, "month": 3,
  "daysPresent": 2, "daysLate": 0, "halfDays": 0,
  "workingDaysInMonth": 22,
  "daysAbsent": 17,
  "daysOnApprovedLeave": 3,
  "totalHours": 16, "attendanceRate": 9.09
}
```

Approved leave is subtracted from absence — counting it as absent would punish employees for
leave the company granted. A request spanning a month boundary contributes only the part
inside the window.

## Reports

All of `/reports` is **Admin, HR** only.

| Method | Path | Returns |
|---|---|---|
| GET | `/reports/employees` | Headcount, status split, average tenure, per-department counts |
| GET | `/reports/departments/{id}` | Manager, headcount, distinct designations |
| GET | `/reports/attendance?from=&to=` | Present/late/half-day counts, open records, hours |
| GET | `/reports/leave?from=&to=` | Counts by status and by type, approved working days |

An inverted date range is **422** on both ranged reports. The attendance average covers closed
records only, so an open day does not drag it toward zero.
