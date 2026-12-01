
SELECT
    d.Date                 AS Dato,
    d.DayName              AS Ugedag,
    l.RoomName             AS Rum,
    MAX(f.HumidityPercent) AS MaxFugtProcent
FROM dwh.FactIndoorClimateReading AS f
JOIN dwh.DimDate         AS d ON d.DateKey = f.DateKey
JOIN dwh.DimLocationRoom AS l ON l.LocationRoomKey = f.LocationRoomKey
WHERE d.Year = 2026
  AND d.Month = 11
  AND l.RoomName = N'Kælder'
GROUP BY d.Date, d.DayName, l.LocationSlug, l.RoomName
ORDER BY l.LocationSlug, d.Date;
