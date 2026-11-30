using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace ProxySwitch
{
    internal sealed class ProxyEndpoint
    {
        internal string Address { get; private set; }
        internal int Port { get; private set; }
        internal string Server { get; private set; }

        private ProxyEndpoint(IPAddress address, int port)
        {
            Address = address.ToString();
            Port = port;
            string host = address.AddressFamily == AddressFamily.InterNetworkV6 ? "[" + Address + "]" : Address;
            Server = host + ":" + Port.ToString(CultureInfo.InvariantCulture);
        }

        internal static bool TryCreate(string addressText, string portText, out ProxyEndpoint endpoint)
        {
            endpoint = null;
            string host = (addressText ?? String.Empty).Trim();
            IPAddress address;
            int port;
            if (!IPAddress.TryParse(host, out address) ||
                !Int32.TryParse((portText ?? String.Empty).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) ||
                port < 1 || port > 65535)
                return false;

            if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) ||
                (address.AddressFamily == AddressFamily.InterNetwork && host != address.ToString()))
                return false;

            endpoint = new ProxyEndpoint(address, port);
            return true;
        }
    }
}
