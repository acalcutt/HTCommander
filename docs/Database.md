# HTCommander MSSQL Database Integration Guide (Updated)

This guide details the integration of Microsoft SQL Server logging and remote control capabilities into HTCommander, allowing you to persist and analyze radio status, channel configurations, voice activity, GPS location, APRS messages, and execute commands via a central database. Crucially, all logging tables now include the `RadioMAC` identifier to support multiple application instances connected to different radios logging to the same database.

---

## 1. Prerequisites and Setup

(*Content remains largely the same here*)

### 1.2 Configuration

1. Run HTCommander.
2. Navigate to the Settings Menu and open Database Settings....
3. Configure your connection settings.
4. Click "Test Connection".
5. If the tables do not exist, confirm "Yes" to create all required tables.
6. Click "Save".

---

## 2. Database Schema Reference

The system now creates seven tables to track activity, store radio metadata, and facilitate remote control. The `RadioMAC` column is used in all log tables as a foreign key reference to the `Radios` table.

| Table Name | Purpose |
| :--- | :--- |
| Radios | Stores static metadata for each physical radio (MAC is the primary key). |
| RadioStatus | Periodic snapshots of radio operational status. |
| Channels | Stores radio channel configuration details. |
| VoiceMessages | Logs transcribed voice traffic. |
| GpsPositions | Tracks radio location history. |
| AprsMessages | Logs APRS packet messages. |
| RadioCommands | Queue for remote command execution (referenced by MAC to target a specific radio). |

### Radios Table (NEW Primary Metadata Table)
Stores static information about each unique radio identified by its MAC address.

| Column | Type | Description |
|--------|------|-------------|
| MACAddress | NVARCHAR(50) | Primary Key. Unique identifier for the radio. |
| Nickname | NVARCHAR(100) | User-friendly name for the radio (e.g., "Mobile Unit 1"). |

### RadioStatus Table (Logging)
Logs periodic snapshots of radio state.

| Column | Type | Description |
|--------|------|-------------|
| Id | BIGINT | Auto-increment primary key |
| Timestamp | DATETIME2 | When status was recorded |
| RadioMAC | NVARCHAR(50) | Identifier of the radio instance (Foreign Key). |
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

### Channels Table (Configuration/Logging)
Stores channel configuration, uniquely identified by channel ID and the radio's MAC.

| Column | Type | Description |
|--------|------|-------------|
| Id | INT | Channel ID |
| RadioMAC | NVARCHAR(50) | Identifier of the radio instance (Foreign Key). |
| Name | NVARCHAR(100) | Channel name |
| RxFreq | BIGINT | Receive frequency (Hz) |
| TxFreq | BIGINT | Transmit frequency (Hz) |
| RxFreqMhz | NVARCHAR(20) | Receive frequency (MHz, formatted) |
| TxFreqMhz | NVARCHAR(20) | Transmit frequency (MHz, formatted) |
| LastUpdated | DATETIME2 | Last configuration update |

### VoiceMessages Table (Logging)
Logs speech-to-text transcriptions.

| Column | Type | Description |
|--------|------|-------------|
| Id | BIGINT | Auto-increment primary key |
| Timestamp | DATETIME2 | Message timestamp |
| RadioMAC | NVARCHAR(50) | Identifier of the radio instance (Foreign Key). |
| Text | NVARCHAR(MAX) | Transcribed text |
| Channel | NVARCHAR(100) | Channel name |
| Completed | BIT | Transcription complete |
| Outgoing | BIT | Sent vs received |

### GpsPositions Table (Logging)
Tracks GPS location history.

| Column | Type | Description |
|--------|------|-------------|
| Id | BIGINT | Auto-increment primary key |
| Timestamp | DATETIME2 | Position timestamp |
| RadioMAC | NVARCHAR(50) | Identifier of the radio instance (Foreign Key). |
| Latitude | FLOAT | Latitude (degrees) |
| Longitude | FLOAT | Longitude (degrees) |
| Altitude | FLOAT | Altitude (meters) |
| Speed | FLOAT | Speed (m/s) |
| Locked | BIT | GPS lock status |

### AprsMessages Table (Logging)
Logs APRS packet messages.

| Column | Type | Description |
|--------|------|-------------|
| Id | BIGINT | Auto-increment primary key |
| Timestamp | DATETIME2 | Message timestamp |
| RadioMAC | NVARCHAR(50) | Identifier of the radio instance (Foreign Key). |
| FromCallsign | NVARCHAR(50) | Sender callsign |
| ToCallsign | NVARCHAR(50) | Destination callsign |
| MessageText | NVARCHAR(MAX) | Message content |
| MessageId | NVARCHAR(10) | APRS message ID |
| Outgoing | BIT | Sent vs received |
| AuthState | INT | Authentication state (0=None, 1=Success, 2=Failed) |

### RadioCommands Table (Remote Control Queue)

This table is polled every few seconds by HTCommander. External systems insert commands here to trigger actions on the radio. The `Parameters` field is now used to specify which radio should execute the command.

| Column | Type | Description |
| :--- | :--- | :--- |
| Id | BIGINT | Primary Key, Auto-increment. |
| Timestamp | DATETIME2 | Time the command was inserted into the queue. |
| RadioMAC | NVARCHAR(50) | (OPTIONAL) Target MAC address for this command. If NULL, any connected instance may pick it up. |
| Command | NVARCHAR(50) | Action name (e.g., `CONNECT`, `SET_CHANNEL_A`, `SPEAK`). |
| Parameters | NVARCHAR(MAX) | JSON string containing command arguments (e.g., `{"channelId": 12}`). |
| Executed | BIT | Flag indicating if HTCommander has processed this command (0=Pending). |
| ExecutedAt | DATETIME2 | Timestamp when the command was executed. |
| Success | BIT | Result of execution (1=Success, 0=Failed). |
| Result | NVARCHAR(MAX) | Output message or error details. |

## 3. Remote Command Usage & Examples

Commands can now optionally include the `RadioMAC` to target a specific instance. If `RadioMAC` is left NULL in the insert statement, the first available connected instance will process it.

### Example 1: Connect to Radio (Self-Targeted Command)
This command targets the specific instance listening on the provided MAC address.

```sql
INSERT INTO RadioCommands (RadioMAC, Command, Parameters) 
VALUES ('AA:BB:CC:DD:EE:FF', 'CONNECT', '{"mac": "AA:BB:CC:DD:EE:FF"}');

-- The instance running the radio with MAC AA:BB:CC:DD:EE:FF will execute the command.
```

### Example 2: Set Channel on a Specific Radio
Set the VFO A channel to a specific memory index (e.g., Channel 5) on a known radio.

```sql
INSERT INTO RadioCommands (RadioMAC, Command, Parameters) 
VALUES ('AA:BB:CC:DD:EE:FF', 'SET_CHANNEL_A', '{"channelId": 5}');
```

### Example 3: Disconnect Radio (Any Instance)
If you do not specify a `RadioMAC`, any instance that finds this command can execute it (though `DISCONNECT` typically only affects the connected radio on that instance).

```sql
INSERT INTO RadioCommands (Command, Parameters) 
VALUES ('DISCONNECT', NULL);

-- The first connected instance to poll this command will execute it.
```

---

## 4. Performance and Indexing

To ensure the database remains responsive, especially for the high volume of data, indexing is crucial. It is now vital to index on `RadioMAC` in combination with `Timestamp` or `Id`.

```sql
-- Indexing on MAC + Timestamp for fast filtering by radio history
CREATE NONCLUSTERED INDEX IX_RadioStatus_MAC_Timestamp ON RadioStatus(RadioMAC, Timestamp DESC);
CREATE NONCLUSTERED INDEX IX_VoiceMessages_MAC_Timestamp ON VoiceMessages(RadioMAC, Timestamp DESC);
CREATE NONCLUSTERED INDEX IX_GpsPositions_MAC_Timestamp ON GpsPositions(RadioMAC, Timestamp DESC);
CREATE NONCLUSTERED INDEX IX_AprsMessages_MAC_Timestamp ON AprsMessages(RadioMAC, Timestamp DESC);

-- Index for command polling (only check for commands targeted at this radio OR untargeted commands)
-- Assuming the application instance uses its own MAC to filter:
CREATE NONCLUSTERED INDEX IX_RadioCommands_Targeted ON RadioCommands (Executed, RadioMAC, Timestamp);
```

---

## 5. Query Examples (Highlights)

These queries now demonstrate how to filter and report activity for a specific radio.

### Get the Current Status of a Specific Radio
```sql
SELECT TOP 1 rs.*
FROM RadioStatus rs
JOIN Radios r ON rs.RadioMAC = r.MACAddress
WHERE r.Nickname = 'Mobile Unit 1' -- Filter by Nickname for easy identification
ORDER BY rs.Timestamp DESC;
```

### GPS Track for Mapping Applications for Radio 'X'
```sql
SELECT
 Timestamp,
 Latitude,
 Longitude,
 Speed
FROM GpsPositions
WHERE RadioMAC = 'AA:BB:CC:DD:EE:FF'
 AND Locked = 1
 AND Timestamp >= DATEADD(HOUR, -6, GETDATE()) -- Last 6 hours
ORDER BY Timestamp;
```
