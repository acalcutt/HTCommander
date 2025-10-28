## HTCommander MSSQL Database Integration Guide

This guide details the integration of Microsoft SQL Server logging and **remote control** capabilities into HTCommander, allowing you to persist and analyze radio status, channel configurations, voice activity, GPS location, APRS messages, and execute commands via a central database.

---

## 1. Prerequisites and Setup

Before proceeding, ensure you have an accessible MSSQL Server instance (local or remote) and the necessary permissions to create databases and tables.

### 1.1 Project Setup

1.  **Add System.Data.SqlClient NuGet Package:**
    Open your solution/project file or use the command line:

    ```bash
    # In your HTCommander project directory
    dotnet add package System.Data.SqlClient
    ```

2.  **Add `DatabaseSettingsForm.cs`:**
    Add the `DatabaseSettingsForm.cs` file (containing the form definition) to your project.

3.  **Modify `MainForm.cs`:**
    Ensure your `MainForm.cs` includes the necessary fields, logging methods, and the extended `InitializeDatabase()` method that creates the full schema, including the new command table.

4.  **Add Menu Integration:**
    Implement the menu item linking to `DatabaseSettingsForm`.

5.  **Enable Runtime Refresh & Polling:**
    Ensure the `MainForm` includes the `RefreshDatabaseSettings()` method and that `MainForm_Load` and `DatabaseSettingsForm.SaveButton_Click` use it to manage the database connection and the remote command polling timer.

### 1.2 Configuration

1.  **Run HTCommander.**
2.  Navigate to the **Settings Menu** and open **Database Settings...**.
3.  Configure your connection settings.
4.  Click **"Test Connection"**.
5.  If the tables do not exist, confirm **"Yes"** to create all 6 required tables, including `RadioCommands`.
6.  Click **"Save"**.

---

## 2. Database Schema Reference (6 Tables)

The system now creates six tables to track activity and facilitate remote control.

| Table Name | Purpose |
| :--- | :--- |
| `RadioStatus` | Periodic snapshots of radio operational status. |
| `Channels` | Stores radio channel configuration details. |
| `VoiceMessages` | Logs transcribed voice traffic. |
| `GpsPositions` | Tracks radio location history. |
| `AprsMessages` | Logs APRS packet messages. |
| `RadioCommands` | Queue for remote command execution. |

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

### `RadioCommands` Table (Remote Control Queue)

This table is polled every few seconds by HTCommander. External systems insert commands here to trigger actions on the radio.

| Column | Type | Description |
| :--- | :--- | :--- |
| Id` | `BIGINT` | Primary Key, Auto-increment. |
| Timestamp | DATETIME2 | Time the command was inserted into the queue. |
| Command | NVARCHAR(50) | Action name (e.g., `CONNECT`, `SET_CHANNEL_A`, `SPEAK`). |
| Parameters | NVARCHAR(MAX) | JSON string containing command arguments (e.g., `{"channelId": 12}`). |
| Executed | BIT | Flag indicating if HTCommander has processed this command (0=Pending). |
| ExecutedAt | DATETIME2 | Timestamp when the command was executed. |
| Success | BIT | Result of execution (1=Success, 0=Failed). |
| Result | NVARCHAR(MAX) | Output message or error details. |

## 3. Remote Command Usage & Examples

To remotely control HTCommander, simply insert a new row into the `RadioCommands` table with `Executed = 0`. HTCommander will automatically process the command within 5 seconds and update the row with the result.

### Example 1: Connect to Radio
This requires knowing the MAC address of the paired radio.

```sql
INSERT INTO RadioCommands (Command, Parameters) 
VALUES ('CONNECT', '{"mac": "AA:BB:CC:DD:EE:FF"}');

-- HTCommander will execute this and update the row:
-- Executed: 1, Success: 1, Result: "Attempting connection to AA:BB:CC:DD:EE:FF."
```

### Example 2: Set Channel
Set the VFO A channel to a specific memory index (e.g., Channel 5).

```sql
INSERT INTO RadioCommands (Command, Parameters) 
VALUES ('SET_CHANNEL_A', '{"channelId": 5}');

-- HTCommander updates the row:
-- Executed: 1, Success: 1, Result: "Set Channel A to ID 5."
```

### Example 3: Send Voice Message (Text-to-Speech)
Transmits the specified text via the radio's voice synthesis capability.

```sql
INSERT INTO RadioCommands (Command, Parameters) 
VALUES ('SPEAK', '{"text": "Attention all stations, this is a remote test message."}');

-- HTCommander updates the row:
-- Executed: 1, Success: 1, Result: "Queued speech transmission: Attention all stations..."
```

### Example 4: Disconnect Radio
Disconnect the software from the radio hardware.

```sql
INSERT INTO RadioCommands (Command, Parameters) 
VALUES ('DISCONNECT', NULL);

-- HTCommander updates the row:
-- Executed: 1, Success: 1, Result: "Radio disconnected."
```

---

## 4. Performance and Indexing

To ensure the database remains responsive, especially for the high volume of data in `RadioStatus`, `RadioCommands` and `GpsPositions`, it is strongly recommended to add indexes.

```sql
-- Add useful indexes for faster queries based on time and location
CREATE NONCLUSTERED INDEX IX_RadioCommands_Executed ON RadioCommands (Executed, Timestamp);
CREATE INDEX IX_RadioStatus_Timestamp ON RadioStatus(Timestamp DESC);
CREATE INDEX IX_VoiceMessages_Timestamp ON VoiceMessages(Timestamp DESC);
CREATE INDEX IX_GpsPositions_Timestamp ON GpsPositions(Timestamp DESC);
CREATE INDEX IX_AprsMessages_Timestamp ON AprsMessages(Timestamp DESC);

-- Optional: Index on foreign keys or frequently filtered columns
CREATE INDEX IX_RadioStatus_ChannelA ON RadioStatus(ChannelA);
CREATE INDEX IX_VoiceMessages_Channel ON VoiceMessages(Channel);
CREATE INDEX IX_AprsMessages_Callsigns ON AprsMessages(FromCallsign, ToCallsign);
```

## 4. Query Examples (Highlights)

These queries provide immediate insight into the logged data.

### Get the Current Status of the Radio
```sql
SELECT TOP 1 *
FROM RadioStatus
ORDER BY Timestamp DESC;
```

### Track Radio Battery Life Over the Last Day
```sql
SELECT Timestamp, Battery
FROM RadioStatus
WHERE Battery IS NOT NULL
  AND Timestamp >= DATEADD(HOUR, -24, GETDATE())
ORDER BY Timestamp;
```

### Analyze Channel Usage (Incoming Voice Messages)
```sql
SELECT
  Channel,
  COUNT(*) AS IncomingMessages
FROM VoiceMessages
WHERE Outgoing = 0 AND Completed = 1
GROUP BY Channel
ORDER BY IncomingMessages DESC;
```

### View Recent APRS Traffic
```sql
SELECT TOP 20
  Timestamp,
  FromCallsign,
  ToCallsign,
  MessageText,
  CASE AuthState
    WHEN 1 THEN 'SUCCESS'
    WHEN 2 THEN 'FAILED'
    ELSE 'NONE'
  END AS AuthStatus
FROM AprsMessages
ORDER BY Timestamp DESC;
```

### GPS Track for Mapping Applications
Retrieves a chronological list of location points for generating maps or calculating distance.
```sql
SELECT
  Timestamp,
  Latitude,
  Longitude,
  Speed
FROM GpsPositions
WHERE Locked = 1
  AND Timestamp >= DATEADD(HOUR, -6, GETDATE()) -- Last 6 hours
ORDER BY Timestamp;
```

---

## 5. Advanced Applications

The centralized data storage opens possibilities for backend control and analysis systems:

### Remote Command Monitoring
You can introduce a separate `RadioCommands` table that HTCommander polls for new instructions, enabling external applications (like a web dashboard or automated scheduler) to remotely control the radio.

```sql
CREATE TABLE RadioCommands (
  Id BIGINT IDENTITY(1,1) PRIMARY KEY,
  Timestamp DATETIME2 DEFAULT GETDATE(),
  Command NVARCHAR(50), 
  Parameters NVARCHAR(MAX), 
  Executed BIT DEFAULT 0,
  ExecutedAt DATETIME2
);
```
*(Implementation requires updating HTCommander to poll this table at regular intervals and execute commands.)*

### Operational Reporting
Use SQL reporting tools (SSRS, PowerBI, Tableau) connected to the database to generate complex operational reports, such as:
*   Daily transmission patterns.
*   Mapping of radio activity based on GPS data.
*   Correlation between RSSI and voice message quality/completion rate.
*   Auditing of all received and sent APRS messages with authentication status.