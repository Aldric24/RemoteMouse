using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Net;
using System.Net.Sockets;

namespace RemoteMouse_Server
{/// <summary>
 /// Listens for a TCP connection from the phone.
 /// Reads commands line by line and dispatches them to MouseController.
 /// Only one client can be connected at a time.
 /// </summary>
    internal class TcpCommandServer
    {
        private readonly int _port;
        private TcpListener? _listener;
        private Thread? _listenThread;
        private bool _running;

        // Fired when a client connects or disconnects — TrayApp will
        // use this to update the tray icon status text
        public event Action<bool>? ConnectionChanged;

        public TcpCommandServer(int port)
        {
            _port = port;
        }

        /// <summary>
        /// Starts the TCP listener on a background thread.
        /// We use a raw Thread instead of Task here because we want
        /// it completely separate from the UI thread with no async overhead.
        /// </summary>
        public void Start()
        {
            _running = true;
            _listenThread = new Thread(ListenLoop)
            {
                IsBackground = true, // dies automatically when app exits
                Name = "TCP-Listen"
            };
            _listenThread.Start();
        }

        public void Stop()
        {
            _running = false;
            _listener?.Stop();
        }

        /// <summary>
        /// Main loop — waits for a client, handles it, then waits again.
        /// If the client disconnects we loop back and wait for the next one.
        /// </summary>
        private void ListenLoop()
        {
            _listener = new TcpListener(IPAddress.Any, _port);
            _listener.Start();

            while (_running)
            {
                try
                {
                    // Blocks here until a phone connects
                    TcpClient client = _listener.AcceptTcpClient();
                    ConnectionChanged?.Invoke(true);

                    // Handle this client — blocks until they disconnect
                    HandleClient(client);
                    ConnectionChanged?.Invoke(false);
                }
                catch (SocketException)
                {
                    // Listener was stopped (app exit) — just break out
                    break;
                }
            }
        }

        /// <summary>
        /// Reads lines from the connected client and parses each command.
        /// Runs until the client disconnects or an error occurs.
        /// </summary>
        private void HandleClient(TcpClient client)
        {
            try
            {
                using (client)
                using (var reader = new StreamReader(client.GetStream()))
                {
                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        ParseAndExecute(line);
                    }
                }
            }
            catch (IOException)
            {
                // Client disconnected abruptly — not a crash, just exit cleanly
            }
            catch (SocketException)
            {
                // Network error — same, exit cleanly
            }
        }

        /// <summary>
        /// Parses a command string and calls the right MouseController method.
        /// Commands look like:
        ///   MOVE 12 -5
        ///   CLICK LEFT
        ///   CLICK RIGHT
        ///   SCROLL 3
        /// </summary>
        private void ParseAndExecute(string line)
        {
            // Split on spaces, ignore empty entries
            var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;

            switch (parts[0].ToUpper())
            {
                case "MOVE" when parts.Length == 3:
                    if (int.TryParse(parts[1], out int dx) &&
                        int.TryParse(parts[2], out int dy))
                    {
                        MouseController.AddVelocity(dx, dy);  // ← changed from Move
                    }
                    break;

                case "CLICK" when parts.Length == 2:
                    bool isRight = parts[1].ToUpper() == "RIGHT";
                    MouseController.Click(isRight);
                    break;

                case "SCROLL" when parts.Length == 2:
                    if (int.TryParse(parts[1], out int delta))
                    {
                        MouseController.Scroll(delta);
                    }
                    break;


                // Unknown command — silently ignore, don't crash
                default:
                    break;
            }
        }
    }
}
