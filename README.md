# Vairas Document Management

School-owned document templates (DOCX) and generated, school-scoped training documents with private blob storage,
malware scanning, DOCX/PDF rendering, exact evidence snapshots from Learning Tracking and an auditable retention
trail (ASP.NET Core 10, PostgreSQL, EF Core/Npgsql, Azure Blob/Azurite, ClamAV, LibreOffice).

## Projects

| Project | Responsibility |
|---|---|
| `Vairas.DocumentManagement` | HTTP API: `Controllers/<Feature>/` with its `Requests/` and `Responses/`, `Mappings/`, `Constants/`, `Configuration/*Configuration`, `Utils/`, `Middleware/`, `Security/` (authorization, the current actor), `Integrations/` (clients of the owning services, Azure Blob storage, ClamAV), `Rendering/` (DOCX filling and validation, PDF conversion), `Workers/` (generation and publication queue, event inbox), operator commands (`Startup/`) |
| `Vairas.DocumentManagement.Business` | `Services/` by subject (templates, files, contracts, generation and its job processor, training documents, publication, downloads, evidence invalidation, the command journal and the audit trail), `Commands/`, `Dtos/`, `Models/`, interfaces of repositories and dependencies |
| `Vairas.DocumentManagement.Domain` | Templates, files, contracts, documents and their versions, jobs and operation records with their behaviour, `Exceptions/`, `Metadata/` (limits and database names shared by validation and mapping) |
| `Vairas.DocumentManagement.Persistence` | `Repositories/`, `UnitOfWork` (transactions scoped to a school), `EntityTypeConfigurations/` (EF Core mappings), migrations with their SQL scripts |
| `Vairas.DocumentManagement.Domain.Tests` | Unit tests of the entities |
| `Vairas.DocumentManagement.Business.Tests` | Unit tests of the services and validation; repositories and dependencies are Moq mocks, no connections |
| `Vairas.DocumentManagement.Tests` | Tests of the API project: integration tests over HTTP against PostgreSQL in a Testcontainers container (`Api/`, `Database/`), unit tests of its own classes (`Rendering/`, `Workers/`, `Middleware/`) and tests of the storage and scanner adapters against Azurite and ClamAV containers (`Integrations/`) |

Each layer registers its own services in `DependencyInjection.cs` (`AddBusiness`, `AddPersistence`, `AddApi`). Data
crosses layers as `Request` → command → entity and back as entity → `Dto` → `Response`. Expected errors are exceptions
without codes; the HTTP status and the `code` of the problem response are chosen by exception type in
`Utils/ExceptionExtensions`, and the reason is the `title` of the response. The rules are described in
`../../Documentation/Backend/CONVENTIONS.md`.

## Dependencies

PostgreSQL 17, Authentication, User Management, School Management, Learning Tracking; Azure Blob Storage (Azurite
locally), ClamAV, a DOCX-to-PDF renderer (`soffice`) and optionally Service Bus. Local origin `https://localhost:7700`;
`compose.yaml` starts the local storage and scanner.

## Essential configuration

Options are bound and validated at startup (`Configuration/OptionsConfiguration.cs`, classes in
`Configuration/Options/`). The HTTPS, secret and storage requirements are enforced in the Production environment.
Use `__` in environment variables.

| Section | Notes |
|---|---|
| `ConnectionStrings:DocumentManagement` | required, restricted runtime role |
| `ConnectionStrings:Delivery` | separate worker role; required when `Documents:WorkersEnabled` |
| `Authentication` | HTTPS `Authority`/`Issuer`, audiences, `WorkloadClients` allowlist |
| `Dependencies` | HTTPS origins including `LearningBaseUrl`; `ClientSecret` required |
| `Documents` | `PublicOrigin` (HTTPS), upload/render limits, `WorkersEnabled` |
| `Blob` | `ConnectionString` (Azurite) or `ServiceUri`; development storage is rejected outside Development |
| `Scanner`, `Renderer`, `ServiceBus` | ClamAV endpoint, renderer executable; a disabled broker needs no credentials |

## Run locally

```powershell
dotnet run --project Vairas.DocumentManagement --launch-profile https
dotnet run --project Vairas.DocumentManagement -- --provision-storage   # operator commands: --migrate, --grant-runtime, --seed-demo
```

The complete local stack is started from `../local/Start.ps1`. Database roles and grants: `database/`.

## Tests

```powershell
dotnet test Vairas.DocumentManagement.Domain.Tests                              # unit tests, no Docker
dotnet test Vairas.DocumentManagement.Business.Tests                            # unit tests, no Docker
dotnet test Vairas.DocumentManagement.Tests --filter "TestCategory=Unit"        # unit tests of the API project, no Docker
dotnet test Vairas.DocumentManagement.Tests --filter "TestCategory=Integration" # HTTP + PostgreSQL, Docker required
dotnet test Vairas.DocumentManagement.Tests --filter "TestCategory=Infrastructure" # real Azurite and ClamAV, Docker required
./scripts/verify.ps1 -SkipIntegration           # build, model check, unit tests with the coverage gate (Business and Domain >= 70 %)
./scripts/verify.ps1                            # the same plus the integration tests
```

`verify.ps1` also validates the contracts in `api/` and the local documentation links; `-IncludeInfrastructure`,
`-IncludeServices` and `-IncludeRender` add the adapter tests, the six-service HTTP suite of Learning Tracking and
the LibreOffice render check.

Readiness (`/health/ready`) answers 200 when every table can be read by the runtime role; liveness (`/health/live`)
does not depend on the database.

Contract notes: [CONTRACT-NOTES.md](CONTRACT-NOTES.md). API exports: `api/`. Extended notes, design sources,
validation reports and evidence: `../../Documentation/Communication/Api/document-management.openapi.yaml` (published contract) and `../../Documentation/Database/document-management/` (database).

## Tests and coverage

Requirements: .NET SDK 10 and Docker (PostgreSQL integration tests start a throw-away container via Testcontainers).

```powershell
dotnet test Vairas.DocumentManagement.slnx                  # unit + integration tests (the adapter tests download the ClamAV image)
dotnet test Vairas.DocumentManagement.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults   # measure coverage
```

**Coverage report** (snapshot of 2026-11-25, taken before the layers were restructured; file names in it are the old ones): [docs/coverage/README.md](docs/coverage/README.md) (summary, per-assembly table, least covered files); machine-readable `docs/coverage/coverage-summary.json` and `docs/coverage/index.html` (per-file table). The raw cobertura XML of a local run is written to `TestResults/`.