using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace RemoteMouse_Server
{
    internal class TrayApp : ApplicationContext
    {
        public static TrayApp? Instance { get; private set; }
        private readonly NotifyIcon _trayIcon = null!;
        private readonly TcpCommandServer _tcpServer = null!;
        private readonly UdpBeacon _udpBeacon = null!;


        // These match what the phone listens/connects on
        private const int TcpPort = 5000;
        private const int UdpPort = 5001;
        private static readonly string BeaconMessage = $"REMOTEMOUSE_SERVER:{Environment.MachineName}";

        private readonly ToolStripMenuItem _statusItem = null!;
        private static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "remotemouse_startup.txt");
        public TrayApp()
        {
            Instance = this;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            try
            {
                File.AppendAllText(LogPath, "TrayApp constructor started\n");

                // ── Build the right-click tray menu ───────────────────
                _statusItem = new ToolStripMenuItem("Waiting for connection...")
                {
                    Enabled = false
                };

                File.AppendAllText(LogPath, "Status item created\n");

                var exitItem = new ToolStripMenuItem("Exit");
                exitItem.Click += (s, e) => ExitApp();

                var autoStartItem = new ToolStripMenuItem("Disable Autostart");
                autoStartItem.Click += (s, e) =>
                {
                    using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", writable: true);
                    key?.DeleteValue("RemoteMouse", throwOnMissingValue: false);
                    autoStartItem.Enabled = false;
                    autoStartItem.Text = "Autostart disabled";
                };

                var contextMenu = new ContextMenuStrip();
                contextMenu.Items.Add(_statusItem);
                contextMenu.Items.Add(new ToolStripSeparator());
                contextMenu.Items.Add(autoStartItem);
                contextMenu.Items.Add(new ToolStripSeparator());
                contextMenu.Items.Add(exitItem);

                File.AppendAllText(LogPath, "Context menu built\n");

                // ── Build the tray icon ───────────────────────────────
                _trayIcon = new NotifyIcon
                {
                    Icon = SystemIcons.Application,
                    Text = "RemoteMouse Server",
                    ContextMenuStrip = contextMenu,
                    Visible = true
                };

                File.AppendAllText(LogPath, "Tray icon created\n");

                // ── Start services ────────────────────────────────────
                MouseController.Start();
                File.AppendAllText(LogPath, "MouseController started\n");

                _tcpServer = new TcpCommandServer(TcpPort);
                _tcpServer.ConnectionChanged += OnConnectionChanged;
                _tcpServer.Start();
                File.AppendAllText(LogPath, "TCP server started\n");

                _udpBeacon = new UdpBeacon(UdpPort, BeaconMessage);
                _udpBeacon.Start();
                File.AppendAllText(LogPath, "UDP beacon started\n");

                RegisterAutoStart();
                File.AppendAllText(LogPath, "Autostart registered\n");

                File.AppendAllText(LogPath, "TrayApp constructor completed successfully\n");
            }
            catch (Exception ex)
            {
                File.AppendAllText(LogPath, $"TrayApp FAILED: {ex}\n");
            }
        }

        /// <summary>
        /// Called from the TCP server background thread when a phone
        /// connects or disconnects. Must marshal back to UI thread
        /// to safely update the tray menu.
        /// </summary>
        private void OnConnectionChanged(bool connected)
        {

            // control.Invoke — this works even before the handle is created
            if (_trayIcon.ContextMenuStrip?.IsHandleCreated == true)
            {
                _trayIcon.ContextMenuStrip.Invoke(() =>
                {
                    _statusItem.Text = connected
                        ? "Connected ✓"
                        : "Waiting for connection...";
                });
            }
            else
            {
                // Handle not created yet — update directly on this thread
                // since no UI operations are actually happening yet
                _statusItem.Text = connected
                    ? "Connected ✓"
                    : "Waiting for connection...";
            }
        }
        private static void RegisterAutoStart()
        {
            const string appName = "RemoteMouse";
            string exePath = Application.ExecutablePath;

            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", writable: true);

            if (key?.GetValue(appName) == null)
                key?.SetValue(appName, $"\"{exePath}\"");
        }
        private void ExitApp()
        {
            // Broadcast goodbye so clients remove us from their list
            _udpBeacon.SendGoodbye();

            _tcpServer.Stop();
            _udpBeacon.Stop();
            MouseController.Stop();
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _trayIcon.Visible = false;
            Application.Exit();
        }
        public void SendGoodbye()
        {
            try
            {
                using var udp = new UdpClient();
                udp.EnableBroadcast = true;
                var endpoint = new IPEndPoint(IPAddress.Broadcast, _port);
                var data = Encoding.UTF8.GetBytes("REMOTEMOUSE_GOODBYE");
                udp.Send(data, data.Length, endpoint);
            }
            catch { }
        }
        // Clean up if the context is disposed by WinForms
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _trayIcon.Dispose();
            }
            base.Dispose(disposing);
        }
        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            File.AppendAllText(LogPath, $"Power mode changed: {e.Mode} at {DateTime.Now}\n");

            switch (e.Mode)
            {
                case PowerModes.Suspend:
                    // Machine going to sleep — stop services cleanly
                    File.AppendAllText(LogPath, "Suspending services...\n");
                    _tcpServer.Stop();
                    _udpBeacon.Stop();
                    break;

                case PowerModes.Resume:
                    // Machine waking up — wait for network to come back then restart
                    File.AppendAllText(LogPath, "Resuming services...\n");
                    Task.Delay(3000).ContinueWith(_ => RestartServices());
                    break;
            }
        }

        private void RestartServices()
        {
            try
            {
                File.AppendAllText(LogPath, "Restarting services after resume...\n");

                _tcpServer.Stop();
                _udpBeacon.Stop();

                // Give sockets time to fully close
                Thread.Sleep(1000);

                _tcpServer.Start();
                _udpBeacon.Start();

                File.AppendAllText(LogPath, "Services restarted successfully\n");

                // Update tray status
                OnConnectionChanged(false);
            }
            catch (Exception ex)
            {
                File.AppendAllText(LogPath, $"RestartServices FAILED: {ex}\n");
            }
        }
    }
}
