# Architecture

## Layers

```
┌─────────────────────────────────────────────────────────────┐
│  HRManagement.Api                                           │
│  Controllers · JWT bearer auth · exception middleware        │
│  Swagger · CurrentUser (reads claims)                        │
└───────────────────────────┬─────────────────────────────────┘
                            │ depends on
┌───────────────────────────▼─────────────────────────────────┐
│  HRManagement.Application                                    │
│  Services (Auth, Employee, Department, Leave, Attendance,    │
│  Report) · DTOs · interfaces · mapping                       │
│  Declares IRepository / IUnitOfWork / IClock / ICurrentUser   │
└───────────────────────────┬─────────────────────────────────┘
                            │ depends on
┌───────────────────────────▼─────────────────────────────────┐
│  HRManagement.Domain                                         │
│  Entities with their own rules · enums · exceptions          │
│  No framework references at all                              │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│  HRManagement.Infrastructure                                 │
│  EF Core DbContext · configurations · repositories           │
│  UnitOfWork · BCrypt hasher · JWT token service · clock       │
│  Implements the Application interfaces                       │
└─────────────────────────────────────────────────────────────┘
```

Dependencies point inwards. `Domain` references nothing. `Application` references only
`Domain`. `Infrastructure` implements the interfaces that `Application` declares, and `Api`
composes the three at startup. The practical payoff is that every service is unit-testable
against mocks with no database — 95 of the 137 tests never open a connection.

## Where the rules live

Rules that must hold no matter who calls them sit on the entity:

| Rule | Lives in |
|---|---|
| Weekends are not deducted from a leave balance | `LeaveRequest.WorkingDays` |
| A half day must start and end on one date | `LeaveRequest.Create` |
| Nobody approves their own leave | `LeaveRequest.Decide` |
| A balance cannot go negative; unpaid leave is exempt | `LeaveBalance.CanAbsorb` / `Consume` |
| Cancelling twice cannot manufacture entitlement | `LeaveBalance.Restore` (clamped at zero) |
| Late arrival is not overwritten by a short day | `AttendanceRecord.CheckOut` |
| A manager must belong to the department they manage | `Department.AssignManager` |

Rules that need to look at other rows sit in the service: overlap detection, duplicate
employee numbers, and the balance check at apply time.

## The two-phase balance check

A leave request's balance is checked twice, deliberately:

1. **On apply** — so the employee is told immediately rather than after an approver's time is spent.
2. **On approve** — because another request may have consumed the balance in between.

The second check is the authoritative one. Approval and deduction run inside one transaction:
an approved leave that failed to deduct is free leave, and a deduction without an approval is a
stolen day. If `Consume` throws, the whole decision rolls back and the request stays pending.

## Error handling

Domain exceptions carry no HTTP knowledge. `ExceptionHandlingMiddleware` maps them once:

| Exception | Status | Meaning |
|---|---|---|
| `NotFoundException` | 404 | The row does not exist |
| `ConflictException` | 409 | Collides with existing state (duplicate, already done) |
| `BusinessRuleException` | 422 | Well-formed but breaks a rule |
| `ForbiddenException` | 403 | Authenticated, but not allowed |
| anything else | 500 | Logged with a trace id; the body says nothing specific |

Every response is `application/problem+json` and carries a `traceId`. A 500 never returns a
stack trace or an internal message.
