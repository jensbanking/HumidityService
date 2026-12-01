WITH Inde AS (
    SELECT f.DateKey, l.LocationSlug,
           MAX(f.HumidityPercent)    AS MaxFugt,
           MIN(f.TemperatureCelsius) AS MinTemp
    FROM dwh.FactIndoorClimateReading AS f
    JOIN dwh.DimLocationRoom AS l ON l.LocationRoomKey = f.LocationRoomKey
    WHERE l.RoomName = N'Entre'
    GROUP BY f.DateKey, l.LocationSlug
),
Ude AS (
    SELECT f.DateKey, l.LocationSlug,
           MAX(f.HumidityPercent)    AS MaxFugt,
           MIN(f.TemperatureCelsius) AS MinTemp
    FROM dwh.FactOutdoorClimateReading AS f
    JOIN dwh.DimLocationRoom AS l ON l.LocationRoomKey = f.LocationRoomKey
    GROUP BY f.DateKey, l.LocationSlug
)
SELECT
    d.Date                                   AS Dato,
    d.DayName                                AS Ugedag,
    COALESCE(i.LocationSlug, u.LocationSlug) AS Lokation,
    i.MaxFugt                                AS MaxFugtEntreProcent,
    u.MaxFugt                                AS MaxFugtUdeProcent,
    i.MinTemp                                AS MinTempEntreCelsius,
    u.MinTemp                                AS MinTempUdeCelsius
FROM Inde AS i
FULL OUTER JOIN Ude AS u
    ON u.DateKey = i.DateKey
   AND u.LocationSlug = i.LocationSlug
JOIN dwh.DimDate AS d ON d.DateKey = COALESCE(i.DateKey, u.DateKey)
WHERE d.Year = 2026
  AND d.Month = 11
ORDER BY Lokation, d.Date;