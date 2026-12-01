SELECT
    d.Date                AS Dato,
    d.DayName             AS Ugedag,
    MAX(f.HumidityPercent) AS MaxUdeFugtProcent
   
FROM dwh.FactOutdoorClimateReading AS f
JOIN dwh.DimDate         AS d ON d.DateKey = f.DateKey
JOIN dwh.DimLocationRoom AS l ON l.LocationRoomKey = f.LocationRoomKey
WHERE d.Year = 2026
  AND d.Month = 11
GROUP BY d.Date, d.DayName, l.LocationSlug
ORDER BY l.LocationSlug, d.Date;
