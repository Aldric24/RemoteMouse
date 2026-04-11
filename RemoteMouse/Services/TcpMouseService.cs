using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;

namespace RemoteMouse.Services
{
    public class TcpMouseService
    {
        private const int TcpPort = 5000;

        private TcpClient? _client;
        private NetworkStream? _stream;
        private bool _connected;
        private string? _lastIp;
private const int MaxRetries = 3;
private const int RetryDelayMs = 2000;
        // Thread-safe queue — touch thread enqueues, send thread dequeues
        private readonly ConcurrentQueue<string> _sendQueue = new();
        private Thread? _sendThread;

        public bool IsConnected => _connected;
        public event Action? Disconnected;
        public string? LastIp => _lastIp;

        public async Task<bool> ConnectAsync(string ip)
        {
            try
            {
                _client = new TcpClient();
                var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await _client.ConnectAsync(ip, TcpPort, cts.Token);

                // Disable Nagle algorithm — sends packets immediately
                // instead of buffering small packets together
                _client.NoDelay = true;
                _lastIp = ip;
                _stream = _client.GetStream();
                _connected = true;

                // Start the dedicated send thread
                _sendThread = new Thread(SendLoop)
                {
                    IsBackground = true,
                    Name = "TCP-Send",
                    Priority = ThreadPriority.AboveNormal
                };
                _sendThread.Start();

                _ = MonitorConnectionAsync();
                return true;
            }
            catch
            {
                _connected = false;
                return false;
            }
        }

        /// <summary>
        /// Dedicated send loop — runs on its own thread, drains the queue
        /// as fast as the network allows with no async overhead.
        /// </summary>
        private void SendLoop()
        {
            // 120Hz = one frame every 8.33ms
            const double targetFrameMs = 1000.0 / 120.0;
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            double nextFrameTime = 0;

            while (_connected)
            {
                double now = stopwatch.Elapsed.TotalMilliseconds;

                if (now >= nextFrameTime)
                {
                    nextFrameTime = now + targetFrameMs;

                    if (_sendQueue.TryDequeue(out string? command))
                    {
                        try
                        {
                            var data = Encoding.UTF8.GetBytes(command + "\n");
                            _stream?.Write(data, 0, data.Length);
                        }
                        catch
                        {
                            _connected = false;
                            MainThread.BeginInvokeOnMainThread(() => Disconnected?.Invoke());
                            break;
                        }
                    }
                }
                else
                {
                    // Spin wait for sub-millisecond precision
                    // Thread.Sleep is too imprecise for 8ms targets
                    Thread.SpinWait(10);
                }
            }
        }

        public void Disconnect()
        {
            _connected = false;
            _stream?.Close();
            _client?.Close();
        }

        /// <summary>
        /// Enqueue a move command — drops oldest move if queue is backing up
        /// to prevent lag accumulation during fast movement.
        /// </summary>
        public void SendMove(int dx, int dy)
        {
            // If queue is backing up, clear old move commands
            // We only care about the latest position delta
            if (_sendQueue.Count > 3)
            {
                while (_sendQueue.TryDequeue(out _)) { }
            }
            _sendQueue.Enqueue($"MOVE {dx} {dy}");
        }

        public void SendClick(bool rightClick = false)
            => _sendQueue.Enqueue(rightClick ? "CLICK RIGHT" : "CLICK LEFT");

        public void SendScroll(int delta)
            => _sendQueue.Enqueue($"SCROLL {delta}");
        public async Task<bool> TryReconnectAsync(Action<int, int> onAttempt)
        {
            if (_lastIp == null) return false;

            for (int i = 1; i <= MaxRetries; i++)
            {
                onAttempt(i, MaxRetries);
                Debug.WriteLine("hello");
                // Clean up old connection first
                _stream?.Close();
                _client?.Close();
                _connected = false;

                 bool success = await ConnectAsync(_lastIp);
                if (success) return true;

                if (i < MaxRetries)
                    await Task.Delay(RetryDelayMs);
                Debug.WriteLine("hello");
            }

            return false;
        }
        private async Task MonitorConnectionAsync()
        {
            try
            {
                var buffer = new byte[1];
                while (_connected)
                {
                    int bytesRead = await _stream!.ReadAsync(buffer);
                    if (bytesRead == 0)
                    {
                        _connected = false;
                        MainThread.BeginInvokeOnMainThread(() => Disconnected?.Invoke());
                        break;
                    }
                }
            }
            catch
            {
                if (_connected)
                {
                    _connected = false;
                    MainThread.BeginInvokeOnMainThread(() => Disconnected?.Invoke());
                }
            }
        }
    }
}