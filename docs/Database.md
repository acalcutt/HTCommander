# HTCommander MSSQL Database Integration Guide

This guide details the integration of Microsoft SQL Server logging and remote control capabilities into HTCommander, allowing you to persist and analyze radio status, channel configurations, voice activity, GPS location, APRS messages, and execute commands via a central database. All logging tables include the `RadioMAC` identifier to support multiple application instances connected to different radios logging to the same database.

---

## 1. Prerequisites and Setup

### 1.1 Requirements

- Microsoft SQL Server 2016 or later (Express, Standard, or Enterprise)
- Network connectivity between HTCommander and the SQL Server
- A database user account with permissions to:
  - Create tables (initial setup only)
  - INSERT, UPDATE, SELECT on all HTCommander tables
  - DELETE on RadioCommands table (for command cleanup)

### 1.2 Configuration

1. Run HTCommander
2. Navigate to **Settings Menu → Database Settings**
3. Configure your connection settings:
   - Server name/IP
   - Database name
   - Authentication method (Windows or SQL Server)
   - Credentials (if using SQL Server authentication)
4. Click **Test Connection**
5. If tables do not exist, confirm **Yes** to create all required tables
6. Click **Save**

HTCommander will automatically:
- Create all necessary tables on first connection
- Start logging radio activity immediately
- Begin polling for remote commands every 5 seconds

---

## 2. Database Schema Reference

The system creates seven tables to track activity, store radio metadata, and facilitate remote control. The `RadioMAC` column is used in all log tables as a foreign key reference to the `Radios` table.

| Table Name | Purpose |
| :--- | :--- |
| **Radios** | Stores static metadata for each physical radio (MAC is the primary key) |
| **RadioStatus** | Periodic snapshots of radio operational status |
| **Channels** | Stores radio channel configuration details |
| **VoiceMessages** | Logs transcribed voice traffic and audio recordings |
| **GpsPositions** | Tracks radio location history |
| **AprsMessages** | Logs APRS packet messages |
| **RadioCommands** | Queue for remote command execution (referenced by MAC to target a specific radio) |

### 2.1 Radios Table

Stores static information about each unique radio identified by its MAC address.

| Column | Type | Description |
|--------|------|-------------|
| **MACAddress** | NVARCHAR(50) | **Primary Key.** Unique identifier for the radio (e.g., "AA:BB:CC:DD:EE:FF") |
| Nickname | NVARCHAR(100) | User-friendly name for the radio (e.g., "Mobile Unit 1") |

**Notes:**
- Automatically populated when a new radio connects
- MAC address is obtained from the Bluetooth connection
- Nickname can be updated manually in the database

### 2.2 RadioStatus Table

Logs periodic snapshots of radio operational state (updated every 30 seconds while connected).

| Column | Type | Description |
|--------|------|-------------|
| **Id** | BIGINT | **Primary Key.** Auto-increment |
| **Timestamp** | DATETIME2 | When status was recorded (defaults to GETDATE()) |
| **RadioMAC** | NVARCHAR(50) | Radio identifier (Foreign Key → Radios.MACAddress) |
| State | NVARCHAR(50) | Connection state: "Connected", "Disconnected", "Connecting", etc. |
| Connected | BIT | Connection state (1=Connected, 0=Disconnected) |
| RSSI | INT | Signal strength indicator (0-15 scale) |
| Battery | INT | Battery percentage (0-100) |
| IsInRx | BIT | Currently receiving (1=Yes, 0=No) |
| IsInTx | BIT | Currently transmitting (1=Yes, 0=No) |
| ChannelA | INT | Primary channel ID (VFO A) |
| ChannelB | INT | Secondary channel ID (VFO B, dual watch) |
| DualWatch | BIT | Dual watch mode enabled (1=Yes, 0=No) |
| Scan | BIT | Scan mode active (1=Yes, 0=No) |
| CurrentRegion | INT | Active frequency region/band |
| CurrentChannelId | INT | Currently active channel being monitored |

**Logging Triggers:**
- Status update received from radio (every ~30 seconds)
- Connection state changes
- Channel changes

### 2.3 Channels Table

Stores channel configuration with composite primary key (RadioMAC + Id).

| Column | Type | Description |
|--------|------|-------------|
| **RadioMAC** | NVARCHAR(50) | **Primary Key (1/2).** Radio identifier (Foreign Key → Radios.MACAddress) |
| **Id** | INT | **Primary Key (2/2).** Channel ID/number |
| Name | NVARCHAR(100) | Channel name (e.g., "APRS", "Repeater 1") |
| RxFreq | BIGINT | Receive frequency in Hertz |
| TxFreq | BIGINT | Transmit frequency in Hertz |
| RxFreqMhz | NVARCHAR(20) | Receive frequency formatted (e.g., "146.520") |
| TxFreqMhz | NVARCHAR(20) | Transmit frequency formatted (e.g., "146.520") |
| LastUpdated | DATETIME2 | Last configuration update timestamp |

**Logging Triggers:**
- Channel list downloaded from radio
- Channel configuration modified
- Uses MERGE logic to update existing or insert new channels

### 2.4 VoiceMessages Table

Logs speech-to-text transcriptions and audio recordings.

| Column | Type | Description |
|--------|------|-------------|
| **Id** | BIGINT | **Primary Key.** Auto-increment |
| **Timestamp** | DATETIME2 | Message timestamp (when transmission started) |
| **RadioMAC** | NVARCHAR(50) | Radio identifier (Foreign Key → Radios.MACAddress) |
| Text | NVARCHAR(MAX) | Transcribed text (may be null if transcription failed) |
| AudioClip | VARBINARY(MAX) | WAV audio file data (32kHz, 16-bit, mono) |
| Channel | NVARCHAR(100) | Channel name where message was heard/sent |
| Completed | BIT | Transcription completed (1=Yes, 0=Partial/In-Progress) |
| Outgoing | BIT | Message direction (1=Transmitted, 0=Received) |

**Important Notes:**
- `AudioClip` contains complete WAV file with headers (can be extracted and played directly)
- Audio is captured even if transcription fails (Text may be null but AudioClip populated)
- Timestamp represents when voice segment **started**, not when transcription completed
- Audio format is always 32kHz, 16-bit PCM, mono channel

**Logging Triggers:**
- Incoming voice transcription completed (Outgoing=0)
- Outgoing voice transmitted via TTS/Morse (Outgoing=1, no audio)

### 2.5 GpsPositions Table

Tracks GPS location history.

| Column | Type | Description |
|--------|------|-------------|
| **Id** | BIGINT | **Primary Key.** Auto-increment |
| **Timestamp** | DATETIME2 | Position timestamp |
| **RadioMAC** | NVARCHAR(50) | Radio identifier (Foreign Key → Radios.MACAddress) |
| Latitude | FLOAT | Latitude in decimal degrees |
| Longitude | FLOAT | Longitude in decimal degrees |
| Altitude | FLOAT | Altitude in meters |
| Speed | FLOAT | Speed in meters per second |
| Locked | BIT | GPS lock status (1=Locked, 0=No Lock) |

**Logging Triggers:**
- GPS position update received from radio
- Only logged when GPS is enabled in settings
- Typically updates every 30-60 seconds when GPS is active

### 2.6 AprsMessages Table

Logs APRS packet messages.

| Column | Type | Description |
|--------|------|-------------|
| **Id** | BIGINT | **Primary Key.** Auto-increment |
| **Timestamp** | DATETIME2 | Message timestamp |
| **RadioMAC** | NVARCHAR(50) | Radio identifier (Foreign Key → Radios.MACAddress) |
| FromCallsign | NVARCHAR(50) | Sender callsign (e.g., "N0CALL-5") |
| ToCallsign | NVARCHAR(50) | Destination callsign (e.g., "CQ", "ALL") |
| MessageText | NVARCHAR(MAX) | Message content |
| MessageId | NVARCHAR(10) | APRS message ID for acknowledgment tracking |
| Outgoing | BIT | Message direction (1=Transmitted, 0=Received) |
| AuthState | INT | Authentication state: 0=None, 1=Success, 2=Failed |

**AuthState Values:**
- **0 (None)**: No authentication applied or checked
- **1 (Success)**: Message authentication verified successfully
- **2 (Failed)**: Message authentication failed verification

**Logging Triggers:**
- APRS message sent or received on APRS channel
- Only logs actual messages (not position beacons or other packet types)

### 2.7 RadioCommands Table

Queue for remote command execution. HTCommander polls this table every 5 seconds.

| Column | Type | Description |
|--------|------|-------------|
| **Id** | BIGINT | **Primary Key.** Auto-increment |
| **Timestamp** | DATETIME2 | When command was queued (defaults to GETDATE()) |
| RadioMAC | NVARCHAR(50) | **Optional.** Target radio MAC address. If NULL, any connected instance may execute |
| **Command** | NVARCHAR(50) | Action name (see command list below) |
| Parameters | NVARCHAR(MAX) | JSON string with command arguments (may be NULL) |
| Executed | BIT | Execution status (0=Pending, 1=Executed) |
| ExecutedAt | DATETIME2 | When command was executed (NULL until executed) |
| Success | BIT | Execution result (NULL=Not executed, 1=Success, 0=Failed) |
| Result | NVARCHAR(MAX) | Output message or error details |

**Command Polling:**
- HTCommander queries for commands WHERE `Executed = 0` every 5 seconds
- If `RadioMAC` is specified, only that instance will process the command
- If `RadioMAC` is NULL, first available connected instance will process it
- Commands are processed in FIFO order (by Timestamp)
- Maximum 10 commands processed per polling cycle

---

## 3. Remote Command Reference

Commands are inserted into the `RadioCommands` table and executed asynchronously by HTCommander.

### 3.1 Available Commands

| Command | Parameters (JSON) | Description |
|---------|-------------------|-------------|
| **CONNECT** | `{"mac": "AA:BB:CC:DD:EE:FF"}` | Connect to specified radio |
| **DISCONNECT** | None | Disconnect current radio |
| **SET_CHANNEL_A** | `{"channelId": 5}` | Change VFO A to specified channel |
| **SET_REGION** | `{"regionId": 0}` | Change frequency region/band |
| **SPEAK** | `{"text": "Hello world"}` | Transmit text-to-speech message |

### 3.2 Command Examples

#### Example 1: Connect to Specific Radio
```sql
INSERT INTO RadioCommands (RadioMAC, Command, Parameters) 
VALUES ('AA:BB:CC:DD:EE:FF', 'CONNECT', '{"mac": "AA:BB:CC:DD:EE:FF"}');
```

**Result:** The HTCommander instance managing that MAC address will connect to the radio.

#### Example 2: Change Channel
```sql
INSERT INTO RadioCommands (RadioMAC, Command, Parameters) 
VALUES ('AA:BB:CC:DD:EE:FF', 'SET_CHANNEL_A', '{"channelId": 12}');
```

**Result:** VFO A will switch to channel 12 (memory location 12).

#### Example 3: Transmit Voice Message
```sql
INSERT INTO RadioCommands (RadioMAC, Command, Parameters) 
VALUES ('AA:BB:CC:DD:EE:FF', 'SPEAK', '{"text": "This is a test transmission"}');
```

**Result:** The radio will transmit the text using text-to-speech synthesis.

#### Example 4: Disconnect (Any Instance)
```sql
INSERT INTO RadioCommands (Command, Parameters) 
VALUES ('DISCONNECT', NULL);
```

**Result:** First connected instance to poll will disconnect its radio.

### 3.3 Checking Command Results
```sql
SELECT 
    Id,
    Timestamp,
    Command,
    Parameters,
    ExecutedAt,
    Success,
    Result
FROM RadioCommands
WHERE Id = 123; -- Your command ID
```

**Result Interpretation:**
- `Executed = 0`: Command is still pending
- `Executed = 1, Success = 1`: Command completed successfully
- `Executed = 1, Success = 0`: Command failed (check `Result` for error)

---

## 4. Performance and Indexing

For optimal performance with high-volume logging, create these indexes:
```sql
-- Radio status history by MAC and time
CREATE NONCLUSTERED INDEX IX_RadioStatus_MAC_Timestamp 
ON RadioStatus(RadioMAC, Timestamp DESC);

-- Voice message history by MAC and time
CREATE NONCLUSTERED INDEX IX_VoiceMessages_MAC_Timestamp 
ON VoiceMessages(RadioMAC, Timestamp DESC);

-- GPS position history by MAC and time
CREATE NONCLUSTERED INDEX IX_GpsPositions_MAC_Timestamp 
ON GpsPositions(RadioMAC, Timestamp DESC);

-- APRS message history by MAC and time
CREATE NONCLUSTERED INDEX IX_AprsMessages_MAC_Timestamp 
ON AprsMessages(RadioMAC, Timestamp DESC);

-- Command polling optimization (critical for performance)
CREATE NONCLUSTERED INDEX IX_RadioCommands_Polling 
ON RadioCommands (Executed, RadioMAC, Timestamp)
INCLUDE (Id, Command, Parameters);

-- Channel lookup by MAC
CREATE NONCLUSTERED INDEX IX_Channels_MAC 
ON Channels(RadioMAC, Id);
```

### 4.1 Maintenance Recommendations

**Automatic Cleanup (Optional):**
```sql
-- Delete old status records (keep 30 days)
DELETE FROM RadioStatus 
WHERE Timestamp < DATEADD(DAY, -30, GETDATE());

-- Delete executed commands (keep 7 days)
DELETE FROM RadioCommands 
WHERE Executed = 1 
  AND ExecutedAt < DATEADD(DAY, -7, GETDATE());

-- Archive old GPS positions
-- (Consider moving to archive table rather than deleting)
```

---

## 5. Query Examples

### 5.1 Current Status Dashboard
```sql
SELECT 
    r.Nickname,
    r.MACAddress,
    rs.State,
    rs.Battery,
    rs.RSSI,
    rs.ChannelA,
    rs.IsInRx,
    rs.IsInTx,
    rs.Timestamp AS LastUpdate
FROM Radios r
LEFT JOIN (
    -- Get most recent status for each radio
    SELECT RadioMAC, *
    FROM RadioStatus
    WHERE Id IN (
        SELECT MAX(Id) 
        FROM RadioStatus 
        GROUP BY RadioMAC
    )
) rs ON r.MACAddress = rs.RadioMAC
ORDER BY r.Nickname;
```

### 5.2 Voice Activity Report (Last 24 Hours)
```sql
SELECT 
    r.Nickname,
    vm.Timestamp,
    vm.Channel,
    vm.Text,
    CASE WHEN vm.Outgoing = 1 THEN 'Sent' ELSE 'Received' END AS Direction,
    CASE WHEN vm.AudioClip IS NOT NULL THEN 'Yes' ELSE 'No' END AS HasAudio,
    LEN(vm.AudioClip) AS AudioSize
FROM VoiceMessages vm
JOIN Radios r ON vm.RadioMAC = r.MACAddress
WHERE vm.Timestamp >= DATEADD(HOUR, -24, GETDATE())
  AND vm.Completed = 1
ORDER BY vm.Timestamp DESC;
```

### 5.3 GPS Track for Mapping
```sql
SELECT 
    Timestamp,
    Latitude,
    Longitude,
    Altitude,
    Speed,
    Locked
FROM GpsPositions
WHERE RadioMAC = 'AA:BB:CC:DD:EE:FF'
  AND Locked = 1
  AND Timestamp >= DATEADD(HOUR, -6, GETDATE())
ORDER BY Timestamp;
```

**Output:** Can be directly imported into mapping tools (Google Earth, QGIS, etc.)

### 5.4 APRS Message Thread
```sql
SELECT 
    Timestamp,
    FromCallsign,
    ToCallsign,
    MessageText,
    CASE WHEN Outgoing = 1 THEN '→' ELSE '←' END AS Direction,
    CASE AuthState 
        WHEN 0 THEN 'None'
        WHEN 1 THEN 'Verified ✓'
        WHEN 2 THEN 'Failed ✗'
    END AS Authentication
FROM AprsMessages
WHERE RadioMAC = 'AA:BB:CC:DD:EE:FF'
  AND (FromCallsign = 'N0CALL' OR ToCallsign = 'N0CALL')
  AND Timestamp >= DATEADD(DAY, -7, GETDATE())
ORDER BY Timestamp;
```

### 5.5 Channel Usage Statistics
```sql
SELECT 
    c.Name AS ChannelName,
    COUNT(*) AS TimesSwitched,
    MAX(rs.Timestamp) AS LastUsed
FROM RadioStatus rs
JOIN Channels c ON rs.RadioMAC = c.RadioMAC 
    AND rs.ChannelA = c.Id
WHERE rs.RadioMAC = 'AA:BB:CC:DD:EE:FF'
  AND rs.Timestamp >= DATEADD(DAY, -30, GETDATE())
GROUP BY c.Name
ORDER BY TimesSwitched DESC;
```

### 5.6 Extract Voice Recording
```sql
-- Get audio data as binary
SELECT AudioClip
FROM VoiceMessages
WHERE Id = 123;

-- Save using external tool or application code
-- The AudioClip column contains complete WAV file data
```

**Note:** To save audio files, use SQL Server Integration Services (SSIS), PowerShell, or application code to extract the binary data and write to `.wav` files.

---

## 6. Multi-Instance Deployment

### 6.1 Architecture

HTCommander supports multiple instances logging to the same database:

- Each instance connects to a different physical radio (unique MAC address)
- All instances share the same database tables
- `RadioMAC` column ensures data isolation
- Commands can target specific radios or broadcast to any available instance

### 6.2 Best Practices

1. **Unique Nicknames**: Assign descriptive nicknames in the `Radios` table
2. **Dedicated Commands**: Use `RadioMAC` in commands to target specific radios
3. **Monitoring**: Query `RadioStatus` to see which radios are currently connected
4. **Load Balancing**: Distribute radios across multiple servers if needed

### 6.3 Connection Status Query
```sql
-- See which radios are currently connected
SELECT 
    r.Nickname,
    r.MACAddress,
    rs.State,
    rs.Timestamp AS LastSeen,
    CASE 
        WHEN rs.Timestamp > DATEADD(MINUTE, -2, GETDATE()) 
        THEN 'Online' 
        ELSE 'Offline' 
    END AS Status
FROM Radios r
LEFT JOIN (
    SELECT RadioMAC, State, Timestamp
    FROM RadioStatus
    WHERE Id IN (
        SELECT MAX(Id) 
        FROM RadioStatus 
        GROUP BY RadioMAC
    )
) rs ON r.MACAddress = rs.RadioMAC
ORDER BY rs.Timestamp DESC;
```

---

## 7. Troubleshooting

### 7.1 Commands Not Executing

**Symptoms:** Commands remain in pending state (`Executed = 0`)

**Solutions:**
1. Verify HTCommander is connected to radio
2. Check database connectivity in HTCommander logs
3. Ensure command polling is enabled (Settings → Database → Enabled)
4. Verify `RadioMAC` matches connected radio (or use NULL for broadcast)
```sql
-- Check pending commands
SELECT * FROM RadioCommands 
WHERE Executed = 0 
ORDER BY Timestamp;
```

### 7.2 No Data Logging

**Symptoms:** Tables exist but no data is being inserted

**Solutions:**
1. Check database connection in HTCommander (Settings → Database → Test Connection)
2. Verify radio is connected (State should be "Connected")
3. Check SQL Server permissions (INSERT permission required)
4. Review HTCommander debug log for SQL errors

### 7.3 Performance Issues

**Symptoms:** Slow queries, command delays

**Solutions:**
1. Implement recommended indexes (Section 4)
2. Archive old data periodically
3. Clean up executed commands regularly
4. Consider partitioning large tables by date
```sql
-- Check table sizes
SELECT 
    t.name AS TableName,
    p.rows AS RowCount,
    (p.reserved * 8) / 1024 AS SizeMB
FROM sys.tables t
INNER JOIN sys.partitions p ON t.object_id = p.object_id
WHERE t.name IN ('RadioStatus', 'VoiceMessages', 'GpsPositions', 'AprsMessages')
  AND p.index_id IN (0,1)
ORDER BY SizeMB DESC;
```

---

## 8. Security Considerations

1. **Database Authentication**: Use Windows Authentication when possible
2. **Least Privilege**: Grant only necessary permissions to HTCommander user
3. **Network Security**: Use encrypted connections (TLS) for remote databases
4. **Command Validation**: HTCommander validates all commands before execution
5. **Audio Storage**: Be mindful of storage requirements for audio recordings

**Recommended SQL User Permissions:**
```sql
-- Create dedicated user (SQL Server authentication)
CREATE LOGIN HTCommanderUser WITH PASSWORD = 'StrongPassword123!';
CREATE USER HTCommanderUser FOR LOGIN HTCommanderUser;

-- Grant minimal required permissions
GRANT SELECT, INSERT, UPDATE ON RadioStatus TO HTCommanderUser;
GRANT SELECT, INSERT, UPDATE ON Channels TO HTCommanderUser;
GRANT SELECT, INSERT ON VoiceMessages TO HTCommanderUser;
GRANT SELECT, INSERT ON GpsPositions TO HTCommanderUser;
GRANT SELECT, INSERT ON AprsMessages TO HTCommanderUser;
GRANT SELECT, INSERT, UPDATE, DELETE ON RadioCommands TO HTCommanderUser;
GRANT SELECT, INSERT, UPDATE ON Radios TO HTCommanderUser;
```

---

## 9. Appendix: Complete Schema Creation Script
```sql
-- Create Radios table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Radios')
CREATE TABLE Radios (
    MACAddress NVARCHAR(50) PRIMARY KEY,
    Nickname NVARCHAR(100)
);

-- Create RadioStatus table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'RadioStatus')
CREATE TABLE RadioStatus (
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    Timestamp DATETIME2 NOT NULL DEFAULT GETDATE(),
    RadioMAC NVARCHAR(50),
    State NVARCHAR(50),
    Connected BIT,
    RSSI INT,
    Battery INT,
    IsInRx BIT,
    IsInTx BIT,
    ChannelA INT,
    ChannelB INT,
    DualWatch BIT,
    Scan BIT,
    CurrentRegion INT,
    CurrentChannelId INT
);

-- Create Channels table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Channels')
CREATE TABLE Channels (
    RadioMAC NVARCHAR(50) NOT NULL,
    Id INT NOT NULL,
    Name NVARCHAR(100),
    RxFreq BIGINT,
    TxFreq BIGINT,
    RxFreqMhz NVARCHAR(20),
    TxFreqMhz NVARCHAR(20),
    LastUpdated DATETIME2 NOT NULL DEFAULT GETDATE(),
    PRIMARY KEY (RadioMAC, Id)
);

-- Create VoiceMessages table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'VoiceMessages')
CREATE TABLE VoiceMessages (
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    RadioMAC NVARCHAR(50),
    Timestamp DATETIME2 NOT NULL,
    Text NVARCHAR(MAX),
    AudioClip VARBINARY(MAX) NULL,
    Channel NVARCHAR(100),
    Completed BIT,
    Outgoing BIT
);

-- Create GpsPositions table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GpsPositions')
CREATE TABLE GpsPositions (
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    RadioMAC NVARCHAR(50),
    Timestamp DATETIME2 NOT NULL,
    Latitude FLOAT,
    Longitude FLOAT,
    Altitude FLOAT,
    Speed FLOAT,
    Locked BIT
);

-- Create AprsMessages table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AprsMessages')
CREATE TABLE AprsMessages (
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    RadioMAC NVARCHAR(50),
    Timestamp DATETIME2 NOT NULL,
    FromCallsign NVARCHAR(50),
    ToCallsign NVARCHAR(50),
    MessageText NVARCHAR(MAX),
    MessageId NVARCHAR(10),
    Outgoing BIT,
    AuthState INT
);

-- Create RadioCommands table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'RadioCommands')
CREATE TABLE RadioCommands (
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    RadioMAC NVARCHAR(50),
    Timestamp DATETIME2 NOT NULL DEFAULT GETDATE(),
    Command NVARCHAR(50) NOT NULL,
    Parameters NVARCHAR(MAX),
    Executed BIT DEFAULT 0,
    ExecutedAt DATETIME2 NULL,
    Success BIT NULL,
    Result NVARCHAR(MAX) NULL
);
