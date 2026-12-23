using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>
    /// The real connection: Netcode for GameObjects, used only to connect people and carry messages. Nothing in the
    /// game is a network object, because the creatures aren't GameObjects and the world's rebuilt every time you die.
    /// </summary>
    public sealed class NetcodeLink : ILink
    {
        // Messages bigger than this have to be sent in pieces, which only sure ones can be. Bytes.
        const int Biggest = 128 * 1024;

        struct News
        {
            public ulong id;
            public byte[] bytes;   // null: joined, or left
            public bool left;
            public string why;
        }

        readonly NetworkManager net;
        readonly Queue<News> news = new();
        bool closed, toldGone;

        public bool Hosting { get; }
        public event Action<ulong> Joined;
        public event Action<ulong, string> Left;
        public event Action<ulong, ArraySegment<byte>> Got;

        /// <summary>Starts listening. Null if the port's taken.</summary>
        /// <param name="everywhere">False only listens to this machine.</param>
        public static NetcodeLink Host(CoopConfig cfg, bool everywhere = true)
        {
            var link = new NetcodeLink(cfg, true, "127.0.0.1", cfg.port, everywhere ? "0.0.0.0" : "127.0.0.1");
            if (link.net.StartServer()) { link.Listen(); return link; }
            link.Dispose();
            return null;
        }

        /// <summary>Starts knocking. Null if that isn't an address.</summary>
        /// <param name="address">Like 192.168.1.20 or 192.168.1.20:7777, or a name.</param>
        public static NetcodeLink Join(CoopConfig cfg, string address)
        {
            if (!TryAddress(address, cfg.port, out string ip, out int port)) return null;
            var link = new NetcodeLink(cfg, false, ip, port, null);
            if (link.net.StartClient()) { link.Listen(); return link; }
            link.Dispose();
            return null;
        }

        NetcodeLink(CoopConfig cfg, bool host, string address, int port, string listen)
        {
            Hosting = host;
            var go = new GameObject(host ? "Network (host)" : "Network (guest)");
            go.SetActive(false);
            var wire = go.AddComponent<UnityTransport>();
            net = go.AddComponent<NetworkManager>();
            net.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = wire,
                EnableSceneManagement = false,
                ForceSamePrefabs = false,
                ConnectionApproval = true,
                ProtocolVersion = CoopSession.Protocol,
                ClientConnectionBufferTimeout = Mathf.CeilToInt(cfg.knockSeconds),
            };
            net.RunInBackground = true;
            net.LogLevel = Unity.Netcode.LogLevel.Error;
            wire.ConnectTimeoutMS = 1000;
            wire.MaxConnectAttempts = Mathf.CeilToInt(cfg.knockSeconds);
            wire.DisconnectTimeoutMS = Mathf.CeilToInt(cfg.silentSeconds * 1000f);
            wire.MaxPayloadSize = Biggest;
            wire.SetConnectionData(true, address, (ushort)port, listen);
            // Who's let in is the session's business. This only stops strangers piling up at the door.
            net.ConnectionApprovalCallback = (ask, answer) =>
            {
                answer.Approved = net.ConnectedClientsIds.Count < cfg.mostPlayers + 2;
                answer.CreatePlayerObject = false;
                answer.Reason = answer.Approved ? "" : "That game's full.";
            };
            go.SetActive(true);
        }

        void Listen()
        {
            net.CustomMessagingManager.OnUnnamedMessage += OnMessage;
            net.OnConnectionEvent += OnConnection;
            net.OnTransportFailure += OnFailure;
        }

        void OnMessage(ulong from, FastBufferReader reader)
        {
            int n = reader.Length - reader.Position;
            if (n <= 0 || n > Biggest) return;
            var bytes = new byte[n];
            reader.ReadBytesSafe(ref bytes, n);
            news.Enqueue(new News { id = Hosting ? from : 0, bytes = bytes });
        }

        void OnConnection(NetworkManager manager, ConnectionEventData what)
        {
            if (what.EventType == ConnectionEvent.ClientConnected) news.Enqueue(new News { id = Hosting ? what.ClientId : 0 });
            else if (what.EventType == ConnectionEvent.ClientDisconnected)
                news.Enqueue(new News { id = Hosting ? what.ClientId : 0, left = true, why = Hosting ? "" : OurOwn(net.DisconnectReason) });
        }

        // Netcode's reasons are for programmers. The session has something to say when there isn't one.
        static string OurOwn(string why) => why == null || why.Contains("server") || why.Contains("Client-") ? "" : why;

        void OnFailure() => news.Enqueue(new News { left = true, why = "The connection broke." });

        public void Send(ulong to, ArraySegment<byte> message, bool sure)
        {
            if (closed || !net.IsListening || net.ShutdownInProgress) return;
            if (!Hosting && !net.IsConnectedClient) return;
            using var w = new FastBufferWriter(message.Count, Allocator.Temp, message.Count);
            w.WriteBytesSafe(message.Array, message.Count, message.Offset);
            net.CustomMessagingManager.SendUnnamedMessage(Hosting ? to : NetworkManager.ServerClientId, w,
                sure ? NetworkDelivery.ReliableFragmentedSequenced : NetworkDelivery.UnreliableSequenced);
        }

        public void Drop(ulong id, string why)
        {
            if (!closed && Hosting && net.IsListening) net.DisconnectClient(id, why);
        }

        public void Poll(double now)
        {
            while (news.Count > 0 && !closed)
            {
                var n = news.Dequeue();
                if (n.bytes != null) Got?.Invoke(n.id, new ArraySegment<byte>(n.bytes));
                else if (!n.left) Joined?.Invoke(n.id);
                else if (Hosting || !toldGone) { toldGone |= !Hosting; Left?.Invoke(n.id, n.why); }
            }
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            if (net == null) return;
            net.OnConnectionEvent -= OnConnection;
            net.OnTransportFailure -= OnFailure;
            var go = net.gameObject;
            if (!net.IsListening) { UnityEngine.Object.Destroy(go); return; }
            // It says goodbye as it stops, a moment from now. Destroyed before that, the others would only find out from the silence.
            net.OnServerStopped += _ => UnityEngine.Object.Destroy(go);
            net.OnClientStopped += _ => UnityEngine.Object.Destroy(go);
            net.Shutdown();
        }

        /// <summary>
        /// This machine's addresses, for a friend to type in. The first is the one for somebody in the same house; any
        /// others are networks some program has made (a VPN), with their names.
        /// </summary>
        public static List<(string address, string network)> Addresses()
        {
            var home = new List<(string, string)>();
            var made = new List<(string, string)>();
            try
            {
                foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var about = card.GetIPProperties();
                    foreach (var a in about.UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (about.GatewayAddresses.Count == 0) continue;   // it goes nowhere
                        (Private(a.Address.GetAddressBytes()) ? home : made).Add((a.Address.ToString(), card.Name));
                    }
                }
            }
            catch (NetworkInformationException) { }
            home.AddRange(made);
            if (home.Count == 0) home.Add(("127.0.0.1", "this machine only"));
            return home;
        }

        // The ranges routers give out. Anything else was made up by a program, or is out on the internet.
        static bool Private(byte[] ip) => ip[0] == 10 || ip[0] == 192 && ip[1] == 168 || ip[0] == 172 && ip[1] >= 16 && ip[1] < 32;

        /// <summary>Makes sense of what somebody typed.</summary>
        public static bool TryAddress(string typed, int usualPort, out string ip, out int port)
        {
            (ip, port) = (null, usualPort);
            typed = (typed ?? "").Trim();
            int colon = typed.LastIndexOf(':');
            if (colon >= 0)
            {
                if (!int.TryParse(typed.Substring(colon + 1), out port) || port < 1 || port > 65535) return false;
                typed = typed.Substring(0, colon);
            }
            if (typed.Length == 0) return false;
            if (typed == "localhost") typed = "127.0.0.1";
            // Four numbers: "192.168.1" would be taken for something else entirely.
            if (IPAddress.TryParse(typed, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetwork && typed.Split('.').Length == 4) { ip = parsed.ToString(); return true; }
            if (!typed.Contains('.') || char.IsDigit(typed[^1])) return false;
            try
            {
                foreach (var a in Dns.GetHostAddresses(typed)) if (a.AddressFamily == AddressFamily.InterNetwork) { ip = a.ToString(); return true; }
            }
            catch (Exception e) when (e is SocketException or ArgumentException) { }
            return false;
        }
    }
}
