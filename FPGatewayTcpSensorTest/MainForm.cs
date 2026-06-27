using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FPGatewayTcpSensorTest
{
    public sealed class MainForm : Form
    {
        private const int DefaultPort = 8899;
        private const int MaxLogLines = 1000;
        private const int MaxReceiveBufferLength = 8192;
        private const int ReconnectDelayMilliseconds = 2000;

        private readonly StringBuilder receiveBuffer = new StringBuilder();
        private readonly Queue<string> logLines = new Queue<string>();
        private readonly object stateLock = new object();

        private TextBox txtIp;
        private TextBox txtPort;
        private Button btnConnect;
        private Button btnDisconnect;
        private CheckBox chkAutoReconnect;
        private Label lblStatus;
        private Label lblLastReceiveTime;
        private TextBox txtRawReceived;
        private TextBox txtParsedFrame;
        private Label lblCurrentRaw;
        private Label lblVoltageRaw;
        private Label lblGasFlowRaw;
        private Label lblFrameCount;
        private Label lblParseErrorCount;
        private TextBox txtLog;

        private CancellationTokenSource connectionCts;
        private Task connectionTask;
        private TcpSensorClient sensorClient;
        private bool userRequestedConnection;
        private long receivedFrameCount;
        private long parseErrorCount;

        public MainForm()
        {
            InitializeComponent();
            SetStatus("Disconnected", Color.Orange);
            AppendLog("Ready. Enter USR-W610 IP/Port and press Connect.");
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            userRequestedConnection = false;
            StopConnection();
            base.OnFormClosing(e);
        }

        private void InitializeComponent()
        {
            Text = "FPGateway TCP Sensor Receive Test";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(980, 720);
            Size = new Size(1160, 820);
            Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.Padding = new Padding(12);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            Controls.Add(root);

            root.Controls.Add(CreateConnectionPanel(), 0, 0);
            root.Controls.Add(CreateStatusPanel(), 0, 1);
            root.Controls.Add(CreateValuePanel(), 0, 2);
            root.Controls.Add(CreateReceivePanel(), 0, 3);
            root.Controls.Add(CreateLogPanel(), 0, 4);
        }

        private Control CreateConnectionPanel()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Top;
            panel.AutoSize = true;
            panel.ColumnCount = 8;
            panel.RowCount = 1;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170F));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90F));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            txtIp = new TextBox();
            txtIp.Dock = DockStyle.Fill;
            txtIp.Text = "192.168.0.7";

            txtPort = new TextBox();
            txtPort.Dock = DockStyle.Fill;
            txtPort.Text = DefaultPort.ToString();

            btnConnect = new Button();
            btnConnect.Text = "Connect";
            btnConnect.AutoSize = true;
            btnConnect.Click += BtnConnect_Click;

            btnDisconnect = new Button();
            btnDisconnect.Text = "Disconnect";
            btnDisconnect.AutoSize = true;
            btnDisconnect.Enabled = false;
            btnDisconnect.Click += BtnDisconnect_Click;

            chkAutoReconnect = new CheckBox();
            chkAutoReconnect.Text = "Auto Reconnect";
            chkAutoReconnect.AutoSize = true;
            chkAutoReconnect.Checked = true;

            panel.Controls.Add(CreateFieldLabel("IP"), 0, 0);
            panel.Controls.Add(txtIp, 1, 0);
            panel.Controls.Add(CreateFieldLabel("Port"), 2, 0);
            panel.Controls.Add(txtPort, 3, 0);
            panel.Controls.Add(btnConnect, 4, 0);
            panel.Controls.Add(btnDisconnect, 5, 0);
            panel.Controls.Add(chkAutoReconnect, 6, 0);

            return panel;
        }

        private Control CreateStatusPanel()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Top;
            panel.AutoSize = true;
            panel.ColumnCount = 4;
            panel.RowCount = 1;
            panel.Margin = new Padding(0, 10, 0, 0);
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180F));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            lblStatus = new Label();
            lblStatus.AutoSize = false;
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.TextAlign = ContentAlignment.MiddleCenter;
            lblStatus.BorderStyle = BorderStyle.FixedSingle;
            lblStatus.Font = new Font(Font, FontStyle.Bold);

            lblLastReceiveTime = new Label();
            lblLastReceiveTime.AutoSize = false;
            lblLastReceiveTime.Dock = DockStyle.Fill;
            lblLastReceiveTime.TextAlign = ContentAlignment.MiddleLeft;
            lblLastReceiveTime.Text = "-";

            panel.Controls.Add(CreateFieldLabel("Connection Status"), 0, 0);
            panel.Controls.Add(lblStatus, 1, 0);
            panel.Controls.Add(CreateFieldLabel("Last Receive Time"), 2, 0);
            panel.Controls.Add(lblLastReceiveTime, 3, 0);

            return panel;
        }

        private Control CreateValuePanel()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Top;
            panel.AutoSize = true;
            panel.ColumnCount = 10;
            panel.RowCount = 1;
            panel.Margin = new Padding(0, 10, 0, 0);

            for (int i = 0; i < panel.ColumnCount; i++)
            {
                panel.ColumnStyles.Add(i % 2 == 0
                    ? new ColumnStyle(SizeType.AutoSize)
                    : new ColumnStyle(SizeType.Percent, 20F));
            }

            lblCurrentRaw = CreateValueLabel();
            lblVoltageRaw = CreateValueLabel();
            lblGasFlowRaw = CreateValueLabel();
            lblFrameCount = CreateValueLabel();
            lblParseErrorCount = CreateValueLabel();

            panel.Controls.Add(CreateFieldLabel("Current Raw"), 0, 0);
            panel.Controls.Add(lblCurrentRaw, 1, 0);
            panel.Controls.Add(CreateFieldLabel("Voltage Raw"), 2, 0);
            panel.Controls.Add(lblVoltageRaw, 3, 0);
            panel.Controls.Add(CreateFieldLabel("Gas Flow Raw"), 4, 0);
            panel.Controls.Add(lblGasFlowRaw, 5, 0);
            panel.Controls.Add(CreateFieldLabel("RX Frames"), 6, 0);
            panel.Controls.Add(lblFrameCount, 7, 0);
            panel.Controls.Add(CreateFieldLabel("Parse Errors"), 8, 0);
            panel.Controls.Add(lblParseErrorCount, 9, 0);

            return panel;
        }

        private Control CreateReceivePanel()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.ColumnCount = 1;
            panel.RowCount = 4;
            panel.Margin = new Padding(0, 10, 0, 0);
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));

            txtRawReceived = CreateReadOnlyMultilineTextBox();
            txtParsedFrame = CreateReadOnlyMultilineTextBox();

            panel.Controls.Add(CreateSectionLabel("Raw Received Text"), 0, 0);
            panel.Controls.Add(txtRawReceived, 0, 1);
            panel.Controls.Add(CreateSectionLabel("Parsed Frame"), 0, 2);
            panel.Controls.Add(txtParsedFrame, 0, 3);

            return panel;
        }

        private Control CreateLogPanel()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.ColumnCount = 1;
            panel.RowCount = 2;
            panel.Margin = new Padding(0, 10, 0, 0);
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            txtLog = CreateReadOnlyMultilineTextBox();
            txtLog.WordWrap = false;
            txtLog.ScrollBars = ScrollBars.Both;

            panel.Controls.Add(CreateSectionLabel("Log (latest 1000 lines)"), 0, 0);
            panel.Controls.Add(txtLog, 0, 1);

            return panel;
        }

        private Label CreateFieldLabel(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Margin = new Padding(0, 4, 8, 4);
            return label;
        }

        private Label CreateSectionLabel(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.Font = new Font(Font, FontStyle.Bold);
            label.Margin = new Padding(0, 0, 0, 4);
            return label;
        }

        private Label CreateValueLabel()
        {
            Label label = new Label();
            label.AutoSize = false;
            label.Dock = DockStyle.Fill;
            label.Text = "0";
            label.TextAlign = ContentAlignment.MiddleCenter;
            label.BorderStyle = BorderStyle.FixedSingle;
            label.BackColor = Color.White;
            label.Margin = new Padding(0, 2, 12, 2);
            return label;
        }

        private TextBox CreateReadOnlyMultilineTextBox()
        {
            TextBox textBox = new TextBox();
            textBox.Dock = DockStyle.Fill;
            textBox.Multiline = true;
            textBox.ReadOnly = true;
            textBox.ScrollBars = ScrollBars.Vertical;
            textBox.Font = new Font("Consolas", 10F, FontStyle.Regular, GraphicsUnit.Point);
            return textBox;
        }

        private void BtnConnect_Click(object sender, EventArgs e)
        {
            string host;
            int port;

            if (!TryReadEndpoint(out host, out port))
            {
                return;
            }

            lock (stateLock)
            {
                if (connectionCts != null)
                {
                    AppendLog("Connect ignored because a connection loop is already running.");
                    return;
                }

                userRequestedConnection = true;
                connectionCts = new CancellationTokenSource();
                connectionTask = Task.Run(() => ConnectionLoopAsync(host, port, connectionCts.Token));
            }

            SetConnectionControls(true);
            AppendLog($"CONNECT REQUEST: {host}:{port}, AutoReconnect={chkAutoReconnect.Checked}");
        }

        private void BtnDisconnect_Click(object sender, EventArgs e)
        {
            userRequestedConnection = false;
            AppendLog("DISCONNECT REQUEST");
            StopConnection();
        }

        private bool TryReadEndpoint(out string host, out int port)
        {
            host = txtIp.Text.Trim();
            port = 0;

            if (string.IsNullOrWhiteSpace(host))
            {
                MessageBox.Show("IP address is required.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            IPAddress ignoredIpAddress;
            if (!IPAddress.TryParse(host, out ignoredIpAddress))
            {
                MessageBox.Show("IP address format is invalid.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (!int.TryParse(txtPort.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                MessageBox.Show("Port must be a number from 1 to 65535.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private async Task ConnectionLoopAsync(string host, int port, CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    sensorClient = CreateSensorClient();

                    try
                    {
                        SetStatusSafe("Connecting", Color.Khaki);
                        AppendLogSafe($"CONNECTING: {host}:{port}");
                        await sensorClient.ConnectAndReadAsync(host, port, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        AppendLogSafe("ERROR: TCP connection/read failed - " + ex.Message);
                    }
                    finally
                    {
                        if (sensorClient != null)
                        {
                            sensorClient.Dispose();
                            sensorClient = null;
                        }
                    }

                    if (!ShouldReconnect())
                    {
                        break;
                    }

                    SetStatusSafe("Reconnect Wait", Color.Khaki);
                    AppendLogSafe($"RECONNECT WAIT: {ReconnectDelayMilliseconds} ms");
                    await Task.Delay(ReconnectDelayMilliseconds, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Normal path when the user presses Disconnect or closes the form.
            }
            finally
            {
                lock (stateLock)
                {
                    if (connectionCts != null)
                    {
                        connectionCts.Dispose();
                        connectionCts = null;
                    }

                    connectionTask = null;
                }

                SetStatusSafe("Disconnected", Color.Orange);
                SetConnectionControlsSafe(false);
            }
        }

        private TcpSensorClient CreateSensorClient()
        {
            TcpSensorClient client = new TcpSensorClient();
            client.Connected += SensorClient_Connected;
            client.Disconnected += SensorClient_Disconnected;
            client.RawTextReceived += SensorClient_RawTextReceived;
            client.ErrorOccurred += SensorClient_ErrorOccurred;
            return client;
        }

        private void SensorClient_Connected(object sender, EventArgs e)
        {
            SetStatusSafe("Connected", Color.LightGreen);
            AppendLogSafe("CONNECTED");
        }

        private void SensorClient_Disconnected(object sender, EventArgs e)
        {
            SetStatusSafe("Disconnected", Color.Orange);
            AppendLogSafe("DISCONNECTED");
        }

        private void SensorClient_RawTextReceived(object sender, string rawText)
        {
            ProcessRawText(rawText);
        }

        private void SensorClient_ErrorOccurred(object sender, string message)
        {
            AppendLogSafe("ERROR: " + message);
        }

        private void StopConnection()
        {
            CancellationTokenSource ctsToCancel;
            TcpSensorClient clientToClose;

            lock (stateLock)
            {
                ctsToCancel = connectionCts;
                clientToClose = sensorClient;
            }

            if (ctsToCancel != null)
            {
                ctsToCancel.Cancel();
            }

            if (clientToClose != null)
            {
                clientToClose.Close();
            }

            if (connectionTask == null)
            {
                SetStatus("Disconnected", Color.Orange);
                SetConnectionControls(false);
            }
        }

        private bool ShouldReconnect()
        {
            if (!userRequestedConnection)
            {
                return false;
            }

            return GetAutoReconnectChecked();
        }

        private bool GetAutoReconnectChecked()
        {
            if (chkAutoReconnect.InvokeRequired)
            {
                return (bool)chkAutoReconnect.Invoke(new Func<bool>(GetAutoReconnectChecked));
            }

            return chkAutoReconnect.Checked;
        }

        private void ProcessRawText(string rawText)
        {
            if (rawText == null)
            {
                return;
            }

            RunOnUiThread(delegate
            {
                string escapedRawText = EscapeForDisplay(rawText);
                txtRawReceived.Text = escapedRawText;
                lblLastReceiveTime.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                AppendLog("RAW: " + escapedRawText);
            });

            lock (receiveBuffer)
            {
                receiveBuffer.Append(rawText);

                // Prevent unbounded memory growth if the delimiter is lost because of noise or wiring issues.
                if (receiveBuffer.Length > MaxReceiveBufferLength)
                {
                    receiveBuffer.Clear();
                    RegisterParseError("Receive buffer exceeded limit before '#'. Buffer was cleared.");
                    return;
                }

                ExtractFramesFromBuffer();
            }
        }

        private void ExtractFramesFromBuffer()
        {
            while (true)
            {
                int frameEndIndex = IndexOf(receiveBuffer, '#');
                if (frameEndIndex < 0)
                {
                    return;
                }

                string payload = receiveBuffer.ToString(0, frameEndIndex);
                receiveBuffer.Remove(0, frameEndIndex + 1);
                ProcessFrame(payload);
            }
        }

        private void ProcessFrame(string payload)
        {
            SensorFrame frame;
            string parseError;

            RunOnUiThread(delegate
            {
                txtParsedFrame.Text = payload + "#";
            });

            if (!SensorFrameParser.TryParse(payload, out frame, out parseError))
            {
                RegisterParseError($"PARSE ERROR: {parseError} Frame='{EscapeForDisplay(payload)}#'");
                return;
            }

            receivedFrameCount++;

            RunOnUiThread(delegate
            {
                lblCurrentRaw.Text = frame.CurrentRaw.ToString();
                lblVoltageRaw.Text = frame.VoltageRaw.ToString();
                lblGasFlowRaw.Text = frame.GasFlowRaw.ToString();
                lblFrameCount.Text = receivedFrameCount.ToString();
            });

            AppendLogSafe(
                $"PARSE OK: CurrentRaw={frame.CurrentRaw}, VoltageRaw={frame.VoltageRaw}, GasFlowRaw={frame.GasFlowRaw}, Ignored={frame.IgnoredRaw}");
        }

        private void RegisterParseError(string message)
        {
            parseErrorCount++;

            RunOnUiThread(delegate
            {
                lblParseErrorCount.Text = parseErrorCount.ToString();
                AppendLog(message);
            });
        }

        private int IndexOf(StringBuilder builder, char value)
        {
            for (int i = 0; i < builder.Length; i++)
            {
                if (builder[i] == value)
                {
                    return i;
                }
            }

            return -1;
        }

        private void SetStatusSafe(string text, Color color)
        {
            RunOnUiThread(delegate
            {
                SetStatus(text, color);
            });
        }

        private void SetStatus(string text, Color color)
        {
            lblStatus.Text = text;
            lblStatus.BackColor = color;
        }

        private void SetConnectionControlsSafe(bool connecting)
        {
            RunOnUiThread(delegate
            {
                SetConnectionControls(connecting);
            });
        }

        private void SetConnectionControls(bool connecting)
        {
            txtIp.Enabled = !connecting;
            txtPort.Enabled = !connecting;
            btnConnect.Enabled = !connecting;
            btnDisconnect.Enabled = connecting;
        }

        private void AppendLogSafe(string message)
        {
            RunOnUiThread(delegate
            {
                AppendLog(message);
            });
        }

        private void AppendLog(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff") + " " + message;

            logLines.Enqueue(line);
            while (logLines.Count > MaxLogLines)
            {
                logLines.Dequeue();
            }

            txtLog.Lines = logLines.ToArray();
            txtLog.SelectionStart = txtLog.TextLength;
            txtLog.ScrollToCaret();
        }

        private string EscapeForDisplay(string text)
        {
            if (text == null)
            {
                return string.Empty;
            }

            return text
                .Replace("\r", "\\r")
                .Replace("\n", "\\n")
                .Replace("\t", "\\t");
        }

        private void RunOnUiThread(Action action)
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(action);
                }
                catch (InvalidOperationException)
                {
                    // The form is closing while the background TCP task is winding down.
                }

                return;
            }

            action();
        }
    }
}

