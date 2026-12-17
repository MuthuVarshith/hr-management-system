# HR Management API

An ASP.NET Core 10 Web API for employees, departments, leave, attendance and reporting, built in
C# with Entity Framework Core, JWT authentication and role-based access control. Layered so the
business rules unit-test against mocks with no database.

An Angular 22 frontend in `frontend/` consumes the API — see [Screenshots](#screenshots)
and [Frontend](#frontend).

**137 automated tests** — 95 unit, 42 integration — building in Release with warnings as errors.

## What it does

| Module | Behaviour |
|---|---|
| **Authentication** | Registration and login, JWT bearer tokens, Admin / HR / Employee roles, role-based authorization |
| **Employees** | CRUD, department assignment, search across name, email and employee number, paging |
| **Departments** | Create and update, assign a manager, manage employee relationships |
| **Leave** | Applications, approval and rejection, cancellation, history, balance calculation |
| **Attendance** | Check-in and check-out, daily records, monthly reports |
| **Reporting** | Employee statistics, department reports, attendance summaries, leave reports |

## The parts worth reading

Most of an HR system is CRUD. These are the parts that are not:

**Weekends are not leave.** A Friday-to-Monday request costs two days, not four
(`LeaveRequest.WorkingDays`). A request made entirely of weekend dates would deduct nothing and
approve nothing, so it is rejected as a mistake rather than stored as a no-op.

**The balance is checked twice, deliberately.** Once when the employee applies, so they are told
immediately; once when an approver decides, because another request may have consumed the
balance in between. Approval and deduction run inside one transaction — an approved leave that
failed to deduct is free leave, and a deduction without an approval is a stolen day. If the
second check fails, the whole decision rolls back and the request stays pending.

**Cancelling returns the days, but only if they were taken.** A cancelled *approved* request
credits its days back; a cancelled *pending* request credits nothing, because it never consumed
any. The restore is clamped at zero so a double cancel cannot manufacture entitlement.

**Nobody approves their own leave.** Enforced on the entity (`LeaveRequest.Decide`), not in a
controller, so it holds for every caller. HR has the role to reach the endpoint and still gets
403 on their own request.

**Approved leave is not absence.** The monthly attendance report subtracts it; counting it as
absent would punish employees for leave the company granted. A request spanning a month boundary
contributes only the part inside the window, so it is not double-counted across two reports.

**Lateness survives a short day.** A day under four hours becomes `HalfDay` — unless the arrival
was already late, in which case it stays `Late`. Arriving late and leaving early is still
lateness, and overwriting it would hide the problem.

**Unpaid leave has no entitlement to exhaust**, so it is never balance-checked. That is the whole
point of it.

## Running it

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Nothing else.

```bash
git clone https://github.com/MuthuVarshith/hr-management-api.git
cd hr-management-api
dotnet run --project src/HRManagement.Api
```

A fresh clone works with no configuration. In Development the API creates a local SQLite
database, generates a JWT signing key for the run, and seeds an admin whose password it prints
**once** to the console:

```
[dev] No Jwt:SigningKey configured - generated an ephemeral one for this run.
[dev] Seeded admin: admin@hrmanagement.local / Dev-xxxxxxxxxxxxxxxx!
[dev] Generated for this run only. Set Seed:AdminPassword in user-secrets to keep one.
```

Copy that password — it is not stored anywhere readable. Swagger is at `/swagger`; paste the
token from `POST /api/auth/login` into its **Authorize** box.

To keep a stable key and password between runs:

```bash
cd src/HRManagement.Api
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 characters>"
dotnet user-secrets set "Seed:AdminPassword" "<a password>"
```

## Tests

```bash
dotnet test
```

| Suite | Count | What it covers |
|---|---|---|
| `HRManagement.Tests` | 95 | Domain rules and service orchestration, against mocks, no database |
| `HRManagement.IntegrationTests` | 42 | The real application over HTTP via `WebApplicationFactory`, on in-memory SQLite |

The integration tests host the same `Program` that ships — routing, middleware, authentication,
authorization and persistence all run. They sign in over the real login endpoint and carry real
tokens, so a broken role attribute fails a test rather than reaching production.

Coverage:

```bash
dotnet test --collect:"XPlat Code Coverage"
```

### What the tests actually assert

Not just happy paths. A sample:

- Friday-to-Monday is two working days; a weekend-only request is 422
- A half day across two dates is 422; a half day deducts exactly 0.5
- Overlapping dates return 409 and name the request that already covers them
- Approving beyond the balance rolls back and leaves the request pending
- An approver deciding their own request is 403, even as HR
- An employee reading a colleague's leave history is 403; HR gets 200
- A second check-in the same day is 409; checking out without checking in is 422
- 09:30 exactly is on time, 09:31 is late; a 4.0-hour day is full, 3.9 is half
- March 2026 has 22 weekdays, and three approved leave days leave 17 absences, not 20
- A 404 is `application/problem+json`, carries a `traceId`, and contains no stack trace
- `pageSize=5000` is clamped to 100

## Configuration

| Setting | Development | Anywhere else |
|---|---|---|
| `Database:Provider` | `Sqlite` | `SqlServer` |
| `ConnectionStrings:Default` | a local file | your server |
| `Jwt:SigningKey` | generated per run | **required**; the process refuses to start without one |
| `Seed:AdminPassword` | generated and printed once | required, or no admin is seeded |

No key, password or connection secret is committed. Outside Development a missing signing key is
a deployment mistake, so the process fails fast at startup rather than returning a 500 on the
first login.

Every setting can be supplied as an environment variable with `__` for `:`, e.g.
`Jwt__SigningKey`.

## Docker

```bash
cp .env.example .env     # then fill in the three passwords
docker compose up --build
```

Brings up SQL Server 2022 and the API on `http://localhost:8080`. Compose waits for SQL Server's
health check before starting the API, because the migration step fails if it connects too early.
The runtime image runs as the non-root `app` user. No password is baked into either file — both
read from `.env`, which is gitignored.

## Database

EF Core migrations target SQL Server and live in
`src/HRManagement.Infrastructure/Persistence/Migrations`.

```bash
dotnet ef migrations add <Name> \
  --project src/HRManagement.Infrastructure \
  --startup-project src/HRManagement.Api \
  --output-dir Persistence/Migrations
```

Six tables with unique constraints that exist for reasons documented in
[docs/02-entity-relationships.md](docs/02-entity-relationships.md) — including one balance row
per employee, type and year (a retried seed would otherwise double someone's entitlement) and one
attendance record per employee per day (so a duplicate check-in cannot slip through two
concurrent requests).

## Project layout

```
src/
  HRManagement.Domain/          entities with their own rules, enums, exceptions. No framework refs
  HRManagement.Application/     services, DTOs, interfaces, mapping
  HRManagement.Infrastructure/  EF Core, repositories, unit of work, BCrypt, JWT, clock
  HRManagement.Api/             controllers, middleware, Swagger, composition root
tests/
  HRManagement.Tests/           95 unit tests
  HRManagement.IntegrationTests/ 42 tests over real HTTP
docs/
  01-architecture.md            layers, where each rule lives, error mapping
  02-entity-relationships.md    ERD, every constraint and why it exists
  03-api-endpoints.md           every endpoint, role, and status code
  HRManagement.postman_collection.json   51 requests, 36 with assertions
```

Dependencies point inwards: `Domain` references nothing, `Application` references only `Domain`,
`Infrastructure` implements what `Application` declares, and `Api` composes them.

## Security

- **BCrypt** password hashing at work factor 12
- **JWT bearer** with issuer, audience, lifetime and signature all validated, and `ClockSkew` set
  to zero — the five-minute default lets an expired token keep working
- **Role-based authorization** on every endpoint; `/reports` is Admin and HR only
- **Row-level checks** beyond roles: an employee naming another employee's id in a query string
  gets 403, so records cannot be read by editing the number in the URL
- **Login does not leak which accounts exist** — an unknown email and a wrong password return the
  same status and the same body, and a hash is verified even when the user is missing so the
  timing does not differ either
- **Registration is Admin-only.** Staff do not self-register into an HR system; an open endpoint
  would let anyone mint themselves an HR account
- **Errors reveal nothing.** Domain exceptions map to RFC 7807 problem responses with a trace id;
  a 500 logs the detail and returns none of it

## API

Full reference in [docs/03-api-endpoints.md](docs/03-api-endpoints.md). Enums are accepted and
returned as names (`"Approved"`), with the numeric form also accepted — integer-only binding is a
defect I have hit before, where a client posting `"status": "Delivered"` got a 400 before
reaching any business rule.

| Status | When |
|---|---|
| 400 | Model validation — a malformed body, before any rule runs |
| 401 | No token, or an invalid one |
| 403 | Authenticated but not allowed, including row-level denials |
| 404 | The row does not exist |
| 409 | Collides with existing state: duplicate key, already checked in, already cancelled |
| 422 | Well-formed but breaks a rule: insufficient balance, weekend-only leave, month 13 |

## Screenshots

The Angular frontend, running against this API with seeded data.

| Dashboard (HR) | Employees |
| --- | --- |
| ![Dashboard](docs/screenshots/01-dashboard-hr.png) | ![Employees](docs/screenshots/02-employees.png) |

| Departments | Leave approvals |
| --- | --- |
| ![Departments](docs/screenshots/03-departments.png) | ![Leave approvals](docs/screenshots/04-approvals.png) |

The same app signed in as an Employee: no HR navigation, and their own balances and history.
The approved request shows the decision note left by HR.

| My leave (Employee) | Attendance |
| --- | --- |
| ![My leave](docs/screenshots/05-my-leave.png) | ![Attendance](docs/screenshots/06-attendance.png) |

## Frontend

An Angular single-page app in `frontend/`, consuming this API over the same JSON contract.
No API change was needed to add it.

- **Angular 22, standalone and zoneless.** No NgModules and no zone.js: change detection is
  driven by signals, so every piece of loaded state is a signal.
- **Lazy-loaded routes.** Each page is its own chunk; the initial bundle is ~74 kB over the wire.
- **One functional `HttpInterceptorFn`** attaches the bearer token and handles the response every
  page would otherwise repeat: a 401 clears the session and returns to sign-in. The login call's
  own 401 is left alone, because that is a wrong password rather than an expired session.
- **Functional route guards.** `authGuard` redirects anonymous users and remembers where they
  were going; `roleGuard('HR', 'Admin')` keeps Employees off the approvals page.
- **`AsyncState` / `ActionState`** hold the loading, data and error bookkeeping once rather than
  in every component, including the first-load-only flag that stops a refresh replacing a table
  with a skeleton.
- **RFC 7807 aware.** `toFailure()` turns a problem response into a message, the field errors
  from a 400, and the `traceId` — which the UI shows, so a bug report can be found in the logs.
- **Role-aware rendering** mirrors the controllers' `[Authorize]` attributes. It is a
  convenience, not a security boundary: the API authorises every request regardless.

### Running the frontend

Start the API first, then:

```bash
cd frontend
npm install
npm start      # http://localhost:4200, proxies /api to http://localhost:5256
npm run build  # production bundle
```

Sign in with the admin credentials the API prints on first run in Development. Other accounts
are created through `POST /api/auth/register`, which is Admin-only.

### Token storage

The JWT is kept in `sessionStorage`, so it dies with the tab. Both `sessionStorage` and
`localStorage` are readable by injected script, so neither defends against XSS; this is the
narrower of the two. An httpOnly cookie would be the real fix and is not implemented here.

## Known limits

Stated plainly, because a README that only lists strengths is not much use:

- **Public holidays are not modelled.** Leave spanning one is over-counted by a day. Adding a
  holidays table is the fix; the shortcut is marked in `LeaveRequest.WorkingDays`.
- **SQL Server has not actually been run.** Docker is not installed on the machine this was built
  on, so every test and manual check executed against SQLite. The schema, migrations and
  connection strings target SQL Server and the provider is selected by configuration, but that
  path is unexercised.
- **The Docker image has not been built.** Same reason. The `Dockerfile` and `docker-compose.yml`
  are written and reviewed, and CI builds the image on every push, but neither has run locally.
- **Attendance thresholds are UTC.** 09:30 and the four-hour half-day rule do not account for a
  local timezone or shift pattern.
- **No refresh tokens.** A token expires after 60 minutes and the client logs in again.
- **Leave accrual is annual and flat.** Balances are seeded once at the configured entitlement;
  there is no monthly accrual, carry-over or pro-rating for mid-year joiners.
- **The frontend has no automated tests.** It was verified by driving the running app against
  a live API, not by a test suite. Playwright coverage is the obvious next step.
- **CI does not build the frontend.** The workflow builds and tests the .NET solution and the
  Docker image only.
