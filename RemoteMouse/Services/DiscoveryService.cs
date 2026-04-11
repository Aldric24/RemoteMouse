using RemoteMouse.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace RemoteMouse.Services
{
    /// <summary>
    /// Listens for UDP broadcast packets from the server.
    /// When it hears the beacon it extracts the sender's IP
    /// and fires the ServerDiscovered event.
    /// </summary>
    public class DiscoveryService
    {
        private const int UdpPort = 5001;
        private const string BeaconMessage = "REMOTEMOUSE_SERVER";

        private UdpClient? _udpClient;
        private bool _listening;

        // DiscoveryPage subscribes to this to know when a server is found
        public event Action<ServerInfo>? ServerDiscovered;
        public event Action<string>? ServerLost;

        /// <summary>
        /// Starts listening for beacons on a background thread.
        /// Fires ServerDiscovered with the server's IP when found.
        /// </summary>
        public void StartListening()
        {
            if (_listening) return;
            _listening = true;

            Thread listenThread = new Thread(ListenLoop)
            {
                IsBackground = true,
                Name = "UDP-Discovery"
            };
            listenThread.Start();
        }

        public void StopListening()
        {
            _listening = false;
            _udpClient?.Close();
        }

        private void ListenLoop()
        {
            try
            {
                _udpClient = new UdpClient(UdpPort);
                _udpClient.Client.SetSocketOption(
                    SocketOptionLevel.Socket,
                    SocketOptionName.ReuseAddress,
                    true);

                while (_listening)
                {
                    var sender = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _udpClient.Receive(ref sender);
                    string message = Encoding.UTF8.GetString(data);
                    string senderIp = sender.Address.ToString();

                    if (message.StartsWith("REMOTEMOUSE_SERVER:"))
                    {
                        string pcName = message.Split(':')[1];
                        var server = new ServerInfo(senderIp, pcName);

                        MainThread.BeginInvokeOnMainThread(() =>
                            ServerDiscovered?.Invoke(server));
                    }
                    else if (message == "REMOTEMOUSE_SERVER_GOODBYE")
                    {
                        MainThread.BeginInvokeOnMainThread(() =>
                            ServerLost?.Invoke(senderIp));
                    }
                }
            }
            catch { }

        }

    }
}
