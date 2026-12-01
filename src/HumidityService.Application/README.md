# HumidityService.Application

Interfaces, DTOs, CQRS handlers, and validators. Orchestrates ELT flows.

References: `HumidityService.Domain` only.

Contents:
- `Services/ClimateIngestionService` - the hourly ingestion run: per location outdoor, then
  indoor, then the humidity alert, each step isolated; one timestamp for the whole run; fails the
  run if any step failed.
- `Services/OutdoorClimateIngestionService` - one location's outdoor step: fetch, persist the raw
  JSON, read the current values (`OpenMeteoResponseParser`).
- `Services/HumidityAlertService`, `HumidityAlertEmailBuilder` - the humidity alert check and
  email, including the outdoor line (Features 5 and 6).
- `Services/ClimateWarehouseSyncService` - the data warehouse sync (Feature 8): lists the blobs
  day by day, keeps the requested locations' indoor and outdoor blobs, skips hours already loaded
  (unless reprocessing) and upserts the rest through `IClimateWarehouse`; each blob and location is
  isolated. `Models/WarehouseSyncRequest` parses the manual trigger's arguments.
- `Services/DanfossDeviceListParser` - reads device ids, room readings (alerts) and per-device
  measurements (`temp_current`, `humidity_value`, `temp_set`; warehouse) from a Danfoss device list.
  The response shape follows `docs/danfoss/DanfossAllyApi.yaml` (Danfoss Ally API 2.4.0); the
  specification doesn't list status codes or scaling - values are integers scaled by 10.
- `Services/ClimateBlobPathBuilder` - the blob paths: `yyyy/MM/dd/HH/apiraw_...` and
  `yyyy/MM/dd/HH/{location}/{indoor|outdoor|subdevices}_{location}_...` (`Models/LocationBlobType`),
  and `TryParse` to read a location blob's path back.
- `Interfaces/` - the ports Infrastructure implements (`IDanfossAuthClient`,
  `IDanfossClimateApiClient`, `IOpenMeteoApiClient`, `IRawClimateBlobStorage`,
  `IHumidityAlertStateStore`, `IEmailSender`, `ILocationProvider`, `IClimateBlobReader`,
  `IClimateWarehouse`).

Planned:
- Payload validation and dead-letter routing (Feature 11).
