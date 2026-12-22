# School Management System

A university-style school management system: admissions, registration, coursework, exams, grades and transcripts, advising, discipline, and a tuition ledger with billing and payments. It is a .NET 10 REST API on PostgreSQL with two React 19 portals, one for students and guardians and one for staff. Amounts are in Ethiopian birr (ETB). It is built to run on a server on the school's own campus network.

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
- **Security:** JWT access tokens with refresh tokens in an HttpOnly cookie, Argon2id password hashing, authenticator-app 2FA (required for every staff role, including teachers; optional for students and guardians), role and resource-ownership authorization, encrypted sensitive columns, an audit log, rate limiting, and idempotency keys.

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

- **Backend:** .NET 10 (LTS), ASP.NET Core Web API, MediatR, FluentValidation, Entity Framework Core 10 with Npgsql, Swagger (Swashbuckle).
- **Database:** PostgreSQL 16.
- **Frontend:** React 19, Vite 6, Tailwind CSS 3, TanStack Query, axios, zod.
- **Monorepo:** pnpm workspaces and Turborepo.
- **Tests:** xUnit, with integration tests running on SQLite.
- **Ops:** Docker Compose (PostgreSQL, API, two nginx-served portals, a Caddy HTTPS gateway and a backup service) and GitHub Actions CI.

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
├── docker/                    Portal Dockerfile, nginx and Caddy (HTTPS) config, backup script
├── docker-compose.yml
└── .env.example
```

The backend follows clean architecture: `SMS.API` depends on `SMS.Application` and `SMS.Infrastructure`, and `SMS.Domain` depends on nothing. Each feature in `SMS.Application/Features` (Admissions, RegistrarPortal, FinancePortal, OnlinePayments and so on) holds its own commands, queries, handlers and DTOs.

In development the portals call a relative `/api`, which Vite proxies to the API at `http://127.0.0.1:5050`. In Docker, the Caddy gateway serves each portal over HTTPS on its own hostname, and each portal's nginx proxies `/api/` to the API container, so the refresh cookie stays first-party and no CORS is needed.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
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

To try the K-12 school instead, start the API against an empty database with `Institution__Mode=K12`. It seeds a demo school (KG 1 to Grade 12, the 2026/27 school year with two semesters, class Grade 7 A with its homeroom teacher and timetable, staff, a pupil in 7A with her guardian, and a Grade 7 pupil not yet placed in a class) and prints these accounts:

| Shown as | Email | Password |
| --- | --- | --- |
| Principal | dawit.haile@school.test | Principal@1234! |
| Vice principal | selam.getachew@school.test | Vice@1234! |
| Teacher (homeroom teacher of 7A) | meron.bekele@school.test | Teacher@1234! |
| Registrar | yared.mekonnen@school.test | Registrar@1234! |
| Cashier | lidya.assefa@school.test | Cashier@1234! |
| Finance | samuel.girma@school.test | Finance@1234! |
| Pupil (Grade 7 A) | hana.tesfaye@school.test | Pupil@1234! |
| Pupil (Grade 7, no class yet) | abel.kebede@school.test | Pupil@1234! |
| Guardian | tesfaye.alemu@school.test | Guardian@1234! |

To try marks and report cards: sign in as Meron Bekele and open a subject class under Teaching to enter and submit its marks (Meron teaches most 7A subjects; the registrar can give the rest to her in Classes). Under Homeroom results she gives conduct and comments and sends the class's results to the principal. Dawit Haile approves them under Results, and Hana and her guardian then see the report card. After the second semester, the promotion list moves pupils to the next grade once the principal approves it.

To try monthly fees: sign in as Samuel Girma (finance) and open the finance page. Set Grade 7's monthly fee, registration fee and late fee, then press *Generate bills* for a month. Each pupil in a class that month gets a bill, and the first bill of the year includes the registration fee. Lidya Assefa (cashier) takes payments as usual. Hana's guardian sees the bills by month. *Add late fees* charges bills that are unpaid after their due date, and *Discount* on a bill records a waiver, for example a sibling discount.

The school type is stored in the database on first start, so an existing university database stays a university whatever `Institution__Mode` says.

To try signing in without email: Hana signs in with her student ID `STU-2026-0701` (any case) and her father Tesfaye with his phone number, typed in any common form (`0911 000 202`, `+251-911-000202`). As Yared Mekonnen (registrar), open *Sign-in and guardians* on the registrar desk and choose class Grade 7 A. *Add guardian* with a phone number makes a new parent account and a printable sign-in slip with a one-time password. Signing in with it asks the parent to choose their own password. *Reset password* makes a new slip for a pupil or parent who forgot theirs. Pupils sign in on their own from the grade set in *School settings* (Grade 7 by default).

2FA is not enforced in Development (`Security:EnforceMandatoryMfa` is `false` there). Everywhere else, staff must set up an authenticator app the first time they sign in.

If seeding fails because an old Docker volume predates the migrations, reset it with `docker compose down -v`.

### Without Docker

Run PostgreSQL 16 yourself and either expose it on `localhost:5433` with user `postgres` / password `postgres` and a database named `sms_enterprise`, or point the API at your own database:

```bash
ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=sms_enterprise;Username=postgres;Password=..." pnpm backend:run
```

Then start the portals with `pnpm install` and `pnpm dev` as above.

### Full stack in Docker

This is how the system runs on the campus server; see [Campus deployment](#campus-deployment) for the full setup. In short:

```bash
cp .env.example .env        # then fill it in
docker compose --profile app up -d --build
```

The portals are then at `https://STUDENT_HOST` and `https://STAFF_HOST` (by default `https://student.school.internal` and `https://staff.school.internal`). The API runs in Production mode and is reached only through the portals at `/api`. Swagger and the demo seed are off in Production.

## Campus deployment

The system runs on one server on the campus network. Students and staff open it in a browser on any computer or phone connected to that network. Everything runs in Docker:

| Service | What it does |
| --- | --- |
| `gateway` | Caddy. The only service the campus network can reach (ports 80 and 443). Serves both portals over HTTPS. |
| `student-portal`, `staff-portal` | The two web apps (nginx), which pass `/api` requests on to the API |
| `api` | The .NET API. Applies database migrations when it starts. |
| `postgres` | The database. Reachable only from the server itself (`127.0.0.1:5433`). |
| `backup` | Backs everything up once a day into the `backups` folder |

### 1. Prepare the server

- A Linux server (or a Windows machine with Docker Desktop) that stays on. 4 GB of RAM and 50 GB of disk is enough for one campus to start with.
- Install Docker and set it to start when the server boots. The containers restart by themselves after a reboot.
- Give the server a fixed IP address on the campus network.
- **Turn on automatic time sync (NTP).** The 6-digit codes from authenticator apps depend on the server's clock. If the clock drifts by more than about a minute, staff cannot sign in.

### 2. Configure

```bash
cp .env.example .env
```

Fill in `.env`:

- `INSTITUTION_MODE`: `University` or `K12` (a school from KG to Grade 12), and `SCHOOL_NAME`. **Choose carefully: the school type is fixed once the first student is added.** Until then a SuperAdmin can change it under *School settings*.
- `POSTGRES_PASSWORD`, `JWT_SECRET_KEY`, `DATA_PROTECTION_KEY` and `DOCUMENT_SIGNING_KEY`: long random values. Create each with `openssl rand -base64 48`.
- `BOOTSTRAP_ADMIN_EMAIL` and `BOOTSTRAP_ADMIN_PASSWORD`: the first SuperAdmin account. Remove both after the first sign-in.
- `STUDENT_HOST` and `STAFF_HOST`: the addresses people type into the browser. The defaults are `student.school.internal` and `staff.school.internal`.

**Keep a copy of `.env` somewhere safe, away from the server** (for example a password manager, or a USB stick in a locked drawer). `DATA_PROTECTION_KEY` encrypts national IDs and authenticator secrets: if it is lost, that data cannot be recovered, even from backups. The backups do not contain `.env`.

### 3. Point the hostnames at the server

Both hostnames must lead to the server's IP address. On a campus network, add two DNS records in the router or the campus DNS server:

```
student.school.internal  ->  <server IP>
staff.school.internal    ->  <server IP>
```

Phones cannot be configured any other way, so a DNS record is the way to go. For a quick test from a single computer you can add the two lines to its hosts file instead.

### 4. Start

```bash
docker compose --profile app up -d --build
docker compose ps          # every service should be "running" (api "healthy") after about a minute
```

### 5. Trust the campus certificate on every device

The gateway is its own certificate authority, so HTTPS works without the internet. Each computer and phone must trust its root certificate once, or the browser shows a security warning. Copy the certificate off the server:

```bash
docker compose cp gateway:/data/caddy/pki/authorities/local/root.crt ./sms-campus-root.crt
```

Then install `sms-campus-root.crt` (you can share it on a USB stick, by email or from a shared folder):

- **Windows:** double-click it, choose *Install Certificate*, *Local Machine*, and place it in *Trusted Root Certification Authorities*.
- **macOS:** open it in *Keychain Access*, add it to the *System* keychain, then open it and set *Trust* to *Always Trust*.
- **Android:** *Settings*, *Security*, *Encryption & credentials*, *Install a certificate*, *CA certificate*.
- **iPhone/iPad:** open the file to install the profile (*Settings*, *Profile Downloaded*), then turn it on under *Settings*, *General*, *About*, *Certificate Trust Settings*.

The certificate stays valid for 10 years and is part of the backups. If the `caddy_data` volume is lost and not restored, Caddy creates a new one and every device has to trust the new certificate.

If the school has a real domain name and the server is reachable from the internet, Caddy can use free public certificates instead; see the comments in `docker/Caddyfile`.

### 6. First sign-in

Open `https://STAFF_HOST` and sign in with the bootstrap admin. You will be asked to set up an authenticator app (Google Authenticator, Microsoft Authenticator or any TOTP app). Then remove `BOOTSTRAP_ADMIN_EMAIL` and `BOOTSTRAP_ADMIN_PASSWORD` from `.env` and run `docker compose --profile app up -d` again.

Every staff member, teachers included, sets up an authenticator app at their first sign-in. If someone loses their phone, a SuperAdmin can reset their 2FA.

### Backups

The `backup` service takes a backup every day at `BACKUP_TIME` (default 02:00, server time zone `TZ`) and keeps `BACKUP_KEEP_DAYS` days (default 14). Each backup is two files in the `backups` folder next to `docker-compose.yml`:

| File | Contains |
| --- | --- |
| `sms-db-YYYYMMDD-HHMM.dump` | The whole database |
| `sms-files-YYYYMMDD-HHMM.tar.gz` | Uploaded files (deposit slips, documents), the API's key ring and the campus certificate authority |

Take a backup right now (for example before an upgrade):

```bash
docker compose run --rm backup now
```

See what the backup service has been doing:

```bash
docker compose logs backup
```

The backups hold the whole school's data, including student records: only administrators should be able to open the folder or the disk you copy it to.

**Copy the backups folder off the server regularly**, for example weekly to a USB disk or another computer. A backup on the same disk does not survive a disk failure, a theft or a fire.

### Restoring a backup

Restoring replaces the current database and files with the backup's. Pick the backup by its date and time (`STAMP`, for example `20261222-0200`):

```bash
docker compose stop api gateway
docker compose run --rm backup restore 20261222-0200
docker compose start api gateway
```

The backup is first loaded into a separate database. The current database is only replaced once that has worked, so a damaged backup file leaves the current data as it was. To restore on a new server, set it up with the **same `.env`** (steps 1 to 4), copy the backup files into its `backups` folder, then run the three commands above.

To look inside a backup without touching the live data, restore it into another database name:

```bash
docker compose run --rm backup restore 20261222-0200 sms_restore_check
docker compose exec postgres psql -U postgres -d sms_restore_check
```

Delete that database afterwards with `docker compose exec postgres dropdb -U postgres sms_restore_check`.

### Updating to a new version

```bash
docker compose run --rm backup now        # always back up first: the API changes the database when it starts
git pull
docker compose --profile app up -d --build
```

### Do not run `docker compose down -v` on the server

`-v` deletes the database, uploaded files, keys and certificates. `docker compose down` (without `-v`) and `docker compose restart` are safe.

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
| `STUDENT_HOST`, `STAFF_HOST` | Hostnames of the two portals (default `student.school.internal`, `staff.school.internal`) |
| `BACKUP_DIR`, `BACKUP_TIME`, `BACKUP_KEEP_DAYS` | Backup folder (default `./backups`), daily time (default `02:00`) and days to keep (default `14`) |
| `TZ` | Time zone for the backup schedule (default `Africa/Addis_Ababa`) |
| `INSTITUTION_MODE`, `SCHOOL_NAME` | `University` or `K12`, and the school's name. Used on the first start only (see [Campus deployment](#2-configure)) |

### Other API settings

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | PostgreSQL connection string (required) |
| `JwtSettings:AccessTokenLifetimeMinutes`, `JwtSettings:RefreshTokenLifetimeDays` | Token lifetimes (10 minutes and 7 days by default) |
| `Security:EnforceMandatoryMfa` | Require 2FA enrolment (on outside Development) |
| `Security:TrustForwardedHeaders`, `Security:KnownProxies`, `Security:KnownNetworks` | Reverse-proxy trust |
| `Cors:AllowedOrigins` | Allowed browser origins outside Development |
| `Email:Host`, `Email:Port`, `Email:User`, `Email:Password`, `Email:From`, `Email:EnableSsl` | SMTP for password-reset email |
| `App:PasswordResetUrl` | Base URL used in reset links (default `http://localhost:3000`; set from `STUDENT_HOST` in Docker) |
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

The portals use types generated from the API's OpenAPI document. After changing an endpoint or DTO, run the API in Development (`pnpm backend:run`) and save its spec. From `packages/api-client/`:

```bash
curl -o openapi.json http://127.0.0.1:5050/swagger/v1/swagger.json
```

Then, still in `packages/api-client/`:

```bash
pnpm generate:api
```

## Tests and checks

Backend (about 200 xUnit tests; the integration tests use SQLite, so no database is needed):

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
