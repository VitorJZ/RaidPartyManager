using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RaidPartyManager.Presentation
{
    // Bind the selected LAN interface and an ephemeral port. No platform HTTP registrations or external host needed.
    internal sealed class ImmersiveLanServer : IDisposable
    {
        readonly TcpListener listener;
        readonly byte[] page;
        readonly byte[] hlsPlayer;
        readonly ConcurrentDictionary<string, string> streamPasses = new();
        internal volatile string StageFolder;
        readonly ConcurrentDictionary<string, byte[]> pictures;
        readonly bool proxied;
        volatile Uri publicOrigin;
        readonly ConcurrentQueue<Request> requests = new();
        // Nine phones can fetch a playlist, audio/video fragment and controls at the same time.
        const int ConnectionLimit = 48;
        readonly SemaphoreSlim clients = new(ConnectionLimit);
        volatile bool closed;
        public string Address { get; }
        internal sealed class Request
        {
            internal string Body;
            internal readonly TaskCompletionSource<string> Reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        internal static List<IPAddress> Addresses() => NetworkInterface.GetAllNetworkInterfaces()
                                                           .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                                                                       n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                                                           .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                                                           .Select(a => a.Address)
                                                           .Where(a => a.AddressFamily == AddressFamily.InterNetwork &&
                                                                       !IPAddress.IsLoopback(a))
                                                           .Distinct()
                                                           .OrderByDescending(a => a.GetAddressBytes()[0] == 192 &&
                                                                                   a.GetAddressBytes()[1] == 168)
                                                           .ToList();

        internal ImmersiveLanServer(IPAddress ip, string html, ConcurrentDictionary<string, byte[]> pictures, byte[] hlsPlayer, bool proxied = false)
        {
            this.hlsPlayer = hlsPlayer;
            this.pictures = pictures;
            this.proxied = proxied;
            page = Encoding.UTF8.GetBytes(html);
            listener = new TcpListener(ip, 0);
            listener.Start(ConnectionLimit);
            Address = "http://" + listener.LocalEndpoint;
            _ = Listen();
        }

        internal void AllowPublicOrigin(Uri origin) => publicOrigin = origin;
        internal string Watch(string session) => "/stage/" + streamPasses.GetOrAdd(session, _ => Guid.NewGuid().ToString("N")) + "/live.m3u8";
        internal void Revoke(string session) => streamPasses.TryRemove(session, out _);

        internal bool TryRead(out Request request) => requests.TryDequeue(out request);

        async Task Listen()
        {
            while (!closed)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception) when (closed)
                {
                    return;
                }
                if (clients.Wait(0))
                    _ = Task.Run(() => Serve(client));
                else
                    client.Dispose();
            }
        }

        void Serve(TcpClient client)
        {
            using (client)
            try
            {
                client.ReceiveTimeout = client.SendTimeout = 4000;
                using var stream = client.GetStream();
                var head = new StringBuilder();
                int end = 0;
                while (end != 0x0d0a0d0a && head.Length < 8192)
                {
                    int b = stream.ReadByte();
                    if (b < 0)
                        return;
                    end = unchecked((end << 8) | b);
                    head.Append((char)b);
                }
                if (end != 0x0d0a0d0a)
                    return;
                string[] lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in lines.Skip(1))
                {
                    int sep = line.IndexOf(':');
                    if (sep > 0)
                        headers[line.Substring(0, sep)] = line.Substring(sep + 1).Trim();
                }
                void Send(string status, string mime, byte[] bytes, bool rangeable = false)
                {
                    string cache = mime == "image/png" ? "private, max-age=3600" : "no-store";
                    int offset = 0, count = bytes.Length;
                    string ranges = "";
                    if (rangeable)
                    {
                        ranges = "Accept-Ranges: bytes\r\n";
                        if (headers.TryGetValue("Range", out var requested) && requested.StartsWith("bytes=", StringComparison.Ordinal))
                        {
                            var span = requested.Substring(6).Split('-');
                            int last = bytes.Length - 1;
                            if (span.Length == 2 && int.TryParse(span[0], out int first) && first >= 0 && first <= last &&
                                (span[1] == "" || int.TryParse(span[1], out last) && last >= first))
                            {
                                offset = first;
                                count = Math.Min(last, bytes.Length - 1) - first + 1;
                                status = "206 Partial Content";
                                ranges += $"Content-Range: bytes {first}-{first + count - 1}/{bytes.Length}\r\n";
                            }
                        }
                    }
                    var header = Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 {status}\r\nContent-Type: {mime}{(mime.StartsWith("text/") ? "; charset=utf-8" : "")}\r\nContent-Length: {count}\r\n{ranges}Cache-Control: {cache}\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");
                    stream.Write(header, 0, header.Length);
                    if (!lines[0].StartsWith("HEAD ", StringComparison.Ordinal)) stream.Write(bytes, offset, count);
                }
                if (lines.Length == 0) return;
                var publicAddress = publicOrigin;
                string allowedOrigin = proxied ? publicAddress?.GetLeftPart(UriPartial.Authority) : Address;
                if (allowedOrigin == null || !headers.TryGetValue("Host", out var host) ||
                    ("http://" + host != Address && (!proxied || !string.Equals(host, publicAddress.Authority, StringComparison.OrdinalIgnoreCase))) ||
                    (headers.TryGetValue("Origin", out var origin) && origin != allowedOrigin))
                {
                    Send("403 Forbidden", "text/plain", Array.Empty<byte>());
                    return;
                }
                if (lines[0].StartsWith("GET / HTTP/1.", StringComparison.Ordinal))
                {
                    Send("200 OK", "text/html", page);
                    return;
                }
                if (lines[0].StartsWith("GET /stage-player.js HTTP/1.", StringComparison.Ordinal))
                {
                    Send("200 OK", "text/javascript", hlsPlayer);
                    return;
                }
                if (lines[0].StartsWith("GET /stage/", StringComparison.Ordinal) || lines[0].StartsWith("HEAD /stage/", StringComparison.Ordinal))
                {
                    var parts = lines[0].Split(' ')[1].Split('/');
                    string folder = StageFolder;
                    if (closed || parts.Length != 4 || folder == null || !streamPasses.Values.Contains(parts[2]))
                    {
                        Send("403 Forbidden", "text/plain", Array.Empty<byte>());
                        return;
                    }
                    string name = parts[3];
                    bool playlist = name == "live.m3u8";
                    bool segment = name.Length == 16 && name.StartsWith("seg", StringComparison.Ordinal) &&
                        name.EndsWith(".m4s", StringComparison.Ordinal) && name.Skip(3).Take(9).All(c => c >= '0' && c <= '9');
                    if (playlist || segment || name == "init.mp4")
                    {
                        try
                        {
                            byte[] bytes;
                            // A Windows reader must allow the encoder to replace the live playlist atomically.
                            using (var file = new FileStream(Path.Combine(folder, name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                            using (var reader = new BinaryReader(file))
                                bytes = reader.ReadBytes((int)file.Length);
                            Send("200 OK", playlist ? "application/vnd.apple.mpegurl" : "video/mp4", bytes, !playlist);
                            return;
                        }
                        catch (FileNotFoundException) { }
                        catch (DirectoryNotFoundException) { }
                    }
                    Send("404 Not Found", "text/plain", Array.Empty<byte>());
                    return;
                }
                if (lines[0].StartsWith("GET /art/", StringComparison.Ordinal))
                {
                    var path = lines[0].Split(' ')[1];
                    if (pictures.TryGetValue(path, out var png))
                        Send("200 OK", "image/png", png);
                    else
                        Send("404 Not Found", "text/plain", Array.Empty<byte>());
                    return;
                }
                if (!lines[0].StartsWith("POST /room HTTP/1.", StringComparison.Ordinal) ||
                    !headers.TryGetValue("Content-Type", out var type) ||
                    !type.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) ||
                    !int.TryParse(headers.GetValueOrDefault("Content-Length"), out int length) || length < 2 || length > 4096)
                {
                    Send("400 Bad Request", "text/plain", Array.Empty<byte>());
                    return;
                }
                var body = new byte[length];
                for (int offset = 0; offset < length;)
                {
                    int count = stream.Read(body, offset, length - offset);
                    if (count == 0)
                        return;
                    offset += count;
                }
                if (closed)
                    return;
                var request = new Request { Body = Encoding.UTF8.GetString(body) };
                requests.Enqueue(request);
                if (!request.Reply.Task.Wait(5000))
                {
                    request.Reply.TrySetCanceled();
                    return;
                }
                Send("200 OK", "application/json", Encoding.UTF8.GetBytes(request.Reply.Task.Result));
            }
            catch (Exception e)
                when (e is IOException || e is SocketException || e is ObjectDisposedException || e is AggregateException)
            {
            }
            finally
            {
                clients.Release();
            }
        }

        public void Dispose()
        {
            closed = true;
            StageFolder = null;
            streamPasses.Clear();
            listener.Stop();
            while (requests.TryDequeue(out var req))
                req.Reply.TrySetCanceled();
        }
    }
}
