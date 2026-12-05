# Support Ticket Tracker

Full-stack mini Support Ticket Tracker built with **ASP.NET Core 8 Web API**, **Entity Framework Core**, **SQL Server**, **xUnit**, and **React + TypeScript**.

Part 2 code review answers are in [REVIEW.md](./REVIEW.md).

---

## Project Structure

```text
ticket-tracker/
├── backend/
│   ├── TicketTracker.sln
│   ├── TicketTracker.Api/        # ASP.NET Core 8 Web API + EF Core + Swagger
│   └── TicketTracker.Tests/      # xUnit integration tests (WebApplicationFactory + SQLite)
├── frontend/                     # React + TypeScript (Vite) UI
├── REVIEW.md                     # Part 2 C# & SQL Server code review
└── README.md
```

---

## Prerequisites

* [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`8.0.x`)
* SQL Server (configured by default for local **SQL Server Express**: `localhost\SQLEXPRESS`, or override via `ConnectionStrings__DefaultConnection`)
* [Node.js](https://nodejs.org/) (v20+ recommended) & `npm`
* `dotnet-ef` CLI (for running/creating migrations):
  ```powershell
  dotnet tool install --global dotnet-ef --version "8.0.*"
  ```

---

## Setup & Run Instructions

### 1. Apply Database Migrations

The development connection string in `backend/TicketTracker.Api/appsettings.Development.json` points to:
`Server=localhost\SQLEXPRESS;Database=TicketTrackerDb;Trusted_Connection=True;TrustServerCertificate=True;`

Apply the EF Core migrations to create `TicketTrackerDb` and the `Tickets` table:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update --project backend/TicketTracker.Api
```

*(If you use LocalDB, Docker SQL Server, or Azure SQL, pass your connection string via user secrets or the `ConnectionStrings__DefaultConnection` environment variable.)*

### 2. Run the Backend API (with Swagger)

```powershell
dotnet run --project backend/TicketTracker.Api --launch-profile http
```

* API base URL: `http://localhost:5081`
* Interactive Swagger UI: `http://localhost:5081/swagger`

#### API Endpoints

| Method | Route | Description |
| :--- | :--- | :--- |
| `GET` | `/api/tickets?status=&search=&page=1&pageSize=10` | Paginated list with optional `status` filter (`open`, `in_progress`, `closed`) and case-insensitive `search` by title |
| `GET` | `/api/tickets/summary` | Ticket counts per `status` and per `priority` (aggregated in SQL via `GROUP BY`) |
| `GET` | `/api/tickets/{id}` | Get ticket by ID (`404 ProblemDetails` if missing) |
| `POST` | `/api/tickets` | Create a ticket (`201 Created` or `400 ValidationProblemDetails`) |
| `PUT` | `/api/tickets/{id}` | Full update of a ticket |
| `PATCH` | `/api/tickets/{id}` | Partial update (e.g., changing status) |
| `DELETE` | `/api/tickets/{id}` | Delete a ticket (`204 No Content` or `404 ProblemDetails`) |

### 3. Run Automated Backend Tests

```powershell
dotnet test backend/TicketTracker.sln
```

Tests boot the real ASP.NET Core pipeline via `WebApplicationFactory<Program>` backed by an isolated in-memory SQLite relational database, verifying creation, validation failures (`400 application/problem+json`), filtering/searching/pagination, database-side summary counts, status updates, deletions, and `404` responses.

### 4. Run the React + TypeScript Frontend

```powershell
cd frontend
npm install
npm run dev
```

*(In Windows PowerShell, if `npm.ps1` is blocked by execution policy, use `npm.cmd` instead of `npm`.)*

* Frontend URL: `http://127.0.0.1:5173`
* Vite proxies `/api/*` requests directly to `http://127.0.0.1:5081` (and backend CORS also permits `http://localhost:5173` and `http://localhost:3000`).

To type-check and build for production:

```powershell
cd frontend
npm run lint
npm run build
```

---

## Technology Choices & Why

* **ASP.NET Core 8 Controllers (`TicketsController` + `ITicketService`):** Keeps HTTP concerns (status codes, routing, `ProblemDetails`) separated from data access, makes Dependency Injection (`Scoped` service + `DbContext`) explicit, and aligns with standard enterprise ASP.NET Core codebases.
* **Entity Framework Core + SQL Server:** Provides strongly typed LINQ queries (parameterized against SQL injection), clean schema evolution via migrations, and database-side `GroupBy` aggregation for `/api/tickets/summary` without loading tickets into memory.
* **Enums serialized as `snake_case` strings (`open`, `in_progress`, `closed`):** Enforces valid states at compile time in C# and TypeScript while matching the exact API contract strings (`JsonStringEnumConverter` with `allowIntegerValues: false` + EF Core `ValueConverter`).
* **`WebApplicationFactory<Program>` + In-Memory SQLite for Tests:** Tests the full HTTP pipeline (model binding, validation `ProblemDetails`, JSON converters, EF Core LINQ-to-SQL translation, and `GROUP BY`) quickly without mutating the local SQL Server database.
* **React + TypeScript + Vite (`strict: true`, zero `any`):** Fast build tooling, strict compile-time API contract checking, debounced search, inline accessible delete confirmation (no native `confirm()`), and pure CSS responsive layout with no heavy UI framework dependencies.

---

## Assumptions

* **Single-team support workspace without login:** Authentication/RBAC was omitted from this core implementation because the assessment lists login as an optional "Nice to have". Before production deployment, authentication (e.g., JWT/cookie auth) and rate limiting should be added (marked with `TODO(security)` in `Program.cs`).
* **Timestamps in UTC:** `created_at` and `updated_at` are managed server-side in UTC inside `AppDbContext.SaveChangesAsync` so clients cannot spoof timestamps and `created_at` remains immutable on updates.
* **Title search uses parameterized `LIKE %term%`:** Escapes SQL wildcard characters (`\`, `%`, `_`, `[`) so user search input containing `%` or `_` is matched literally.
* **Enum values are case-insensitive on query strings (`?status=in_progress`), strict string values in JSON bodies:** Integer enum values are rejected in JSON payloads so clients must pass valid status/priority names.

---

## What I Would Improve With More Time

1. **Authentication & Authorization:** Add user accounts, JWT/cookie authentication, and role-based permissions (`agent` vs `admin`).
2. **Database-backed SQL Server Integration Tests:** Add a Testcontainers SQL Server suite alongside the fast SQLite tests to catch SQL Server-specific collation or migration issues in CI.
3. **Optimistic Concurrency (`RowVersion`):** Add a SQL Server `rowversion` concurrency token on `Ticket` to prevent lost updates when two support agents edit the same ticket simultaneously.
4. **Frontend Component & E2E Tests:** Add Vitest + React Testing Library tests for form validation and Playwright end-to-end tests.
5. **Docker Compose & CI Pipeline:** Containerize API + SQL Server + Frontend for one-command startup and add GitHub Actions to run `dotnet test` and `npm run build` on every push.
