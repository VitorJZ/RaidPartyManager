using System;
using System.Collections;
using System.IO;
using System.Linq;
using RaidPartyManager.Presentation;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RaidPartyManager.Tests
{
    public sealed class ImmersiveModeTests
    {
        [Serializable]
        class Command
        {
            public string op, token, label, value, viewerId, avatar, resume, market;
            public int revision, question, option;
            public long amount;
            public int id, sequence, cursor;
        }
        [Serializable]
        class Control
        {
            public string kind, label;
            public int id;
            public bool disabled;
        }
        [Serializable]
        class Member
        {
            public int position, capacity;
            public string name;
        }
        [Serializable]
        class Desk
        {
            public string page, title;
            public string[] combatants;
            public Control[] controls;
            public Member[] members;
        }
        [Serializable]
        class Reply
        {
            public string status, token, error, resume, stream, streamStatus, audienceUrl, audienceQr, inviteNetwork;
            public bool hasLanInvite, hasWanInvite;
            public Desk desk;
            public Audience audience;
            public Avatar[] avatars;
        }
        [Serializable]
        class Avatar
        {
            public string key, name, art;
        }
        [Serializable]
        class Audience
        {
            public int seat;
            public ViewerInfo[] online;
            public Chat[] messages;
            public Predictions predictions;
        }
        [Serializable]
        class Predictions
        {
            public long chips, prizes;
            public Card[] floors;
        }
        [Serializable]
        class Card
        {
            public string key;
            public int revision;
            public bool entered, locked, settled;
            public Question[] questions;
        }
        [Serializable]
        class Question
        {
            public int answer;
            public Option[] options;
        }
        [Serializable]
        class Option
        {
            public long odds, mine, pool, automatic;
        }
        [Serializable]
        class ViewerInfo
        {
            public int seat;
            public string viewerId, art;
        }
        [Serializable]
        class Chat
        {
            public int number;
            public string viewerId, art, text;
            public bool departure;
        }
        string address, manager, viewer, savePath, responseJson;
        const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
        static readonly Type Flow = typeof(AdventureEventHub).Assembly.GetType("RaidPartyManager.Presentation.AdventureFlow");

        [SetUp]
        public void ResetRun()
        {
            Flow.GetMethod("Reset", Static).Invoke(null, null);
            savePath = Path.Combine(Application.temporaryCachePath, $"immersive-test-{Guid.NewGuid():N}.json");
            Flow.GetField("checkpointPathOverride", Static).SetValue(null, savePath);
        }
        MonoBehaviour room;
        VisualElement root;
        Reply reply;
        int sequence;

        static void Press(VisualElement element)
        {
            Assert.NotNull(element);
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = element;
            element.SendEvent(evt);
        }

        string lanAddress, wanAddress;
        IEnumerator Pair(string scene = "Town", bool openBoth = false, bool managerOnWan = false)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            root = UnityEngine.Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            yield return new WaitForSecondsRealtime(2);
            Press(root.Q("open-settings"));
            yield return null;
            Press(root.Q("settings-immersive"));
            yield return null;
            var pair = root.Q("immersive-pairing");
            Assert.NotNull(pair);
            room = GameObject.Find("沉浸模式").GetComponent<MonoBehaviour>();
            if (pair.Query<Label>().ToList().Any(label => label.text?.Contains("未找到局域网地址") == true))
                Assert.Ignore("测试主机需要可用的局域网地址");
            var code = pair.Q<Image>("immersive-invite-qr");
            Assert.NotNull(code.image);
            Assert.AreEqual(1, pair.Query<Image>().ToList().Count(image => image.image != null));
            var managerCode = code.image;
            var role = pair.Q<DropdownField>("immersive-role");
            role.index = 1;
            Assert.That(code.image, Is.Not.EqualTo(managerCode));
            role.index = 0;
            Assert.That(code.image, Is.EqualTo(managerCode));
            lanAddress = address = pair.Q<Label>("immersive-network-status").text.Split(' ').Last();
            if (openBoth)
            {
                // A loopback origin exercises the tunnel's real HTTP listener without provisioning a public URL.
                const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                var roomType = room.GetType();
                var endpoint = roomType.GetField("remoteServer", fields);
                var remote = Activator.CreateInstance(endpoint.FieldType, fields, null, new object[] { IPAddress.Loopback,
                    Resources.Load<TextAsset>("ImmersiveController").text, roomType.GetField("pngs", fields).GetValue(room),
                    Resources.Load<TextAsset>("StageHlsPlayer").bytes, true }, null);
                endpoint.SetValue(room, remote);
                wanAddress = (string)endpoint.FieldType.GetProperty("Address", fields).GetValue(remote);
                roomType.GetMethod("PublishRemoteInvites", fields).Invoke(room, new object[] { new Uri(wanAddress) });
                pair.Q<DropdownField>("immersive-network").index = 1;
                Assert.That(code.image, Is.Not.EqualTo(managerCode));
                pair.Q<DropdownField>("immersive-network").index = 0;
                Assert.That(code.image, Is.EqualTo(managerCode));
            }
            if (managerOnWan) address = wanAddress;
            yield return Send("confirm", Field(managerOnWan ? "remoteManagerInvite" : "managerInvite"));
            Assert.AreEqual("manager", reply.status, reply.error);
            manager = reply.token;
            Assert.IsNull(root.Q("immersive-pairing"));
            yield return new WaitForSecondsRealtime(.4f);
            yield return State();
        }

        string Field(string name) =>
            (string)room.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(room);
        IEnumerator State() => Send("state", manager);
        IEnumerator Act(Control c) => Send("act", manager, c);
        IEnumerator Send(string op, string token, Control c = null, string text = null,
            string viewerId = null, string avatar = null, int seat = 0, int cursor = 0,
            string market = null, long amount = 0, int revision = 0, int option = 0, string resume = null)
        {
            var json = JsonUtility.ToJson(new Command
            {
                op = op, token = token, id = c?.id ?? seat, label = c?.label, value = text, sequence = ++sequence,
                viewerId = viewerId, avatar = avatar, cursor = cursor, market = market, amount = amount,
                revision = revision, option = option, resume = resume
            });
            var call = Task.Run(() =>
                                {
                                    using var client = new WebClient { Proxy = null, Encoding = Encoding.UTF8 };
                                    client.Headers[HttpRequestHeader.ContentType] = "application/json";
                                    return client.UploadString(address + "/room", json);
                                });
            float until = Time.realtimeSinceStartup + 8;
            while (!call.IsCompleted && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.True(call.IsCompleted, "局域网请求超时");
            responseJson = call.GetAwaiter().GetResult();
            reply = JsonUtility.FromJson<Reply>(responseJson);
        }

        Control Find(string label) => reply.desk.controls.FirstOrDefault(c => c.label == label && !c.disabled);

        static readonly bool[] BothManagerNetworks = { false, true };
        [UnityTest]
        public IEnumerator MixedNetworksShareManagerInvitationsAndSeats([ValueSource(nameof(BothManagerNetworks))] bool managerOnWan)
        {
            yield return Pair(openBoth: true, managerOnWan: managerOnWan);
            string managerAddress = address;
            yield return Send("invite", manager);
            Assert.AreEqual(managerOnWan ? "wan" : "lan", reply.inviteNetwork);
            Assert.IsTrue(reply.hasWanInvite && reply.hasLanInvite);
            string firstQr = reply.audienceQr;
            yield return Send("invite", manager, text: managerOnWan ? "lan" : "wan");
            Assert.AreNotEqual(firstQr, reply.audienceQr);
            string localGuest = null;
            foreach (var network in new[] { "lan", "wan" })
            {
                address = managerAddress;
                yield return Send("invite", manager, text: network);
                address = network == "lan" ? lanAddress : wanAddress;
                string link = reply.audienceUrl;
                StringAssert.StartsWith(address + "/#a.", link);
                string invitation = new Uri(link).Fragment.Substring(3);
                yield return Send("cast", invitation);
                yield return Send("join", invitation, viewerId: network, avatar: reply.avatars[0].key);
                string guest = reply.token;
                yield return Send("seat", guest, seat: 1);
                if (network == "lan") { Assert.AreEqual(1, reply.audience.seat); localGuest = guest; }
                else
                {
                    Assert.AreEqual("error", reply.status);
                    yield return Send("seat", guest, seat: 2);
                    Assert.AreEqual(2, reply.audience.online.Length);
                }
            }
            address = lanAddress;
            yield return Send("state", localGuest);
            Assert.AreEqual(2, reply.audience.online.Single(g => g.viewerId == "wan").seat);
            address = managerAddress;
            yield return State();
            Assert.AreEqual("manager", reply.status);
        }

        [UnityTest]
        public IEnumerator StreamStartsWithManagerAndOnlyEightAdmittedViewersCanWatch()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || Application.isEditor && Application.isBatchMode)
                Assert.Ignore("舞台画面测试需要运行中的游戏窗口");
            yield return Pair();
            float deadline = Time.realtimeSinceStartup + 18;
            while (string.IsNullOrEmpty(reply.stream) && Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForSecondsRealtime(.15f);
                yield return State();
            }
            Assert.IsNotEmpty(reply.stream, reply.streamStatus);
            var managerUrl = reply.stream;
            using var client = new WebClient { Proxy = null };
            StringAssert.Contains("#EXT-X-MAP", client.DownloadString(address + managerUrl));
            string invitation = Field("guestInvite");
            yield return Send("cast", invitation);
            string avatar = reply.avatars[0].key, first = null, firstMedia = null;
            for (int i = 0; i < 8; i++)
            {
                yield return Send("join", invitation, viewerId: "观众" + i, avatar: avatar);
                Assert.AreEqual("audience", reply.status);
                Assert.IsNotEmpty(reply.stream);
                Assert.AreNotEqual(managerUrl, reply.stream);
                if (i == 0) { first = reply.token; firstMedia = reply.stream; }
            }
            yield return Send("join", invitation, viewerId: "第九位", avatar: avatar);
            Assert.AreEqual("audience", reply.status);
            Assert.IsTrue(string.IsNullOrEmpty(reply.stream));
            StringAssert.Contains("直播席已满", reply.streamStatus);
            string waitingViewer = reply.token;
            var init = client.DownloadData(new Uri(new Uri(address + firstMedia), "init.mp4"));
            StringAssert.Contains("avc1", Encoding.ASCII.GetString(init));
            StringAssert.Contains("mp4a", Encoding.ASCII.GetString(init));
            yield return Send("leave", first);
            var refused = Assert.Throws<WebException>(() => client.DownloadData(address + firstMedia));
            Assert.AreEqual(HttpStatusCode.Forbidden, ((HttpWebResponse)refused.Response).StatusCode);
            Assert.IsNotEmpty(client.DownloadData(address + managerUrl));
            yield return Send("state", waitingViewer);
            Assert.IsNotEmpty(reply.stream);
            Assert.IsNotEmpty(client.DownloadData(address + reply.stream));
        }

        [UnityTest]
        public IEnumerator InteractiveModeHostsAudienceWhileTheComputerControlsTheGame()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return new WaitForSecondsRealtime(2);
            root = UnityEngine.Object.FindAnyObjectByType<DockTown>().GetComponent<UIDocument>().rootVisualElement;
            Press(root.Q("open-settings"));
            Press(root.Q("settings-interactive"));
            var pair = root.Q("immersive-pairing");
            Assert.NotNull(pair);
            room = GameObject.Find("互动模式").GetComponent<MonoBehaviour>();
            var status = pair.Q<Label>("immersive-network-status").text;
            if (status.Contains("未找到局域网地址")) Assert.Ignore("测试主机需要可用的局域网地址");
            Assert.IsNull(pair.Q("immersive-role"));
            Assert.IsNull(Field("managerInvite"));
            Assert.IsNull(Field("manager"));
            Assert.NotNull(pair.Q<Image>("immersive-invite-qr").image);
            Assert.NotNull(room.GetComponent("StageBroadcast"));
            address = status.Split(' ').Last();
            string invite = Field("guestInvite");

            yield return Send("confirm", invite);
            Assert.AreEqual("error", reply.status);
            yield return Send("cast", invite);
            var avatar = reply.avatars[0];
            yield return Send("join", invite, viewerId: "互动观众", avatar: avatar.key);
            Assert.AreEqual("audience", reply.status);
            Assert.That(reply.desk?.page, Is.Null.Or.Empty);
            Assert.That(reply.desk?.controls, Is.Null.Or.Empty);
            viewer = reply.token;
            yield return Send("act", viewer, new Control { id = 1, label = "队伍编辑" });
            Assert.AreEqual("error", reply.status);

            Press(pair.Q("close-interactive-invite"));
            yield return new WaitForSecondsRealtime(.45f);
            Assert.IsFalse(root.panel.visualTree.ClassListContains("immersive-stage"));
            Assert.That(root.Q("town-content").resolvedStyle.opacity, Is.GreaterThan(.99f));
            Press(root.Q("open-town-editor"));
            Assert.NotNull(root.Q("party-editor"));
            Press(root.Q("back-party-editor"));
            yield return Send("seat", viewer, seat: 1);
            Assert.AreEqual(1, reply.audience.seat);
            yield return Send("say", viewer, text: "电脑端开打");
            Assert.That(reply.audience.messages.Any(line => line.text == "电脑端开打"), Is.True);
            Assert.That(root.panel.visualTree.Q("audience-danmaku"), Is.Not.Null);
            if (!Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                float streamDeadline = Time.realtimeSinceStartup + 18;
                while (string.IsNullOrEmpty(reply.stream) && Time.realtimeSinceStartup < streamDeadline)
                {
                    yield return new WaitForSecondsRealtime(.15f);
                    yield return Send("state", viewer);
                }
                Assert.IsNotEmpty(reply.stream, reply.streamStatus);
                using var client = new WebClient { Proxy = null };
                StringAssert.Contains("#EXT-X-MAP", client.DownloadString(address + reply.stream));
            }

            Press(root.Q("town-service-Tavern"));
            float deadline = Time.realtimeSinceStartup + 10;
            while (SceneManager.GetActiveScene().name != "Tavern" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual("Tavern", SceneManager.GetActiveScene().name);
            yield return new WaitForSecondsRealtime(2);
            root = UnityEngine.Object.FindAnyObjectByType<TavernRoom>().GetComponent<UIDocument>().rootVisualElement;
            Assert.That(root.Q("tavern-content").resolvedStyle.opacity, Is.GreaterThan(.99f));
            yield return Send("state", viewer);
            Assert.AreEqual("audience", reply.status);
            Assert.AreEqual(1, reply.audience.seat);

            Press(root.Q("open-settings"));
            Press(root.Q("settings-interactive"));
            pair = root.Q("immersive-pairing");
            Assert.NotNull(pair);
            Assert.AreEqual(invite, Field("guestInvite"), "Reopening settings should preserve the invite and its viewers.");
            yield return Send("leave", viewer);
            Assert.AreEqual("ended", reply.status);
            yield return Send("cast", invite);
            Assert.AreEqual("cast", reply.status, "The last viewer leaving should not end the room.");
            Press(pair.Q("end-interactive"));
            yield return null;
            Assert.IsNull(GameObject.Find("互动模式"));
            Assert.IsNull(root.panel.visualTree.Q("audience-danmaku"));
        }

        [UnityTest]
        public IEnumerator ManagerOpensPagesOnPhoneAndRestoresStageAfterDisconnect()
        {
            yield return Pair();
            Assert.AreEqual(4, reply.desk.members.Length);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, reply.desk.members.Select(m => m.position));
            Assert.That(reply.desk.members.Where(m => !string.IsNullOrEmpty(m.name)).All(m => m.capacity > 0));
            var town = SceneManager.GetActiveScene();
            var team = Find("队伍编辑");
            Assert.NotNull(team);
            yield return Act(team);
            yield return null;
            yield return State();
            Assert.AreEqual("party-editor", reply.desk.page);
            Assert.Zero(root.Q("party-editor").resolvedStyle.opacity);
            Assert.AreEqual(town, SceneManager.GetActiveScene());
            yield return Act(team);
            Assert.AreEqual("error", reply.status);
            yield return State();
            yield return Act(Find("返回"));
            yield return null;
            yield return State();
            var tavern = Find("酒馆");
            Assert.NotNull(tavern);
            yield return Act(tavern);
            yield return WaitForDeskPage("tavern-room", "德州扑克");
            Assert.AreEqual("Tavern", SceneManager.GetActiveScene().name);
            var document = UnityEngine.Object.FindAnyObjectByType<TavernRoom>().GetComponent<UIDocument>().rootVisualElement;
            Assert.Zero(document.Q("tavern-content").resolvedStyle.opacity);
            Vector3 wide = Camera.main.transform.position;
            yield return Act(Find("德州扑克"));
            yield return WaitForDeskPage("tavern-holdem-table", "付盲注并发牌");
            Assert.That(Camera.main.transform.position.z, Is.GreaterThan(wide.z + 4));
            yield return Act(Find("付盲注并发牌"));
            yield return State();
            Assert.That(reply.desk.controls.Any(c => c.kind == "note" && c.label.Contains("盖牌")));
            Assert.That(reply.desk.controls.Count(c => c.kind == "note" &&
                (c.label.Contains("盖牌") || c.label.Contains("弃牌"))), Is.EqualTo(3));
            Assert.That(reply.desk.controls.Any(c => c.kind == "note" && c.label.Contains("金币")));
            yield return Act(Find("离桌"));
            yield return State();
            yield return Act(Find("确认离桌"));
            yield return WaitForDeskPage("tavern-room", "德州扑克");
            Assert.That(Vector3.Distance(Camera.main.transform.position, wide), Is.LessThan(.01f));
            Assert.That(reply.desk.controls.Any(c => c.kind == "town-return" && c.label == "返回城镇"));
            yield return Send("leave", manager);
            yield return null;
            Assert.AreEqual("ended", reply.status);
            Assert.That(document.Q("tavern-content").resolvedStyle.opacity, Is.GreaterThan(.99f));
            Assert.False(document.panel.visualTree.ClassListContains("immersive-stage"));
        }

        private IEnumerator WaitForDeskPage(string expected, string readyButton)
        {
            float deadline = Time.realtimeSinceStartup + 12;
            do
            {
                yield return State();
                if (reply.desk?.page == expected &&
                    reply.desk.controls.Any(control => !control.disabled && control.label == readyButton))
                    yield break;
                yield return null;
            } while (Time.realtimeSinceStartup < deadline);
            Assert.Fail($"手机面板未就绪：{expected} / {readyButton}，当前页 {reply.desk?.page}");
        }

        [UnityTest]
        public IEnumerator AudienceCanChooseASeatAndChatWithoutSharingHistoryWithTheManager()
        {
            yield return Pair();
            var row = GameObject.Find("Mist Dock Playhouse").transform.Find("Stalls/Front row");
            var extras = row.Cast<Transform>().Where(chair => chair.childCount > 0)
                .Select(chair => chair.GetChild(0).GetComponent<MeshRenderer>()).ToArray();
            Assert.That(extras, Has.Length.EqualTo(8));
            Assert.That(extras.All(sitter => sitter.forceRenderingOff), Is.True, "空座应保持空着");
            string ticket = Field("guestInvite");
            yield return Send("cast", ticket);
            Assert.That(reply.avatars.Length, Is.GreaterThanOrEqualTo(8));
            var first = reply.avatars[0];
            var second = reply.avatars[1];

            yield return Send("join", ticket);
            Assert.AreEqual("error", reply.status);
            yield return Send("join", ticket, viewerId: "海风", avatar: first.key);
            viewer = reply.token;
            Assert.AreEqual(0, reply.audience.seat);
            yield return Send("join", ticket, viewerId: "海风", avatar: second.key);
            Assert.AreEqual("error", reply.status);
            yield return Send("join", ticket, viewerId: "观星人", avatar: second.key);
            string other = reply.token;
            Assert.AreEqual(2, reply.audience.online.Length);
            yield return Send("seat", viewer, seat: 2);
            Assert.AreEqual(2, reply.audience.seat);
            yield return Send("seat", other, seat: 2);
            Assert.AreEqual("error", reply.status);
            yield return Send("seat", viewer, seat: 3);
            Assert.AreEqual(3, reply.audience.seat);
            yield return Send("act", viewer);
            Assert.AreEqual("error", reply.status);

            yield return Send("say", other, text: "前排稳住！");
            Assert.AreEqual("audience", reply.status, reply.error);
            yield return Send("state", viewer);
            var comment = reply.audience.messages.Single();
            Assert.AreEqual("观星人", comment.viewerId);
            Assert.AreEqual(second.art, comment.art);
            Assert.AreEqual("前排稳住！", comment.text);
            yield return Send("state", viewer, cursor: comment.number);
            Assert.IsEmpty(reply.audience.messages);

            var desktop = root.panel.visualTree;
            Assert.That(desktop.Q("audience-message"), Is.Not.Null);
            Assert.That(desktop.Q("audience-speech"), Is.Null);
            Assert.That(row.Find("Seat L2/观众 海风").GetComponent<MeshRenderer>().forceRenderingOff, Is.False);
            Assert.That(extras.All(sitter => sitter.forceRenderingOff), Is.True);
            yield return State();
            Assert.AreEqual("manager", reply.status);
            StringAssert.DoesNotContain("前排稳住", responseJson);
            StringAssert.DoesNotContain("观星人", responseJson);

            yield return Send("leave", viewer);
            yield return Send("seat", other, seat: 3);
            Assert.AreEqual(3, reply.audience.seat);
            Assert.That(reply.audience.messages.Any(m => m.departure && m.text == "海风离开了剧场"));
            Assert.That(desktop.Q("audience-departure"), Is.Not.Null);
            yield return State();
            yield return new WaitForSecondsRealtime(10);
            Assert.False(desktop.ClassListContains("immersive-stage"));
            Assert.That(extras.All(sitter => !sitter.forceRenderingOff), Is.True, "退出沉浸模式后恢复 AI 观众");
        }

        [UnityTest]
        public IEnumerator EventChoiceUsesTheExistingRewardAndCannotBeReplayed()
        {
            yield return Pair();
            Flow.GetField("inspection", Static).SetValue(null, null);
            Flow.GetMethod("OpenHub", Static, null, Type.EmptyTypes, null).Invoke(null, null);
            float until = Time.realtimeSinceStartup + 8;
            while (SceneManager.GetActiveScene().name != "EventSelect" && Time.realtimeSinceStartup < until)
                yield return null;
            yield return new WaitForSecondsRealtime(2);
            yield return State();
            Assert.AreEqual("EventSelect", SceneManager.GetActiveScene().name);
            var eventChoice = reply.desk.controls.First(c => c.kind == "button" && c.label.Contains("捡到钱了"));
            yield return Act(eventChoice);
            Control collect = null;
            until = Time.realtimeSinceStartup + 10;
            while (collect == null && Time.realtimeSinceStartup < until)
            {
                yield return new WaitForSecondsRealtime(.15f);
                yield return State();
                collect = Find("拾起钱袋");
            }
            Assert.NotNull(collect, reply.desk.title + " · " + string.Join(" / ", reply.desk.controls.Select(c => c.label)));
            yield return Act(collect);
            yield return new WaitForSecondsRealtime(1);
            yield return Act(collect);
            Assert.AreEqual("error", reply.status);
        }

        [UnityTest]
        public IEnumerator BattleControlsKeepTheLiveRosterAndHudOnThePhone()
        {
            yield return Pair("BattlePrototype");
            Assert.That(reply.desk.combatants, Is.Not.Empty);
            Assert.That(reply.desk.combatants.Any(s => s.Contains("/")));
            Assert.That(root.Q("battle-apron").resolvedStyle.scale.value.x, Is.Zero);
            Assert.That(root.Q("combatant-caption").resolvedStyle.scale.value.x, Is.Zero);
            yield return Send("leave", manager);
            yield return null;
            Assert.That(root.Q("battle-apron").resolvedStyle.scale.value.x, Is.EqualTo(1f));
        }

        AdventureRun StartCampaign()
        {
            var host = UnityEngine.Object.FindAnyObjectByType<DockTown>();
            var art = (AdventureContentAsset)typeof(DockTown).GetField("assets", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(host);
            Flow.GetMethod("Select", Static, null, new[] { typeof(AdventureContentAsset), typeof(bool), typeof(bool) }, null)
                .Invoke(null, new object[] { art, false, true });
            var content = art.Encounter;
            return (AdventureRun)Flow.GetMethod("StartRoute", Static).Invoke(null, new object[] { content,
                content.Party.Take(2).Select(unit => unit.Character).ToArray() });
        }

        [UnityTest]
        public IEnumerator ViewerBetsArePrivateRejoinableAndUpdateBothPhones()
        {
            yield return Pair();
            var run = StartCampaign();
            string invitation = Field("guestInvite");
            yield return Send("cast", invitation);
            var avatar = reply.avatars[0].key;
            yield return Send("join", invitation, viewerId: "甲", avatar: avatar);
            var first = reply.token;
            var recovery = reply.resume;
            var market = reply.audience.predictions.floors.Single();
            Assert.AreEqual(10000, reply.audience.predictions.chips);
            Assert.AreEqual(5, market.questions.Length);
            Assert.True(market.questions.All(q => q.answer == -1));
            yield return Send("join", invitation, viewerId: "乙", avatar: avatar);
            var second = reply.token;
            yield return Send("bet", first, market: market.key, amount: 400);
            Assert.AreEqual("audience", reply.status, reply.error);
            Assert.AreEqual(9600, reply.audience.predictions.chips);
            var quote = reply.audience.predictions.floors[0].questions[0].options[0];
            yield return Send("state", second);
            var publicQuote = reply.audience.predictions.floors[0].questions[0].options[0];
            Assert.AreEqual(quote.odds, publicQuote.odds);
            Assert.AreEqual(400, publicQuote.pool);
            Assert.AreEqual(0, publicQuote.mine);
            yield return Send("bet", first, market: market.key, amount: 400);
            Assert.AreEqual("error", reply.status);
            yield return Send("leave", first);
            yield return Send("join", invitation, viewerId: "甲", avatar: avatar);
            Assert.AreEqual("error", reply.status);
            yield return Send("join", invitation, viewerId: "甲", avatar: avatar, resume: recovery);
            Assert.AreEqual(9600, reply.audience.predictions.chips);
            Assert.AreEqual(400, reply.audience.predictions.floors[0].questions[0].options[0].mine);
            yield return Send("leave", reply.token);
            run.Predictions.Lock(run.Predictions.ForFloor(run.Floor));
            yield return Send("state", second);
            Assert.Zero(reply.audience.predictions.chips);
            Assert.AreEqual(10000, reply.audience.predictions.floors[0].questions.SelectMany(q => q.options).Sum(o => o.automatic));
            yield return Send("join", invitation, viewerId: "甲", avatar: avatar, resume: recovery);
            Assert.Zero(reply.audience.predictions.chips);
            var locked = reply.audience.predictions.floors[0].questions.SelectMany(q => q.options).ToArray();
            Assert.AreEqual(9600, locked.Sum(o => o.automatic));
            Assert.AreEqual(400, locked.Sum(o => o.mine - o.automatic));
            Assert.AreEqual(20000, locked.Sum(o => o.pool));
            yield return Send("bet", manager, market: market.key, amount: 100);
            Assert.AreEqual("error", reply.status);
            yield return State();
            StringAssert.DoesNotContain(market.key, responseJson);
            StringAssert.DoesNotContain(recovery, responseJson);
        }

        [UnityTest]
        public IEnumerator FinalCurtainReopensForTheActualWinningAvatarAndReturnsToMenu()
        {
            yield return Pair();
            var source = StartCampaign();
            var host = UnityEngine.Object.FindAnyObjectByType<DockTown>();
            var art = (AdventureContentAsset)typeof(DockTown).GetField("assets", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(host);
            var content = art.Encounter;
            var saved = source.CaptureProgressCheckpoint();
            saved.Floor = 4;
            saved.Stage = DockRoute.Stages;
            saved.Options = new[] { NodeKind.Boss };
            var run = AdventureRun.RestoreCheckpoint(saved, content.CharacterCatalog, content.StartingEquipment.Concat(content.SkillBooks), false);
            Flow.GetField("route", Static).SetValue(null, run);
            Flow.GetProperty("Active", Static).SetValue(null, run);
            var invitation = Field("guestInvite");
            yield return Send("cast", invitation);
            var avatar = reply.avatars[3].key;
            yield return Send("join", invitation, viewerId: "前排冠军", avatar: avatar);
            var ticket = reply.token;
            yield return Send("seat", ticket, seat: 2);
            Assert.True(run.EnterRoute(0));
            Flow.GetField("destination", Static).SetValue(null, "BloodMoonHunt");
            yield return SceneManager.LoadSceneAsync("BloodMoonHunt");
            yield return null;
            // Use the request the scene automatically started, then reopen at the normal reward checkpoint.
            var encounter = run.Current.Battle;
            var key = encounter.RequestId ?? run.Party.BeginBattle(encounter.Enemies, 400, null).Id;
            run.BindBattle(key);
            var units = run.Party.CaptureFormation(Side.Party).Concat(encounter.Enemies).ToArray();
            var health = units.ToDictionary(u => u.Id, u => u.Side == Side.Party ? 1 : 0);
            var ratings = units.Select(u => new BattleRating { UnitId = u.Id, Side = u.Side, Name = u.Character.Name,
                ScoreTenths = 75 }).ToArray();
            var result = new BattleResult(key, BattleOutcome.Victory, health, Array.Empty<BattleEvent>(), ratings: ratings);
            Assert.True(run.Party.TryFinishBattle(result, out _));
            Assert.True(run.SettleBattle(result, out _));
            var reward = run.RecordBattleRewards(1, Array.Empty<EquipmentDefinition>());
            yield return SceneManager.LoadSceneAsync("BloodMoonHunt");
            yield return new WaitForSecondsRealtime(.9f);
            Assert.True(reward.ClaimGold(run.Party));
            yield return Send("state", ticket);
            Assert.True(reply.audience.predictions.floors.Last().settled);
            var score = reply.audience.predictions.prizes;
            Flow.GetMethod("FinishCampaign", Static).Invoke(null, null);
            float until = Time.realtimeSinceStartup + 14;
            bool closed = false, climbed = false;
            var block = new MaterialPropertyBlock();
            while (SceneManager.GetActiveScene().name != "MainMenu" && Time.realtimeSinceStartup < until)
            {
                yield return State();
                yield return Send("state", ticket);
                var house = UnityEngine.Object.FindAnyObjectByType<DockPlayhouse>();
                if (house == null) continue;
                house.transform.Find("Curtain L").GetComponent<MeshRenderer>().GetPropertyBlock(block);
                if (block.GetFloat("_Travel") < .01f) closed = true;
                var figure = GameObject.Find("领奖 · 前排冠军");
                if (figure && Mathf.Abs(figure.transform.localPosition.x) < .015f && figure.transform.localPosition.y > 1.64f &&
                    GameObject.Find("颁发金章") && block.GetFloat("_Travel") > .99f)
                {
                    figure.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                    Assert.AreEqual(avatar, block.GetTexture("_MainTex").name);
                    Assert.AreEqual(0, block.GetVector("_MainTex_ST").w, "奖台上的观众应保持全身形象");
                    Assert.True(GameObject.Find("观众 前排冠军").GetComponent<MeshRenderer>().forceRenderingOff);
                    var label = UnityEngine.Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree.Q("audience-award-caption");
                    Assert.That(label.Query<Label>().ToList().Any(l => l.text.Contains("前排冠军") && l.text.Contains(score.ToString("N0"))));
                    climbed = true;
                }
                yield return new WaitForSecondsRealtime(.12f);
            }
            Assert.True(closed);
            Assert.True(climbed);
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
        }

        [TearDown]
        public void TearDown()
        {
            if (room != null)
                room.GetType().GetMethod("End", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(room, null);
            Flow.GetMethod("ClearSceneContext", Static).Invoke(null, null);
            Flow.GetField("checkpointPathOverride", Static).SetValue(null, null);
            PlayerPrefs.DeleteKey("RaidPartyManager.Guide.v1:" + savePath);
            File.Delete(savePath);
            File.Delete(savePath + ".tmp");
        }
    }
}
