# Entity relationships

```
                    ┌──────────────┐
                    │  Department  │
                    │──────────────│
                    │ Id (PK)      │
                    │ Name         │
                    │ Code (UQ)    │
         ┌─────────▶│ ManagerEmpId │ (FK, nullable, RESTRICT)
         │          └──────┬───────┘
         │                 │ 1
         │                 │
         │                 │ *
         │          ┌──────▼───────────┐
         │          │    Employee      │
         │          │──────────────────│
         └──────────│ Id (PK)          │
                    │ EmployeeNumber UQ│
                    │ Email (UQ)       │
                    │ DepartmentId FK  │ (RESTRICT)
                    │ DateOfJoining    │
                    │ Designation      │
                    │ Status           │
                    └─┬──────┬───────┬─┘
                      │ 1    │ 1     │ 1
          ┌───────────┘      │       └──────────────┐
          │ *                │ *                    │ *
┌─────────▼────────┐ ┌───────▼─────────┐ ┌──────────▼─────────┐
│  LeaveRequest    │ │  LeaveBalance   │ │ AttendanceRecord   │
│──────────────────│ │─────────────────│ │────────────────────│
│ Id (PK)          │ │ Id (PK)         │ │ Id (PK)            │
│ EmployeeId FK    │ │ EmployeeId FK   │ │ EmployeeId FK      │
│ LeaveType        │ │ LeaveType       │ │ WorkDate           │
│ StartDate        │ │ Year            │ │ CheckInUtc         │
│ EndDate          │ │ EntitledDays    │ │ CheckOutUtc (null) │
│ IsHalfDay        │ │ UsedDays        │ │ Status             │
│ Status           │ │                 │ │                    │
│ DecidedByEmpId   │ │ UQ(EmpId,Type,  │ │ UQ(EmpId,WorkDate) │
│ CASCADE          │ │     Year)       │ │ CASCADE            │
└──────────────────┘ │ CASCADE         │ └────────────────────┘
                     └─────────────────┘

┌──────────────┐
│     User     │
│──────────────│
│ Id (PK)      │
│ Email (UQ)   │
│ PasswordHash │
│ Role         │
│ EmployeeId FK│ (nullable, RESTRICT) ──▶ Employee
└──────────────┘
```

## Why each constraint exists

| Constraint | Reason |
|---|---|
| `Users.Email` unique | Two concurrent registrations would otherwise create two logins for one address |
| `Employees.EmployeeNumber` unique | It is the identifier people quote; duplicates make it useless |
| `Employees.Email` unique | Used to link a login to a person |
| `Departments.Code` unique | Short code used in reports and imports |
| `LeaveBalances (EmployeeId, LeaveType, Year)` unique | A retried seed would otherwise double someone's entitlement |
| `AttendanceRecords (EmployeeId, WorkDate)` unique | Stops a duplicate check-in slipping through two concurrent requests |
| `Employees.DepartmentId` indexed | Filtering by department is the most common query |
| `LeaveRequests (EmployeeId, StartDate, EndDate)` indexed | Overlap detection and history both filter on this |

## Delete behaviour

`Employee → Department` and `User → Employee` are **RESTRICT**: deleting a department must
never silently delete its staff, and the service returns 409 telling the caller to reassign
them first. `Department → Manager → Department` is a cycle, so neither side cascades.

Leave requests, balances and attendance records **CASCADE** from their employee: they have no
meaning without the person they describe.

## Nullability

`User.EmployeeId` is nullable so an Admin can administer the system without being a member of
staff. Every other role requires the link, enforced in `AuthService.RegisterAsync` — an HR
login with no personnel record could not apply for or approve leave.

`AttendanceRecord.CheckOutUtc` is nullable so an open day (checked in, not yet out) is
distinguishable from a zero-length one. `HoursWorked` returns null while it is open, which is
why reports average over closed records only.
