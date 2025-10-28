# HTCommander MSSQL Database Integration Guide

This guide provides two approaches to integrate Microsoft SQL Server database logging with HTCommander to track radio status, channels, voice messages, GPS positions, and APRS messages.

## Table of Contents

1. [Overview](#overview)
2. [Approach 1: Standalone WebSocket Logger](#approach-1-standalone-websocket-logger)
3. [Approach 2: Direct Integration](#approach-2-direct-integration)
4. [Database Schema](#database-schema)
5. [Configuration](#configuration)
6. [Querying Data](#querying-data)
7. [Remote Control via Database](#remote-control-via-database)

---

## Overview

HTCommander can log all radio activity to a Microsoft SQL Server database, including:

- **Radio Status**: Connection state, RSSI, battery, active channels, dual watch, scan mode
- **Channel Information**: All configured channels with frequencies
- **Voice Messages**: Speech-to-text transcriptions (incoming and outgoing)
- **GPS Positions**: Location tracking with altitude and speed
- **APRS Messages**: Amateur radio packet messages with authentication state

### Benefits

- **Historical Analysis**: Track radio usage patterns over time
- **Remote Monitoring**: Query current radio status from external applications
- **Alerting**: Build triggers for low battery, signal loss, etc.
- **Reporting**: Generate usage reports, coverage maps, communication logs
- **Integration**: Connect HTCommander data to other systems

---

## Approach 1: Standalone WebSocket Logger

**Best for:** Running HTCommander as-is without modifying the source code.

### Advantages
- ✅ No need to modify HTCommander source
- ✅ Can run on a different machine
- ✅ Easy to stop/start logging independently
- ✅ Multiple loggers can connect simultaneously

### Setup

1. **Enable HTCommander Web Server**
   - Open HTCommander
   - Go to Settings → Configure web server
   - Enable web server on port 8080 (or your preferred port)
   - Restart HTCommander

2. **Create Logger Project**
   ```bash
   # Create new console application
   dotnet new console -n HTCommanderLogger
   cd HTCommanderLogger
   
   # Add required packages
   dotnet add package System.Data.SqlClient
   dotnet add package Newtonsoft.Json
   ```

3. **Add DatabaseLogger.cs**
   - Copy the code from the "MSSQL Database Logger Service" artifact
   - Save as `DatabaseLogger.cs` in your project

4. **Configure Connection**
   - Edit `Program.cs` or use command-line arguments:
   ```bash
   dotnet run -- -sql "Server=localhost;Database=HTCommanderDB;Integrated Security=true;" -url "ws://localhost:8080/websocket.aspx"
   ```

5. **Run the Logger**
   ```bash
   dotnet run
   ```

The logger will:
- Connect to HTCommander via WebSocket
- Automatically create database tables if needed
- Start logging all activity in real-time
- Reconnect automatically if connection is lost

---

## Approach 2: Direct Integration

**Best for:** Maximum performance and tighter integration.

### Advantages
- ✅ No separate process needed
- ✅ Slightly better performance
- ✅ Can control via settings menu
- ✅ Synchronized with application lifecycle

### Setup

1. **Add System.Data.SqlClient NuGet Package**
   ```bash
   # In your HTCommander project directory
   dotnet add package System.Data.SqlClient
   ```

2. **Add DatabaseSettingsForm.cs**
   - Add new file `DatabaseSettingsForm.cs` to project
   - Copy code from the "DatabaseSettingsForm.cs" artifact

3. **Modify MainForm.cs**
   - Add the database fields and methods from "MainForm.cs Database Integration" artifact
   - Follow instructions in "Adding Database Settings to MainForm Menu" artifact to add menu item

4. **Add Menu Item**
   - Use Visual Studio Designer OR
   - Manually add code as shown in the menu integration guide

5. **Configure Database**
   - Run HTCommander
   - Go to Radio → Database Settings (or wherever you added the menu)
   - Enter your SQL Server details
   - Click "Test Connection"
   - If tables don't exist, click "Yes" to create them
   - Click "Save"
   - Restart HTCommander

### Files to Modify

```
HTCommander/
├── src/
│   ├── MainForm.cs                 (Modify - add database logging)
│   ├── DatabaseSettingsForm.cs     (New - settings UI)
│   └── WebServerClass.cs           (Already has WebSocket support)
```

---

## Database Schema

### RadioStatus Table
Logs periodic snapshots of radio state.

| Column | Type | Description |
|--------|------|-------------|
| Id | BIGINT | Auto-increment primary key |
| Timestamp | DATETIME2 | When status was recorded |
| State | NVARCHAR(50) | Connected, Disconnected, etc. |
| Connected | BIT | Connection state |
| RSSI | INT | Signal strength (0-15) |
| Battery | INT | Battery percentage |
| IsInRx | BIT | Receiving |
| IsInTx | BIT | Transmitting |
| ChannelA | INT | Primary channel ID |
| ChannelB | INT | Secondary channel ID (dual watch) |
| DualWatch | BIT | Dual watch enabled |
| Scan | BIT | Scan mode active |
| CurrentRegion | INT | Active region |
| CurrentChannelId | INT | Currently active channel |

### Channels Table
Stores channel configuration.

| Column | Type | Description |
|--------|------|-------------|
| Id | INT | Channel ID (primary key) |
| Name | NVARCHAR(100) | Channel name |
| RxFreq | BIGINT | Receive frequency (Hz) |
| TxFreq | BIGINT | Transmit frequency (Hz) |
| RxFreqMhz | NVARCHAR(20) | Receive frequency (MHz, formatted) |
| TxFreqMhz | NVARCHAR(20) | Transmit frequency (MHz, formatted) |
| LastUpdated | DATETIME2 | Last configuration update |

### VoiceMessages Table
Logs speech-to-text transcriptions.

| Column | Type | Description |
|--------|------|-------------|
| Id | BIGINT | Auto-increment primary key |
| Timestamp | DATETIME2 | Message timestamp |
| Text | NVARCHAR(MAX) | Transcribed text |
| Channel | NVARCHAR(100) | Channel name |
| Completed | BIT | Transcription complete |
| Outgoing | BIT | Sent vs received |

### GpsPositions Table
Tracks GPS location history.

| Column | Type | Description |
|--------|------|-------------|
| Id | BIGINT | Auto-increment primary key |
| Timestamp | DATETIME2 | Position timestamp |
| Latitude | FLOAT | Latitude (degrees) |
| Longitude | FLOAT | Longitude (degrees) |
| Altitude | FLOAT | Altitude (meters) |
| Speed | FLOAT | Speed (m/s) |
| Locked | BIT | GPS lock status |

### AprsMessages Table (Direct Integration Only)
Logs APRS packet messages.

| Column | Type | Description |
|--------|------|-------------|
| Id | BIGINT | Auto-increment primary key |
| Timestamp | DATETIME2 | Message timestamp |
| FromCallsign | NVARCHAR(50) | Sender callsign |
| ToCallsign | NVARCHAR(50) | Destination callsign |
| MessageText | NVARCHAR(MAX) | Message content |
| MessageId | NVARCHAR(10) | APRS message ID |
| Outgoing | BIT | Sent vs received |
| AuthState | INT | Authentication state (0=None, 1=Success, 2=Failed) |

---

## Configuration

### Connection Strings

**Windows Authentication:**
```
Server=localhost;Database=HTCommanderDB;Integrated Security=true;
```

**SQL Authentication:**
```
Server=localhost;Database=HTCommanderDB;User Id=htcommander;Password=yourpassword;
```

**Remote Server:**
```
Server=192.168.1.100,1433;Database=HTCommanderDB;User Id=htcommander;Password=yourpassword;
```

### Performance Tuning

For high-frequency logging, consider:

1. **Batch Inserts**: Modify code to batch multiple records
2. **Indexes**: Add indexes on frequently queried columns
3. **Partitioning**: Partition large tables by date
4. **Archiving**: Move old data to archive tables

```sql
-- Add useful indexes
CREATE INDEX IX_RadioStatus_Timestamp ON RadioStatus(Timestamp DESC);
CREATE INDEX IX_VoiceMessages_Timestamp ON VoiceMessages(Timestamp DESC);
CREATE INDEX IX_VoiceMessages_Channel ON VoiceMessages(Channel);
CREATE INDEX IX_GpsPositions_Timestamp ON GpsPositions(Timestamp DESC);
CREATE INDEX IX_GpsPositions_Location ON GpsPositions(Latitude, Longitude);
```

---

## Querying Data

See the "SQL Query Examples" artifact for complete query examples. Here are some highlights:

### Current Radio Status
```sql
SELECT TOP 1 * FROM RadioStatus 
ORDER BY Timestamp DESC;
```

### Battery History
```sql
SELECT Timestamp, Battery
FROM RadioStatus
WHERE Battery IS NOT NULL
  AND Timestamp >= DATEADD(HOUR, -24, GETDATE())
ORDER BY Timestamp;
```

### Voice Messages by Channel
```sql
SELECT Channel, COUNT(*) AS MessageCount
FROM VoiceMessages
WHERE Completed = 1
GROUP BY Channel
ORDER BY MessageCount DESC;
```

### GPS Track
```sql
SELECT Timestamp, Latitude, Longitude, Speed
FROM GpsPositions
WHERE Locked = 1
  AND Timestamp >= DATEADD(HOUR, -24, GETDATE())
ORDER BY Timestamp;
```

---

## Remote Control via Database

You can potentially create a "command" table that HTCommander monitors for remote control:

```sql
CREATE TABLE RadioCommands (
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    Timestamp DATETIME2 DEFAULT GETDATE(),
    Command NVARCHAR(50), -- 'CONNECT', 'DISCONNECT', 'SWITCH_CHANNEL'
    Parameters NVARCHAR(MAX), -- JSON parameters
    Executed BIT DEFAULT 0,
    ExecutedAt DATETIME2
);
```

Then modify HTCommander to poll this table and execute commands. This enables:
- Web dashboards that control the radio
- Automated channel switching based on time/conditions
- Remote emergency disconnect
- Scheduled operations

---

## Troubleshooting

### Connection Issues

**Problem:** Can't connect to SQL Server
- Check SQL Server is running: `services.msc` → SQL Server
- Check SQL Server Browser is running
- Enable TCP/IP in SQL Server Configuration Manager
- Check firewall allows port 1433
- Verify connection string

**Problem:** WebSocket connection fails
- Verify HTCommander web server is enabled and running
- Check port number matches
- Ensure no firewall blocking
- Try `ws://localhost:8080/websocket.aspx` first

### Performance Issues

**Problem:** Logging slows down HTCommander
- Use async database calls (already implemented)
- Add indexes to database tables
- Consider Approach 1 (standalone logger)
- Reduce logging frequency

### Data Issues

**Problem:** Missing data in tables
- Check HTCommander debug log for errors
- Verify database permissions
- Check disk space on SQL Server
- Review transaction log size

---

## Next Steps

1. **Choose your approach** (Standalone logger or Direct integration)
2. **Set up SQL Server** (Express edition is free)
3. **Configure HTCommander** following the setup instructions
4. **Test the connection** using the Test button
5. **Start logging** and verify data is being written
6. **Create queries** and reports based on your needs

For questions or issues, refer to the HTCommander GitHub repository or SQL Server documentation.
