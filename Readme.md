# HumidityService

An enterprise-grade .NET 10 cloud service designed for Azure. It automates the extraction, transformation, and loading (ELT) of indoor temperature and humidity telemetry from the Danfoss Ally API and outdoor meteorological data from Open-Meteo, across one or more configured locations, into an Azure SQL Database for Power BI consumption. It also sends an email alert via Azure Communication Services when the humidity in a room reaches a configurable limit.


## Architecture Overview

The system strictly follows **Clean Architecture** principles to isolate the core domain business rules from external frameworks, infrastructure, and presentation details:

* **Domain**: Contains basic domain abstractions, climate models, and validation logic. Free of external dependencies.
* **Application**: Houses the orchestration of ELT flows, data transformation mappings, and business rules.
* **Infrastructure**: Implements data persistence, external API clients, managed identity for SQL database login, and resilience retry strategies.
* **Function Host**: Entry point managing the cron configurations, dependency injection wire-ups, and configuration management.

```mermaid
flowchart LR
    DANFOSS[Danfoss Ally API]
    METEO[Open-Meteo API]

    INGEST[Azure Function<br/>Ingestion per Location]
    BLOB[Azure Blob Storage<br/>Raw JSON]

    PROCESS[Azure Function<br/>ELT Processing]

    DWH[(Azure SQL Database<br/>Star Schema)]

    PBI[Power BI]

    ALERT[Humidity Alert Check<br/>per Location]
    ACS[Azure Communication Services<br/>Email]
    MAIL[Recipients]

    DANFOSS --> INGEST
    METEO --> INGEST
    INGEST --> BLOB
    INGEST --> ALERT
    ALERT --> ACS
    ACS --> MAIL
    BLOB --> PROCESS
    PROCESS --> DWH
    DWH --> PBI
```

## Tech Stack

* **Runtime:** .NET 10
* **Cloud Platform:** Azure (Functions, Blob Storage, SQL Database, Key Vault, VNet, Communication Services)
* **External APIs:** Danfoss Ally API (indoor climate), Open-Meteo API (outdoor climate)
* **Notifications:** Azure Communication Services (ACS) Email
* **Infrastructure as Code:** Terraform
* **CI/CD:** GitHub Actions
* **Database ORM:** Entity Framework Core (Star Schema Design)
* **Resilience:** Polly (Retry policies for OAuth, REST, Blob, SQL, and email sending)
* **Observability:** OpenTelemetry & Azure Application Insights
* **Testing:** xUnit & NSubstitute

## ELT Flow

1. A single timer-triggered Azure Function (`ClimateIngestion`) executes hourly and iterates over all configured locations. Every blob in the run uses the same UTC timestamp.
2. For each location, outdoor climate data is first retrieved from Open-Meteo, then indoor climate data from the Danfoss Ally API. A failure for one location does not block processing of the others, and a failed outdoor fetch does not block the location's indoor ingestion or humidity alert.
3. Raw JSON payloads are persisted to Azure Blob Storage under the hour they were captured (UTC): the account-wide Danfoss response once (`yyyy/MM/dd/HH/apiraw_….json`), and per location the raw Open-Meteo response, the raw Danfoss sub-devices response, and the location's own devices extracted from the account-wide response (`yyyy/MM/dd/HH/{location}/{outdoor|subdevices|indoor}_{location}_….json`).
4. Right after the location's indoor extract is persisted, the humidity of every room with a humidity sensor is checked against its limit, and an email alert, including the outdoor reading, is sent for the location if any room is at or above it (see [Humidity Alerts](#humidity-alerts)).
5. Once a day (03:00 UTC) a separate function, `WarehouseSync`, loads the stored indoor and outdoor blobs into the Azure SQL data warehouse (see [Data Warehouse Sync](#data-warehouse-sync)). It runs on its own schedule rather than after every hourly ingestion, so the serverless database can auto-pause in between.
6. (Planned, Feature 11) Incoming payloads are validated, and corrupt or unparseable files are routed to a dedicated `dead-letter` container.
7. Power BI consumes the dimensional model for reporting.

## Data Warehouse Sync

`WarehouseSync` (timer, daily at 03:00 UTC) and `WarehouseSyncManual` (HTTP) load blobs into the warehouse. Neither calls the Danfoss or Open-Meteo APIs; they only read what ingestion stored.

- **What is loaded:** each location's `indoor_…` blob (one fact row per device that reports `temp_current`, `humidity_value` or `temp_set`; the gateway has none and is left out) and `outdoor_…` blob (`current.temperature_2m` / `relative_humidity_2m`). `apiraw` and `subdevices` blobs, and blobs of locations that aren't configured, are ignored.
- **Catching up:** the daily run looks at today and the `DwhSync__CatchUpDays` (default 7) days before it and loads every hour that isn't in the warehouse yet, so a missed run or a failed blob is picked up the next day.
- **Idempotency:** every write is an upsert on (date, hour, room/location) in one serializable transaction, so loading a blob again updates its rows instead of duplicating them.
- **Isolation:** a blob that can't be read, parsed or written is logged and skipped, and one location's failure doesn't stop the others; the run then fails (a failed invocation) so it's visible.
- **Enabled:** `DwhSync__Enabled` (default `false`; Terraform's `dwh_sync_enabled`). It is `true` in development, where the deploy pipeline applies the migrations and creates the Function App's database user, and `false` in the environments without a pipeline yet.

Backfill or reload on demand (function key required in Azure; locally none):

```bash
# One location, one month; add &reprocess=true to reload hours that are already loaded
curl -X POST "https://<function-app>.azurewebsites.net/api/dwh-sync?from=2026-11-01&to=2026-11-30&location=aarhus-house1&code=<function-key>"
```

`from` is required, `to` defaults to `from` (UTC days, `yyyy-MM-dd`), and `location` defaults to all. One request may span at most 31 days, because an HTTP request in Azure times out after about 230 seconds (a week of one location took under a minute locally) - split longer backfills into months, one location at a time. It returns `{"Loaded":…,"Skipped":…,"Empty":…,"Failed":…}` (`Skipped` = already loaded, `Empty` = nothing to store), 400 for bad arguments and 503 while the sync is disabled.
- **Implausible values** (temperature outside -60..100 °C, humidity outside 0..100 %, e.g. a sensor's error code) are dropped with a warning instead of being stored, so they can't block a day's load.


## Humidity Alerts

Every hour, right after a location's Danfoss Ally response has been persisted, the service checks the humidity of each room that has a humidity sensor (the Danfoss Ally Room Sensors).

* **Limit:** a global default (`70` % relative humidity) applies to all rooms. A location can override it per room via `humidityThresholds` in its `Locations` entry, e.g. a higher limit for a basement where raising the temperature isn't an option.
* **When:** at most one email per location per day. The first hourly check of the day that finds a room at or above its limit sends the email; later checks that day send nothing. If a room is still above its limit the next day, a new email is sent. Nothing is sent when every room is below.
* **Room names:** per-room limits are keyed by the room's name in the Danfoss app (case-insensitive). If you rename a room there, update its key in `humidityThresholds` too.
* **Recipients:** a configurable list of email addresses.
* **Subject:** `Fugtigheds alarm fra {location}`, where `{location}` is the location's slug.
* **Body:** the heading `Fugtighedsmålinger for {location}` with the date and time on the next line (Danish time, e.g. `26. Nov 2026 kl. 00:00`), then the location's outdoor reading for the same hour from Open-Meteo (`Ude: 8,3 °C, 92 % fugt`, or `Ude: ikke tilgængelig` when it couldn't be fetched or lacks values - the email is sent either way), then a table with the columns `Rum`, `Temp` and `Fugt %`, one row per room with a humidity sensor. Rows for rooms at or above their limit are shown in bold red.
* **Isolation:** a failed alert is logged and never affects the persisted data or the other locations.

Configuration:

| Setting | Purpose |
|---|---|
| `HumidityAlert__DefaultThresholdPercent` | Global limit, default `70` |
| `HumidityAlert__Recipients` | JSON array of email addresses. Empty means no email is sent (the breach is still logged) |
| `HumidityAlert__SenderAddress` | Sender on the ACS email domain, shown as "Humidity service" (set by Terraform) |
| `CommunicationServices__Endpoint` | ACS endpoint, used with Managed Identity (set by Terraform) |
| `humidityThresholds` in `Locations` | Optional per-room limits, e.g. `{"Kælder":85}` |

In Azure, recipients come from the GitHub Actions variable `HUMIDITY_ALERT_RECIPIENTS` (e.g. `["you@example.com"]`) and locations from the GitHub Actions secret `LOCATIONS` (see `terraform/README.md`), so addresses, gateway ids and home coordinates stay out of source control. The date of the last alert per location is stored as `alert-state/humidity-alert/{location}.txt`.

Example email body:

> Fugtighedsmålinger for lyngby<br>
> 26. Nov 2026 kl. 00:00
>
> Ude: 8,3 °C, 92 % fugt
>
> | Rum | Temp | Fugt % |
> |---|--:|--:|
> | **Kælder** | **16,1 °C** | **81,5 %** |
> | Soveværelse | 19,8 °C | 59,7 % |
> | Stue | 21,4 °C | 58,2 % |
>
> Rum med rød fed skrift har nået deres grænseværdi.

## Data Warehouse Schema

The Azure SQL Database holds a star schema in the `dwh` schema, modeled code-first with Entity Framework Core (`src/HumidityService.Infrastructure/Persistence/Dwh`). All dates and hours are UTC, like the blob paths.

| Table | Grain | Key | Notes |
|---|---|---|---|
| `DimDate` | one row per day | `DateKey` = `yyyyMMdd` | Danish month/day names, ISO week, weekend flag. Added by the ETL as data arrives. |
| `DimTime` | one row per hour | `TimeKey` = hour 0-23 | Seeded by the migration; `DayPart` is `nat`/`morgen`/`dag`/`aften`. |
| `DimLocationRoom` | one row per room, plus one location-level row per location | `LocationRoomKey` (identity) | A room is identified by location slug + Danfoss device id (compared case-sensitively); a renamed room keeps its row and only `RoomName` changes (SCD type 1). `RoomName` also sets the Danish collation itself, so rooms sort in Danish order (æ, ø, å last) even on a database with another default. The location-level row (no device, no room) is what outdoor readings point to. |
| `FactIndoorClimateReading` | one row per room per hour | (`DateKey`, `TimeKey`, `LocationRoomKey`) | `TemperatureCelsius` (`temp_current`), `HumidityPercent` (`humidity_value`), `TargetTemperatureCelsius` (`temp_set`) - each null when the device doesn't report it (e.g. no humidity sensor) - plus `SourceBlobPath`, `LoadedAtUtc`. |
| `FactOutdoorClimateReading` | one row per location per hour | (`DateKey`, `TimeKey`, `LocationRoomKey`) | `TemperatureCelsius` (`temperature_2m`), `HumidityPercent` (`relative_humidity_2m`), `SourceBlobPath`, `LoadedAtUtc`. |

The database's default collation is Danish (`Danish_Norwegian_CI_AS`), so text sorts and compares in Danish order; note that it treats "aa" as "å". In Azure, Terraform sets it (`database_collation` in `terraform/modules/sql`); changing it recreates the database. Danfoss device ids use a binary collation (`Latin1_General_100_BIN2`) instead, so they compare exactly, case included.

The fact keys make loads idempotent: reprocessing an hour updates its rows instead of adding new ones. Measures are `decimal(4,1)`; deleting a dimension row that facts point to is refused.

Migrations live in `Persistence/Dwh/Migrations`; `dotnet-ef` is a local tool (`dotnet tool restore`):

```bash
# Add a migration after changing the model (no database needed)
dotnet ef migrations add <Name> --project src/HumidityService.Infrastructure --output-dir Persistence/Dwh/Migrations

# Locally, create the database with the Danish collation first - EF would otherwise create it with the server's default
sqlcmd -S localhost -E -C -Q "CREATE DATABASE [HumidityDwh] COLLATE Danish_Norwegian_CI_AS;"

# Apply to a local SQL Server (or set the SqlConnectionString environment variable to target another database)
dotnet ef database update --project src/HumidityService.Infrastructure
```

In Azure the deploy pipeline applies the migrations (see [CI/CD](#cicd)); `dotnet ef database update` is for local databases.


## Data Integrity

The ELT process is fully idempotent.
Duplicate source payloads never create duplicate fact records.
Incoming payloads are validated against the expected schema; invalid or malformed records are logged without halting the pipeline, and corrupt or unparseable source files are routed to a dedicated `dead-letter` blob storage container.

## Getting Started

### Prerequisites
* .NET 10 SDK
* Azure CLI
* Terraform CLI
* Azurite (Local Azure Storage Emulator)

### Local Configuration
Ensure Azurite is running for local blob management. Create a `local.settings.json` file inside the `FunctionHost` project directory:

```json
{
  "IsEncrypted": false,
  "Values": {
    "AzureWebJobsStorage": "UseDevelopmentStorage=true",
    "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
    "DanfossApi__BaseUrl": "https://api.danfoss.com",
    "OpenMeteoApi__BaseUrl": "https://api.open-meteo.com",
    "Locations": "[{\"slug\":\"aarhus-house1\",\"danfossGatewayId\":\"<gateway-id>\",\"latitude\":56.1629,\"longitude\":10.2039,\"humidityThresholds\":{\"Kælder\":85}}]",
    "HumidityAlert__DefaultThresholdPercent": "55",
    "HumidityAlert__Recipients": "[\"you@example.com\"]",
    "HumidityAlert__SenderAddress": "humidity@<your-acs-domain>.azurecomm.net",
    "CommunicationServices__Endpoint": "https://<your-acs-resource>.communication.azure.com",
    "SqlConnectionString": "Server=localhost;Database=HumidityDwh;Trusted_Connection=True;TrustServerCertificate=True;",
    "DwhSync__Enabled": "true"
  }
}
```

Raw readings go to Azurite by default. To read and write the real blobs in an Azure environment instead (e.g. to try out the ETL against real data), add `"ClimateStorage__ServiceUri": "https://<storage-account>.blob.core.windows.net"` and sign in with `az login`: the storage account is then reached with your own Entra ID login (`DefaultAzureCredential`) rather than a key. Your user needs a blob data role on the account; Terraform grants `Storage Blob Data Reader` to the object IDs in `blob_data_reader_object_ids`, which is read-only, so writes (ingestion runs) will fail against Azure - use Azurite for those.

### Running Tests
To execute the automated unit test suite utilizing NSubstitute:
```bash
dotnet test
```

### Deploying Infrastructure
Navigate to the Terraform folder to manage environment deployments:
```bash
terraform init
terraform workspace select development
terraform apply
```

## CI/CD
Pull requests run `ci.yml` (build, tests incl. the warehouse tests on a throwaway SQL Server, 80 % coverage gate, Terraform validate). A push to `main` runs `deploy-development.yml`:
1. **Build & test** - also generates one idempotent migration script (`dotnet ef migrations script --idempotent`, artifact `db-migrations`).
2. **Terraform apply** (development).
3. **Database migrations** - allows the runner's IP through the SQL firewall for the job, applies the migration script (each migration only if missing from `dwh.__EFMigrationsHistory`, so it's a no-op when nothing changed), creates or updates the Function App's database user (`scripts/sql/function-app-db-user.sql`), and removes the firewall rule again. Requires a one-time `db_owner` grant for the pipeline per environment - see `terraform/modules/sql/README.md`.
4. **Function deployment** - only after the migrations, so new code always finds its schema.

## Monitoring & Operations
Application logs and traces are structured via OpenTelemetry. Live monitoring dashboards, ingestion health states, ELT processing metrics, and operational alerts are available through Azure Application Insights.

## Security

* Azure Key Vault for secret management
* Zero secrets committed to source control
* VNet integration for SQL access restriction
* Azure Managed Identity authentication for Azure SQL Database and Azure Communication Services

### Local Development
For local development a SQL connection string may be used.
Production environments rely exclusively on Managed Identity authentication.

### Future Enhancements
Simple temperature control based on humidity readings
AI temperature control based on humidity readings from weather forecast and actual measurements