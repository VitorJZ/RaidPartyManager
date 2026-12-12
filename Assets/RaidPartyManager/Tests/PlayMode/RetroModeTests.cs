using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Tests
{
    public sealed class RetroModeTests
    {
        private const string Pref = "Art.RetroMode";
        private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
        private static Type Presentation(string name) =>
            typeof(BattlePrototype).Assembly.GetType("RaidPartyManager.Presentation." + name);
        private static readonly PropertyInfo Mode = Presentation("RetroMode").GetProperty("Enabled", Hidden);
        private int? previous;

        [SetUp]
        public void Begin()
        {
            previous = PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetInt(Pref) : null;
            Mode.SetValue(null, false);
        }

        [TearDown]
        public void End()
        {
            Mode.SetValue(null, previous.GetValueOrDefault() == 1);
            if (!previous.HasValue) PlayerPrefs.DeleteKey(Pref);
            PlayerPrefs.Save();
        }

        private static void Key(VisualElement overlay, KeyCode key)
        {
            using var press = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = key });
            press.target = overlay;
            overlay.SendEvent(press);
        }

        private static void CheckFrame(VisualElement overlay)
        {
            Assert.That(overlay, Is.Not.Null);
            var frame = (Texture2D)overlay.Q<Image>().image;
            Assert.That(frame.width, Is.EqualTo(256));
            Assert.That(frame.height, Is.EqualTo(240));
            Assert.That(frame.filterMode, Is.EqualTo(FilterMode.Point));
            var colors = ((Color32[])Presentation("NesCanvas").GetField("Palette", Hidden).GetValue(null)).ToHashSet();
            Assert.That(colors.Count, Is.EqualTo(54));
            var shown = frame.GetPixels32().Distinct().ToArray();
            Assert.That(shown.Length, Is.GreaterThan(4));
            Assert.That(shown.All(colors.Contains), Is.True);
        }

        [UnityTest]
        public IEnumerator ToggleChangesGraphicsAndAudioAndRestoresBothWithoutReloading()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return new WaitForSecondsRealtime(1.1f);
            var doc = Object.FindAnyObjectByType<PrototypeSceneMenu>().GetComponent<UIDocument>();
            var host = doc.rootVisualElement.panel.visualTree;
            var music = GameObject.Find("Game audio").GetComponents<AudioSource>().Single(s => s.loop);
            var original = music.clip;
            var button = host.Q<Button>("open-settings");
            using (var send = NavigationSubmitEvent.GetPooled())
            {
                send.target = button;
                button.SendEvent(send);
            }
            var toggle = host.Q<Toggle>("settings-retro-mode");
            Assert.That(toggle.text, Is.EqualTo("复古模式"));
            toggle.value = true;
            yield return new WaitForSecondsRealtime(.5f);
            CheckFrame(host.Q("retro-screen"));
            Assert.That(music.clip, Is.Not.Null.And.Not.SameAs(original));
            Assert.That(music.clip.channels, Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetInt(Pref), Is.EqualTo(1));
            var overlay = host.Q("retro-screen");
            Key(overlay, KeyCode.X);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(host.Q("run-settings"), Is.Null);
            Key(overlay, KeyCode.UpArrow);
            yield return null;
            Key(overlay, KeyCode.Z);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(host.Q("run-settings"), Is.Not.Null);
            for (int i=0;i<4;i++)
            {
                Key(overlay, KeyCode.DownArrow);
                yield return null;
            }
            Key(overlay, KeyCode.Z);
            yield return null;
            Assert.That(host.Q("retro-screen"), Is.Null);
            Assert.That(music.clip, Is.SameAs(original));
            Assert.That(host.Q<Toggle>("settings-retro-mode").value, Is.False);
            Assert.That(Object.FindAnyObjectByType<PrototypeSceneMenu>().GetComponent<UIDocument>(), Is.SameAs(doc));
        }

        [UnityTest]
        public IEnumerator SurvivesSceneChangeAndRestoresCamera()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return new WaitForSecondsRealtime(.5f);
            int mask = Camera.main.cullingMask;
            Mode.SetValue(null, true);
            yield return new WaitForSecondsRealtime(.4f);
            var root = Object.FindAnyObjectByType<DockTown>().GetComponent<UIDocument>().rootVisualElement;
            CheckFrame(root.panel.visualTree.Q("retro-screen"));
            Assert.That(Camera.main.cullingMask, Is.Zero);
            Mode.SetValue(null, false);
            Assert.That(Camera.main.cullingMask, Is.EqualTo(mask));
            yield return null;
            Mode.SetValue(null,true);
            yield return SceneManager.LoadSceneAsync("BloodMoonHunt");
            yield return new WaitForSecondsRealtime(.6f);
            var doc = Object.FindAnyObjectByType<BattlePrototype>().GetComponent<UIDocument>();
            CheckFrame(doc.rootVisualElement.panel.visualTree.Q("retro-screen"));
            Assert.That(Camera.main.cullingMask, Is.Zero);
            var music = GameObject.Find("Game audio").GetComponents<AudioSource>().Single(s => s.loop);
            var fight = doc.GetComponent<BattlePrototype>();
            Presentation("GameAudio").GetMethod("BeginBattleMusic", Hidden)
                .Invoke(null, new object[] { fight, "EnemyRedMoonKing" });
            Assert.That(music.clip.name, Is.EqualTo("FC-EnemyRedMoonKing"));
            Mode.SetValue(null, false);
            Assert.That(music.clip, Is.Not.Null);
            Assert.That(music.clip.name, Does.Not.StartWith("FC-"));
            Mode.SetValue(null, true);
            yield return null;
            Assert.That(music.clip.name, Is.EqualTo("FC-EnemyRedMoonKing"));
            Assert.That(doc.GetComponent<BattlePrototype>(), Is.SameAs(fight));
            Assert.That(GameObject.Find("Game audio").GetComponents<AudioSource>().Count(s => s.loop), Is.EqualTo(1));
        }

        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static object Field(object obj, string name) => obj.GetType().GetField(name, Instance).GetValue(obj);
        private static object Screen => Field(Presentation("RetroMode").GetField("instance", Hidden).GetValue(null), "screen");
        private static object[] Rows => ((IEnumerable)Field(Screen, "rows")).Cast<object>().ToArray();
        private static string Name(object row) => (string)Field(row, "element");
        private static string Kind(object row) => (string)Field(row, "kind");
        private static string Label(object row) => (string)Field(row, "label");

        private static void Choose(VisualElement overlay, string element)
        {
            var rows = Rows;
            int target = Array.FindIndex(rows, r => Name(r) == element);
            Assert.That(target, Is.GreaterThanOrEqualTo(0), element + " missing from " + string.Join(", ", rows.Select(Name)));
            int current = (int)Field(Screen, "index");
            for (int i = 0; i < (target - current + rows.Length) % rows.Length; i++) Key(overlay, KeyCode.DownArrow);
            Key(overlay, KeyCode.Z);
        }

        private static void CheckTrade()
        {
            var rows = Rows;
            string menu = string.Join(", ", rows.Select(Label));
            Assert.That(rows.Count(r => Kind(r) == "trade-exit" && Label(r) == "退出交易" && !(bool)Field(r, "disabled")),
                Is.EqualTo(1), menu);
            Assert.That(rows.Any(r => (bool)Field(r, "toolbar") || Kind(r) == "town-return" ||
                Label(r) is "队伍编辑" or "返回城镇" or "离开柜台" or "返回柜台" or "返回主菜单"), Is.False, menu);
        }

        [UnityTest]
        public IEnumerator RetroCounterHasOneExitAndNoCameraWait()
        {
            typeof(BattlePrototype).GetMethod("ResetPlaySession", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var town = Object.FindAnyObjectByType<DockTown>().GetComponent<UIDocument>().rootVisualElement;
            Choose(town.panel.visualTree.Q("retro-screen"), "town-service-Shop");
            yield return DirectLoad("DockShop");
            yield return null;
            Assert.That(Presentation("DockPlayhouse").GetProperty("Moving", Hidden).GetValue(null), Is.False);
            var shop = Object.FindAnyObjectByType<DockShop>();
            var stage = Field(shop, "stage");
            var overlay = shop.GetComponent<UIDocument>().rootVisualElement.panel.visualTree.Q("retro-screen");
            yield return new WaitForSecondsRealtime(.16f);
            foreach (string counter in new[] { "shop-books-counter", "shop-counter", "shop-fusion-counter" })
            {
                Choose(overlay, counter);
                yield return null;
                yield return null;
                Assert.That(stage.GetType().GetProperty("CounterReady", Instance).GetValue(stage), Is.True);
                CheckTrade();
                if (counter != "shop-fusion-counter")
                    Assert.That(Rows.Any(r => Kind(r) == "hold"), Is.True);
                if (counter == "shop-counter")
                {
                    Choose(overlay, "shop-sell");
                    yield return new WaitForSecondsRealtime(.16f);
                    CheckTrade();
                    Assert.That(Rows.Select(Name), Does.Contain("shop-confirm-sale"));
                }
                Key(overlay, KeyCode.X);
                yield return new WaitForSecondsRealtime(.16f);
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("DockShop"));
                Assert.That(Rows.Select(Name), Does.Contain("shop-counter"));
                Assert.That(Rows.Select(Label), Does.Contain("返回城镇"));
                Assert.That(Rows.Any(r => Kind(r) == "trade-exit"), Is.False);
            }
            Key(overlay, KeyCode.X);
            yield return DirectLoad("Town");
        }

        private static IEnumerator DirectLoad(string scene)
        {
            var operation = (AsyncOperation)typeof(PrototypeSceneMenu).GetField("loadingScene", Hidden).GetValue(null);
            Assert.That(operation, Is.Not.Null, "The scene hand-off must start with the input, without a curtain or turn.");
            yield return operation;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
        }

        [UnityTest]
        public IEnumerator RetroRecruitmentTrainingAndBargainingStayInTheMarket()
        {
            typeof(BattlePrototype).GetMethod("ResetPlaySession", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("TalentMarket");
            yield return new WaitForSecondsRealtime(.2f);
            var market = Object.FindAnyObjectByType<TalentMarket>();
            var overlay = market.GetComponent<UIDocument>().rootVisualElement.panel.visualTree.Q("retro-screen");
            foreach (string entry in new[] { "market-list-open", "market-super-trainer", "market-broker" })
            {
                Choose(overlay, entry);
                yield return new WaitForSecondsRealtime(.16f);
                CheckTrade();
                if (entry == "market-list-open")
                {
                    Assert.That(Kind(Rows[(int)Field(Screen, "index")]), Is.EqualTo("candidate"));
                    Key(overlay, KeyCode.Z);
                    yield return new WaitForSecondsRealtime(.16f);
                    Assert.That(Rows.Select(Name), Does.Contain("confirm-market-recruit"));
                    CheckTrade();
                }
                if (entry == "market-broker") Choose(overlay, "broker-leave");
                else Key(overlay, KeyCode.X);
                yield return new WaitForSecondsRealtime(.16f);
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("TalentMarket"));
                Assert.That(Rows.Select(Name), Does.Contain("market-list-open"));
                Assert.That(Rows.Select(Label), Does.Contain("队伍编辑"));
            }
        }

        [Test]
        public void EveryOneShotHasFiniteQuantizedChipSamples()
        {
            var render = Presentation("RetroEffects").GetMethod("Render", Hidden);
            var enumeration = Presentation("SoundCue");
            int count=0;
            foreach (object cue in Enum.GetValues(enumeration))
            {
                if (cue.ToString() == "None" || cue.ToString().StartsWith("Amb")) continue;
                var samples = (float[])render.Invoke(null, new[] { cue });
                Assert.That(samples, Is.Not.Null.And.Not.Empty, cue.ToString());
                Assert.That(samples.Any(sample => Mathf.Abs(sample) > .05f), Is.True, cue.ToString());
                Assert.That(samples.All(sample => Mathf.Abs(sample) < .8f &&
                    Mathf.Abs(sample*127-Mathf.Round(sample*127)) < .0001f), Is.True, cue.ToString());
                count++;
            }
            Assert.That(count, Is.GreaterThanOrEqualTo(205));
        }
    }
}
