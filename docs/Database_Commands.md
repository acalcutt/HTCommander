-- HTCommander Database Query Examples
-- Use these queries to retrieve and analyze logged data

-- ========================================
-- RADIO STATUS QUERIES
-- ========================================

-- Get current radio status
SELECT TOP 1 *
FROM RadioStatus
ORDER BY Timestamp DESC;

-- Get radio status history for last 24 hours
SELECT 
    Timestamp,
    State,
    Connected,
    RSSI,
    Battery,
    ChannelA,
    ChannelB,
    DualWatch,
    Scan
FROM RadioStatus
WHERE Timestamp >= DATEADD(HOUR, -24, GETDATE())
ORDER BY Timestamp DESC;

-- Get average RSSI by hour for the last day
SELECT 
    DATEPART(HOUR, Timestamp) AS Hour,
    AVG(RSSI) AS AvgRSSI,
    MIN(RSSI) AS MinRSSI,
    MAX(RSSI) AS MaxRSSI,
    COUNT(*) AS SampleCount
FROM RadioStatus
WHERE Timestamp >= DATEADD(DAY, -1, GETDATE())
    AND RSSI IS NOT NULL
GROUP BY DATEPART(HOUR, Timestamp)
ORDER BY Hour;

-- Get battery drain rate
SELECT 
    Timestamp,
    Battery,
    LAG(Battery) OVER (ORDER BY Timestamp) AS PreviousBattery,
    DATEDIFF(MINUTE, LAG(Timestamp) OVER (ORDER BY Timestamp), Timestamp) AS MinutesElapsed
FROM RadioStatus
WHERE Battery IS NOT NULL
    AND Timestamp >= DATEADD(HOUR, -24, GETDATE())
ORDER BY Timestamp;

-- Get channel usage statistics
SELECT 
    ChannelA AS ChannelId,
    COUNT(*) AS UsageCount,
    MIN(Timestamp) AS FirstUsed,
    MAX(Timestamp) AS LastUsed
FROM RadioStatus
WHERE ChannelA IS NOT NULL
GROUP BY ChannelA
ORDER BY UsageCount DESC;

-- ========================================
-- CHANNEL QUERIES
-- ========================================

-- Get all active channels
SELECT 
    Id,
    Name,
    RxFreqMhz,
    TxFreqMhz,
    LastUpdated
FROM Channels
ORDER BY Id;

-- Get channel details with usage statistics
SELECT 
    c.Id,
    c.Name,
    c.RxFreqMhz,
    c.TxFreqMhz,
    COUNT(rs.Id) AS UsageCount,
    MAX(rs.Timestamp) AS LastUsedTime
FROM Channels c
LEFT JOIN RadioStatus rs ON c.Id = rs.ChannelA OR c.Id = rs.ChannelB
GROUP BY c.Id, c.Name, c.RxFreqMhz, c.TxFreqMhz
ORDER BY UsageCount DESC;

-- Find channels that have been configured but never used
SELECT 
    c.Id,
    c.Name,
    c.RxFreqMhz,
    c.TxFreqMhz,
    c.LastUpdated
FROM Channels c
WHERE NOT EXISTS (
    SELECT 1 
    FROM RadioStatus rs 
    WHERE c.Id = rs.ChannelA OR c.Id = rs.ChannelB
);

-- ========================================
-- VOICE MESSAGE QUERIES
-- ========================================

-- Get recent voice messages
SELECT TOP 100
    Timestamp,
    Channel,
    Text,
    Outgoing,
    Completed
FROM VoiceMessages
ORDER BY Timestamp DESC;

-- Get voice messages by channel
SELECT 
    Channel,
    COUNT(*) AS MessageCount,
    COUNT(CASE WHEN Outgoing = 1 THEN 1 END) AS OutgoingCount,
    COUNT(CASE WHEN Outgoing = 0 THEN 1 END) AS IncomingCount,
    MIN(Timestamp) AS FirstMessage,
    MAX(Timestamp) AS LastMessage
FROM VoiceMessages
WHERE Completed = 1
GROUP BY Channel
ORDER BY MessageCount DESC;

-- Get voice communication timeline for specific channel
SELECT 
    Timestamp,
    CASE WHEN Outgoing = 1 THEN 'OUT' ELSE 'IN' END AS Direction,
    Text,
    LEN(Text) AS TextLength
FROM VoiceMessages
WHERE Channel = 'APRS' -- Replace with your channel name
    AND Completed = 1
ORDER BY Timestamp;

-- Search voice messages by content
SELECT 
    Timestamp,
    Channel,
    Text,
    Outgoing
FROM VoiceMessages
WHERE Text LIKE '%search_term%'  -- Replace search_term
    AND Completed = 1
ORDER BY Timestamp DESC;

-- Get voice activity summary by day
SELECT 
    CAST(Timestamp AS DATE) AS Date,
    COUNT(*) AS TotalMessages,
    COUNT(CASE WHEN Outgoing = 1 THEN 1 END) AS Sent,
    COUNT(CASE WHEN Outgoing = 0 THEN 1 END) AS Received,
    COUNT(DISTINCT Channel) AS ChannelsUsed
FROM VoiceMessages
WHERE Completed = 1
GROUP BY CAST(Timestamp AS DATE)
ORDER BY Date DESC;

-- ========================================
-- GPS POSITION QUERIES
-- ========================================

-- Get current GPS position
SELECT TOP 1 
    Timestamp,
    Latitude,
    Longitude,
    Altitude,
    Speed,
    Locked
FROM GpsPositions
ORDER BY Timestamp DESC;

-- Get GPS track for the last 24 hours
SELECT 
    Timestamp,
    Latitude,
    Longitude,
    Altitude,
    Speed,
    Locked
FROM GpsPositions
WHERE Timestamp >= DATEADD(HOUR, -24, GETDATE())
    AND Locked = 1
ORDER BY Timestamp;

-- Calculate distance traveled (simple approximation)
WITH PositionPairs AS (
    SELECT 
        Timestamp,
        Latitude,
        Longitude,
        LAG(Latitude) OVER (ORDER BY Timestamp) AS PrevLat,
        LAG(Longitude) OVER (ORDER BY Timestamp) AS PrevLon
    FROM GpsPositions
    WHERE Locked = 1
        AND Timestamp >= DATEADD(HOUR, -24, GETDATE())
)
SELECT 
    Timestamp,
    Latitude,
    Longitude,
    -- Haversine formula approximation
    SQRT(
        POWER((Latitude - PrevLat) * 111000, 2) + 
        POWER((Longitude - PrevLon) * 111000 * COS(RADIANS(Latitude)), 2)
    ) AS DistanceMeters
FROM PositionPairs
WHERE PrevLat IS NOT NULL
ORDER BY Timestamp;

-- Get GPS position bounds (bounding box)
SELECT 
    MIN(Latitude) AS MinLat,
    MAX(Latitude) AS MaxLat,
    MIN(Longitude) AS MinLon,
    MAX(Longitude) AS MaxLon,
    MIN(Altitude) AS MinAlt,
    MAX(Altitude) AS MaxAlt,
    MAX(Speed) AS MaxSpeed
FROM GpsPositions
WHERE Locked = 1
    AND Timestamp >= DATEADD(HOUR, -24, GETDATE());

-- Get GPS lock statistics
SELECT 
    CAST(Timestamp AS DATE) AS Date,
    COUNT(*) AS TotalReadings,
    COUNT(CASE WHEN Locked = 1 THEN 1 END) AS LockedReadings,
    CAST(COUNT(CASE WHEN Locked = 1 THEN 1 END) * 100.0 / COUNT(*) AS DECIMAL(5,2)) AS LockPercentage,
    AVG(CASE WHEN Locked = 1 THEN Speed END) AS AvgSpeed,
    MAX(CASE WHEN Locked = 1 THEN Speed END) AS MaxSpeed
FROM GpsPositions
GROUP BY CAST(Timestamp AS DATE)
ORDER BY Date DESC;

-- ========================================
-- APRS MESSAGE QUERIES
-- ========================================

-- Get recent APRS messages
SELECT TOP 100
    Timestamp,
    From