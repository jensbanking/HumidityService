# Project Roadmap: HumidityService

# Global Engineering Standards

## Development Environment & OS
- OS: Windows 11 / Windows 10.
- Shell: PowerShell (v7 or Windows PowerShell).
- Local Storage Emulator: Azurite running locally (`UseDevelopmentStorage=true`).
- Terminal Commands: Always use Windows/PowerShell compatible commands (e.g., use `\` for paths or ensure cross-platform dotnet tools).

## Architecture

- Follow Clean Architecture strictly.
- Dependencies may only point inward.
- Domain must not reference Application, Infrastructure, or FunctionHost.

## Coding Standards

- Nullable enabled.
- Implicit usings enabled.
- File-scoped namespaces.
- XML documentation on public APIs.
- Async/await everywhere appropriate.

## Dependency Injection

- Use constructor injection only.
- No service locator pattern.

## Error Handling

- Never swallow exceptions.
- Log all failures with context.

## Testing

- xUnit
- NSubstitute
- High coverage for Application layer

## Security

- No secrets in source control.
- Managed Identity preferred.
- Key Vault for secrets.

## Location Configuration

- A single deployed environment supports **multiple locations** (e.g., multiple houses/devices), configured statically per environment — no dynamic discovery from the Danfoss API and no runtime location resolution.
- Each location is defined as a static config entry containing:
  - `slug` — a URL/path-safe identifier of lowercase letters `a-z`, digits and single hyphens between them (no spaces, `/`, `_` or `æøå`; e.g. `aarhus-house1`), at most 100 characters, unique across locations, used identically for both indoor and outdoor naming so readings can be correlated.
  - `danfossGatewayId` — the Danfoss Ally gateway ID (from the `/ally/devices` response) identifying the location's house; no two locations may share a gateway.
  - `latitude` / `longitude` — the coordinate pair used for the Open-Meteo outdoor query (latitude -90..90, longitude -180..180).
  - `humidityThresholds` (optional) — per-room humidity alert limits keyed by room name, overriding the global default (see Feature 5).
- The full set of locations is stored as a list (e.g., a JSON app setting, config file, or small config table) rather than as individual scalar environment variables, since cardinality is >1 per environment.
- Indoor and outdoor ingestion (Features 1 & 2) iterate over this list on every run, producing one blob per location per run for each of indoor/outdoor (plus the account-wide raw Danfoss response once per run). Danfoss gateways on the account that aren't configured are only logged, never processed.
- Each location's fetch/write is isolated from the others — a failure processing one location must not prevent the others from being fetched and persisted in the same run.

## Architecture & Code Quality Requirements

### Clean Architecture Foundation
* Implement **Domain** layer containing core entities, value objects, and business logic.
* Implement **Application** layer containing interfaces, DTOs, CQRS handlers, and validators.
* Implement **Infrastructure** layer handling database, API clients, storage, and external services.
* Implement **Function Host** layer containing Azure Function triggers and Dependency Injection setup.

### Testing & Quality Assurance
* Achieve at least 80% test coverage across Application and Infrastructure layers.
* Use **NSubstitute** for isolating dependencies and mocking external interfaces.
* Enforce extensive XML documentation comments on all public classes, methods, and interfaces.

### Observability & Security
* Configure **OpenTelemetry** logging, metrics, and tracing.
* Export data to **Azure Application Insights** for deep analysis.
* Utilize **Azure Key Vault** for all application secrets.
* Strictly enforce zero secrets in the source code repositories.

### Resilience & Retry Policies
* Implement Polly retry policies for all **OAuth requests**.
* Implement Polly retry policies for all **REST API requests**.
* Implement Polly retry policies for all **Azure Blob Storage uploads**.
* Retry all **Azure SQL Database calls** on transient failures. Deliberate exception to Polly: EF Core's built-in SQL Server retry (`EnableRetryOnFailure`, 5 attempts, max 30 s delay, in `HumidityDwhSqlServer`) is used instead, as it knows SQL Server's transient error numbers, covers a serverless database resuming from auto-pause, and works with EF's transactions.

---

## Technical Features Blueprint

A feature may only be marked `[x]` after the `definition-of-done` skill (`.claude/skills/definition-of-done/SKILL.md`) has been run on it and the user has approved its report.

### - [x] Feature 1: Data Ingestion indoor climate (Azure Function & Storage)
* Develop a timer-triggered Azure Function running at the top of every hour.
* Iterate over all configured locations (see Location Configuration); process each location independently so a failure on one does not block the others in the same run.
* Fetch OAuth tokens from `https://api.danfoss.com/oauth2/token`.
* Fetch climate data from `https://api.danfoss.com/ally/devices`, using each location's `danfossGatewayId`.
* Persist the unmodified, account-wide `/ally/devices` response first, once per run: `yyyy/MM/dd/HH/apiraw_yyyy_MM_dd_HH.json`. If that fails, the run aborts.
* Then, per configured location, call `https://api.danfoss.com/ally/devices/{danfossGatewayId}/sub-devices` and persist that raw response as `yyyy/MM/dd/HH/{location}/subdevices_{location}_yyyy_MM_dd_HH.json`.
* Extract the location's own devices (its gateway and sub-devices) from the account-wide response and persist them as `yyyy/MM/dd/HH/{location}/indoor_{location}_yyyy_MM_dd_HH.json`; the humidity alert (Feature 5) runs on this extract.
* `{location}` is the location's `slug`; dates and hours are UTC; file names are lowercase.
* Fallback to local emulator storage (Azurite) as default configuration.

### - [x] Feature 2: Expand the Azure function with Outdoor Climate (Azure Function & Storage)
* Fetch meteorological data from Open-Meteo api.
* Iterate over all configured locations (see Location Configuration); process each location independently so a failure on one does not block the others in the same run.
* Query specific parameters (`temperature_2m,relative_humidity_2m`) filtered by each location's `latitude/longitude`.
* Persist raw JSON responses directly to Azure Blob Storage, one blob per location.
* Enforce naming format: `yyyy/MM/dd/HH/{location}/outdoor_{location}_yyyy_MM_dd_HH.json` (UTC), where `{location}` is the same `slug` used in Feature 1, so indoor and outdoor readings for an hour sit side by side.
* Fallback to local emulator storage (Azurite) as default configuration.

### - [x] Feature 3: Infrastructure as Code (Terraform)
* Author Terraform configurations to support 4 environments (`development`, `test`, `staging`, `production`) and 1 `shared` resource group.
* Provision an environment-specific Azure Function, Blob Storage, Azure SQL Database, and Virtual Network (VNet) for SQL firewalling.
* Automate wiring Blob Storage into the Azure Function's environment variables: the blob service endpoint (`ClimateStorage__ServiceUri`), reached with the Function App's Managed Identity - no storage connection string or account key in app settings or Key Vault.
* Enforce **Managed Identity** for securing Azure SQL Database access.
* Provision a Shared Resource Group containing the Terraform State Blob Storage Container and the central Azure Key Vault.

### - [x] Feature 4: CI/CD Pipeline (GitHub Actions)
* Configure GitHub Actions workflows for automated continuous integration and delivery.
* Orchestrate Terraform infrastructure deployment steps.
* Build and deploy the .NET 10 Function app artifact to Azure.
* Database migrations are deliberately out of scope here — see Feature 9, which depends on the EF Core schema (Feature 7) existing first.
* Covers the `development` environment only (`deploy-development.yml`); `test`, `staging` and `production` are deferred to Feature 12.

### - [x] Feature 5: Humidity Alert Email Notifications (Azure Communication Services)
* Right after each location's indoor extract (its own devices, see Feature 1) is persisted (hourly), check the humidity of every room with a humidity sensor (`humidity_value`, scaled by 10 like `temp_current`).
* A room alerts when its humidity is `>=` its limit: a global default (`70` %), or an optional per-room override (`humidityThresholds` in the location config, keyed case-insensitively by Danfoss room name).
* Send at most one email per location per day (`Europe/Copenhagen`) via **Azure Communication Services (ACS) Email** to a configurable recipient list; persist the last-sent date so the limit survives restarts.
* Subject `Fugtigheds alarm fra {location}`; body starts `Fugtighedsmålinger for {location}` with the Danish date and time on the next line (moved there by Feature 6, which also adds the outdoor reading), then a table (`Rum`, `Temp`, `Fugt %`) of all rooms with a humidity sensor, rooms over their limit in **bold red**.
* An alert failure is logged and never affects persisted data or the other locations.
* Managed Identity to ACS, Polly retry on send; Terraform provisions ACS, its email domain and the `HumidityAlert__*` / `CommunicationServices__Endpoint` app settings.

### - [x] Feature 6: Outdoor Climate in Humidity Alert Emails
* Add the location's outdoor reading for the same hour (Open-Meteo `temperature_2m` and `relative_humidity_2m`) to the humidity alert email (Feature 5).
* Show it as one line above the room table, in the same Danish number format as the table: `Ude: 8,3 °C, 92 % fugt`. When no outdoor reading is available, show `Ude: ikke tilgængelig`. The plain-text body gets the same line.
* Move the Danish date and time from the end of the body's first line to its own second line: `Fugtighedsmålinger for {location}`, then `{Danish date and time}`.
* The email is sent even when the outdoor reading is missing - a failed or missing outdoor fetch never blocks or delays the alert.
* Merge indoor and outdoor ingestion into one hourly timer function, so the hour's outdoor reading exists before the alert check. Per location: fetch and persist outdoor (Feature 2), then indoor (Feature 1), then run the alert check with both. Each step stays isolated: an outdoor failure doesn't stop the indoor ingestion or the alert, and one location's failures don't stop the others.
* Take the outdoor values from the Open-Meteo response just fetched (`current.temperature_2m`, `current.relative_humidity_2m`), not by re-reading blob storage. If either value is `null` or missing in the response, treat the reading as unavailable (`Ude: ikke tilgængelig`), the same as a failed fetch.
* Use one UTC timestamp for the whole run, so a location's indoor and outdoor blobs always land in the same `yyyy/MM/dd/HH` folder.

### - [x] Feature 7: Data Warehouse Design (EF Core)
* Model a Relational Star Schema using Entity Framework Core code-first approach.
* Implement a **Date Dimension** (`DimDate`).
* Implement a **Time Dimension** (`DimTime`).
* Implement a **Location & Room Dimension** (`DimLocationRoom`).
* Implement a **Temperature and Humidity Fact Table** (`FactIndoorClimateReading`).
* Implement a **Temperature and Humidity Fact Table** (`FactOutdoorClimateReading`).

### - [x] Feature 8: Data Processing & ETL Logic
* Build a core process to parse raw JSON source structures using the Danfoss OpenAPI specification.
* Run the sync as its own timer function once a day (03:00 UTC), not chained after every hourly ingestion (decided 2026-12-01, see the resolved decision below). It catches up on the last `DwhSync__CatchUpDays` (default 7) days' hours that aren't loaded yet.
* Support an argument parameter to trigger processing independently without pulling fresh API data: an HTTP trigger (`POST /api/dwh-sync?from=&to=&location=&reprocess=`, function key).
* Enable batch processing to backfill and catch up on unprocessed blobs from storage, keyed by both location and date so backfill can target a specific location without reprocessing others. Blob paths are date/hour first (`yyyy/MM/dd/HH/{location}/...`), so a location's backfill lists by date prefix and filters on the `{location}` segment.
* Guarantee strict **Idempotency** for all data entries written to the Data Warehouse.
* Hours already in the warehouse are found by querying it, not by marking blobs.
* `DwhSync__Enabled` (default `false`) gates the sync; it stays off in Azure until Feature 9 has created the schema and database user.
* **Resolved decision (2026-12-01): daily sync.** Chaining the sync after ingestion would hit Azure SQL every hour, which works against the serverless database's auto-pause (Feature 3 sets `auto_pause_delay_in_minutes = 60`, Azure's minimum). It therefore runs once a day on its own schedule, so the database can sleep the rest of the day; data in the warehouse is up to a day old, while the blobs (and the humidity alert) stay hourly. No impact on the Feature 3 infrastructure.

### - [x] Feature 9: CI/CD Database Migration Pipeline
* Extend the Feature 4 GitHub Actions pipeline to execute Entity Framework Core database migrations against target databases, once Feature 7 (Data Warehouse schema) and Feature 8 (ETL logic) exist.
* Run `dotnet tool restore` before `dotnet ef` (the tool is pinned in `dotnet-tools.json`), and set `DwhSync__Enabled = true` (`dwh_sync_enabled`) once migrations have run.
* Resolve the `manage_database_user = false` gap in the Terraform SQL module (see `terraform/README.md`, "What's still open") so the Function App's managed identity can authenticate to Azure SQL non-interactively.
* Decide and implement migration cadence/safety — e.g. run only on schema-changing deploys. Applies the same manual-approval gate as Feature 12 for `staging`/`production`.
* **Decided (2026-12-01):** migrations run on every deploy as one idempotent script (`dotnet ef migrations script --idempotent`, generated in the build job), after Terraform and before the code deploy, so new code always finds its schema; a deploy without schema changes applies nothing.
* **Decided:** the pipeline reaches the VNet-firewalled SQL server through a firewall rule for the runner's IP, added for the migrate job and always removed again; its service principal signs in with its Entra token and holds `db_owner`, granted once per environment by the SQL admin (`terraform/modules/sql/README.md`). It creates the Function App's database user from the identity's client id (`WITH SID ..., TYPE = E`), so the SQL server needs no Directory Readers role; this replaces `manage_database_user`.
* The DWH sync cadence vs. serverless SQL auto-pause was decided in Feature 8 (a daily timer, decoupled from the hourly ingestion); this pipeline only applies migrations.

### - [ ] Feature 10: Monitoring & Alerting
* Design operational dashboards inside Azure Application Insights.
* Configure metric alerts for failed ingestion cycles.
* Configure metric alerts for ETL processing errors and database sync failures.

### - [ ] Feature 11: Data Quality & Governance
* Enforce request payload validation on incoming API schemas.
* Intercept and log invalid or malformed data records without halting the application pipeline.
* Route corrupt or unparseable source files to a dedicated blob storage container called `dead-letter`.

### - [ ] Feature 12: CI/CD for Remaining Environments (GitHub Actions)
* Extend the Feature 4 pipeline (today `development` only) to the `test`, `staging` and `production` environments.
* Refactor `deploy-development.yml` into a reusable workflow called once per environment, rather than duplicating it four times.
* `development`/`test` deploy automatically; `staging`/`production` require manual approval (e.g. a GitHub Environments protection rule) before the deployment job runs.
* Provision the per-environment GitHub Environments, secrets and Azure federated credentials/role assignments each deployment needs.
* Per environment, have the SQL admin run the pipeline's one-time `db_owner` grant (`terraform/modules/sql/README.md`) and set `dwh_sync_enabled = true` once its pipeline applies the migrations (Feature 9 does this for `development`).
