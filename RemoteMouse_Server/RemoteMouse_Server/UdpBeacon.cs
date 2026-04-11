using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace RemoteMouse_Server
{
    /// <summary>
    /// Broadcasts a UDP packet every second so the phone can
    /// find this PC on the local network without needing an IP address.
    /// </summary>
    internal class UdpBeacon
    {
        private readonly int _port;
        private readonly string _message;
        private Thread? _beaconThread;
        private bool _running;

        public UdpBeacon(int port, string message)
        {
            _port = port;
            _message = message;
        }

        public void Start()
        {
            _running = true;
            _beaconThread = new Thread(BeaconLoop)
            {
                IsBackground = true,
                Name = "UDP-Beacon"
            };
            _beaconThread.Start();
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
        public void Stop()
        {
            _running = false;
        }

        /// <summary>
        /// Sends a broadcast packet every second.
        /// IPAddress.Broadcast (255.255.255.255) reaches all devices
        /// on the same local network segment.
        /// </summary>
        private void BeaconLoop()
        {
            using var udp = new UdpClient();

            // Allow sending to broadcast address
            udp.EnableBroadcast = true;

            var endpoint = new IPEndPoint(IPAddress.Broadcast, _port);
            var data = Encoding.UTF8.GetBytes(_message);

            while (_running)
            {
                try
                {
                    udp.Send(data, data.Length, endpoint);
                }
                catch
                {
                    // Network hiccup — just try again next second
                }

                Thread.Sleep(1000);
            }
        }
    }
}
