# Business Esbjerg - Vacation Management System

The project is a full-stack solution designed as an exam project for the 3rd semester of the Computer Science program at SEA Esbjerg for Business Esbjerg (later referred to as "the company").

The company previously used an old vacation planning system that was functional but outdated, as it did not adequately reflect current legislation. Our goal was to create a system that not only resolves this issue, but also allows administrators to adjust configuration settings to reflect potential future changes and remain fully functional over time. To achieve that, we focused on tracking changes in legislation, employees’ work schedules and FTEs, and vacation balances. The system also implements the security measures described in the Security chapter.

---

## 1. Database Schema

During development, we used a local database with sample data injected via a seeder. This database will later be replaced with XXXXXXXX. The database follows the structure below:

* **Users table:** Contains information about all users, regardless of their role. Each employee has their own row in the table, with their role set as `Employee`. Each account corresponds to a single role. Staff members with administrative duties (Accountant and System Owner) have two separate user accounts: a standard Employee account for managing their own holidays, and an elevated account for reviewing and managing team requests. Passwords are stored in hashed form; the database never contains plain-text passwords.
* **Closed Days table:** A standalone table storing the dates and names of days when the company is closed. The list of closed days is fetched from an external API, but can also store manually added days if the company closes on a non-bank holiday (tracked via the `is_manual` column).
* **Contracts and Work Schedules tables:** In this context, a contract is defined as a specific work schedule arrangement for an employee. When an employee's schedule changes, a new contract record is added even if they did not physically sign a new employment agreement. Specific working days and daily hours are defined in the `work_schedules` table.
* **Vacation Agreements table:** Each row represents a specific vacation policy—initially the KL Agreement and the Danish Holiday Act (*Ferieloven*). This table allows the system to support new company-wide benefit policies or legislative updates without requiring schema changes.
* **Vacation Details table:** Specifies the granular parameters of each policy. We separated days, months, and offsets to avoid storing hard-coded dates, as this table defines recurring policy templates rather than single calendar years.
* **Holiday Balances table:** During development, our team evaluated whether to store accrued hours directly in the database and update them via a monthly background timer. We decided against using a background worker for a practical reason: our deployment on Fly.io uses free-tier containers that sleep when inactive. If a background worker is scheduled to update database records on the 1st of every month while the server is asleep, the database records become outdated and unreliable. Therefore, balances are calculated dynamically in business logic and presented in the UI rather than permanently stored as static accrued values.
* **Holiday Requests table:** Each row represents a holiday request submitted by an employee. The `status` column tracks its lifecycle from submission (`Pending`), to review (`Approved` or `Rejected`), to completion.
* **Holiday Transfer Requests table:** Used for registering and tracking transfers of unused vacation hours (such as the statutory 5th holiday week) between consecutive holiday balance periods.

---

## 2. Business Logic

Due to the architectural constraints outlined in the Database Schema chapter, vacation accrual is treated as a derived state calculated on demand:

* **Dynamic Calculation:** Whenever a user opens their dashboard or submits a request, the backend calculates their accrued hours dynamically based on elapsed months since their contract started or since the start of the current holiday period.
* **Contract and Schedule Changes:** If an employee changes their work hours (e.g., from full-time 37 hours down to 30 hours per week), the existing contract is not overwritten. Instead, `valid_to` is set on the existing contract and a new contract record is inserted. When calculating accrued hours, the calculation engine evaluates both periods separately to ensure historical accruals remain accurate.

Submitting a vacation request for a date range triggers a calculation of the exact number of scheduled working hours within that interval—accounting for the employee's active work schedule, weekends, and closed days (both fetched from the external API and manually added). Following this calculation, the employee selects the vacation balance from which the hours should be deducted.

### 2.1 Request Lifecycle

Each holiday request follows a defined lifecycle:

* **Pending:** The employee submits the request. The requested hours are marked as pending so the employee cannot allocate those same hours to overlapping requests.
* **Approved:** An Accountant or System Owner reviews and approves the request. The hours are formally deducted from the designated balance.
* **Rejected:** The reviewer rejects the request. The reserved hours are returned to the employee's available balance pool.
* **Cancelled:** If the employee withdraws the request before the leave begins, any deducted or pending hours are restored.

### 2.2 Transferring the 5th Holiday Week

Under the Danish Holiday Act (*Ferieloven*), an employee must take at least 4 weeks (20 days) of vacation per year for health and occupational safety reasons. However, the 5th holiday week (up to 5 days / 37 hours) may be transferred to the subsequent holiday year if agreed upon by both the employee and the employer prior to December 31.

In this system, the transfer cannot be initiated unilaterally by the employee. Instead, the Accountant evaluates eligibility and initiates the transfer through their administrative account. The eligible hours are transferred from one balance period to the next, and the transaction is recorded in the database.

---

## 3. Security

Because this system manages personal employee information, employment contracts, and holiday approvals, maintaining data confidentiality and strict access boundaries is critical. The security architecture is built on three core pillars: secure credential storage, stateless token-based authentication, and role-based authorization.

### 3.1 Password Hashing & Credential Storage

The database never stores passwords in plain text, preventing credential leaks in the event of an unauthorized database export or backup exposure.

* **One-Way Hashing:** When an account is created or updated, the backend hashes the password using a cryptographic one-way hashing function (PBKDF2 / BCrypt via ASP.NET Core’s password hashing infrastructure) before writing to the `password_hash` column of the `users` table.
* **Salting:** Each hash incorporates a cryptographically secure, unique salt. This ensures identical passwords yield distinct hash values, mitigating risks from rainbow table attacks and precomputed dictionary tables.
* **Authentication Verification:** During login, the backend hashes the incoming plain-text password using the stored salt and compares the resulting hashes. The server never decrypts passwords, as cryptographic hashes are non-reversible by design.

### 3.2 Token-Based Authentication (JWT)

To prevent reliance on stateful server-side sessions—which would fail when inactive Fly.io container instances sleep or restart—the system uses **JSON Web Tokens (JWT)** for stateless authentication.

* **Login Flow:** When a user authenticates with valid credentials (`email` and `password`), the backend issues a cryptographically signed JWT to the client.
* **Token Payload:** The token contains non-sensitive claims required by the client application, including the user's unique `id`, `email`, and assigned `role`.
* **Cryptographic Signature:** The token is signed using a secret key held exclusively in backend environment variables. Clients cannot modify payload claims (such as elevating a role) without invalidating the token's cryptographic signature.
* **Request Handling:** The client includes this token in the HTTP `Authorization` header (`Bearer <token>`) on subsequent requests. Middleware validates the token's signature, issuer, and expiration timestamp before routing the request to business logic handlers.

### 3.3 Role-Based Authorization (RBAC)

System capabilities are restricted across four user roles:

* **Employee:** Can view their personal holiday balances, work schedules, and contract details; can submit, view, and cancel their own holiday requests; can view team-wide vacation calendars.
* **Accountant:** Can view team-wide vacation calendars; can approve or reject pending holiday requests; can execute balance transfers between holiday periods.
* **System Owner:** Holds administrative privileges; can manage users and role assignments, configure contracts and work schedules, update vacation agreement policies, and manage company-closed days.
* **Anonymous:** Unauthenticated users; restricted exclusively to accessing the login interface to authenticate.

To enforce these permissions, role-based policies are applied directly to API route endpoints using ASP.NET Core authorization attributes (e.g., `[Authorize(Roles = "Accountant,SystemOwner")]`).

When an incoming HTTP request reaches a protected route:
1. Authentication middleware extracts and validates the JWT from the `Authorization` header.
2. Authorization middleware reads the `role` claim from the validated token.
3. If the role lacks necessary access rights (for example, an `Employee` accessing an approval endpoint), the server rejects the request immediately with an HTTP `403 Forbidden` status code before invoking controller or database logic.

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