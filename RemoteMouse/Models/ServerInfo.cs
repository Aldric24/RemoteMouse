using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RemoteMouse.Models
{
    public class ServerInfo
    {
        public string IpAddress { get; set; }
        public string PCName { get; set; }

        public ServerInfo(string ipAddress, string pcName)
        {
            IpAddress = ipAddress;
            PCName = pcName;
        }
    }
}
