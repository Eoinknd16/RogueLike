using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>
    /// Sixteen letters and numbers that are where a game is: the host's address on the internet, their address at home
    /// and the port, packed up. There's no server keeping track of games, so anybody with the code knows the address.
    /// </summary>
    public static class RoomCode
    {
        const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // no I, O, 0 or 1: they look like each other
        const int Long = 16, Bytes = 10;

        /// <summary>Like ABCD-EFGH-JKLM-NPQR. Null if those aren't addresses.</summary>
        public static string Make(string outside, string home, int port)
        {
            if (!Four(outside, out var o) || !Four(home, out var h)) return null;
            var b = new byte[Bytes];
            Array.Copy(o, 0, b, 0, 4);
            Array.Copy(h, 0, b, 4, 4);
            (b[8], b[9]) = ((byte)(port >> 8), (byte)port);
            var s = new StringBuilder();
            int held = 0, bits = 0;
            foreach (byte v in b)
            {
                held = held << 8 | v;
                for (bits += 8; bits >= 5; bits -= 5) s.Append(Letters[held >> bits - 5 & 31]);
                held &= (1 << bits) - 1;
            }
            for (int i = 12; i > 0; i -= 4) s.Insert(i, '-');
            return s.ToString();
        }

        /// <summary>Makes sense of one however it's typed: small letters, spaces, no dashes.</summary>
        public static bool TryRead(string typed, out string outside, out string home, out int port)
        {
            (outside, home, port) = (null, null, 0);
            var b = new byte[Bytes];
            int held = 0, bits = 0, n = 0, letters = 0;
            foreach (char c in (typed ?? "").ToUpperInvariant())
            {
                if (c == '-' || char.IsWhiteSpace(c)) continue;
                int v = Letters.IndexOf(c);
                if (v < 0 || ++letters > Long) return false;
                held = held << 5 | v;
                bits += 5;
                if (bits < 8) continue;
                b[n++] = (byte)(held >> (bits -= 8));
                held &= (1 << bits) - 1;
            }
            if (letters != Long) return false;
            outside = $"{b[0]}.{b[1]}.{b[2]}.{b[3]}";
            home = $"{b[4]}.{b[5]}.{b[6]}.{b[7]}";
            port = b[8] << 8 | b[9];
            return port > 0;
        }

        static bool Four(string address, out byte[] bytes)
        {
            bytes = IPAddress.TryParse(address ?? "", out var ip) && ip.AddressFamily == AddressFamily.InterNetwork ? ip.GetAddressBytes() : null;
            return bytes != null;
        }
    }

    /// <summary>
    /// Finds out where this house is on the internet, and asks its router to let friends in while a game's open. All of it
    /// happens off to one side, because it can take seconds. Anything it opened it shuts again; it never touches a
    /// way in that was there already.
    /// </summary>
    public sealed class FrontDoor
    {
        public enum How
        {
            /// <summary>Still finding out.</summary>
            Asking,
            /// <summary>The router's letting friends in: it was asked to, or it already was.</summary>
            Open,
            /// <summary>The router won't say, or won't do it. It may have been set up by hand.</summary>
            Unsure,
            /// <summary>No internet. Only this house.</summary>
            HomeOnly,
        }

        readonly int port, hours;
        readonly string home;
        volatile bool shut;
        string control, service;   // set only while there's something of ours to take down
        readonly object door = new();

        public How State { get; private set; } = How.Asking;
        /// <summary>For friends. Null while it's asking.</summary>
        public string Code { get; private set; }

        /// <param name="homeAddress">This machine's, on its own network.</param>
        /// <param name="leaseHours">The router forgets by itself after this long, in case the game never gets to say.</param>
        public FrontDoor(string homeAddress, int port, int leaseHours)
        {
            (home, this.port, hours) = (homeAddress, port, leaseHours);
            Task.Run(Ask);
        }

        void Ask()
        {
            try
            {
                string outside = Outside();
                bool open = Router.LetIn(home, port, hours, out string c, out string s, out bool ours);
                lock (door) if (ours) (control, service) = (c, s);
                Code = RoomCode.Make(outside ?? home, home, port);
                State = outside == null ? How.HomeOnly : open ? How.Open : How.Unsure;
                if (shut) Shut();
            }
            catch (Exception e)
            {
                // It's only the convenience that's lost: the addresses still work.
                Debug.LogWarning("Co-op: couldn't ask the router. " + e.Message);
                Code = RoomCode.Make(home, home, port);
                State = How.HomeOnly;
            }
        }

        public void Shut()
        {
            shut = true;
            string c, s;
            lock (door) { (c, s) = (control, service); (control, service) = (null, null); }
            if (c != null) Task.Run(() => Router.ShutOut(port, c, s));
        }

        /// <summary>This house's address on the internet, or null. Asks a site that does nothing but say it. Takes seconds.</summary>
        public static string Outside()
        {
            foreach (string url in new[] { "https://api.ipify.org", "https://checkip.amazonaws.com", "https://ipv4.icanhazip.com" })
            {
                try
                {
                    string said = Web.Get(url).Trim();
                    if (IPAddress.TryParse(said, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork) return said;
                }
                catch (Exception e) when (e is WebException or IOException) { }
            }
            return null;
        }

        /// <summary>Which of a room's two addresses to knock at: the one at home, if this is the same house.</summary>
        public static Task<string> Way(string outside, string home) => Task.Run(() => outside == home || Outside() == outside ? home : outside);
    }

    static class Web
    {
        const int Patience = 3500;   // milliseconds

        public static string Get(string url)
        {
            var ask = (HttpWebRequest)WebRequest.Create(url);
            (ask.Timeout, ask.ReadWriteTimeout, ask.UserAgent) = (Patience, Patience, "LivingArsenal");
            using var answer = ask.GetResponse();
            using var read = new StreamReader(answer.GetResponseStream());
            return read.ReadToEnd();
        }

        /// <summary>Asks a router to do something. Null if it wouldn't.</summary>
        public static string Order(string control, string service, string what, string details)
        {
            byte[] body = Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">"
                + $"<s:Body><u:{what} xmlns:u=\"{service}\">{details}</u:{what}></s:Body></s:Envelope>");
            var ask = (HttpWebRequest)WebRequest.Create(control);
            (ask.Method, ask.Timeout, ask.ReadWriteTimeout, ask.ContentType, ask.ContentLength) = ("POST", Patience, Patience, "text/xml; charset=\"utf-8\"", body.Length);
            ask.Headers.Add("SOAPACTION", $"\"{service}#{what}\"");
            try
            {
                using (var write = ask.GetRequestStream()) write.Write(body, 0, body.Length);
                using var answer = ask.GetResponse();
                using var read = new StreamReader(answer.GetResponseStream());
                return read.ReadToEnd();
            }
            catch (WebException) { return null; }
        }
    }

    /// <summary>Just enough UPnP to ask a home router to send one port to this machine.</summary>
    static class Router
    {
        const string Called = "Living Arsenal";

        /// <param name="ours">It's open because we asked, so it's ours to shut.</param>
        public static bool LetIn(string home, int port, int hours, out string control, out string service, out bool ours)
        {
            (control, service, ours) = (null, null, false);
            try
            {
                string about = Find(home);
                if (about == null) return false;
                foreach (Match m in Regex.Matches(Web.Get(about), "<service>(.*?)</service>", RegexOptions.Singleline))
                {
                    string kind = Inside(m.Groups[1].Value, "serviceType"), at = Inside(m.Groups[1].Value, "controlURL");
                    if (kind == null || at == null || !kind.Contains("WANIPConnection") && !kind.Contains("WANPPPConnection")) continue;
                    string url = new Uri(new Uri(about), at).ToString(), which = $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{port}</NewExternalPort><NewProtocol>UDP</NewProtocol>";
                    // Somebody may have opened it by hand. That's theirs, and it stays.
                    if (Web.Order(url, kind, "GetSpecificPortMappingEntry", which) is { } had && Inside(had, "NewInternalClient") is { Length: > 0 } to) return to == home;
                    string Rest(int seconds) => which + $"<NewInternalPort>{port}</NewInternalPort><NewInternalClient>{home}</NewInternalClient><NewEnabled>1</NewEnabled>"
                        + $"<NewPortMappingDescription>{Called}</NewPortMappingDescription><NewLeaseDuration>{seconds}</NewLeaseDuration>";
                    // Some only do it for good.
                    if (Web.Order(url, kind, "AddPortMapping", Rest(hours * 3600)) == null && Web.Order(url, kind, "AddPortMapping", Rest(0)) == null) continue;
                    (control, service, ours) = (url, kind, true);
                    return true;
                }
            }
            catch (Exception e) when (e is WebException or IOException or SocketException or UriFormatException) { }
            return false;
        }

        public static void ShutOut(int port, string control, string service)
        {
            try { Web.Order(control, service, "DeletePortMapping", $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{port}</NewExternalPort><NewProtocol>UDP</NewProtocol>"); }
            catch (Exception e) when (e is IOException or SocketException) { }   // it'll forget by itself
        }

        // Shouts to the house for a router, from the network card the friends will come in by. Gives where it describes itself.
        static string Find(string home)
        {
            using var shout = new UdpClient(new IPEndPoint(IPAddress.Parse(home), 0));
            shout.Client.ReceiveTimeout = 1200;
            var everybody = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            foreach (string what in new[] { "device:InternetGatewayDevice:1", "device:InternetGatewayDevice:2", "service:WANIPConnection:1" })
            {
                byte[] words = Encoding.ASCII.GetBytes($"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 1\r\nST: urn:schemas-upnp-org:{what}\r\n\r\n");
                shout.Send(words, words.Length, everybody);
                try
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    var place = Regex.Match(Encoding.ASCII.GetString(shout.Receive(ref from)), "LOCATION:\\s*(\\S+)", RegexOptions.IgnoreCase);
                    // Only whoever answered may say where to look: nobody gets to send the game somewhere else.
                    if (place.Success && Uri.TryCreate(place.Groups[1].Value, UriKind.Absolute, out var uri) && uri.Scheme == "http" && uri.Host == from.Address.ToString()) return uri.ToString();
                }
                catch (SocketException) { }   // nobody by that name
            }
            return null;
        }

        static string Inside(string xml, string tag)
        {
            var m = Regex.Match(xml, $"<{tag}>(.*?)</{tag}>", RegexOptions.Singleline);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }
    }
}
