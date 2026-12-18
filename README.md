# School Management System

A university-style school management system: admissions, registration, coursework, exams, grades and transcripts, advising, discipline, and a tuition ledger with billing and payments. It is a .NET 9 REST API on PostgreSQL with two React 19 portals, one for students and guardians and one for staff.

## Features

- **Admissions:** public application intake and an admissions desk for reviewing applicants.
- **Registration:** course registration with prerequisite checks, waitlists that expire automatically, and an academic calendar.
- **Teaching:** teacher workspace, coursework, attendance, leave, and online exams timed on the server.
- **Grades and records:** grade submission with approval for grade changes, transcripts, degree audit, transfer credit, and a graduation desk.
- **Documents:** signed transcripts and letters (such as enrolment letters) that anyone can check on a public verify page, with revocation and signing-key rotation.
- **Finance:** a double-entry tuition ledger, fee structures, instalments, a cashier desk, waivers and reversals with separation of duties, and automatic financial holds.
- **Online payments:** a checkout flow for tuition (simulated for now, see [Status and roadmap](#status-and-roadmap)).
- **People:** academic advising, discipline cases with appeals, course evaluations, messaging, notifications, and guardian (family) access to a student's records.
- **Reports:** management and registrar reports.
- **Security:** JWT access tokens with refresh tokens in an HttpOnly cookie, Argon2id password hashing, authenticator-app 2FA (required for SuperAdmin), role and resource-ownership authorization, encrypted sensitive columns, an audit log, rate limiting, and idempotency keys.

## Roles

| Role | Portal |
| --- | --- |
| Student | Student portal |
| Guardian | Student portal (family access) |
| Teacher | Staff portal |
| Registrar | Staff portal |
| Secretary | Staff portal |
| Cashier | Staff portal |
| FinanceOfficer | Staff portal |
| FinanceDirector | Staff portal |
| DepartmentHead | Staff portal |
| Dean | Staff portal |
| AcademicVP | Staff portal |
| SuperAdmin | Staff portal (included in nearly every policy) |

The roles are defined in `backend/src/SMS.Domain/Enums/Enums.cs` and the authorization policies in `backend/src/SMS.API/Program.cs`.

## Tech stack

- **Backend:** .NET 9, ASP.NET Core Web API, MediatR, FluentValidation, Entity Framework Core 9 with Npgsql, Swagger (Swashbuckle).
- **Database:** PostgreSQL 16.
- **Frontend:** React 19, Vite 6, Tailwind CSS 3, TanStack Query, axios, zod.
- **Monorepo:** pnpm workspaces and Turborepo.
- **Tests:** xUnit, with integration tests running on SQLite.
- **Ops:** Docker Compose (PostgreSQL, API, two nginx-served portals) and GitHub Actions CI.

## Architecture and repo layout

```
.
├── apps/
│   ├── student-portal/        React app for students and guardians (port 3000)
│   └── staff-portal/          React app for all staff roles (port 3001)
├── packages/
│   ├── api-client/            Typed API client generated from openapi.json (axios + React Query)
│   ├── auth/                  Shared auth context and session handling
│   ├── ui/                    Shared UI components and Tailwind preset
│   └── validation/            Shared zod schemas
├── backend/
│   ├── SMS.sln
│   ├── src/
│   │   ├── SMS.Domain/        Entities, value objects, enums, domain events
│   │   ├── SMS.Application/   Use cases by feature (MediatR commands and queries, validators)
│   │   ├── SMS.Infrastructure/ EF Core DbContext and migrations, security, mail, files, background workers
│   │   └── SMS.API/           Controllers, middleware, startup
│   └── tests/SMS.UnitTests/   Unit and integration tests
├── docker/                    Portal Dockerfile and nginx config
├── docker-compose.yml
└── .env.example
```

The backend follows clean architecture: `SMS.API` depends on `SMS.Application` and `SMS.Infrastructure`, and `SMS.Domain` depends on nothing. Each feature in `SMS.Application/Features` (Admissions, RegistrarPortal, FinancePortal, OnlinePayments and so on) holds its own commands, queries, handlers and DTOs.

In development the portals call a relative `/api`, which Vite proxies to the API at `http://127.0.0.1:5050`. In Docker, each portal's nginx proxies `/api/` to the API container, so the refresh cookie stays first-party and no CORS is needed.

## Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- Node.js 22 and pnpm (the version is pinned in `package.json`; `corepack enable` picks it up)
- Docker, for PostgreSQL or the full stack

## Running locally

### Development (recommended)

1. Start PostgreSQL in Docker. It listens on `127.0.0.1:5433`:

   ```bash
   docker compose up -d postgres
   ```

2. Run the API. It uses `appsettings.Development.json`, listens on `http://127.0.0.1:5050`, applies migrations and seeds demo data on start:

   ```bash
   pnpm backend:run
   ```

   Swagger UI is at http://127.0.0.1:5050/swagger.

3. In another terminal, install the frontend packages and start both portals:

   ```bash
   pnpm install
   pnpm dev
   ```

   - Student portal: http://localhost:3000
   - Staff portal: http://localhost:3001

The development seed prints these demo accounts to the API console. They exist only in a development database:

| Role | Email | Password |
| --- | --- | --- |
| Student | alex.rivera@university.edu | Student@1234! |
| Teacher | alan.turing@university.edu | Faculty@1234! |
| Registrar | elizabeth.vance@university.edu | Registrar@1234! |
| Secretary | clara.oswald@university.edu | Secretary@1234! |
| Cashier | sarah.jenkins@university.edu | Cashier@1234! |
| Finance | robert.fischer@university.edu | Finance@1234! |
| Department head | linus.torvalds@university.edu | Chair@1234! |
| Dean | margaret.hamilton@university.edu | Dean@1234! |

2FA is not enforced in Development (`Security:EnforceMandatoryMfa` is `false` there).

If seeding fails because an old Docker volume predates the migrations, reset it with `docker compose down -v`.

### Without Docker

Run PostgreSQL 16 yourself and either expose it on `localhost:5433` with user `postgres` / password `postgres` and a database named `sms_enterprise`, or point the API at your own database:

```bash
ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=sms_enterprise;Username=postgres;Password=..." pnpm backend:run
```

Then start the portals with `pnpm install` and `pnpm dev` as above.

### Full stack in Docker

1. Copy the example environment file and fill it in:

   ```bash
   cp .env.example .env
   ```

   `JWT_SECRET_KEY` and `DATA_PROTECTION_KEY` are required; the API refuses to start without them. To create the first SuperAdmin, set `BOOTSTRAP_ADMIN_EMAIL` and `BOOTSTRAP_ADMIN_PASSWORD`, then remove them after the first sign-in. That account must enrol an authenticator app when it first signs in.

2. Build and start everything:

   ```bash
   docker compose --profile app up -d --build
   ```

   - Student portal: http://localhost:3000
   - Staff portal: http://localhost:3001

   The API runs in Production mode and is reached only through the portals at `/api`. Swagger and the demo seed are off in Production.

## Configuration

The API reads standard ASP.NET Core configuration: `appsettings.json`, `appsettings.Development.json`, then environment variables (use `__` for nesting, for example `JwtSettings__SecretKey`). Never commit real secrets; `.env` is git-ignored.

### Docker Compose variables (`.env`)

| Variable | Purpose |
| --- | --- |
| `POSTGRES_PASSWORD` | PostgreSQL password |
| `JWT_SECRET_KEY` | JWT signing key, at least 32 bytes (required) |
| `DATA_PROTECTION_KEY` | Key for encrypted columns, at least 32 characters (required). Losing it makes those columns unreadable. |
| `JWT_ISSUER`, `JWT_AUDIENCE` | Token issuer and audience |
| `MIGRATE_ON_STARTUP` | Apply EF migrations when the API starts (default `true`) |
| `BOOTSTRAP_ADMIN_EMAIL`, `BOOTSTRAP_ADMIN_PASSWORD` | First-run SuperAdmin (password at least 12 characters) |
| `DOCUMENT_SIGNING_KEY` | Signs issued documents; falls back to the JWT key when empty |
| `DOCUMENT_SIGNING_PREVIOUS_KEY` | Old signing key, so documents keep verifying after rotation |
| `COMPOSE_NETWORK_CIDR` | Optional. Network trusted to send `X-Forwarded-For` (default `172.16.0.0/12`) |

### Other API settings

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | PostgreSQL connection string (required) |
| `JwtSettings:AccessTokenLifetimeMinutes`, `JwtSettings:RefreshTokenLifetimeDays` | Token lifetimes (10 minutes and 7 days by default) |
| `Security:EnforceMandatoryMfa` | Require 2FA enrolment (on outside Development) |
| `Security:TrustForwardedHeaders`, `Security:KnownProxies`, `Security:KnownNetworks` | Reverse-proxy trust |
| `Cors:AllowedOrigins` | Allowed browser origins outside Development |
| `Email:Host`, `Email:Port`, `Email:User`, `Email:Password`, `Email:From`, `Email:EnableSsl` | SMTP for password-reset email |
| `App:PasswordResetUrl` | Base URL used in reset links (default `http://localhost:3000`) |
| `Payments:Mode` | `Simulated` or `Disabled` (default `Disabled`; `Simulated` in Development) |
| `Payments:StudentPortalUrl` | Student portal URL used by the payment checkout |
| `DataProtection:KeysPath` | Where ASP.NET data-protection keys are stored |

## Database migrations

Migrations live in `backend/src/SMS.Infrastructure/Persistence/Migrations`. In Development they are applied automatically when the API starts; elsewhere when `Database:MigrateOnStartup` is `true`.

The EF tools are pinned in `backend/dotnet-tools.json`. From `backend/`:

```bash
dotnet tool restore

# Add a migration
dotnet ef migrations add <Name> --project src/SMS.Infrastructure --startup-project src/SMS.Infrastructure

# Apply migrations to the database
dotnet ef database update --project src/SMS.Infrastructure --startup-project src/SMS.Infrastructure

# Check the model and migrations are in sync (CI runs this)
dotnet ef migrations has-pending-model-changes --project src/SMS.Infrastructure --startup-project src/SMS.Infrastructure
```

The design-time factory connects to `localhost:5433` (the Docker database) unless `SMS_MIGRATIONS_CONNECTION` is set.

## Regenerating the API client

The portals use types generated from the API's OpenAPI document. After changing an endpoint or DTO, build the API, export the spec and regenerate. From `backend/`:

```bash
dotnet build SMS.sln
ASPNETCORE_ENVIRONMENT=Development dotnet swagger tofile --output ../packages/api-client/openapi.json src/SMS.API/bin/Debug/net9.0/SMS.API.dll v1
```

Then from `packages/api-client/`:

```bash
pnpm generate:api
```

## Tests and checks

Backend (about 170 xUnit tests; the integration tests use SQLite, so no database is needed):

```bash
dotnet test backend/SMS.sln
```

Frontend type checks and build:

```bash
pnpm check-types
pnpm build
```

CI (`.github/workflows/ci.yml`) runs the backend build, tests and migration check, and the frontend type check and build, on every push and pull request.

## Health checks

- `GET /api/health`: the API process is up.
- `GET /api/health/ready`: the database is reachable.

## Status and roadmap

The core system works end to end. These parts are not finished yet:

- **Payments are simulated.** `SimulatedPaymentGateway` stands in for a real gateway; no money moves. A Chapa or Telebirr adapter is still to be written.
- **Password-reset email needs SMTP.** Without `Email:Host`, nothing is sent; in Development the reset link is only written to the log.
- **Uploads are stored on local disk** (`Storage/Uploads`), not in object storage.
- **Redis is configured but unused.** `ConnectionStrings:Redis` exists in settings, but no code reads it yet.
- **No frontend tests** yet.
- **No license** file yet.
