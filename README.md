# Business Esbjerg - Vacation Management System

The project is a full-stack solution designed as an exam project for the 3rd semester of the Computer Science program at SEA Esbjerg for Business Esbjerg (later referred to as "the company").

The company previously used an old vacation planning system that was functional but outdated, as it did not adequately reflect current legislation. Our goal was to create a system that not only resolves this issue, but also allows administrators to adjust configuration settings to reflect potential future changes and remain fully functional over time. To achieve that, we focused on tracking changes in legislation, employees’ work schedules and FTEs, and vacation balances. The system also implements the security measures described in the Security chapter.

---

## 1. Database Schema

During development, we used a local SQLite database (db.db) with sample data injected via a seeder. In production, this is replaced with a managed PostgreSQL database instance, configured via environment variables. The database follows the structure below:

<img width="1660" height="3276" alt="image" src="https://github.com/user-attachments/assets/098c95b9-d78d-44d8-b12b-b21c3f51e3de" />

- **Users (`users`):** Stores account details for all users regardless of role. Each employee has a dedicated row with their `role` stored as an integer enum (`Employee`, `Accountant`, or `SystemOwner`). Each account corresponds to a single role: staff members with administrative duties have two separate user accounts—a standard Employee account for managing their own holidays, and an elevated account for reviewing and managing team requests. Passwords are stored in hashed form (`password_hash`) rather than in plain text, `is_active` allows accounts to be deactivated without losing historical records, and `must_change_password` enforces a password update on initial login for newly created or reset accounts.
- **Closed Days (`closed_days`):** A standalone table storing the `date` and `name` of days when the company is closed. Public holidays are fetched from an external API, while manually added company closure days are tracked via the `is_manual` boolean flag.
- **Contracts & Work Schedules (`contracts`, `work_schedules`):** Represents a specific work schedule arrangement and `fte` (full-time equivalent) allocation for a user (`user_id`), bounded by `valid_from` and `valid_to` dates. Whenever an employee's working hours change, a new contract record is created even if no new physical employment contract was signed. Specific working days (`weekday`) and daily `hours` are defined in `work_schedules` and linked to their parent contract via `contract_id`.
- **Vacation Agreements (`vacation_agreements`):** Defines each vacation policy (`title`)—initially the KL Agreement (*6th Week*) and the Danish Holiday Act (*Ferieloven*). The `is_mandatory` and `is_offered` flags distinguish statutory policies from optional company-wide benefits, enabling new policies or legislative updates without schema changes.
- **Vacation Details (`vacation_details`):** Specifies the granular accrual parameters (`unit` and `rate`) of each policy via `agreement_id`. Day, month, and year-offset columns (`earning_start_day`, `earning_start_month`, `earning_end_day`, `earning_end_month`, `earning_end_offset`, and the corresponding `usage_*` columns) are separated to avoid hard-coded calendar years, allowing the table to serve as a recurring policy template. Additionally, `valid_from` and `valid_to` dates version policy parameters over time without corrupting historical calculations.
- **Holiday Periods & Ledger Entries (`holiday_periods`, `holiday_ledger_entries`):** Implements an event-sourced ledger instead of static balance snapshots. Each `holiday_periods` record defines the `earning_start`–`earning_end` and `usage_start`–`usage_end` window for a specific user (`user_id`) and policy (`agreement_id`), while `holiday_ledger_entries` records individual hour movements (`entry_type`, `year`, `month`, `hours`, and `created_at`) linked via `holiday_period_id`. During development, updating accrued hours via a monthly background timer was evaluated and rejected because Fly.io free-tier containers sleep when inactive—a scheduled worker on the 1st of the month would be missed whenever the container is asleep. Instead, accruals and deductions are recorded as ledger entries and summed dynamically on demand.
- **Holiday Requests (`holiday_requests`):** Tracks holiday requests submitted by an employee (`user_id`) against a specific holiday period (`balance_id`). Alongside `start_date`, `end_date`, `hours_deducted`, and whether the leave counts toward the statutory main holiday (`is_main_holiday`), each record tracks its `status` across its lifecycle (submission, review, and potential cancellation) together with audit metadata (`created_at`, `reviewed_by_id`, and `reviewed_at`).
- **Holiday Transfer Requests (`holiday_transfer_requests`):** Tracks requests by an employee (`user_id`) to transfer unused vacation `hours` (such as the statutory 5th holiday week) from one holiday period (`from_balance_id`) into the next consecutive period (`to_balance_id`), recording review `status` alongside `created_at`, `reviewed_by_id`, and `reviewed_at` audit fields[cite: 3].

---

## 2. Business Logic


*## Business Logic

The domain layer implements the rules of the Danish Holiday Act (*Ferieloven*) alongside company-specific policies such as the KL Agreement (*6th Week*), handling accrual calculations, work-schedule deductions, request lifecycles, and period-to-period transfers.

### Core Mechanisms

- **Event-Sourced Holiday Ledger & Dynamic Forecasts:** Instead of storing mutable balance counters, the system models holiday balances through `holiday_periods` and `holiday_ledger_entries`. During a period's `earning_start`–`earning_end` window, vacation hours accrue monthly based on the agreement's `rate` scaled by the employee's active contract `fte`. Every balance-affecting event—monthly accrual, booking deduction, cancellation refund, or period transfer—is recorded as an individual ledger entry (`entry_type`). Available balances are calculated dynamically by summing these entries on demand, which also powers the **forecast mode** where employees can project their expected balance to a future date before booking.
- **Vacation Booking & Working-Hour Deductions:** When an employee books leave between `start_date` and `end_date`, `hours_deducted` is calculated against their active `work_schedules` rather than calendar days. Weekends, non-working weekdays (for part-time schedules), and company `closed_days` (both public bank holidays and manual closures) are automatically excluded so employees are only charged for hours they were scheduled to work. Bookings are validated against the period's `usage_start`–`usage_end` window, support splitting a single continuous vacation across multiple eligible periods when one period lacks sufficient hours, and flag whether the booking counts toward the statutory main holiday (`is_main_holiday`).
- **Holiday Request Lifecycle & Cancellation Flow:** Every booking in `holiday_requests` follows a controlled state lifecycle tracked via `status` and audited with `created_at`, `reviewed_by_id`, and `reviewed_at`:
  - **`Pending`:** Created upon employee submission; hours are reserved against the target period while awaiting review.
  - **`Approved` / `Rejected`:** Reviewed by an Accountant. Rejected requests release any reserved hours, while approved requests transition into *Upcoming* (and subsequently *Completed* once the end date passes).
  - **Cancellation Workflow:** Employees cannot unilaterally delete an approved holiday; instead, requesting cancellation flags the booking for Accountant confirmation. Once confirmed, the request is marked cancelled and a compensating ledger entry credits the deducted hours back to the employee's period.
- **Transfer of Unused Holiday Hours (5th Week Carry-Over):** Under the Danish Holiday Act, employees earn five weeks (25 days) of statutory paid holiday per year, where the first four weeks must be used within the holiday period while unused hours from the 5th week (or optional 6th week) can be carried over rather than lost at `usage_end`. Employees submit a `holiday_transfer_requests` record specifying the `hours` to move from `from_balance_id` to `to_balance_id`. When an Accountant approves the request (`Pending` $\rightarrow$ `Approved`), paired ledger entries deduct the hours from the expiring period and credit them to the consecutive period.
- **Effective-Dated Contracts & Policy Versioning:** Historical calculations are protected through `valid_from` and `valid_to` date ranges on both `contracts` and `vacation_details`. When an employee changes their working hours or `fte` mid-year, a new contract and schedule record is created so prior accruals and past bookings remain tied to the schedule active at that time. Likewise, System Owners update policy rates or rules with a future `valid_from` date without altering historical periods.

---

## 3. Security

Because this system manages personal employee information, employment contracts, and holiday approvals, maintaining data confidentiality and strict access boundaries is critical. The security architecture is built on three core pillars: secure credential storage, stateless token-based authentication, and role-based authorization.

### 3.1 Password Hashing & Credential Storage

Passwords are stored exclusively in hashed form rather than plain text, protecting user credentials in the event of unauthorized database access or backup exposure.

- **One-Way Hashing (`Argon2id`):** When an account is created or updated, the backend hashes the password using **Argon2id** before writing to the `password_hash` column of the `users` table.
- **Per-User Salting:** Each hash incorporates a cryptographically secure, random salt so identical passwords produce distinct hash values, defending against rainbow table and precomputed dictionary attacks.
- **Authentication Verification:** During login, the backend derives the hash of the submitted password using the stored salt and verifies it against `password_hash` without ever storing or decrypting plain-text credentials.
- **Account Lifecycle Controls:** Newly provisioned or administrator-reset accounts carry `must_change_password = true` to enforce a password update upon initial login, while deactivated accounts (`is_active = false`) are rejected at authentication without deleting historical audit records.

### 3.2 Token-Based Authentication (JWT)

To prevent reliance on stateful server-side sessions—which would fail when inactive Fly.io container instances sleep or restart—the system uses **JSON Web Tokens (JWT)** for stateless authentication.

- **Login Flow:** When a user authenticates with valid credentials (`email` and `password`), the backend issues a cryptographically signed JWT to the client.
- **Token Payload:** The token contains essential claims required by the client application, including the user's unique `id`, `email`, and assigned `role`.
- **Cryptographic Signature:** The token is signed using a secret key (`JwtSecret`) held exclusively in backend environment variables. Clients cannot modify payload claims (such as elevating a role) without invalidating the token's signature.
- **Client Storage & Request Handling:** The React client stores the JWT in `sessionStorage` (clearing it when the browser session ends or on logout) and sends it via the HTTP `Authorization` header (`Bearer <token>`) on subsequent requests. Middleware validates the token's signature and expiration timestamp before routing the request to business logic handlers, while strict **CORS** policies (`Cors__AllowedOrigins`) restrict browser access to trusted frontend origins.

### 3.3 Role-Based Authorization (RBAC)

System capabilities are divided across **three authenticated roles** (`Employee`, `Accountant`, `SystemOwner`), while **unauthenticated (`Anonymous`)** users are restricted exclusively to authenticating at `/login`:

- **Employee:** Can view their personal holiday balances, forecasts, work schedules, and contract details; can submit, view, and request cancellation of their own holiday requests; and can view the team-wide vacation calendar.
- **Accountant:** Can view team-wide vacation calendars and employee holiday profiles; can approve or reject pending holiday requests and cancellation requests; and can trigger balance transfers between holiday periods.
- **System Owner:** Holds administrative privileges; can manage user accounts and role assignments, reset passwords, configure contracts and work schedules, update vacation agreement policies, and manage company-closed days.
- **Anonymous:** Unauthenticated users; restricted exclusively to accessing the login interface to authenticate.

To enforce these permissions and prevent broken access control (OWASP A01), authorization is applied across multiple layers:

1. **Endpoint Role Policies:** Role-based policies are applied directly to API route endpoints using ASP.NET Core authorization attributes (e.g., `[Authorize(Roles = "Accountant,SystemOwner")]`). If an incoming request lacks a valid token (`401 Unauthorized`) or carries a `role` claim without the required permissions (such as an `Employee` calling an approval or user-management endpoint), the server rejects it immediately with HTTP `403 Forbidden` before invoking controller or database logic.
2. **Data Minimization via Dedicated DTOs:** While employees can view the team-wide vacation calendar, that feature is served through a dedicated DTO and endpoint that exposes only non-sensitive absence dates—keeping full user records, contracts, and individual balance details isolated behind privileged endpoints.
3. **Ownership & Separation of Duties:** On employee-scoped endpoints, the backend resolves the caller's identity directly from the validated JWT claims rather than trusting client-supplied user IDs. Additionally, because staff with `Accountant` or `SystemOwner` duties use a separate `Employee` account for their personal leave, users cannot approve their own holiday bookings.

---

## 4. Project Overview

The team initiated development based on the following user stories:

<!-- [Screenshot: Initial User Stories / Issues Board] -->

Initial development focused on establishing a frontend mockup based on the Figma prototype, defining domain entities, building the database structure, and implementing CRUD functionality for all core resources (e.g., Users, Holiday Agreements and Details, Contracts, and Schedules).

By the project midpoint, progress on the project board was structured as follows:

<!-- [Screenshot: Mid-Project Board Status] -->

The second phase centered on implementing the core domain logic: calculating accrued holiday hours dynamically, managing request deduction workflows across irregular schedules, and handling holiday balance transfers between periods.

### Future Improvements
<!-- Document planned features or architectural enhancements to implement given additional time -->

---

## 5. Deployment

<!-- Deployment configuration, CI/CD pipeline, and hosting details to be added -->

---

## 6. AI Disclosure

Generative AI tooling was utilized during development and documentation under the following parameters:

* **Figma Prototype:** Figma AI was used to draft initial user interface layouts presented to stakeholders during initial planning meetings.
* **Frontend Mockup:** Google Gemini (Gemini 3.8 Flash), November 2026. Used to assist in drafting CSS layouts, view scaffolding, and component structures based on design mockups.
* **Database Seeder:** Google Gemini (Gemini 3.8 Flash), November 2026. Used to scaffold test data generation scripts in alignment with the database entity schema.
* **Documentation:** Google Gemini (Gemini 3.8 Flash), December 2026. Used to review and refine the `README.md` file for grammatical accuracy, technical consistency, and structural completeness.
* **Technical Advisory:** Google Gemini (Gemini 3.8 Flash), November–December 2026:
    * **Database Architecture:** Consulted on relational structures, evaluating trade-offs between static column storage versus derived state, and configuring Virtual Foreign Key metadata in JetBrains Rider.
    * **GitHub Workflows:** Consulted on branching strategies to prevent merge conflicts across concurrent feature tasks, along with Git CLI commands for branch comparison and safe merges.
    * **Code Reviews & Debugging:** Reviewed code segments for consistent architectural standards and error handling.
    * **Query Optimization:** Consulted on LINQ query structuring for nested relational retrieval in `ContractService.cs` and `PresetService.cs`.
