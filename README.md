# Gym Management System — Power Fitness

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
[![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/aspnet/core/mvc/overview)
[![EF Core 10](https://img.shields.io/badge/EF%20Core-10.0.9-68217A?style=flat-square)](https://learn.microsoft.com/en-us/ef/core/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server-T--SQL-CC2927?style=flat-square&logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/en-us/sql-server)
[![Bootstrap 5.3](https://img.shields.io/badge/Bootstrap-5.3.3-7952B3?style=flat-square&logo=bootstrap&logoColor=white)](https://getbootstrap.com/)

**Power Fitness** is a full-stack gym operations management platform built with **ASP.NET Core MVC (.NET 10)**, **Entity Framework Core 10**, and **SQL Server**. Designed around a strict **3-Layer Architecture (`PL → BLL → DAL`)**, it manages members, health records, trainers, subscription plans, memberships, training sessions, bookings, and attendance tracking with role-based access control and concurrency-safe database transactions.

---

## Key Features

### Dashboard Analytics (`HomeController`, `DashboardService`)
- Real-time operational metrics displayed on the landing dashboard: **Total Members**, **Active Members**, **Total Trainers**, **Upcoming Sessions**, **Ongoing Sessions**, and **Completed Sessions**.
- Structured error logging via `ILogger<DashboardService>` with graceful UI fallback.

### Members & Health Records (`MembersController`, `MemberService`)
- Full member lifecycle management (`SuperAdmin`-restricted): create, view details, edit profile, and soft-delete.
- 1:1 **Health Record** management (`Height`, `Weight`, `BloodType`, `Notes`) created alongside the member and displayed in a dedicated health profile view.
- Member profile photo uploads stored safely under `wwwroot/Attachments/members` with automatic old-photo cleanup on update or failed persistence.
- Active plan summary displayed on member detail views.
- Deletion guard preventing removal of members with active future session bookings, with cascading soft delete of the associated `HealthRecord`.

### Trainers & Specialties (`TrainersController`, `TrainerService`)
- Manage fitness instructors across `Speciality` disciplines (`PersonalTraining`, `Yoga`, `CrossFit`, `Boxing`, `Cardio`, `BodyBuilding`).
- Unique Egyptian mobile phone validation and server-side duplicate checks.
- Deletion guard blocking removal of trainers assigned to upcoming sessions.

### Plans & Memberships (`PlansController`, `MembershipsController`)
- Pre-seeded membership packages (`Basic Plan`, `Standard Plan`, `Premium Plan`, `Annual Plan`) with duration (`1–365` days) and pricing.
- Toggle plan activation (`IsActive`) and edit plan details, guarded against modifying or deactivating plans with active member subscriptions.
- Assign plans to members with automatic `EndDate` calculation (`StartDate + DurationDays`), single-active-membership enforcement per member, and instant membership cancellation (soft delete).

### Sessions, Bookings & Attendance (`SessionsController`, `BookingsController`)
- Schedule training sessions with capacity limits (`1–25`), date range validation, and automatic **Trainer Specialty ↔ Category** matching.
- Edit/delete guards preventing modifications to started sessions or sessions that already have bookings.
- **Sessions Schedule** workspace separating **Upcoming** sessions (create/cancel bookings, live remaining slots) and **Ongoing** sessions (mark member attendance via `IsAttended`).
- SQL-filtered dropdowns showing only members with active memberships who are not already booked for the target session.

### Authentication & RBAC (`AccountController`, `IdentitySeeder`)
- **ASP.NET Core Identity** (`ApplicationUser`, `ApplicationRole` with `Guid` keys) with cookie authentication (`10`-hour sliding expiration).
- Role-based authorization (`SuperAdmin` and `Admin`) with dedicated `/Account/AccessDenied` handling, open-redirect protection (`Url.IsLocalUrl`), and brute-force account lockout (`lockoutOnFailure: true`).

---

## Engineering & Architecture Highlights

- **Strict 3-Layer Architecture (`PL → BLL → DAL`)**: Clear separation across `GymManagementSystem.PL`, `GymManagementSystem.BLL`, and `GymManagementSystem.DAL` with dependency injection extension methods (`AddGymDataAccess`, `AddBusinessLogic`).
- **Unit of Work & Generic + Specialized Repositories**: `IUnitOfWork` coordinates `IRepository<TEntity>` and domain repositories (`MemberRepository`, `TrainerRepository`, `PlanRepository`, `SessionRepository`, `MembershipRepository`, `BookingRepository`), defaulting read queries to `AsNoTracking()` with explicit opt-in tracking (`trackChanges: true`) for mutations.
- **Typed `Result` / `Result<T>` Pattern**: Services return `Result` and `Result<T>` discriminated by `ResultKind` (`Ok`, `NotFound`, `Conflict`, `ValidationFailed`, `Forbidden`), avoiding exception-driven control flow.
- **Automated Audit Trail (`AuditColumnsInterceptor`)**: EF Core `SaveChangesInterceptor` automatically populates UTC `CreatedAt`, `UpdatedAt`, and `DeletedAt` columns across all `BaseEntity` types.
- **Global Soft Delete & Filtered Unique Indexes**: EF Core global query filters (`!e.IsDeleted`) paired with SQL Server filtered unique indexes (`WHERE [IsDeleted] = 0`) on `Users(Email)`, `Users(Phone)`, `Plans(Name)`, and `Bookings(MemberId, SessionId)` allow soft-deleted records to be re-created cleanly.
- **Database-Level Check Constraints**: Enforced directly in SQL Server for phone format (`CK_User_Phone`), health metrics (`CK_HealthRecord_Height`, `CK_HealthRecord_Weight`), plan duration (`PlanDurationDays`), membership date ordering (`CK_MemberShip_DateRange`), and session capacity/dates (`CK_Session_Capacity`, `CK_Session_DateRange`).
- **Concurrency-Safe Session Booking**: `BookingService.CreateNewBookingAsync` wraps booking validation and insertion inside `UnitOfWork.ExecuteInTransactionAsync` (using EF Core's `CreateExecutionStrategy()` with `IsolationLevel.RepeatableRead`) and acquires an explicit SQL Server row-level update lock via `SessionRepository.LockSessionRowAsync` (`WITH (UPDLOCK, ROWLOCK)`) before capacity checks, preventing overbooking under concurrent requests.
- **Batched Queries Eliminating N+1**: `SessionRepository.GetBookedCountsBySessionIdsAsync` aggregates booking counts across all sessions in a single `GROUP BY` query, and `MembershipRepository.GetAvailableMembersForSessionAsync` pushes eligibility filtering to SQL.
- **Global CSRF Protection**: `AutoValidateAntiforgeryTokenAttribute` registered globally on MVC controllers so every state-changing non-GET request validates an antiforgery token.
- **Hardened File Upload Pipeline**: `AttachmentService` and `AttachmentRules` enforce a 5 MB size cap, extension allowlist (`.jpg`, `.jpeg`, `.png`), MIME type check, GUID-randomized filenames, and **magic-byte header inspection** (JPEG `FF D8 FF`, PNG `89 50 4E 47 0D 0A 1A 0A`).

---

## Architecture Overview

```mermaid
flowchart TB
    subgraph PL["Presentation Layer (GymManagementSystem.PL)"]
        Controllers["MVC Controllers\n(Home, Members, Trainers, Plans,\nMemberships, Sessions, Bookings, Account)"]
        Views["Razor Views + Bootstrap 5.3.3"]
        Filters["Global AutoValidateAntiforgeryToken\n& Identity Cookie Auth / RBAC"]
    end

    subgraph BLL["Business Logic Layer (GymManagementSystem.BLL)"]
        Services["Domain Services\n(Dashboard, Member, Trainer, Plan,\nMembership, Session, Booking)"]
        Result["Typed Result / Result(T)"]
        Mapping["AutoMapper 16.1.1 Profiles"]
        Attachments["AttachmentService\n(Magic-Bytes & Size Validation)"]
    end

    subgraph DAL["Data Access Layer (GymManagementSystem.DAL)"]
        UoW["UnitOfWork & Repositories\n(AsNoTracking + ExecutionStrategy)"]
        Interceptor["AuditColumnsInterceptor\n(UTC CreatedAt / UpdatedAt / DeletedAt)"]
        DbContext["GymDbContext\n(IdentityDbContext + EF Core 10)"]
        Seeder["DatabaseSeeder\n(Identity, Plans, Categories)"]
    end

    DB[("SQL Server\nTPH Users, Soft-Delete Filters,\nFiltered Unique Indexes, Check Constraints,\nUPDLOCK/ROWLOCK Transactions")]

    Views --> Filters --> Controllers
    Controllers --> Services
    Services --> Result
    Services --> Mapping
    Services --> Attachments
    Services --> UoW
    UoW --> DbContext
    DbContext --> Interceptor
    Seeder --> DbContext
    DbContext --> DB
```

---

## Project Structure

```text
GymManagementSystem/
├── GymManagementSystem.sln
├── README.md
├── docs/
│   └── PROJECT_CONTEXT.md                     # Detailed technical & architectural reference
├── GymManagementSystem/                       # Presentation Layer (Project: GymManagementSystem.PL)
│   ├── Controllers/                           # Account, Bookings, Home, Members, Memberships, Plans, Sessions, Trainers
│   ├── Models/                                # ErrorViewModel
│   ├── Properties/launchSettings.json
│   ├── Views/                                 # Razor views grouped by controller + Shared partials
│   ├── wwwroot/                               # Static assets, Bootstrap 5.3.3, jQuery, Attachments/
│   ├── appsettings.json
│   ├── appsettings.Development.json
│   ├── GymManagementSystem.PL.csproj
│   └── Program.cs                             # DI wiring, Identity/Cookie config, auto-migration & seeding
├── GymManagementSystem.BLL/                   # Business Logic Layer
│   ├── Attachments/                           # AttachmentRules, AttachmentsCategories, AttachmentService, IAttachmentService
│   ├── Common/                                # Result, Result<T>, ResultKind
│   ├── Mapping/                               # 6 AutoMapper Profiles (Booking, Member, Membership, Plan, Session, Trainer)
│   ├── Services/
│   │   ├── Classes/                           # BookingService, DashboardService, MemberService, MembershipService, PlanService, SessionService, TrainerService
│   │   └── Interfaces/                        # IBookingService, IDashboardService, IMemberService, IMembershipService, IPlanService, ISessionService, ITrainerService
│   ├── ViewModels/                            # ViewModels grouped by feature module
│   ├── ServiceCollectionExtensions.cs         # AddBusinessLogic()
│   └── GymManagementSystem.BLL.csproj
└── GymManagementSystem.DAL/                   # Data Access Layer
    ├── Data/
    │   ├── Configuration/                     # 9 Fluent API IEntityTypeConfiguration<T> classes
    │   ├── Contexts/GymDbContext.cs           # IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
    │   ├── Identity/                          # ApplicationUser, ApplicationRole
    │   └── Seeder/                            # DatabaseSeeder, IdentitySeeder, PlanSeeder, CategorySeeder, JSON seed files
    ├── Enums/                                 # BloodType, Gender, Speciality
    ├── Interceptors/                          # AuditColumnsInterceptor
    ├── Migrations/                            # EF Core migrations & GymDbContextModelSnapshot
    ├── Models/                                # BaseEntity, User, Member, Trainer, HealthRecord, Plan, MemberShip, Session, Category, Booking, ValueObjects/Address
    ├── Repositories/
    │   ├── Classes/                           # Repository<T>, UnitOfWork, and 6 domain repositories
    │   └── Interfaces/                        # IRepository<T>, IUnitOfWork, and 6 domain repository interfaces
    ├── ServiceCollectionExtensions.cs         # AddGymDataAccess(connectionString)
    └── GymManagementSystem.DAL.csproj
```

---

## Getting Started & Local Setup

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
- [SQL Server](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) (LocalDB, Express, or Developer Edition)
- Visual Studio 2022/2026, JetBrains Rider, or VS Code with C# Dev Kit

### 1. Clone the Repository
```bash
git clone https://github.com/Bola-Edward/Gym-Management-System.git
cd GymManagementSystem
```

### 2. Configure the Connection String
Update `ConnectionStrings:DefaultConnection` in `GymManagementSystem/appsettings.json` (or override it via User Secrets / `appsettings.Development.json`):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=GymManagementSystem2;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

### 3. Configure Seed Credentials via User Secrets
`IdentitySeeder` reads account credentials from configuration keys under `IdentitySeed` and intentionally contains **no hardcoded fallback passwords**. If credentials are omitted, user seeding is skipped with a console warning.

Set them locally using `dotnet user-secrets` from the repository root (referencing the PL project):

```bash
dotnet user-secrets --project GymManagementSystem/GymManagementSystem.PL.csproj set "IdentitySeed:SuperAdminEmail" "superadmin@powerfitness.local"
dotnet user-secrets --project GymManagementSystem/GymManagementSystem.PL.csproj set "IdentitySeed:SuperAdminPassword" "StrongPass123"
dotnet user-secrets --project GymManagementSystem/GymManagementSystem.PL.csproj set "IdentitySeed:AdminEmail" "admin@powerfitness.local"
dotnet user-secrets --project GymManagementSystem/GymManagementSystem.PL.csproj set "IdentitySeed:AdminPassword" "AdminPass123"
```

> **Password Policy (`Program.cs`):** Minimum 8 characters, at least one uppercase letter, one lowercase letter, and one digit (`RequireNonAlphanumeric = false`).

### 4. Run the Application
On startup, `Program.cs` automatically checks `dbContext.Database.GetPendingMigrations()`, runs `MigrateAsync()`, and invokes `DatabaseSeeder.SeedAllAsync(...)` to seed roles, configured users, default membership plans, and workout categories.

```bash
dotnet run --project GymManagementSystem/GymManagementSystem.PL.csproj
```

The application listens on `https://localhost:7267` and `http://localhost:5175` (configured in `GymManagementSystem/Properties/launchSettings.json`).

---

## Roles & Access Matrix

| Module / Controller | Route Base | `SuperAdmin` | `Admin` | Unauthenticated |
| :--- | :--- | :---: | :---: | :---: |
| **Authentication** (`AccountController`) | `/Account/Login`, `/Account/AccessDenied` | Allowed | Allowed | Allowed (Login/Denied) |
| **Dashboard** (`HomeController`) | `/`, `/Home/Index` | Full Access | Full Access | Redirect to Login |
| **Members & Health Records** (`MembersController`) | `/Members/*` | **Full Access** | **403 Forbidden** | Redirect to Login |
| **Trainers** (`TrainersController`) | `/Trainers/*` | Full Access | Full Access | Redirect to Login |
| **Membership Plans** (`PlansController`) | `/Plans/*` | Full Access | Full Access | Redirect to Login |
| **Memberships** (`MembershipsController`) | `/Memberships/*` | Full Access | Full Access | Redirect to Login |
| **Training Sessions** (`SessionsController`) | `/Sessions/*` | Full Access | Full Access | Redirect to Login |
| **Session Bookings & Attendance** (`BookingsController`) | `/Bookings/*` | Full Access | Full Access | Redirect to Login |

---

## Screenshots

> Add captured UI screenshots under `docs/screenshots/` to showcase the live interface.

| View | Preview |
| :--- | :--- |
| **Login Page** | `![Login Page](docs/screenshots/login.png)` |
| **Dashboard Overview** | `![Dashboard Overview](docs/screenshots/dashboard.png)` |
| **Members & Health Records** | `![Members Directory](docs/screenshots/members.png)` |
| **Membership Plans** | `![Membership Plans](docs/screenshots/plans.png)` |
| **Training Sessions** | `![Training Sessions](docs/screenshots/sessions.png)` |
| **Bookings & Attendance** | `![Bookings and Attendance](docs/screenshots/bookings.png)` |
