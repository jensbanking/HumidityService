# HumidityService.Infrastructure

Database, API clients, storage, and external services.

References: `HumidityService.Application` (and `Domain` transitively).

Contents:
- `ExternalApis/` - `DanfossAuthClient`, `DanfossClimateApiClient`, `OpenMeteoApiClient`
  (typed `HttpClient`s with a Polly retry policy on transient HTTP errors).
- `Storage/` - `BlobRawClimateStorage` (raw JSON readings), `BlobHumidityAlertStateStore`
  (last alert date per location) and `BlobServiceClientFactory` (Managed Identity via
  `ClimateStorage:ServiceUri`, or a connection string - Azurite by default).
- `Email/AcsEmailSender` - Azure Communication Services Email with Managed Identity.
- `Resilience/AzureRetryPipeline` - the Polly pipeline for Azure SDK calls; the SDK clients' own
  retries are turned off so it's the only retry layer.
- `Configuration/` - options and parsing/validation of the `Locations` and `HumidityAlert`
  app settings.
- `Persistence/Dwh/` - `HumidityDwhContext`, the EF Core star schema (`dwh` schema; see
  "Data Warehouse Schema" in the root `Readme.md`): entities, `IEntityTypeConfiguration`s,
  migrations, `HumidityDwhSqlServer` (SQL Server provider with EF Core's transient-failure retry)
  and the design-time factory for `dotnet ef`. Reads `SqlConnectionString`, which in Azure is a Key
  Vault reference to a connection string using `Authentication=Active Directory Managed Identity`.
- `DependencyInjection/` - `AddHumidityInfrastructure`.

Planned:
- Loading the warehouse from the raw blobs (Feature 8) and migrations in CI/CD (Feature 9).
- Dead-letter routing for unparseable source files (Feature 11).
- OpenTelemetry configuration (a project-wide requirement in `claude.md`, not yet wired up).
