using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FPGatewayTcpSensorTest
{
    /// <summary>
    /// Lightweight TCP client dedicated to reading ASCII sensor data from the USR-W610.
    /// Reconnect policy is owned by MainForm so the UI option can be changed without recreating this class.
    /// </summary>
    internal sealed class TcpSensorClient : IDisposable
    {
        private readonly object syncRoot = new object();
        private TcpClient tcpClient;

        public event EventHandler Connected;

        public event EventHandler Disconnected;

        public event EventHandler<string> RawTextReceived;

        public event EventHandler<string> ErrorOccurred;

        public async Task ConnectAndReadAsync(string host, int port, CancellationToken cancellationToken)
        {
            TcpClient localClient = new TcpClient();

            lock (syncRoot)
            {
                tcpClient = localClient;
            }

            try
            {
                await localClient.ConnectAsync(host, port).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                OnConnected();

                await ReadLoopAsync(localClient, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                CloseClient(localClient);
                OnDisconnected();
            }
        }

        public void Close()
        {
            TcpClient clientToClose;

            lock (syncRoot)
            {
                clientToClose = tcpClient;
                tcpClient = null;
            }

            CloseClient(clientToClose);
        }

        public void Dispose()
        {
            Close();
        }

        private async Task ReadLoopAsync(TcpClient client, CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[1024];
            NetworkStream stream = client.GetStream();

            while (!cancellationToken.IsCancellationRequested)
            {
                int readCount = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                if (readCount == 0)
                {
                    OnErrorOccurred("Remote side closed the TCP connection.");
                    return;
                }

                // The sensor protocol is ASCII digits, commas, and '#'. Replacement is acceptable for noise checks.
                string rawText = Encoding.ASCII.GetString(buffer, 0, readCount);
                OnRawTextReceived(rawText);
            }
        }

        private void CloseClient(TcpClient client)
        {
            if (client == null)
            {
                return;
            }

            try
            {
                client.Close();
            }
            catch (SocketException ex)
            {
                OnErrorOccurred("Socket close failed: " + ex.Message);
            }
            catch (ObjectDisposedException)
            {
                // The close path can race with Disconnect; already disposed is a valid terminal state.
            }
        }

        private void OnConnected()
        {
            EventHandler handler = Connected;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void OnDisconnected()
        {
            EventHandler handler = Disconnected;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void OnRawTextReceived(string rawText)
        {
            EventHandler<string> handler = RawTextReceived;
            if (handler != null)
            {
                handler(this, rawText);
            }
        }

        private void OnErrorOccurred(string message)
        {
            EventHandler<string> handler = ErrorOccurred;
            if (handler != null)
            {
                handler(this, message);
            }
        }
    }
}

