# MediClaim | Healthcare claims demo
Personal interview project for Ketan Kapure. All records are synthetic. This is NOT a production healthcare or insurance system.

## What is in this starter?
- Angular 21 dashboard, sign-in, search/filter/pagination, create/edit/view/delete claims, approve/reject, audit timeline.
- .NET 10 API with four layers: Domain -> Application -> Infrastructure, API composes them. Application depends only on Domain; Infrastructure implements its repository interface.
- SQL Server: members, hospitals, policies, users, claims, audit logs. Seeded lookup records and three claims. Index, view, stored procedure.
- EF Core, DTO validation, JWT and role-based authorization (Admin can delete; ClaimsOfficer can review), middleware for timing + errors, async queries, rowversion optimistic concurrency.
- Four xUnit domain tests.
- Member/hospital/policy records are read-only dropdowns in this MVP. User accounts are seeded at development startup; no registration or full user administration. The SQL stored procedure is for a separate SSMS demonstration, not the EF CRUD path.
- Client-side paging/search for the small demo; use server-side paging for large real systems.

## Step 1 — SSMS
1. Connect to your local SQL Server. Note the Server name exactly (e.g. localhost, .\\SQLEXPRESS, (localdb)\\MSSQLLocalDB).
2. Open database/01-setup.sql and Execute. It creates MediClaimDB and seed data. Refresh Databases. The script does not drop existing objects.
3. Confirm that SELECT * FROM dbo.vw_ClaimSummary returns three seed rows (inside MediClaimDB).
4. Run EXEC dbo.usp_GetClaimStatus @ClaimId=1; after checking the actual IDs.

SSMS is a management tool; a SQL Server database engine must also be installed/running. Database creation needs appropriate local permissions.

## Step 2 — local .NET setup
Install .NET 10 SDK; confirm via `dotnet --list-sdks`. Open PowerShell at the extracted MediClaim folder.
Run:
```powershell
Set-Location backend
dotnet restore MediClaim.slnx
dotnet build MediClaim.slnx
dotnet test MediClaim.slnx
```
Use a compatible Visual Studio version supporting .NET 10, or the terminal.
Package versions float within their stated major versions so restore can pick patches.

## Step 3 — connection string and demo secrets
From the MediClaim root:
```powershell
powershell -ExecutionPolicy Bypass -File .\configure-local.ps1
```
The script asks for the SSMS server name and two distinct local passwords (12 or more characters). It writes the SQL connection string and a generated signing key to .NET user secrets for this project. It uses Windows authentication and TrustServerCertificate=True for a development-only local database. For SQL authentication, set a suitable connection string via user secrets instead; do not put credentials in Git.

The startup seed creates officer and admin only if absent. Changing secrets later does not change already-seeded account passwords; to reset, delete only the relevant demo user row from dbo.Users and restart in Development with new secrets. Never reuse professional or personal passwords.

From backend:
```powershell
dotnet run --project MediClaim.Api
```
API: http://localhost:5080
Health: http://localhost:5080/health
OpenAPI JSON: http://localhost:5080/openapi/v1.json (Development only).
Use VS Code REST Client, Visual Studio HTTP editor, or Postman (requests.http shows the routes).
The API uses local HTTP to simplify the demo. For real deployments require HTTPS, proper identity management, rate limits, secure session handling and a full threat model.

## Step 4 — Angular
Install Node 22.12+ (or Node 24; Angular 21 compatibility documented at https://v21.angular.dev/reference/versions).
In another terminal at MediClaim root:
```powershell
Set-Location frontend
npm install
npm run build
npm start
```
Open http://localhost:4200. Sign in using officer or admin and the password you set in step 3. The JWT is stored in memory, so reload means sign in again.

## Step 5 — demo and practical verification
1. Sign in as officer. Dashboard displays 3 initial claim rows.
2. New claim: choose member, matching policy, hospital, a service date today or earlier within the policy and AED 1000, description "Demo checkup". Save. Verify Pending.
3. Edit the amount or description, then view the claim and check its audit history.
4. Try an amount above the policy maximum; expect validation response (400).
5. Approve a pending claim; try changing it again using API; expect 409. Reject another with a reason; blank rejection reason should fail.
6. Sign out; sign in as admin; create then delete a pending claim. It disappears from the register, but row and audit events remain in SQL.
7. In two independent browser windows, open the same pending claim. Edit and save one, then try saving the stale other; expect 409. Refresh.
8. Test unauthenticated API requests (401) and officer delete (403).
9. Inspect SQL view and run stored procedure in SSMS. Run xUnit tests.

## Interview explanation
1. Domain: state transitions, validation rules, pure logic; knows no EF or HTTP.
2. Application: orchestrates use cases; depends on IClaimRepository.
3. Infrastructure: implements repository with scoped EF DbContext. Tracking used for writes, AsNoTracking for reads. SaveChanges persists claim and audit log atomically; SQL rowversion detects update conflicts.
4. API: controllers use DI; auth via JWT, role-based policies, CORS only for local Angular origin, timing and exception middleware.
5. Angular: typed DTOs, an interceptor, form validation, filters and CRUD UI.
6. SQL: normalized reference data, FKs, data constraints, filtered index, joined view and PL/SQL-style comparison using a T-SQL procedure.

Pitch: "I built a small TPA workflow demo to practice the concepts in the job description. It uses SQL Server because that is what I had locally; the repository boundary helps separate business logic from the database provider, but moving to Oracle would still require provider-specific query/schema changes and testing. I kept the workflow simple and have not used any real member information."

## Scope and validation
The source is a starter for local run, not a verified deployment. This workspace had Node but lacked .NET SDK, SQL Server and installed Angular dependencies, so only static file/structure checks were possible before delivery. Execute the local commands and smoke tests above. The example includes custom middleware and xUnit tests, but no production compliance claim, no payments, no Oracle, no actual microservices, no broker, no server-side paging and no full CRUD for lookup entities. Those are possible extensions.
