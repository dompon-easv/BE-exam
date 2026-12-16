# Business Esbjerg - Vacation Management System

The project is a full-stack solution designed as an exam project for the 3rd semester of the Computer Science program at SEA Esbjerg for Business Esbjerg (later referred to as "the company").

The company previously used an old vacation planning system that was functional but outdated, as it did not adequately reflect current legislation. Our goal was to create a system that not only resolves this issue, but also allows administrators to adjust configuration settings to reflect potential future changes and remain fully functional over time. To achieve that, we focused on tracking changes in legislation, employees’ work schedules and FTEs, and vacation balances. The system also implements the security measures described in the Security chapter.

---

## 1. Database Schema

During development, we used a local SQLite database (db.db) with sample data injected via a seeder. In production, this is replaced with a managed PostgreSQL database instance (using neon.com), configured via environment variables. The database follows the structure below:

<img width="1660" height="3276" alt="image" src="https://github.com/user-attachments/assets/098c95b9-d78d-44d8-b12b-b21c3f51e3de" />

- **Users (`users`):** Stores account details for all users regardless of role. Each employee has a dedicated row with their `role` stored as an integer enum (`Employee`, `Accountant`, or `SystemOwner`). Each account corresponds to a single role: staff members with administrative duties have two separate user accounts—a standard Employee account for managing their own holidays, and an elevated account for reviewing and managing team requests. Passwords are stored in hashed form (`password_hash`) rather than in plain text, `is_active` allows accounts to be deactivated without losing historical records, and `must_change_password` enforces a mandatory password update on initial login for newly created or administrator-reset accounts.
- **Closed Days (`closed_days`):** A standalone table storing the `date` and `name` of days when the company is closed. Public holidays are fetched from an external API, while manually added company closure days are tracked via the `is_manual` boolean flag.
- **Contracts & Work Schedules (`contracts`, `work_schedules`):** Represents a specific work schedule arrangement and `fte` (full-time equivalent) allocation for a user (`user_id`), bounded by `valid_from` and `valid_to` dates. Whenever an employee's working hours change, a new contract record is created even if no new physical employment contract was signed. Specific working days (`weekday`) and daily `hours` are defined in `work_schedules` and linked to their parent contract via `contract_id`.
- **Vacation Agreements (`vacation_agreements`):** Defines each vacation policy (`title`)—initially the KL Agreement (*6th Week*) and the Danish Holiday Act (*Ferieloven*). The `is_mandatory` and `is_offered` flags distinguish statutory policies from optional company-wide benefits, enabling new policies or legislative updates without schema changes.
- **Vacation Details (`vacation_details`):** Specifies the accrual parameters (`unit` and `rate`) of each policy via `agreement_id`. Day, month, and year-offset columns (`earning_start_day`, `earning_start_month`, `earning_end_day`, `earning_end_month`, `earning_end_offset`, and the corresponding `usage_*` columns) are separated to avoid hard-coded calendar years, allowing the table to serve as a recurring policy template. Additionally, `valid_from` and `valid_to` dates version policy parameters over time without corrupting historical calculations.
- **Holiday Periods & Ledger Entries (`holiday_periods`, `holiday_ledger_entries`):** Implements an append-only ledger instead of static balance snapshots. Each `holiday_periods` record defines the `earning_start`–`earning_end` and `usage_start`–`usage_end` window for a specific user (`user_id`) and policy (`agreement_id`), while `holiday_ledger_entries` records `MonthlyAccrual` and `ScheduleAdjustment` hour movements (`entry_type`, `year`, `month`, `hours`, and `created_at`) linked via `holiday_period_id`. During development, updating accrued hours via a monthly background timer was evaluated and rejected because Fly.io free-tier containers sleep when inactive—a scheduled worker on the 1st of the month would be missed whenever the container is asleep. Instead, accruals are materialized idempotently on demand and available balances are derived dynamically per period from ledger entries, incoming/outgoing transfers, and active holiday requests.
- **Holiday Requests (`holiday_requests`):** Tracks holiday requests submitted by an employee (`user_id`) against a specific holiday period (`balance_id`). Alongside `start_date`, `end_date`, `hours_deducted`, and whether the leave counts toward the statutory main holiday (`is_main_holiday`), each record tracks its `status` across its lifecycle (submission, review, and potential cancellation) together with audit metadata (`created_at`, `reviewed_by_id`, and `reviewed_at`).
- **Holiday Transfer Requests (`holiday_transfer_requests`):** Tracks Accountant-initiated transfers of unused vacation `hours` (such as the statutory 5th holiday week) for an employee (`user_id`) from one holiday period (`from_balance_id`) into the next consecutive period (`to_balance_id`), recorded as `Approved` with `created_at` (nullable `reviewed_by_id` and `reviewed_at` columns are reserved in the schema for a future employee-requested approval flow).

---

## 2. Business Logic

The domain layer implements the rules of the Danish Holiday Act (*Ferieloven*) alongside company-specific policies such as the KL Agreement (*6th Week*), handling accrual calculations, work-schedule deductions, request lifecycles, and period-to-period transfers.

### Core Mechanisms

- **Holiday Ledger & Dynamic Forecasts:** Instead of storing mutable balance counters, the system models holiday balances through `holiday_periods` and `holiday_ledger_entries`. During a period's `earning_start`–`earning_end` window, vacation hours accrue monthly based on the agreement's `rate` scaled by the employee's active contract `fte`. Monthly accruals (`MonthlyAccrual`) and FTE schedule conversions (`ScheduleAdjustment`) are stored in `holiday_ledger_entries`, while available balances are computed dynamically on demand (`ledger entries + approved incoming transfers - outgoing transfers - active/pending holiday requests`), which also powers the **forecast mode** where employees can project their expected balance to a future date before booking.
- **Vacation Booking & Working-Hour Deductions:** When an employee books leave between `start_date` and `end_date`, `hours_deducted` is calculated against their active `work_schedules` rather than calendar days. Weekends, non-working weekdays (for part-time schedules), and company `closed_days` (both public bank holidays and manual closures) are automatically excluded so employees are only charged for hours they were scheduled to work. Bookings are validated against the period's `usage_start`–`usage_end` window and support splitting a single continuous vacation across multiple eligible periods when one period lacks sufficient hours (the `is_main_holiday` column is stored in the schema and defaults to `false` pending automatic classification under *Future Opportunities* `#25`).
- **Holiday Request Lifecycle & Cancellation Flow:** Every booking in `holiday_requests` follows a controlled state lifecycle tracked via `status` and audited with `created_at`, `reviewed_by_id`, and `reviewed_at`:
  - **`Pending`:** Created upon employee submission; hours are reserved against the target period while awaiting review.
  - **`Approved` / `Rejected`:** Reviewed by an Accountant. Rejected requests release any reserved hours, while approved requests transition into *Upcoming* (and subsequently *Completed* once the end date passes).
  - **Cancellation Workflow & Holiday Debt:** Employees cannot simply delete an approved holiday; instead, requesting cancellation flags the booking (`CancellationRequested`) for Accountant confirmation. Once confirmed, the request is marked `Cancelled`, automatically releasing the deducted hours back into the dynamically calculated period balance. Additionally, under the statutory agreement, employees may request holiday with up to 1 week (5 working days) of holiday debt, provided projected accruals bring the balance back to `>= 0.00` hours by the end of the earning period (August 31).
- **Transfer of Unused Holiday Hours (5th Week Carry-Over):** Under the Danish Holiday Act, employees earn five weeks (25 days) of statutory paid holiday per year, where the first four weeks must be used within the holiday period while unused hours from the 5th week (or optional 6th week) can be carried over rather than lost at `usage_end`. Accountants have an option to transfer up to 5 days of holidays to the next period within the same holiday type.
- **Effective-Dated Contracts & Policy Versioning:** Historical calculations are protected through `valid_from` and `valid_to` date ranges on both `contracts` and `vacation_details`. When an employee changes their working hours or `fte` mid-year, a new contract and schedule record is created so prior accruals and past bookings remain tied to the schedule active at that time. Likewise, System Owners update policy rates or rules with a future `valid_from` date without altering historical periods.
- **FTE & Work Schedule Changes (`ScheduleAdjustment`):** Holiday balances are stored in hours while Danish holiday entitlement (*Ferieloven*) corresponds to weeks of leave under an employee's current schedule, changing working hours requires converting remaining accrued hours proportionally. Active contracts lock their `Fte`, `ValidFrom`, and `WorkSchedules` (allowing only `ValidTo` to be updated to end the current arrangement), while new contracts enforce non-overlapping date ranges and require daily schedules to sum to `Fte * 37.0` hours. When a new contract with a different `Fte` is created in `ContractService`, the system first runs accrual catch-up (`GetBalanceAsync` / `AccrueToDateAsync`) so all accruals up to that point are materialized, then calculates the proportional hour difference (`CalculateScheduleConversionDelta`) between the old and new weekly hours for every non-expired holiday period (`UsageEnd >= ValidFrom`). Any resulting delta is saved atomically alongside the new contract as a `ScheduleAdjustment` row in `holiday_ledger_entries`, keeping historical accruals intact while ensuring the employee's remaining balance reflects their new schedule.

---

## 3. Security

Because this system manages personal employee information, employment contracts, and holiday approvals, maintaining data confidentiality and strict access boundaries is critical. The security architecture is built on three core pillars: secure credential storage, stateless token-based authentication, and role-based authorization.

### 3.1 Password Hashing & Credential Storage

Passwords are stored exclusively in hashed form rather than plain text, protecting user credentials in the event of unauthorized database access or backup exposure.

- **One-Way Hashing (`Argon2id`):** When an account is created or updated, the backend hashes the password using **Argon2id** before writing to the `password_hash` column of the `users` table.
- **Per-User Salting:** Each hash incorporates a cryptographically secure, random salt so identical passwords produce distinct hash values, defending against rainbow table and precomputed dictionary attacks.
- **Authentication Verification:** During login, the backend derives the hash of the submitted password using the stored salt and verifies it against `password_hash` without ever storing or decrypting plain-text credentials.
- **Account Lifecycle Controls:** Newly created employees receive a unique temporary password generated via Web Crypto CSPRNG (`crypto.getRandomValues`) rather than a static default. Newly provisioned or administrator-reset accounts carry `must_change_password = true`; on login, the React client persists this flag and locks all routes to `/change-password` until the user re-authenticates with their current temporary password and rotates it via `POST /api/Auth/change-password` (re-hashing with a fresh Argon2id salt and clearing the flag atomically). Deactivated accounts (`is_active = false`) are rejected at authentication without deleting historical audit records.

### 3.2 Token-Based Authentication (JWT)

To prevent reliance on stateful server-side sessions—which would fail when inactive Fly.io container instances sleep or restart—the system uses **JSON Web Tokens (JWT)** for stateless authentication.

- **Login Flow:** When a user authenticates with valid credentials (`email` and `password`), the backend issues a cryptographically signed JWT to the client.
- **Token Payload:** The token contains essential claims required by the client application, including the user's unique `id`, `email`, and assigned `role`.
- **Cryptographic Signature:** The token is signed using a secret key (`JwtSecret`) held exclusively in backend environment variables. Clients cannot modify payload claims (such as elevating a role) without invalidating the token's signature.
- **Client Storage & Request Handling:** The React client stores the JWT in `sessionStorage` (clearing it when the browser session ends or on logout) and sends it via the HTTP `Authorization` header (`Bearer <token>`) on subsequent requests. Middleware validates the token's signature and expiration timestamp before routing the request to business logic handlers, while strict **CORS** policies (`Cors__AllowedOrigins`) restrict browser access to trusted frontend origins.

### 3.3 Role-Based Authorization (RBAC)

System capabilities are divided across **three authenticated roles** (`Employee`, `Accountant`, `SystemOwner`), while **unauthenticated (`Anonymous`)** users are restricted exclusively to authenticating at `/login`:

- **Employee:** Can view their personal holiday balances, forecasts, work schedules, and contract details; can submit, view, and request cancellation of their own holiday requests; and can view the team-wide vacation calendar.
- **Accountant:** Can view team-wide vacation calendars and employee holiday profiles; can manage employee contracts and work schedules; can approve or reject pending holiday requests and cancellation requests; and can trigger balance transfers between holiday periods.
- **System Owner:** Holds administrative privileges; can manage user accounts and role assignments, reset passwords, configure contracts and work schedules, update vacation agreement policies, and manage company-closed days.
- **Anonymous:** Unauthenticated users; restricted exclusively to accessing the login interface to authenticate.

To enforce these permissions and prevent broken access control (OWASP A01), authorization is applied across multiple layers:

1. **Endpoint Role Policies:** Role-based policies are applied directly to API route endpoints using ASP.NET Core authorization attributes (e.g., `[Authorize(Roles = "Accountant,SystemOwner")]`). If an incoming request lacks a valid token (`401 Unauthorized`) or carries a `role` claim without the required permissions (such as an `Employee` calling an approval or user-management endpoint), the server rejects it immediately with HTTP `403 Forbidden` before invoking controller or database logic.
2. **Data Minimization via Dedicated DTOs:** While employees can view the team-wide vacation calendar, that feature is served through a dedicated DTO and endpoint that exposes only non-sensitive absence dates—keeping full user records, contracts, and individual balance details isolated behind privileged endpoints.
3. **Ownership & Separation of Duties:** On employee-scoped endpoints, the backend resolves the caller's identity directly from the validated JWT claims rather than trusting client-supplied user IDs. Additionally, because staff with `Accountant` or `SystemOwner` duties use a separate `Employee` account for their personal leave, users cannot approve their own holiday bookings.

---

## 4. Project Overview

Throughout development, requirements and engineering tasks were tracked iteratively through GitHub Issues, resulting in 37 closed issues spanning initial architecture setup, core domain logic, security hardening, and cloud deployment.

Initial development focused on establishing a frontend mockup based on the Figma prototype, defining domain entities, building the database structure, and implementing CRUD functionality for all core resources (e.g., Users, Holiday Agreements and Details, Contracts, and Schedules).

The second phase centered on implementing the core domain logic: calculating accrued holiday hours dynamically, managing request deduction workflows across irregular schedules, and handling holiday balance transfers between periods.

<img width="1024" height="723" alt="image" src="https://github.com/user-attachments/assets/61a8b5da-6235-407e-8b2f-68490f145785" />
<img width="1024" height="896" alt="image" src="https://github.com/user-attachments/assets/8bd3342d-f6c2-4b37-83e3-1789d8d8ec89" />
<img width="1024" height="777" alt="image" src="https://github.com/user-attachments/assets/904012b0-3c1a-4b99-a801-ab7cd71f284a" />

## Future Opportunities

After discussing the needs with the company representative, we made a decision to only implement the features listed in the completed user stories. However, we see potential to extend the system and introduce additional functionalities in the future.

- **Booking in Advance Based on Forecasted Balance:** Right now, employees can check their projected balance for a future date and request up to one week of holiday debt, but booking validation still checks hours against their current balance rather than what they will have accrued by the start of the vacation. Updating `CreateRequestAsync` to validate against the forecasted balance at `start_date` would let employees book summer or winter holidays months ahead without relying on holiday debt.
- **Illness Before or During Holiday (`#30`):** Under *Ferieloven*, an employee who gets sick before their holiday begins—or after the statutory waiting period during an ongoing holiday—is entitled to replacement leave (*erstatningsferie*). Adding an illness registration flow would let employees report sick days during scheduled leave so an Accountant can approve crediting those deducted hours back to their `holiday_periods` ledger. Right now those cases are handled by requesting a cancellation rather than submitting a sick leave.
- **Automatic Main Holiday Classification (`#25`):** Under the Danish Holiday Act, employees are entitled to take at least three consecutive weeks (15 working days) of main holiday (*hovedferie*) between May 1 and September 30. The next step would be automatically flagging requests that meet the 15-day rule within that date window instead of relying on manual review.
- **Statutory Notice Period Validation (`#24`):** Danish holiday rules require employees to follow specific notice periods (typically 3 months for main holiday and 1 month for remaining holiday, unless waived by the employer). Automatically blocking or warning on requests that violate the 3-month or 1-month notice window would catch policy issues at submission time. According to the company's representative's request, we let the accountant make a decision if the request should be rejected due to any reason, including not keeping the request deadline.
- **Concurrency & Double-Booking Protection (`#67`):** In `CreateRequestAsync`, two requests submitted at almost the same moment could pass overlap or balance checks before either one is persisted. Wrapping request creation in a database transaction with proper locking and overlap validation would protect against race conditions and accidental double-bookings.

  <img width="394" height="582" alt="image" src="https://github.com/user-attachments/assets/73b3f626-6607-42b6-9d58-8f69d2445abd" />

---

## 5. Deployment

The application is deployed as two separate services on **Fly.io** in the Stockholm (`arn`) region, backed by a managed PostgreSQL database and an automated CI/CD pipeline in GitHub Actions:

- **Frontend:** https://be-exam-frontend.fly.dev/
- **Backend API:** https://be-exam-backend.fly.dev/
- **Swagger:** https://be-exam-backend.fly.dev/swagger

- **Separate Frontend & Backend Services:** Splitting the client and API into two independent services allows each part of the stack to be built, configured, and deployed separately over HTTPS.
- **Automatic Sleep & Wake:** To stay within free-tier hosting limits, the Fly.io containers automatically stop when there is no traffic and start back up when a new request arrives. This directly shaped our architecture—using stateless JWTs instead of in-memory sessions and calculating balances dynamically instead of relying on background timers.
- **Containerized Builds & Health Checks:** Both services are packaged with Docker. The frontend is compiled into static production files with the backend API URL configured at build time, while the .NET backend exposes a `/health` endpoint so Fly.io can verify that the API is running before routing traffic to it.

### Environment & Database Configuration

Environment-specific behavior is controlled through Fly.io secrets rather than hardcoded configuration files:

- **Provider-Agnostic Database Switching:** In `Program.cs`, the backend inspects `ConnectionStrings:DefaultConnection` at startup to choose the database provider automatically—falling back to local SQLite (`db.db`) when empty, using isolated SQLite files (`Data Source=...`) during E2E test runs, and connecting to **PostgreSQL** (`postgres://` / `postgresql://`) in production.
- **Production Secrets & Seeding:** Production deployments require `JwtSecret` for token signing, `Cors__AllowedOrigins` to restrict cross-origin browser requests to the deployed frontend URL, and `Seed__SystemOwnerPassword` to bootstrap the initial `SystemOwner` account. Because `seedDemoData` is disabled outside `Development` and `IntegrationTests`, sample employees and mock contracts are never injected into production.

### CI/CD Pipeline (GitHub Actions)

Every push and pull request targeting `dev` or `master` triggers a multi-stage GitHub Actions workflow:

1. **Backend & Frontend CI (Parallel):** `backend-ci` restores, builds, and runs the .NET 10 unit and integration test suite in `Release` configuration, while `frontend-ci` installs dependencies with Bun (`--frozen-lockfile`) and runs TypeScript compilation and the production bundle build.
2. **End-to-End Verification (`e2e-ci`):** Once both build jobs pass, the pipeline pre-builds the .NET API, installs Playwright Chromium, and runs the full browser E2E suite (`bun run test:e2e`) against an isolated test database. If any test fails, the HTML Playwright report is uploaded as a build artifact for debugging.
3. **Automated Production Deployment:** On pushes to `master`, once `backend-ci`, `frontend-ci`, and `e2e-ci` all succeed, `deploy-backend` and `deploy-frontend` deploy both apps to Fly.io via `flyctl deploy --remote-only` using repository secrets (`FLY_API_TOKEN_BACKEND` and `FLY_API_TOKEN_FRONTEND`) and concurrency locks to prevent overlapping releases.

### Local Setup & Running Tests

#### Prerequisites
- **.NET 10 SDK** (`10.0.x`)
- **Bun** (latest)

#### 1. Run the Backend (.NET 10 API)
From the repository root, start the API using the local SQLite database (`db.db`), which is created and seeded automatically in `Development` mode:

```bash
dotnet run --project server/api/api.csproj
```

- API base URL: `http://localhost:5154`
- Swagger UI: `http://localhost:5154/swagger`
- Health check: `http://localhost:5154/health`

#### 2. Run the Frontend (React + TypeScript)
In a separate terminal, install dependencies and start the Bun dev server:

```bash
cd client && bun install && bun run dev
```

- Frontend URL: `http://localhost:3000`

#### Local Development Accounts (Seeded in `Development` Only)
When running locally in `Development` mode, `DatabaseSeeder` creates the following SQLite test accounts so all three roles can be evaluated immediately. **These accounts and default passwords are never seeded in production**, where `seedDemoData` is disabled and `Seed__SystemOwnerPassword` is injected exclusively via Fly.io secrets:

| Role | Email | Local Dev Password |
| :--- | :--- | :--- |
| `SystemOwner` | `system_owner@businessesbjerg.dk` | `Test1234` |
| `Accountant` | `accountant@businessesbjerg.dk` | `Test1234` |
| `Employee` | `anna.jensen@businessesbjerg.dk` | `Test1234` |
| `Employee` | `mikkel.hansen@businessesbjerg.dk` | `Test1234` |

#### 3. Regenerate the TypeScript API Client (Optional)
With the backend running on `http://localhost:5154`, regenerate `client/src/api/Api.ts` from the live OpenAPI specification:

```bash
cd client && bun run gen:tsapi
```

#### 4. Run Automated Tests
- **Backend Unit & Integration Tests:**
  ```bash
  dotnet test BE-exam.slnx --configuration Release
  ```
- **End-to-End Tests (Playwright):** Install Chromium once, then run the suite (Playwright starts an isolated backend and frontend automatically):
  ```bash
  cd client && bunx playwright install chromium && bun run test:e2e
  ```

---

## 6. Testing
Most of the system's functionalities are broadly tested using unit, integration and end-to-end tests. We chose to use a mixed approach of TDD and test last depending on tested features. Some tests were written after implementing the simpler features like user management, contract creation, or company presets. Test driven development approach was used for all features that need more complicated calculations - accruals, transfers, requests and debts.
- **Unit tests** To ensure the core holiday calculation rules work accurately without needing a database or running server, we wrote isolated unit tests using **xUnit** (`UnitTests`). Using parameterized test cases (`[Theory]`) alongside standard `[Fact]` checks, the suite verifies monthly accruals (for full-time, part-time, and partial-month schedules), working-hour deductions (skipping weekends, closed days, and handling mid-holiday contract changes), proportional FTE balance conversions, one-week holiday debt limits, and Danish Holiday Act period boundaries. All unit tests run automatically in GitHub Actions on every push and pull request.
- **Integration tests** cover all functionalities, which outcome is stored in the database. Rather than mocking the data layer, the test setup runs the API in the `IntegrationTests` environment against an isolated SQLite database, checking how controllers, services, and LinqToDB queries behave together. Across dedicated test classes, the suite covers authentication and RBAC enforcement, contract and schedule changes, vacation policy presets, monthly accruals, balance forecasts, holiday request lifecycles, and period-to-period transfers. Like the unit tests, the entire integration suite runs automatically in GitHub Actions on every push and pull request.
- **End-to-End (E2E) Tests**: To verify that the React frontend, ASP.NET Core API, and database work together properly from a user's perspective, we implemented browser-based E2E tests using Playwright. E2E tests run against a dedicated setup so they never interfere with local development data. Playwright starts the frontend on port `3001`, which automatically routes API requests to an isolated backend instance (`http://127.0.0.1:5155`) running in the `IntegrationTests` environment with its own temporary SQLite database. On startup, `DatabaseSeeder` populates deterministic test accounts for each role so every test run starts from a known state. Rather than testing isolated components, the suite exercises full user journeys through a real Chromium browser—including authentication, viewing holiday balances and schedules, submitting and reviewing holiday requests, and verifying role-based access control boundaries (ensuring `Employee` users cannot access restricted views like `/users` or administrative actions, while `Accountant` and `SystemOwner` accounts can).

---

## 7. Lighthouse & Sustainability

To evaluate frontend quality, accessibility, and software sustainability, we ran **Google Lighthouse** audits against the deployed production frontend (`https://be-exam-frontend.fly.dev/`) before and after targeted refactoring (PR `#89`).

### Audit Results

| Category | Before | After | Change |
| :--- | :---: | :---: | :---: |
| **Performance** | 100 | 99* | -1 |
| **Accessibility** | 92 | 100 | +8 |
| **Best Practices** | 100 | 100 | 0 |
| **SEO** | 82 | 100 | +18 |

*\*The 1-point shift in Performance (`100` to `99`) reflects normal live-network and Time to First Byte (TTFB) variance between runs on Fly.io's auto-sleep containers and remains well within Lighthouse's optimal green range (`90–100`).*

#### Before Optimization
![Lighthouse audit before optimization](docs/images/lighthouse-before.png)

#### After Optimization
![Lighthouse audit after optimization](docs/images/lighthouse-after.png)

### Key Improvements Implemented

- **Accessibility (`92` $\rightarrow$ `100`):**
  - Updated CSS palette tokens, status badges, green checkmarks (`#2d6a3e`), `--primary-salmon` (`#a84130`), and attention avatar initials (`#9e3c2c`) across light and dark navy surfaces to meet or exceed **WCAG AA (`>= 4.5:1`)** contrast ratios.
  - Corrected skipped heading levels (`h1` $\rightarrow$ `h3` changed to `h1` $\rightarrow$ `h2`) across card and calendar components (`CalendarMonth`, `ClosedDaysCard`, `HolidayCard`, `UserCard`, `VacationRowCard`) so screen readers follow a valid document outline.
- **SEO (`82` $\rightarrow$ `100`):**
  - Added a descriptive `<meta name="description">` tag and updated the document `<title>` in `client/src/index.html`.
  - Added an explicit `location = /robots.txt` rule in `client/nginx.conf` returning a valid `text/plain` response instead of falling back to the SPA `index.html`.
- **Sustainability, Caching & Security Headers:**
  - Configured **1-year immutable caching** (`Cache-Control: public, max-age=31536000, immutable`) for content-hashed static assets (`.js`, `.css`, `.svg`, `.png`, `.ico`, `.woff2`) while keeping `index.html` at `no-cache`, eliminating redundant downloads on repeat visits.
  - Tuned Nginx **gzip compression** (`gzip_comp_level 6`, `gzip_min_length 1024`, `gzip_vary on`) and added baseline HTTP security headers (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin`).
  - Removed production sourcemaps from the `bun build` script and uninstalled the unused `lucide-react` dependency to reduce build artifacts and bundle footprint.
  - Co-located the Fly.io frontend container from Frankfurt (`fra`) to **Stockholm (`arn`)** to match the backend region, reducing cross-region network hops, lowering latency for users in Esbjerg, and running on a lower-carbon Nordic power grid.

---

## 8. AI Disclosure

Generative AI tooling was utilized during development and documentation under the following parameters:

* **Figma Prototype:** Figma AI was used to draft initial user interface layouts presented to stakeholders during initial planning meetings.
* **Frontend Mockup:** Google Gemini (Gemini 3.8 Flash), November 2026. Used to draft CSS layouts, view scaffolding, and component structures based on design mockups.
* **Database Seeder:** Google Gemini (Gemini 3.8 Flash), November 2026. Used to scaffold test data generation scripts in alignment with the database entity schema.
* **Documentation:** Google Gemini (Gemini 3.8 Flash), December 2026. Used to review and refine the `README.md` file for grammatical accuracy, technical consistency, and structural completeness.
* **Technical Advisory:** Google Gemini (Gemini 3.8 Flash), November–December 2026:
    * **Database Architecture:** Consulted on relational structures, evaluating trade-offs between static column storage versus derived state, and configuring Virtual Foreign Key metadata in JetBrains Rider.
    * **GitHub Workflows:** Consulted on branching strategies to prevent merge conflicts across concurrent feature tasks, along with Git CLI commands for branch comparison and safe merges.
    * **Syntax help**
    * **Code Reviews & Debugging:** Reviewed code segments for consistent architectural standards and error handling.
    * **Query Optimization:** Consulted on LINQ query structuring for nested relational retrieval in `ContractService.cs` and `PresetService.cs`.
    * **E2E testing**: Assistance in implementing E2E testing step-by-step.
  * **AI generated files** :
    * All .css files
    * Views and Components - based on Figma mockup and populated with example data
    * DatabaseSeeder - example data with injection to database
    * calendarUtils.ts
    
