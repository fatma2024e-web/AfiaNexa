# MediLink — Unified Medical History & Emergency Referral System

**MediLink** is an academic full-stack web prototype built with **ASP.NET Core 10 (Razor Pages)**, **C#**, **Entity Framework Core**, **ASP.NET Core Identity**, and **SQLite** (with **PostgreSQL** support via `Npgsql.EntityFrameworkCore.PostgreSQL`). It demonstrates role-based access control (RBAC), hospital boundary isolation, opaque-token emergency QR lookups, cross-hospital referral coordination, immutable audit logging, and non-diagnostic assistive prototype AI features between **two virtual hospitals**.

> **Important Prototype & Academic Disclaimer**
> - This application is an **academic prototype only** and is **not** production-ready healthcare software.
> - It uses **synthetic patient and staff data exclusively** between two fictional virtual hospitals.
> - It does not connect to real hospitals, real patient databases, national health platforms, or external messaging services.
> - It does **not** diagnose patients or recommend treatment. All AI-assisted tools are strictly assistive prototypes requiring clinician review and explicit confirmation.

---

## Architecture & Key Design Choices

- **Stack:** ASP.NET Core 10 Razor Pages + Bootstrap 5 (bundled locally in `wwwroot/lib`) + EF Core 10 + ASP.NET Core Identity + `QRCoder`.
- **Database Portability (SQLite Default / PostgreSQL Ready):**
  - Uses **SQLite** (`medilink_dev.db`) out of the box so the app runs locally with zero external dependencies.
  - Configured with `Npgsql.EntityFrameworkCore.PostgreSQL` and portable EF Core mappings (`Database:Provider = "PostgreSQL"`). When switching to PostgreSQL, generate/apply Npgsql migrations using `dotnet ef` with a PostgreSQL connection string stored in `dotnet user-secrets` or environment variables.
- **Role-Based Access Control (RBAC) & Hospital Isolation:**
  - Every protected Razor Page and POST handler enforces authentication, Identity role policies, and facility scoping (`HospitalId`) on the server.
  - **Hospital Administrator:** Manages user accounts, assigns staff roles, associates staff with one of the two virtual hospitals, activates/manages non-clinical Patient Portal accounts after identity verification, and reviews audit events scoped to their own hospital. Blocked from clinical patient records and emergency medical summaries.
  - **Nurse:** Registers synthetic patients, views/updates demographics and structured medical records at their hospital, and activates Patient Portal accounts after identity verification. Can access emergency QR summaries.
  - **Doctor:** Reviews patient records at their hospital, records clinical encounters (with doctor-entered diagnoses), creates cross-hospital referrals with granular data sharing selections, resubmits rejected referrals, activates Patient Portal accounts after identity verification, and uses assistive AI tools.
  - **Receiving Hospital Staff:** Reviews incoming referrals addressed to their hospital (seeing *only* the patient data categories explicitly shared by the referring doctor) and updates workflow status. Can access emergency QR summaries.
  - **IT Security Administrator:** Reviews the read-only system-wide security and audit log (`/AuditLog`). Blocked from modifying/deleting audit logs and blocked from clinical patient records/emergency summaries.
  - **Patient (Read-Only Portal):** Linked strictly 1:1 to a single patient record via `Patient.LinkedUserId`, activated only through an authorized staff identity-verification workflow (self-registration is disabled). Can view a read-only summary and their own opaque emergency QR card (`/Portal`), print/download that QR, and manage their own sign-in credentials (`/Portal/Credentials`). Staff must confirm the temporary password was securely handed to the patient during activation. Blocked from all staff pages, AI tools, audit logs, and other patients' records.
- **Synthetic Identity Number & Masking:**
  - Patients include a clearly labeled `SyntheticIdentityNumber` using short synthetic demo codes (`SJ-1001`..`SJ-1004`, `HV-2001`..`HV-2005`; real 14-digit national IDs are rejected by server-side validation).
  - Masked on list, profile, portal, and account-activation screens (`SJ-**01`) and never placed in QR codes, URLs, or audit-log summaries.
- **Arabic-First RTL Localization & Switch:**
  - Defaults to Arabic (`dir="rtl"`, `bootstrap.rtl.min.css`), with an Arabic / English switcher persisted via cookie (`/SetLanguage`). Clinical disease and medication terms remain in English with bidirectional isolation (`dir="ltr"`).
- **Opaque Emergency QR Lookup & Lifecycle:**
  - Each patient has a cryptographically random 24-byte URL-safe `EmergencyToken` with a 90-day expiration window and explicit revocation/rotation controls at `/Patients/QrCard/{id}`.
  - QR codes encode *only* `/Emergency/Lookup?token=<opaque_token>` — zero clinical data or patient names are embedded in the QR payload.
  - Scanning requires authentication and server-side RBAC authorization (`Doctor`, `Nurse`, `ReceivingHospitalStaff`) and displays only **Allergies**, **Chronic Conditions**, and **Current Medications**. Expired, revoked, and unrecognized tokens are denied and logged.
- **Unidentified Emergency Cases & Controlled Break-Glass Access:**
  - Unconscious or unidentified patients can be registered immediately at `/Emergency/TemporaryCase` (`TEMP-2026-XXXX`, labeled `Unidentified / Identity Not Verified`) without blocking care. Doctors can search candidate patients safely, confirm identity before linking (preserving all emergency notes), and merge accidental duplicate temporary cases.
  - Controlled Break-Glass Access (`/Emergency/BreakGlass`) is restricted strictly to `Doctor`, requires a documented clinical justification, grants a 30-minute minimum-necessary emergency summary only, and logs every access for retrospective review by `ITSecurityAdministrator` at `/Emergency/BreakGlassReview`.
- **Referral State Machine & Traceable Resubmission:**
  - Enforced server-side in `ReferralWorkflowService`:
    - `Pending → Accepted → In Progress → Completed`
    - `Pending → Rejected` (requires a rejection reason)
    - `Rejected → Pending` (Resubmission by referring hospital's Doctor increments `AttemptNumber` and preserves full `ReferralStatusHistory`)
- **Append-Only Audit Log:**
  - `MediLinkDbContext.SaveChanges` / `SaveChangesAsync` blocks `Modified` or `Deleted` states on `AuditEvent` entities. Audit summaries never store sensitive clinical details.
- **Assistive Prototype AI + Dual-Mode Operational & Documentation AI Assistant:**
  - **Local Deterministic Assistive Tools** (`AssistiveAiService`): Zero external calls for clinical note parsing, database-only history summarization, and specialty-based referral suggestion (clinician confirmation always required).
  - **Dual-Mode AI Assistant** (`/Help` & floating quick-chat drawer, backed by `Docs/MediLink-RAG.py` + `OperationalAiService` + local Ollama `embeddinggemma` and `qwen2.5:1.5b`):
    - **Knowledge Assistant (Static RAG):** Answers documentation questions grounded strictly in `Docs/knowledge_base.txt` using `embeddinggemma` cosine similarity and `qwen2.5:1.5b`.
    - **Live Operational Assistant (Read-Only Backend Tools):** Classifies operational questions via `/plan`, executes role- and hospital-scoped EF Core queries in ASP.NET Core (`GetPendingReferrals`, `GetReferralById`, `GetReferralsByStatus`, `GetReferralsByHospital`, `GetMyPendingTasks`, `GetReferralStatistics`, `GetHospitalPatientCount`, `GetRecentReferralActivity`), and formats authorized results via `/format` with clickable record links. Never allows the LLM to execute SQL or bypass RBAC.

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.115` or newer)
- *(Optional)* PostgreSQL 15+ if running against PostgreSQL instead of the default SQLite local development database.

---

## Setup & Running Locally

### 1. Restore & Build

```powershell
dotnet restore
dotnet build
```

### 2. Migrate & Seed Synthetic Data (SQLite Default)

Running the app automatically applies EF Core migrations and seeds synthetic data if empty. You can also run seeding or a clean synthetic-data reset explicitly:

```powershell
# Apply migrations and idempotently seed synthetic data
dotnet run -- --seed

# Delete the local database, re-apply migrations, and re-seed fresh synthetic data
dotnet run -- --reset-seed
```

### 3. Run the Application

```powershell
dotnet run
```

Open the local URL printed by ASP.NET Core (for example, `https://localhost:xxxx` or `http://localhost:xxxx` from `Properties/launchSettings.json`). You will be redirected to `/Account/Login`.

For deployments that run under a restricted service account, configure a persistent, private Data Protection key directory with `DataProtection__KeysPath`. On Windows, keys stored in this configured directory are protected with DPAPI. Keep the directory persistent across restarts and do not share it publicly; this allows antiforgery tokens and sign-in cookies to work reliably.

---

## Environment Variables & PostgreSQL Configuration

Secrets and environment-specific connection strings are kept out of source control (`.gitignore` excludes `*.db` and production overrides).

To switch from SQLite to PostgreSQL:

1. Set the provider and connection string via environment variables or `dotnet user-secrets`:
   ```powershell
   dotnet user-secrets init
   dotnet user-secrets set "Database:Provider" "PostgreSQL"
   dotnet user-secrets set "ConnectionStrings:PostgreSqlConnection" "Host=localhost;Port=5432;Database=medilink;Username=postgres;Password=YOUR_DEV_PASSWORD"
   ```
   Or using environment variables:
   ```powershell
   $env:Database__Provider = "PostgreSQL"
   $env:ConnectionStrings__PostgreSqlConnection = "Host=localhost;Port=5432;Database=medilink;Username=postgres;Password=YOUR_DEV_PASSWORD"
   ```
2. Generate/apply PostgreSQL migrations if initializing a fresh PostgreSQL schema:
   ```powershell
   dotnet tool run dotnet-ef database update
   ```
   *(Note: The included `InitialCreate` migration was generated with SQLite active; if targeting PostgreSQL in a separate deployment, regenerate migrations against the Npgsql provider.)*

---

## Demonstration-Only Accounts

> **Warning:** All accounts below are **demonstration-only synthetic accounts** with a shared prototype password. Never use these credentials in production.

**Shared Demo Password:** `MediLinkDemo!2026`

| Role | St. Jude Virtual General Hospital (`SJGH`) | Harborview Virtual Medical Center (`HVMC`) |
| --- | --- | --- |
| **Doctor** | `doctor.sjgh@medilink.demo` (د. أحمد سامي) | `doctor.hvmc@medilink.demo` (د. منى فؤاد) |
| **Nurse** | `nurse.sjgh@medilink.demo` (الممرضة سارة علي) | `nurse.hvmc@medilink.demo` (الممرض عمر حسن) |
| **Receiving Hospital Staff** | `intake.sjgh@medilink.demo` (أ. طارق منصور) | `intake.hvmc@medilink.demo` (أ. يمنى عادل) |
| **Hospital Administrator** | `admin.sjgh@medilink.demo` (أ. هدى الشريف) | `admin.hvmc@medilink.demo` (أ. خالد نصر) |
| **IT Security Administrator** | `security.sjgh@medilink.demo` (م. كريم عبد الرحمن) | `security.hvmc@medilink.demo` (م. مازن توفيق) |
| **Patient (Read-Only Portal)** | `patient.arthur@medilink.demo` (أحمد حسن · `SJ-1001`) | `patient.evelyn@medilink.demo` (منى محمود · `HV-2001`) |

---

## Implemented Features & Routes

- `/` — Role-scoped Overview Dashboard (summary cards & recent activity without exposing clinical details)
- `/Account/Login`, `/Account/Logout`, `/Account/AccessDenied` — Identity authentication with lockout & audit logging
- `/Account/ForgotPassword` — Patient-facing password recovery instructions. Because the prototype has no email/SMS integration, patients contact their hospital for identity verification and a securely handed temporary password, then change it in the portal.
- `/Patients`, `/Patients/Create`, `/Patients/Edit/{id}`, `/Patients/Details/{id}` — Patient registration, search, demographics, structured history, and profile
- `/Patients/MedicalRecord/{id}` — Structured allergies/conditions/medications/surgeries editor + AI-Assisted Data Entry
- `/Patients/Encounters/Create/{patientId}` — Doctor-only encounter & diagnosis recording
- `/Patients/QrCard/{id}` — Printable emergency QR card + PNG/SVG downloads
- `/Emergency/Lookup?token=...` — Authenticated, RBAC-protected limited emergency summary via QR token (Allergies, Chronic Conditions, Current Medications only)
- `/Emergency/Intake`, `/Emergency/PartnerSummary/{patientId}`, `/Emergency/TemporaryCase` — Doctor/Nurse-only Emergency Intake: decode a QR image selected from disk, paste QR link manually, exact synthetic-ID partner-hospital lookup with identity confirmation gate, temporary unidentified emergency cases (`Unverified`), safe multi-candidate verification/linking, and duplicate temporary-case resolution.
- `/Emergency/BreakGlass`, `/Emergency/BreakGlassReview` — Controlled Doctor-only Break-Glass emergency access (30-minute minimum-necessary summary with documented reason) and IT Security Administrator retrospective review.
- `/Help` (plus floating AI drawer) — Dual-mode AI Assistant (Knowledge Documentation RAG + authorized read-only Live Operational Assistant with structured record links).
- `/Referrals`, `/Referrals/Create`, `/Referrals/Details/{id}`, `/Referrals/Resubmit/{id}` — Cross-hospital referral workflow with explicit-opt-in data sharing, pre-submit data-sharing preview, duplicate active referral guard, status transitions, rejection reason, and traceable resubmission.
- `/Reports` — Aggregate patient & referral counts by status, urgency, hospital, and date range
- `/AuditLog` — Read-only audit trail; Hospital Administrators see their own hospital only, while `ITSecurityAdministrator` sees system-wide events
- `/Admin/Users`, `/Admin/Users/Create`, `/Admin/Users/Edit/{id}` — Staff account, role, and hospital management for `HospitalAdministrator`
- `/Admin/PatientAccounts`, `/Patients/ActivateAccount/{id}` — Staff identity-verified Patient Portal account activation & access management
- `/Portal`, `/Portal?handler=DownloadQrPng`, `/Portal/Credentials` — Patient-only read-only summary, own opaque QR card with print/download, and secure password/email management. Patients receive their temporary password from hospital staff and can change it after signing in.
- `/Settings` — Staff session context, virtual hospital services, prototype safety boundaries, and demo credentials reference

---

## Known Prototype Limitations

- **Local Deterministic AI:** The assistive AI features use a local rule/keyword-based deterministic prototype rather than an LLM API, so free-text parsing is limited to common clinical terms and patterns.
- **Academic Scale & Load Testing:** The application is designed for lightweight academic demonstration (EF Core relational queries, indexed lookups, minimal payload projections), **not** formally load-tested for 50 simultaneous users or benchmarked against response-time SLAs.
- **No External Integrations:** No real HL7/FHIR endpoints, national health registries, SMS/email notifications, or real-world HIPAA/GDPR certification controls are implemented.
