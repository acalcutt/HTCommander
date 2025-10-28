/*
 * Database Settings Form for HTCommander
 * Add this as a new file: DatabaseSettingsForm.cs
 */

using System;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace HTCommander
{
    public partial class DatabaseSettingsForm : Form
    {
        private MainForm parent;
        private TextBox serverTextBox;
        private TextBox databaseTextBox;
        private TextBox usernameTextBox;
        private TextBox passwordTextBox;
        private CheckBox integratedSecurityCheckBox;
        private CheckBox enabledCheckBox;
        private Button testConnectionButton;
        private Button saveButton;
        private Button cancelButton;
        private Label statusLabel;

        public DatabaseSettingsForm(MainForm parent)
        {
            this.parent = parent;
            InitializeComponent();
            LoadSettings();
        }

        private void InitializeComponent()
        {
            this.Text = "Database Settings";
            this.Size = new System.Drawing.Size(500, 500);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;

            // Enable checkbox
            enabledCheckBox = new CheckBox
            {
                Location = new System.Drawing.Point(20, 20),
                Size = new System.Drawing.Size(200, 25),
                Text = "Enable Database Logging"
            };
            enabledCheckBox.CheckedChanged += EnabledCheckBox_CheckedChanged;

            // Server
            Label serverLabel = new Label
            {
                Location = new System.Drawing.Point(20, 60),
                Size = new System.Drawing.Size(150, 20),
                Text = "Server:"
            };

            serverTextBox = new TextBox
            {
                Location = new System.Drawing.Point(20, 85),
                Size = new System.Drawing.Size(440, 25)
            };

            // Database
            Label databaseLabel = new Label
            {
                Location = new System.Drawing.Point(20, 120),
                Size = new System.Drawing.Size(150, 20),
                Text = "Database:"
            };

            databaseTextBox = new TextBox
            {
                Location = new System.Drawing.Point(20, 145),
                Size = new System.Drawing.Size(440, 25)
            };

            // Integrated Security
            integratedSecurityCheckBox = new CheckBox
            {
                Location = new System.Drawing.Point(20, 180),
                Size = new System.Drawing.Size(200, 25),
                Text = "Use Windows Authentication"
            };
            integratedSecurityCheckBox.CheckedChanged += IntegratedSecurityCheckBox_CheckedChanged;

            // Username
            Label usernameLabel = new Label
            {
                Location = new System.Drawing.Point(20, 215),
                Size = new System.Drawing.Size(150, 20),
                Text = "Username:"
            };

            usernameTextBox = new TextBox
            {
                Location = new System.Drawing.Point(20, 240),
                Size = new System.Drawing.Size(440, 25)
            };

            // Password
            Label passwordLabel = new Label
            {
                Location = new System.Drawing.Point(20, 275),
                Size = new System.Drawing.Size(150, 20),
                Text = "Password:"
            };

            passwordTextBox = new TextBox
            {
                Location = new System.Drawing.Point(20, 300),
                Size = new System.Drawing.Size(440, 25),
                PasswordChar = '*'
            };

            // Status Label
            statusLabel = new Label
            {
                Location = new System.Drawing.Point(20, 335),
                Size = new System.Drawing.Size(440, 20),
                ForeColor = System.Drawing.Color.Green
            };

            // Test Connection Button
            testConnectionButton = new Button
            {
                Location = new System.Drawing.Point(260, 365),
                Size = new System.Drawing.Size(120, 30),
                Text = "Test Connection"
            };
            testConnectionButton.Click += TestConnectionButton_Click;

            // Save Button
            saveButton = new Button
            {
                Location = new System.Drawing.Point(390, 365),
                Size = new System.Drawing.Size(80, 30),
                Text = "Save"
            };
            saveButton.Click += SaveButton_Click;

            // Cancel Button
            cancelButton = new Button
            {
                Location = new System.Drawing.Point(170, 365),
                Size = new System.Drawing.Size(80, 30),
                Text = "Cancel"
            };
            cancelButton.Click += (s, e) => this.Close();

            // Add controls
            this.Controls.Add(enabledCheckBox);
            this.Controls.Add(serverLabel);
            this.Controls.Add(serverTextBox);
            this.Controls.Add(databaseLabel);
            this.Controls.Add(databaseTextBox);
            this.Controls.Add(integratedSecurityCheckBox);
            this.Controls.Add(usernameLabel);
            this.Controls.Add(usernameTextBox);
            this.Controls.Add(passwordLabel);
            this.Controls.Add(passwordTextBox);
            this.Controls.Add(statusLabel);
            this.Controls.Add(testConnectionButton);
            this.Controls.Add(saveButton);
            this.Controls.Add(cancelButton);
        }

        private void LoadSettings()
        {
            enabledCheckBox.Checked = parent.registry.ReadInt("DatabaseEnabled", 0) == 1;
            serverTextBox.Text = parent.registry.ReadString("DatabaseServer", "localhost");
            databaseTextBox.Text = parent.registry.ReadString("DatabaseName", "HTCommanderDB");
            integratedSecurityCheckBox.Checked = parent.registry.ReadInt("DatabaseIntegratedSecurity", 1) == 1;
            usernameTextBox.Text = parent.registry.ReadString("DatabaseUsername", "");
            passwordTextBox.Text = parent.registry.ReadString("DatabasePassword", "");

            UpdateControlStates();
        }

        private void EnabledCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            UpdateControlStates();
        }

        private void IntegratedSecurityCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            UpdateControlStates();
        }

        private void UpdateControlStates()
        {
            bool enabled = enabledCheckBox.Checked;
            bool useIntegrated = integratedSecurityCheckBox.Checked;

            serverTextBox.Enabled = enabled;
            databaseTextBox.Enabled = enabled;
            integratedSecurityCheckBox.Enabled = enabled;
            usernameTextBox.Enabled = enabled && !useIntegrated;
            passwordTextBox.Enabled = enabled && !useIntegrated;
            testConnectionButton.Enabled = enabled;
        }

        private string BuildConnectionString()
        {
            var builder = new SqlConnectionStringBuilder
            {
                DataSource = serverTextBox.Text,
                InitialCatalog = databaseTextBox.Text
            };

            if (integratedSecurityCheckBox.Checked)
            {
                builder.IntegratedSecurity = true;
            }
            else
            {
                builder.UserID = usernameTextBox.Text;
                builder.Password = passwordTextBox.Text;
            }

            return builder.ConnectionString;
        }

        private void TestConnectionButton_Click(object sender, EventArgs e)
        {
            statusLabel.Text = "Testing connection...";
            statusLabel.ForeColor = System.Drawing.Color.Blue;
            Application.DoEvents();

            try
            {
                string connString = BuildConnectionString();
                using (var conn = new SqlConnection(connString))
                {
                    conn.Open();

                    // Try to check if tables exist
                    var cmd = new SqlCommand(
                        "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME IN ('RadioStatus', 'Channels', 'VoiceMessages', 'GpsPositions', 'AprsMessages')",
                        conn);
                    int tableCount = (int)cmd.ExecuteScalar();

                    statusLabel.Text = $"Connection successful! {tableCount} of 5 tables found.";
                    statusLabel.ForeColor = System.Drawing.Color.Green;

                    if (tableCount == 0)
                    {
                        var result = MessageBox.Show(
                            "Database is empty. Would you like to create the required tables?",
                            "Create Tables",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question);

                        if (result == DialogResult.Yes)
                        {
                            CreateTables(conn);
                            statusLabel.Text = "Connection successful! Tables created.";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                statusLabel.Text = "Connection failed!";
                statusLabel.ForeColor = System.Drawing.Color.Red;
                MessageBox.Show(
                    $"Failed to connect to database:\n\n{ex.Message}",
                    "Connection Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void CreateTables(SqlConnection conn)
        {
            try
            {
                // Create RadioStatus table
                var createRadioStatus = @"
                    CREATE TABLE RadioStatus (
                        Id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        Timestamp DATETIME2 NOT NULL DEFAULT GETDATE(),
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
                    )";

                // Create Channels table
                var createChannels = @"
                    CREATE TABLE Channels (
                        Id INT PRIMARY KEY,
                        Name NVARCHAR(100),
                        RxFreq BIGINT,
                        TxFreq BIGINT,
                        RxFreqMhz NVARCHAR(20),
                        TxFreqMhz NVARCHAR(20),
                        LastUpdated DATETIME2 NOT NULL DEFAULT GETDATE()
                    )";

                // Create VoiceMessages table
                var createVoiceMessages = @"
                    CREATE TABLE VoiceMessages (
                        Id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        Timestamp DATETIME2 NOT NULL,
                        Text NVARCHAR(MAX),
                        Channel NVARCHAR(100),
                        Completed BIT,
                        Outgoing BIT
                    )";

                // Create GpsPositions table
                var createGpsPositions = @"
                    CREATE TABLE GpsPositions (
                        Id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        Timestamp DATETIME2 NOT NULL,
                        Latitude FLOAT,
                        Longitude FLOAT,
                        Altitude FLOAT,
                        Speed FLOAT,
                        Locked BIT
                    )";

                // Create AprsMessages table
                var createAprsMessages = @"
                    CREATE TABLE AprsMessages (
                        Id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        Timestamp DATETIME2 NOT NULL,
                        FromCallsign NVARCHAR(50),
                        ToCallsign NVARCHAR(50),
                        MessageText NVARCHAR(MAX),
                        MessageId NVARCHAR(10),
                        Outgoing BIT,
                        AuthState INT
                    )";

                using (var cmd = new SqlCommand(createRadioStatus, conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SqlCommand(createChannels, conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SqlCommand(createVoiceMessages, conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SqlCommand(createGpsPositions, conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SqlCommand(createAprsMessages, conn))
                    cmd.ExecuteNonQuery();

                MessageBox.Show(
                    "Database tables created successfully!",
                    "Success",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to create tables:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void SaveButton_Click(object sender, EventArgs e)
        {
            // Save settings to registry
            parent.registry.WriteInt("DatabaseEnabled", enabledCheckBox.Checked ? 1 : 0);
            parent.registry.WriteString("DatabaseServer", serverTextBox.Text);
            parent.registry.WriteString("DatabaseName", databaseTextBox.Text);
            parent.registry.WriteInt("DatabaseIntegratedSecurity", integratedSecurityCheckBox.Checked ? 1 : 0);
            parent.registry.WriteString("DatabaseUsername", usernameTextBox.Text);
            parent.registry.WriteString("DatabasePassword", passwordTextBox.Text);

            // Build and save connection string
            string connString = BuildConnectionString();
            parent.registry.WriteString("DatabaseConnectionString", connString);

            // Refresh the database state immediately
            parent.RefreshDatabaseSettings();

            MessageBox.Show(
                "Settings saved successfully!",
                "Settings Saved",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            this.Close();
        }
    }
}
