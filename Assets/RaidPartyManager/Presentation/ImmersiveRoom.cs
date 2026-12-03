using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    [DefaultExecutionOrder(-500)]
    internal sealed class ImmersiveRoom : MonoBehaviour
    {
        [Serializable]
        internal sealed class Message
        {
            public string op, token, label, value, viewerId, avatar, resume, market;
            public int question, option, revision;
            public long amount;
            public int id, sequence, cursor;
        }
        [Serializable]
        internal sealed class Response
        {
            public string status, token, error, audienceQr, audienceUrl, resume;
            public DeskState desk;
            public AudienceState audience;
            public Avatar[] avatars;
        }
        [Serializable]
        internal sealed class Avatar
        {
            public string key, name, art;
        }
        [Serializable]
        internal sealed class AudienceState
        {
            public string viewerId;
            public int seat;
            public ViewerInfo[] online;
            public ChatLine[] messages;
            public AudiencePredictionView predictions;
            public bool identityConflict;
        }
        [Serializable]
        internal sealed class ViewerInfo
        {
            public string viewerId, art;
            public int seat;
        }
        [Serializable]
        internal sealed class ChatLine
        {
            public int number;
            public string viewerId, art, text;
            public bool departure;
        }
        internal sealed class Guest
        {
            internal string Id, Identity;
            internal int Voice, Seat = -1;
            internal Avatar Avatar;
            internal bool Remote;
            internal double Seen, Spoke = double.NegativeInfinity;
        }
        const double Lease = 9;
        const int MaxGuests = 32;
        const int HistoryLimit = 100;
        static ImmersiveRoom room;
        internal static bool Active => room != null && room.manager != null;
        internal static Guest SeatAt(int index) => Active ? room.seats[index] : null;

        readonly Dictionary<string, Guest> guests = new();
        readonly Guest[] seats = new Guest[TheatreAudience.FrontSeats.Length];
        readonly Queue<ChatLine> history = new();
        AudienceDanmaku danmaku;
        Avatar[] avatars;
        int chatNumber;
        AdventureRun predictionRun;
        AudienceContest.Market predictionMarket;

        void RefreshPredictions()
        {
            var run = AdventureFlow.Active;
            if (!Active || !AdventureFlow.OnRoute || run == null || run.IsInspection) return;
            if (predictionRun == run && predictionMarket?.Floor == run.Floor) return;
            predictionRun = run;
            predictionMarket = run.OpenAudienceMarket();
            if (predictionMarket == null) return;
            foreach (var guest in guests.Values) Admit(guest);
        }

        void Admit(Guest guest) => predictionRun.Predictions.Admit(predictionMarket, guest.Identity, guest.Id, guest.Avatar.key);

        static string IdentityFor(string name, string secret)
        {
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(name.ToUpperInvariant() + ":" + secret)));
        }

        internal static AudienceContest.Viewer[] AwardWinners(AdventureRun run) =>
            Active && run?.CampaignWon == true ? run.Predictions?.Champions() ?? Array.Empty<AudienceContest.Viewer>() :
                Array.Empty<AudienceContest.Viewer>();

        readonly ImmersiveDesk desk = new();
        readonly Dictionary<(Texture2D source, int frame), string> pictures = new();
        readonly ConcurrentDictionary<string, byte[]> pngs = new();
        ImmersiveLanServer server, remoteServer;
        ImmersiveTunnel tunnel;
        double tunnelStarted;
        string managerInvite, guestInvite, manager, guestQrData;
        string publicOrigin, remoteManagerInvite, remoteGuestInvite, remoteGuestQrData;
        bool managerRemote;
        int sequence;
        string incomingScene;

        internal static void PreviewScene(string destination)
        {
            if (Active)
                room.incomingScene = destination;
        }
        double seen, lastUpdate;
        bool injecting, previousBackground;
        VisualElement panel, pairing;
        SettingsPanel settings;
        BattlePrototype battle;
        StyleSheet sheet;
        Texture2D managerQr, guestQr, remoteManagerQr, remoteGuestQr;
        Action refreshPairing;
        string localStatus, remoteStatus;

        void Awake() => danmaku = new AudienceDanmaku();

        internal static void Pair(SettingsPanel settings)
        {
            if (room != null)
                return;
            var go = new GameObject("沉浸模式");
            DontDestroyOnLoad(go);
            room = go.AddComponent<ImmersiveRoom>();
            room.settings = settings;
            room.desk.Thumbnail = room.Thumbnail;
            room.previousBackground = Application.runInBackground;
            Application.runInBackground = true;
            room.sheet = Resources.Load<StyleSheet>("ImmersiveStage");
            room.ShowPairing();
        }

        static string Key() => Guid.NewGuid().ToString("N");
        void ShowPairing()
        {
            pairing = new VisualElement { name = "immersive-pairing" };
            PrototypeStyle.Fill(pairing);
            pairing.style.backgroundColor = new Color(.05f, .075f, .10f, .96f);
            pairing.style.alignItems = Align.Center;
            pairing.style.justifyContent = Justify.Center;
            settings.parent.Add(pairing);
            settings.SetEnabled(false);
            pairing.Add(PrototypeStyle.Text("沉浸模式", 28, PrototypeStyle.Accent));
            pairing.Add(PrototypeStyle.Text("选择要分享的网络和身份，一次显示一个二维码。", 16));

            var controls = PrototypeStyle.Row();
            controls.style.justifyContent = Justify.Center;
            controls.style.flexWrap = Wrap.Wrap;
            var network = new DropdownField("网络", new List<string> { "局域网", "外网" }, 0)
                { name = "immersive-network" };
            var identity = new DropdownField("显示二维码", new List<string> { "经理人", "观众" }, 0)
                { name = "immersive-role" };
            controls.Add(network);
            controls.Add(identity);
            pairing.Add(controls);

            List<IPAddress> ips;
            try { ips = ImmersiveLanServer.Addresses(); }
            catch (Exception) { ips = new List<IPAddress>(); }
            var picker = ips.Count > 1
                ? new DropdownField("电脑地址", ips.Select(a => a.ToString()).ToList(), 0)
                : null;
            if (picker != null)
            {
                picker.RegisterValueChangedCallback(e => StartLocal(IPAddress.Parse(e.newValue)));
                pairing.Add(picker);
            }

            var title = PrototypeStyle.Text("", 20, PrototypeStyle.Accent);
            pairing.Add(title);
            var code = new Image { name = "immersive-invite-qr", scaleMode = ScaleMode.ScaleToFit };
            code.style.width = code.style.height = 185;
            pairing.Add(code);
            var status = PrototypeStyle.Text("", 14);
            status.name = "immersive-network-status";
            pairing.Add(status);
            var buttons = PrototypeStyle.Row();
            buttons.style.justifyContent = Justify.Center;
            buttons.style.flexWrap = Wrap.Wrap;
            var toggleRemote = PrototypeStyle.Button("启用外网通道", "immersive-remote-toggle", () =>
            {
                if (tunnel == null) StartRemote();
                else StopRemote("外网通道已关闭。");
                refreshPairing?.Invoke();
            });
            var install = PrototypeStyle.Button("安装 cloudflared", "immersive-tunnel-download",
                () => Application.OpenURL("https://developers.cloudflare.com/tunnel/downloads/"));
            var copy = PrototypeStyle.Button("复制邀请链接", "immersive-copy-invite", () =>
            {
                string link = Link(network.index == 1, identity.index == 1);
                if (link == null) return;
                GUIUtility.systemCopyBuffer = link;
                status.text = "已复制" + identity.value + "邀请链接。";
            });
            buttons.Add(toggleRemote);
            buttons.Add(install);
            buttons.Add(copy);
            buttons.Add(PrototypeStyle.Button("取消", "cancel-pairing", End));
            pairing.Add(buttons);
            refreshPairing = Refresh;
            network.RegisterValueChangedCallback(_ => Refresh());
            identity.RegisterValueChangedCallback(_ => Refresh());
            if (ips.Count == 0)
                localStatus = "未找到局域网地址，可以切换到外网。";
            else
                StartLocal(ips[0]);
            Refresh();

            void Refresh()
            {
                bool external = network.index == 1, audience = identity.index == 1;
                title.text = network.value + " · " + identity.value;
                code.image = external
                    ? audience ? remoteGuestQr : remoteManagerQr
                    : audience ? guestQr : managerQr;
                code.style.display = code.image != null ? DisplayStyle.Flex : DisplayStyle.None;
                copy.SetEnabled(code.image != null);
                if (picker != null) picker.style.display = external ? DisplayStyle.None : DisplayStyle.Flex;
                toggleRemote.style.display = external ? DisplayStyle.Flex : DisplayStyle.None;
                toggleRemote.text = tunnel == null ? "启用外网通道" : "关闭外网通道";
                install.style.display = external && tunnel == null ? DisplayStyle.Flex : DisplayStyle.None;
                status.text = external ? remoteStatus ?? "启用后，外网玩家可以扫码或打开邀请链接。"
                    : localStatus ?? "同一局域网的玩家可以扫码或打开邀请链接。";
            }
        }

        string Link(bool external, bool audience)
        {
            string origin = external ? publicOrigin : server?.Address;
            string ticket = external ? audience ? remoteGuestInvite : remoteManagerInvite : audience ? guestInvite : managerInvite;
            return origin == null || ticket == null ? null : origin + (audience ? "/#a." : "/#m.") + ticket;
        }

        static string ImageData(Texture2D texture) =>
            "data:image/png;base64," + Convert.ToBase64String(texture.EncodeToPNG());

        void StartLocal(IPAddress address)
        {
            ReleaseLocal();
            foreach (string key in guests.Where(entry => !entry.Value.Remote).Select(entry => entry.Key).ToArray())
                LeaveAudience(key, Time.realtimeSinceStartupAsDouble);
            try
            {
                server = new ImmersiveLanServer(address, Resources.Load<TextAsset>("ImmersiveController").text, pngs);
                managerInvite = Key();
                guestInvite = Key();
                managerQr = ImmersiveQr.Draw(Link(false, false));
                guestQr = ImmersiveQr.Draw(Link(false, true));
                guestQrData = ImageData(guestQr);
                localStatus = "同一局域网的玩家可以扫码 · " + server.Address;
            }
            catch (Exception e)
            {
                ReleaseLocal();
                localStatus = "无法开启局域网配对 · " + e.Message;
            }
            refreshPairing?.Invoke();
        }

        void StartRemote()
        {
            try
            {
                remoteServer = new ImmersiveLanServer(IPAddress.Loopback,
                    Resources.Load<TextAsset>("ImmersiveController").text, pngs, proxied: true);
                tunnel = new ImmersiveTunnel();
                tunnel.Start(remoteServer.Address);
                tunnelStarted = Time.realtimeSinceStartupAsDouble;
                remoteStatus = "正在连接外网通道…";
            }
            catch (System.ComponentModel.Win32Exception)
            {
                StopRemote("无法启动 cloudflared，请先安装后重试。");
            }
            catch (Exception e)
            {
                StopRemote("无法启用外网通道 · " + e.Message);
            }
        }

        void CheckRemote(double now)
        {
            if (tunnel == null) return;
            if (!tunnel.Running)
            {
                StopRemote(publicOrigin == null ? "外网通道启动失败，请检查网络或 cloudflared 配置。" : "外网通道已断开。");
                return;
            }
            if (publicOrigin != null) return;
            var address = tunnel.ReadyAddress;
            if (address == null)
            {
                if (now - tunnelStarted > 30) StopRemote("连接外网通道超时，请检查网络后重试。");
                return;
            }
            try
            {
                publicOrigin = address.GetLeftPart(UriPartial.Authority);
                remoteManagerInvite = Key();
                remoteGuestInvite = Key();
                remoteManagerQr = ImmersiveQr.Draw(Link(true, false));
                remoteGuestQr = ImmersiveQr.Draw(Link(true, true));
                remoteGuestQrData = ImageData(remoteGuestQr);
                remoteServer.AllowPublicOrigin(address);
                remoteStatus = "外网通道已开启，可分享二维码或邀请链接。";
                refreshPairing?.Invoke();
            }
            catch (Exception e)
            {
                StopRemote("无法生成外网邀请 · " + e.Message);
            }
        }

        void StopRemote(string status)
        {
            tunnel?.Dispose();
            remoteServer?.Dispose();
            tunnel = null;
            remoteServer = null;
            publicOrigin = remoteManagerInvite = remoteGuestInvite = remoteGuestQrData = null;
            if (remoteManagerQr != null) Destroy(remoteManagerQr);
            if (remoteGuestQr != null) Destroy(remoteGuestQr);
            remoteManagerQr = remoteGuestQr = null;
            foreach (string key in guests.Where(entry => entry.Value.Remote).Select(entry => entry.Key).ToArray())
                LeaveAudience(key, Time.realtimeSinceStartupAsDouble);
            remoteStatus = status;
            refreshPairing?.Invoke();
        }

        void Update()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            // Scene loading can block both rendering and the HTTP main-thread dispatcher.
            if (lastUpdate > 0 && now - lastUpdate > 2)
            {
                double stall = now - lastUpdate;
                seen += stall;
                foreach (var guest in guests.Values)
                    guest.Seen += stall;
            }
            lastUpdate = now;
            if (manager == null && pairing?.panel == null)
            {
                End();
                return;
            }
            CheckRemote(now);
            RefreshPredictions();
            Drain(server, false);
            Drain(remoteServer, true);
            if (manager != null && now - seen > Lease)
            {
                End();
                return;
            }
            foreach (var key in guests.Where(p => now - p.Value.Seen > Lease).Select(p => p.Key).ToArray())
                LeaveAudience(key, now);
            if (Active) danmaku.Tick(now);

            void Drain(ImmersiveLanServer endpoint, bool external)
            {
                for (int i = 0; i < 32 && endpoint != null && endpoint.TryRead(out var req); i++)
                {
                    if (req.Reply.Task.IsCompleted)
                        continue;
                    try
                    {
                        req.Reply.TrySetResult(JsonUtility.ToJson(Handle(JsonUtility.FromJson<Message>(req.Body), now, external)));
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        req.Reply.TrySetResult("{\"status\":\"error\",\"error\":\"操作未完成\"}");
                    }
                }
            }
        }

        Response Handle(Message m, double now, bool external)
        {
            Response Error(string s, string status = "error") => new() { status = status, error = s };
            if (m == null || string.IsNullOrEmpty(m.token))
                return Error("请重新扫码", "ended");
            if (m.op == "confirm" && m.token == (external ? remoteManagerInvite : managerInvite) && manager == null)
            {
                manager = Key();
                managerRemote = external;
                managerInvite = remoteManagerInvite = null;
                refreshPairing = null;
                seen = now;
                Hook(settings.panel.visualTree);
                pairing.RemoveFromHierarchy();
                settings.SetEnabled(true);
                settings.Close();
                SceneManager.sceneLoaded += OnScene;
                FindScreen();
                RefreshPredictions();
                return ManagerInvitation(manager);
            }
            if (m.token == (external ? remoteGuestInvite : guestInvite))
            {
                if (m.op == "cast")
                    return new Response { status = "cast", avatars = AudienceCast() };
                if (m.op != "join") return Error("请先填写观众资料");

                string name = CleanInput(m.viewerId);
                if (name.Length is < 1 or > 18) return Error("观众 ID 请填写 1～18 个字");
                RefreshPredictions();
                if (!string.IsNullOrEmpty(m.resume) && !Guid.TryParseExact(m.resume, "N", out _))
                    return Error("找回码应为 32 位，请核对后重试");
                string secret = string.IsNullOrEmpty(m.resume) ? Key() : m.resume.ToLowerInvariant();
                string identity = IdentityFor(name, secret);
                var existing = guests.FirstOrDefault(p => string.Equals(p.Value.Id, name, StringComparison.OrdinalIgnoreCase));
                var reserved = predictionRun?.Predictions?.Named(name);
                if (existing.Value != null && existing.Value.Identity != identity || reserved != null && reserved.Identity != identity)
                    return Error("这个观众 ID 已有人使用。可用原设备、找回码或其他 ID 入场");
                if (existing.Value == null && guests.Count >= MaxGuests) return Error("剧场在线观众已满");
                int voice = Array.FindIndex(AudienceCast(), avatar => avatar.key == m.avatar);
                if (voice < 0) return Error("请选择一个观众形象");
                var ticket = Key();
                var guest = existing.Value ?? new Guest { Id = name, Identity = identity };
                if (existing.Value != null) guests.Remove(existing.Key);
                guest.Voice = voice;
                guest.Avatar = avatars[voice];
                guest.Seen = now;
                guest.Remote = external;
                guests[ticket] = guest;
                if (CanPredict && predictionMarket != null) Admit(guest);
                var joined = AudienceReply(guest, 0, ticket);
                joined.resume = secret;
                return joined;
            }
            if (guests.TryGetValue(m.token, out var g) && g.Remote == external)
            {
                g.Seen = now;
                switch (m.op)
                {
                    case "leave":
                        LeaveAudience(m.token, now);
                        return new Response { status = "ended" };
                    case "seat":
                        if (m.id < 0 || m.id > seats.Length) return Error("该座位不存在");
                        int place = m.id - 1;
                        if (place >= 0 && seats[place] != null && seats[place] != g)
                            return Error("这个座位刚刚被选走了，请换一个空位");
                        if (g.Seat >= 0) seats[g.Seat] = null;
                        g.Seat = place;
                        if (place >= 0) seats[place] = g;
                        break;
                    case "say":
                        string line = CleanInput(m.value);
                        if (line.Length is < 1 or > 80) return Error("请填写 1～80 个字");
                        if (now - g.Spoke < 1.5) return Error("请稍等片刻再发弹幕");
                        g.Spoke = now;
                        Post(g, line, false, now);
                        break;
                    case "bet":
                        RefreshPredictions();
                        if (!CanPredict || predictionMarket == null || predictionMarket.Id != m.market)
                            return Error("竞猜场次已更新，请重新选择");
                        var error = predictionRun.Predictions.Bet(predictionMarket.Floor, g.Identity, m.revision,
                            m.question, m.option, m.amount);
                        if (error != null) return Error(error);
                        break;
                    case "state":
                        break;
                    default:
                        return Error("该操作仅限经理人");
                }
                return AudienceReply(g, m.cursor);
            }
            if (manager == null || m.token != manager || managerRemote != external)
                return Error("配对已结束，请重新扫码", "ended");
            seen = now;
            if (m.op == "invite") return ManagerInvitation();
            if (m.op == "leave")
            {
                End();
                return new Response { status = "ended" };
            }
            if (m.op != "state" && m.op != "act")
                return Error("未知操作");
            if (panel == null || panel.panel == null)
                FindScreen();
            if (battle == null && panel?.Q("battle-screen") != null)
                battle = FindAnyObjectByType<BattlePrototype>();
            var state = ReadDesk();
            if (m.op == "act")
            {
                if (m.sequence <= sequence)
                    return new Response { status = "manager", desk = state };
                sequence = m.sequence;
                injecting = true;
                try
                {
                    if (!desk.Execute(m.id, m.label, m.value))
                        return Error("选项已更新，请重新选择");
                }
                finally
                {
                    injecting = false;
                }
                state = ReadDesk();
            }
            return new Response { status = "manager", desk = state };
        }

        Response ManagerInvitation(string ticket = null)
        {
            bool external = publicOrigin != null;
            return new Response
            {
                status = "manager",
                token = ticket,
                audienceQr = external ? remoteGuestQrData : guestQrData,
                audienceUrl = Link(external, true)
            };
        }

        static string CleanInput(string input) => string.IsNullOrEmpty(input) ? "" :
            new string(input.Select(c => char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c).ToArray()).Trim();

        Avatar[] AudienceCast()
        {
            return avatars ??= AudienceVoice.Cast.Select(voice => new Avatar
            {
                key = voice.Art,
                name = voice.Name,
                art = Thumbnail(Resources.Load<Texture2D>("Audience/" + voice.Art), 12)
            }).ToArray();
        }

        bool CanPredict => Active && AdventureFlow.OnRoute && predictionRun == AdventureFlow.Active && predictionRun != null;

        Response AudienceReply(Guest guest, int cursor, string ticket = null)
        {
            RefreshPredictions();
            var book = predictionRun?.Predictions;
            bool finished = predictionRun?.CampaignWon == true;
            var identity = book?.Named(guest.Id);
            return new Response
            {
                status = Active ? "audience" : "waiting",
                token = ticket,
                audience = new AudienceState
                {
                    viewerId = guest.Id,
                    identityConflict = identity != null && identity.Identity != guest.Identity,
                    predictions = (CanPredict || finished || predictionRun?.Failed == true) && Active
                        ? AudiencePredictionView.Read(book, guest.Identity, predictionRun.Floor, finished) : null,
                    seat = guest.Seat + 1,
                    online = guests.Values.Select(other => new ViewerInfo
                    {
                        viewerId = other.Id, art = other.Avatar.art, seat = other.Seat + 1
                    }).ToArray(),
                    messages = history.Where(line => line.number > cursor).ToArray()
                }
            };
        }

        void LeaveAudience(string token, double now)
        {
            if (!guests.Remove(token, out var guest)) return;
            if (guest.Seat >= 0) seats[guest.Seat] = null;
            guest.Seat = -1;
            Post(guest, guest.Id + "离开了剧场", true, now);
        }

        void Post(Guest guest, string text, bool departure, double now)
        {
            history.Enqueue(new ChatLine
            {
                number = ++chatNumber, viewerId = guest.Id, art = guest.Avatar.art, text = text, departure = departure
            });
            while (history.Count > HistoryLimit) history.Dequeue();
            danmaku.Enqueue(departure ? text : guest.Id + "：" + text, departure, now);
        }

        DeskState ReadDesk() => desk.Read(panel, battle != null && battle.isActiveAndEnabled ? battle : null,
            incomingScene, SceneManager.GetActiveScene().name);

        void OnScene(Scene scene, LoadSceneMode mode)
        {
            incomingScene = null;
            FindScreen();
        }
        void FindScreen()
        {
            var doc = FindObjectsByType<UIDocument>().FirstOrDefault(d => d.isActiveAndEnabled &&
                                                                          d.gameObject.scene == SceneManager.GetActiveScene() &&
                                                                          d.rootVisualElement?.panel != null);
            if (doc != null)
            {
                Hook(doc.rootVisualElement.panel.visualTree);
                danmaku.style.unityFontDefinition = doc.rootVisualElement.resolvedStyle.unityFontDefinition;
            }
            battle = FindAnyObjectByType<BattlePrototype>();
        }

        void Hook(VisualElement next)
        {
            if (next == panel)
                return;
            if (panel != null)
                Attach(false);
            panel = next;
            if (panel != null)
                Attach(true);
        }

        void Attach(bool on)
        {
            panel.EnableInClassList("immersive-stage", on);
            if (on)
            {
                panel.styleSheets.Add(sheet);
                panel.Add(danmaku);
                Register(true);
            }
            else
            {
                panel.styleSheets.Remove(sheet);
                danmaku.RemoveFromHierarchy();
                Register(false);
            }
        }
        void Register(bool on)
        {
            Listen<PointerDownEvent>();
            Listen<PointerMoveEvent>();
            Listen<PointerUpEvent>();
            Listen<ClickEvent>();
            Listen<WheelEvent>();
            Listen<KeyDownEvent>();
            Listen<KeyUpEvent>();
            Listen<NavigationMoveEvent>();
            Listen<NavigationSubmitEvent>();
            Listen<NavigationCancelEvent>();
            void Listen<T>() where T : EventBase<T>, new()
            {
                if (on)
                    panel.RegisterCallback<T>(Guard, TrickleDown.TrickleDown);
                else
                    panel.UnregisterCallback<T>(Guard, TrickleDown.TrickleDown);
            }
        }

        void Guard<T>(T evt)
            where T : EventBase<T>, new()
        {
            if (!injecting)
                evt.StopImmediatePropagation();
        }

        string Thumbnail(Texture2D source) => Thumbnail(source, -1);

        string Thumbnail(Texture2D source, int frame)
        {
            if (source == null || (server == null && remoteServer == null) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return null;
            var key = (source, frame);
            if (pictures.TryGetValue(key, out var cached))
                return cached;
            int columns = frame < 0 ? 1 : 4;
            float scale = Mathf.Min(1f, columns * (source.name == "PartyStatusBackdrop" ? 640f : 192f) /
                Mathf.Max(source.width, source.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale / columns));
            int height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale / columns));
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                if (frame < 0) Graphics.Blit(source, target);
                else Graphics.Blit(source, target, new Vector2(.25f, .25f),
                    new Vector2(frame % 4 * .25f, (3 - frame / 4) * .25f));
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                string path = "/art/" + Key();
                pngs[path] = image.EncodeToPNG();
                pictures[key] = path;
                return path;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
        }

        void ReleaseLocal()
        {
            server?.Dispose();
            server = null;
            managerInvite = guestInvite = guestQrData = null;
            if (managerQr != null) Destroy(managerQr);
            if (guestQr != null) Destroy(guestQr);
            managerQr = guestQr = null;
        }
        void End()
        {
            if (room != this) return;
            Shutdown();
            Destroy(gameObject);
        }

        void Shutdown()
        {
            refreshPairing = null;
            ReleaseLocal();
            StopRemote(null);
            pictures.Clear();
            pngs.Clear();
            SceneManager.sceneLoaded -= OnScene;
            var editor = panel?.Q<PartyEditorView>();
            Hook(null);
            if (pairing?.parent != null)
                pairing.RemoveFromHierarchy();
            if (manager == null && settings?.panel != null)
                settings.SetEnabled(true);
            manager = null;
            editor?.Q<CharacterEquipmentPopup>()?.RefreshLayout();
            editor?.RefreshRosterLayout();
            Application.runInBackground = previousBackground;
            room = null;
        }
        void OnDestroy()
        {
            if (room == this)
                Shutdown();
        }
    }
}
