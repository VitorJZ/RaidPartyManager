using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Presentation;
using RaidPartyManager.Run;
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
        public void End() => Restore(previous);

        private static void Restore(int? previous)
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

        [Test]
        public void SuperHeroKeepsAnimatedGlintsInRosterMenuAndBattle()
        {
            var cast = Presentation("RetroCast");
            var draw = cast.GetMethod("Draw", Hidden);
            var match = cast.GetMethod("Match", Hidden);
            var canvas = Activator.CreateInstance(Presentation("NesCanvas"), true);
            var clear = canvas.GetType().GetMethod("Clear", Instance);
            var copy = canvas.GetType().GetMethod("CopyTo", Instance);
            var label = (string)match.Invoke(null, new object[] { "1号 超级天弓 · 出战" });
            Assert.That(label, Is.EqualTo("超级天弓"));

            byte[] Frame(string id, string name, bool super, float time, int height)
            {
                clear.Invoke(canvas, new object[] { 0x0f });
                draw.Invoke(null, new object[] { canvas, id, name, 64, 60, height, false, time,
                    false, false, false, super });
                var frame = new byte[256 * 240];
                copy.Invoke(canvas, new object[] { frame });
                return frame;
            }

            foreach (int height in new[] { 17, 26, 30 })
            {
                var normal = Frame("TianGong", null, false, 0, height);
                var hero = Frame("TianGong", null, true, 0, height);
                Assert.That(normal.Count(p => p == 0x27), Is.Zero);
                Assert.That(hero.Count(p => p == 0x27), Is.Positive);
                Assert.That(hero.SequenceEqual(Frame(null, label, false, 0, height)), Is.True);
                Assert.That(hero.SequenceEqual(Frame("TianGong", "天弓", true, .1f, height)), Is.False);
            }
        }

        [Test]
        public void EachEventHasItsOwnSceneryBelowThePrompt()
        {
            var canvas = Activator.CreateInstance(Presentation("NesCanvas"), true);
            var draw = Presentation("RetroScenery").GetMethod("DrawVisit", Hidden);
            var copy = canvas.GetType().GetMethod("CopyTo", Instance);
            var frame = new byte[256 * 240];
            var scenes = new System.Collections.Generic.Dictionary<string, byte[]>();

            void Check(NodeKind node, AdventureEventKind? kind)
            {
                var visit = (AdventureVisit)Activator.CreateInstance(typeof(AdventureVisit), Instance, null,
                    new object[] { node, kind }, null);
                string name = kind?.ToString() ?? node.ToString();
                string scene = kind == AdventureEventKind.RecruitmentWheel ? "DockShop" : "EventSelect";
                Assert.That(draw.Invoke(null, new object[] { canvas, scene, visit, 1f }), Is.True, name);
                copy.Invoke(canvas, new object[] { frame });
                // Compare only visible artwork. Titles, text and the cast cannot make the test pass.
                var band = frame[(76 * 256)..(145 * 256)];
                foreach (var other in scenes)
                    Assert.That(band.SequenceEqual(other.Value), Is.False, name + " duplicates " + other.Key);
                scenes.Add(name, band);
                Assert.That(draw.Invoke(null, new object[] { canvas, "Town", visit, 1f }), Is.False, name);
            }

            foreach (AdventureEventKind kind in Enum.GetValues(typeof(AdventureEventKind))) Check(NodeKind.Event, kind);
            Check(NodeKind.TreasureChest, null);
            Assert.That(draw.Invoke(null, new object[] { canvas, "EventSelect", null, 1f }), Is.False);
        }

        [UnityTest]
        public IEnumerator OnlyTitleChangesGraphicsAndAudioAndRestoresBothWithoutReloading()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return new WaitForSecondsRealtime(1.1f);
            var doc = Object.FindAnyObjectByType<PrototypeSceneMenu>().GetComponent<UIDocument>();
            var host = doc.rootVisualElement.panel.visualTree;
            var music = GameObject.Find("Game audio").GetComponents<AudioSource>().Single(s => s.loop);
            var original = music.clip;
            var button = host.Q<Button>("menu-switch-mode");
            Assert.That(button.text, Is.EqualTo("切换到复古模式"));
            using (var send = NavigationSubmitEvent.GetPooled())
            {
                send.target = button;
                button.SendEvent(send);
            }
            Assert.That(button.text, Is.EqualTo("切换到正常模式"));
            yield return new WaitForSecondsRealtime(.5f);
            CheckFrame(host.Q("retro-screen"));
            Assert.That(music.clip, Is.Not.Null.And.Not.SameAs(original));
            Assert.That(music.clip.channels, Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetInt(Pref), Is.EqualTo(1));
            var overlay = host.Q("retro-screen");
            Key(overlay, KeyCode.F8);
            yield return null;
            Assert.That(Mode.GetValue(null), Is.True);
            Assert.That(host.Q("run-settings"), Is.Null);
            Key(overlay, KeyCode.W);
            yield return null;
            Key(overlay, KeyCode.Z);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(host.Q("quit-game-confirmation"), Is.Not.Null);
            Assert.That(Rows.Select(Name), Is.EqualTo(new[] { "cancel-quit-game", "confirm-quit-game" }));
            Key(overlay, KeyCode.X);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(host.Q("quit-game-confirmation"), Is.Null);
            Key(overlay, KeyCode.X);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(host.Q("run-settings"), Is.Not.Null);
            Assert.That(Rows.Select(Name), Does.Contain("settings-quit-game"));
            Assert.That(Rows.Select(Name), Does.Not.Contain("settings-immersive"));
            Assert.That(Rows.Select(Name), Does.Not.Contain("settings-interactive"));
            Assert.That(host.Q("settings-retro-mode"), Is.Null);
            Assert.That(Rows.Select(Name), Does.Not.Contain("menu-switch-mode"));
            Key(overlay, KeyCode.X);
            yield return new WaitForSecondsRealtime(.25f);
            Choose(overlay, "menu-switch-mode");
            yield return null;
            Assert.That(host.Q("retro-screen"), Is.Null);
            Assert.That(music.clip, Is.SameAs(original));
            Assert.That(button.text, Is.EqualTo("切换到复古模式"));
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

        private static IList ReadCurrentAndReturn(VisualElement overlay)
        {
            var before = Field(Screen, "index");
            Key(overlay, KeyCode.H);
            var book = Field(Screen, "handbook");
            Assert.NotNull(book);
            Assert.IsFalse((bool)book.GetType().GetProperty("Index", Instance).GetValue(book));
            var current = ((IEnumerable)Field(book, "chapters")).Cast<IList>().First();
            Key(overlay, KeyCode.H);
            Assert.IsNull(Field(Screen, "handbook"));
            Assert.AreEqual(before, Field(Screen, "index"));
            return current;
        }

        [Test]
        public void NewLootHasDistinctPixelIconsAndReadableUpgrades()
        {
            var type = Presentation("NesCanvas");
            var canvas = Activator.CreateInstance(type, true);
            var clear = type.GetMethod("Clear", Instance);
            var copy = type.GetMethod("CopyTo", Instance);
            var draw = Presentation("RetroItems").GetMethod("Draw", Hidden);
            var describe = Presentation("EquipmentTooltip").GetMethod("RetroDescription", Hidden);
            var tiles = new System.Collections.Generic.HashSet<string>();
            var frame = new byte[256 * 240];
            foreach (var item in RetroBalance.Additions.Concat(RetroBalance.ExtraBooks))
            foreach (var quality in new[] { ItemQuality.Standard, ItemQuality.Gold, ItemQuality.Diamond })
            {
                var preview = item.WithQuality(quality);
                string detail = (string)describe.Invoke(null, new object[] { preview });
                Assert.That(detail, Does.Contain(preview.Description).And.Not.Contain("<color"), preview.Name);
                Assert.That(preview.Description, Is.Not.Empty, preview.Name);
                clear.Invoke(canvas, new object[] { 0x0f });
                Assert.IsTrue((bool)draw.Invoke(null, new object[] { canvas, preview.Name, 0, 0, 1 }), preview.Name);
                copy.Invoke(canvas, new object[] { frame });
                var tile = Enumerable.Range(0, 16*16).Select(i => frame[i/16*256 + i%16]).ToArray();
                Assert.That(tile.Distinct().Count(), Is.GreaterThan(2), preview.Name);
                Assert.IsTrue(tiles.Add(Convert.ToBase64String(tile)), preview.Name);
            }
        }

        [UnityTest]
        public IEnumerator HandbookHasAllStatusesVoicesAndTraitsAndDoesNotSubmitTheMenu()
        {
            Presentation("AdventureFlow").GetMethod("Reset", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return new WaitForSecondsRealtime(.8f);
            var ui = Presentation("RetroMode").GetField("instance", Hidden).GetValue(null);
            var overlay = (VisualElement)Field(ui, "overlay");
            object before = Field(Screen, "index");
            // Simulate a returning party without changing the player's saved discoveries.
            var field = Presentation("CharacterCodexProgress").GetField("discovered", Hidden);
            var discoveries = field.GetValue(null);
            try
            {
                field.SetValue(null, new System.Collections.Generic.HashSet<string>
                    { "item:guardian-banner", "item:star-chorus", "item:skill-book-01", "item:retired-item" });
                Key(overlay, KeyCode.H);
            }
            finally { field.SetValue(null, discoveries); }
            yield return null;
            var book = Field(Screen, "handbook");
            Assert.NotNull(book);
            var sections = ((IEnumerable)Field(book, "chapters")).Cast<IList>().ToArray();
            Assert.That(sections.Length, Is.EqualTo(9));
            Assert.IsTrue(sections.All(s => s.Count > 0));
            Assert.AreEqual(Enum.GetValues(typeof(StatusKind)).Length, sections[2].Count);
            Assert.AreEqual(Enum.GetValues(typeof(Personality)).Length + 1, sections[3].Count);
            Assert.AreEqual(PlayerMarket.TraitCount + 1, sections[4].Count);
            var entries = sections[6].Cast<object>().Concat(sections[7].Cast<object>()).ToArray();
            foreach (var entry in entries)
                foreach (string key in new[] { "Name", "Tag", "Body" })
                    Assert.That(Field(entry, key)?.ToString() ?? "", Does.Not.Match(@"T[0-3]|稀有度|品质"));
            var titles = entries.Where(row => Field(row, "Tag") is "装备" or "药水" or "技能书" or "首领")
                .Select(row => (string)Field(row, "Name")).ToArray();
            CollectionAssert.Contains(titles, "守护者之旗");
            CollectionAssert.Contains(titles, "群星合鸣");
            CollectionAssert.DoesNotContain(titles, "蜂刺徽针");
            Assert.AreEqual(3, titles.Length);
            foreach (var section in sections)
            foreach (var topic in section)
                Assert.IsFalse(string.IsNullOrWhiteSpace((string)Field(topic, "Body")));
            Key(overlay, KeyCode.Alpha4);
            Key(overlay, KeyCode.D);
            yield return null;
            Assert.AreEqual(1, ((int[])Field(book, "bookmarks"))[3]);
            Key(overlay, KeyCode.LeftArrow);
            Key(overlay, KeyCode.S);
            Key(overlay, KeyCode.S);
            Assert.AreEqual(10, ((int[])Field(book, "bookmarks"))[3], "Reach the last voice from the right column");
            Key(overlay, KeyCode.Alpha3);
            Key(overlay, KeyCode.RightArrow);
            Assert.AreEqual(6, ((int[])Field(book, "bookmarks"))[2]);
            Key(overlay, KeyCode.E);
            Key(overlay, KeyCode.E);
            yield return null;
            Assert.IsNull(Field(Screen, "handbook"));
            Assert.AreEqual(before, Field(Screen, "index"));
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            CheckFrame(overlay);
        }

        [UnityTest]
        public IEnumerator HandbookSuspendsOnlyTheVisibleBattleAndRestoresItsClock()
        {
            Presentation("AdventureFlow").GetMethod("Reset", Hidden).Invoke(null, null);
            typeof(BattlePrototype).GetMethod("ResetPlaySession", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("BattlePrototype");
            yield return new WaitForSecondsRealtime(.4f);
            var fight = Object.FindAnyObjectByType<BattlePrototype>();
            var root = fight.GetComponent<UIDocument>().rootVisualElement;
            var overlay = root.panel.visualTree.Q("retro-screen");
            typeof(BattlePrototype).GetMethod("StartBattle", Instance).Invoke(fight, null);
            yield return new WaitForSecondsRealtime(.4f);
            var clock = typeof(BattlePrototype).GetProperty("DisplayTime", Instance);
            var speed = root.Q<Button>("battle-speed").text;
            Key(overlay, KeyCode.H);
            double at = (double)clock.GetValue(fight);
            Assert.NotNull(Field(Screen, "handbook"));
            Key(overlay, KeyCode.Alpha1);
            yield return new WaitForSecondsRealtime(.45f);
            Assert.AreEqual(at, clock.GetValue(fight));
            CheckFrame(overlay);
            Key(overlay, KeyCode.H);
            yield return new WaitForSecondsRealtime(.1f);
            Assert.Greater((double)clock.GetValue(fight), at);
            Assert.AreEqual(speed, root.Q<Button>("battle-speed").text);
            Assert.IsNull(Field(Screen, "handbook"));
            var readout = typeof(BattlePrototype).GetProperty("DisplayReadout", Instance).GetValue(fight);
            var seen = readout.GetType().GetProperty("LastHit", Instance);
            float end = Time.realtimeSinceStartup + 10;
            while (seen.GetValue(readout) == null && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsNotNull(seen.GetValue(readout));
            var actual = (BattleEvent)seen.GetValue(readout);
            var notes = ReadCurrentAndReturn(overlay);
            Assert.AreEqual("最近受击", Field(notes[0], "Name"));
            Assert.That((string)Field(notes[0], "Body"), Does.Contain($"实际扣血 {actual.Amount}　剩余 {actual.TargetHealth}"));
            Assert.IsTrue(notes.Cast<object>().Any(t => (string)Field(t, "Name") == "战斗时限"));
        }

        [UnityTest]
        public IEnumerator BattleLogFollowsSpokenLinesAndLeavesSpeedControlsAlone()
        {
            Presentation("AdventureFlow").GetMethod("Reset", Hidden).Invoke(null, null);
            typeof(BattlePrototype).GetMethod("ResetPlaySession", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("BattlePrototype");
            yield return new WaitForSecondsRealtime(.4f);
            var fight = Object.FindAnyObjectByType<BattlePrototype>();
            var root = fight.GetComponent<UIDocument>().rootVisualElement;
            var overlay = root.panel.visualTree.Q("retro-screen");
            Assert.That(Field(Screen, "logSource"), Is.Null);
            typeof(BattlePrototype).GetMethod("StartBattle", Instance).Invoke(fight, null);
            yield return new WaitForSecondsRealtime(.35f);
            var spoken = (IList)typeof(BattlePrototype).GetProperty("DisplayCommentary", Instance).GetValue(fight);
            Assert.That(Field(Screen, "logSource"), Is.SameAs(spoken));
            var pages = (IList)Field(Screen, "logPages");
            string Page(int i) => string.Concat((string[])Field(pages[i], "Item1"));
            Assert.That(Page(0), Is.EqualTo(root.Q<Label>("commentator-line").text));
            Assert.That(Page(0), Does.Contain("讨伐队"));
            var speed = root.Q<Button>("battle-speed").text;
            var command = Field(Screen, "index");
            float until = Time.realtimeSinceStartup + 12f;
            while (pages.Count < 2 && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(pages.Count, Is.GreaterThanOrEqualTo(2));
            Key(overlay, KeyCode.LeftArrow);
            yield return null;
            Assert.That(Field(Screen, "reviewPage"), Is.EqualTo(0));
            // New lines may arrive between the two key presses at the faster base speed.
            for (int i = 1; i < pages.Count && i < 12; i++)
            {
                int expected = i == pages.Count - 1 ? -1 : i;
                Key(overlay, KeyCode.RightArrow);
                Assert.That(Field(Screen, "reviewPage"), Is.EqualTo(expected));
                yield return null;
                if (expected == -1) break;
            }
            Assert.That(Field(Screen, "reviewPage"), Is.EqualTo(-1));
            Assert.That(Field(Screen, "index"), Is.EqualTo(command));
            Assert.That(root.Q<Button>("battle-speed").text, Is.EqualTo(speed));
            CheckFrame(overlay);

            typeof(BattlePrototype).GetMethod("ResetDemo", Instance).Invoke(fight, new object[] { false });
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(pages, Is.Empty, "A new encounter must not show the last battle's log.");
        }

        [TestCase("时序回流", RetroPassive.Rewind, "能量")]
        [TestCase("乘胜追击", RetroPassive.Pursuit, "追一击")]
        [TestCase("月蚀催毒", RetroPassive.MoonVenom, "毒")]
        [TestCase("灵辉分饮", RetroPassive.SharePotion, "分两人")]
        [TestCase("毒花回春", RetroPassive.Nectar, "花")]
        public void SpecialtiesShareOneVisibleCueAndOneSpokenLine(string action, RetroPassive expected, string subject)
        {
            var filter = Presentation("RetroProcs").GetMethod("SpecialtyOf", Hidden);
            var voiceType = Presentation("BattleCommentary");
            var voice = Activator.CreateInstance(voiceType, true);
            foreach (var cue in new[]
            {
                new BattleEvent(1, BattleEventKind.Effect, "a", "b", action,
                    actionKind: expected == RetroPassive.Nectar ? ActionKind.Heal : ActionKind.Attack, amount: 2, targetHealth: 5),
                new BattleEvent(1, BattleEventKind.Defeated, "a", "b", action),
                new BattleEvent(1, BattleEventKind.Effect, "a", "b", action, detail: "状态未生效")
            })
            {
                Assert.AreEqual(cue.TargetHealth == 5 ? expected : RetroPassive.None, filter.Invoke(null, new object[] { cue }));
                if (cue.TargetHealth != 5) continue;
                voiceType.GetMethod("Observe").Invoke(voice, new object[] {
                    cue, "甲", "乙", true, expected is not (RetroPassive.MoonVenom or RetroPassive.Pursuit), 8, 0, null, 3d, SkillEffect.None });
                voiceType.GetMethod("Advance").Invoke(voice, new object[] { 3d });
                Assert.That((string)voiceType.GetProperty("Text").GetValue(voice), Does.Contain(subject));
            }
        }

        [TestCase(true, false, "Explain")]
        [TestCase(false, true, "Warn")]
        [TestCase(true, true, "Explain")]
        public void CommentaryRecognisesTheCasterRegardlessOfTarget(bool partyActor, bool partyTarget, string expected)
        {
            var t = Presentation("BattleCommentary");
            var voice = Activator.CreateInstance(t, true);
            var cue = new BattleEvent(1, BattleEventKind.Action, "caster", "target", "闪电鞭",
                actorEnergy: new BattleEnergy(2, 1), skillBookId: "test-book");
            t.GetMethod("Observe").Invoke(voice, new object[] {
                cue, "甲", "乙", partyActor, partyTarget, 8, 0, null, 3d, SkillEffect.LightningWhip });
            t.GetMethod("Advance").Invoke(voice, new object[] { 3d });
            Assert.AreEqual(expected, t.GetProperty("Mood").GetValue(voice).ToString());
            Assert.That(t.GetProperty("Text").GetValue(voice).ToString(), Does.Contain("闪电鞭"));
        }

        [Test]
        public void BattleLogKeepsWholePhrasesAfterTheBubbleFades()
        {
            var voiceType = Presentation("BattleCommentary");
            var voice = Activator.CreateInstance(voiceType, true);
            var advance = voiceType.GetMethod("Advance");
            var text = voiceType.GetProperty("Text");
            var spoken = (IList)voiceType.GetProperty("Spoken", Instance).GetValue(voice);
            var screen = Activator.CreateInstance(Presentation("RetroScreen"), true);
            var canvas = Activator.CreateInstance(Presentation("NesCanvas"), true);
            var draw = screen.GetType().GetMethod("DrawLog", Instance);
            screen.GetType().GetMethod("BindLog", Instance).Invoke(screen, new object[] { spoken });
            var pages = (IList)Field(screen, "logPages");
            voiceType.GetMethod("Opening").Invoke(voice, new object[] { "赤月猎王", 0d });
            var opening = (string)text.GetValue(voice);
            Assert.That(opening, Does.Contain("猎王"));
            advance.Invoke(voice, new object[] { 8d });
            Assert.That(text.GetValue(voice), Is.Null);
            draw.Invoke(screen, new[] { canvas, 8f });
            Assert.That(string.Concat((string[])Field(pages[0], "Item1")), Is.EqualTo(opening));

            var cue = new BattleEvent(1, BattleEventKind.Action, "boss", "ally", "血月狂猎");
            voiceType.GetMethod("Observe").Invoke(voice, new object[] {
                cue, "赤月猎王", "天弓", false, true, 10, 0, null, 9d, SkillEffect.None });
            Assert.That(spoken.Count, Is.EqualTo(1), "A pending line has not been spoken yet.");
            advance.Invoke(voice, new object[] { 9d });
            draw.Invoke(screen, new[] { canvas, 9f });
            Assert.That(string.Concat((string[])Field(pages[1], "Item1")), Is.EqualTo(text.GetValue(voice)));
            voiceType.GetMethod("Result").Invoke(voice, new object[] { BattleOutcome.Victory, 10d });
            draw.Invoke(screen, new[] { canvas, 10f });
            Assert.That(pages.Count, Is.EqualTo(3));
            Assert.That(string.Concat((string[])Field(pages[2], "Item1")), Does.Contain("猎王倒了"));
        }

        [UnityTest]
        public IEnumerator TavernHandsStaySeparateFromNotesAndCommandsInRetroMode()
        {
            Presentation("AdventureFlow").GetMethod("Reset", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("Tavern");
            yield return new WaitForSecondsRealtime(.4f);
            var tavern = Object.FindAnyObjectByType<TavernRoom>();
            var overlay = tavern.GetComponent<UIDocument>().rootVisualElement.panel.visualTree.Q("retro-screen");
            var games = (RaidPartyManager.Run.TavernGames)Field(tavern, "games");
            var frame = (Texture2D)overlay.Q<Image>().image;
            var palette = (Color32[])Presentation("NesCanvas").GetField("Palette", Hidden).GetValue(null);
            int Pixels(int x, int y, int width, int height, int color) =>
                frame.GetPixels(x, 240 - y - height, width, height).Count(p => ((Color32)p).Equals(palette[color]));

            foreach (string game in new[] { "blackjack", "holdem" })
            {
                Choose(overlay, "tavern-seat-" + game);
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That((string)Field(Screen, "lastText"), Does.Not.Contain("说书人"));
                var cells = ((IEnumerable)Field(Screen, "grid")).Cast<object>().ToList();
                Assert.That(cells.Count, Is.EqualTo(Rows.Length));
                Assert.That(cells.All(cell => (int)Field(cell, "Y") >= 167), Is.True);
                Assert.That(((IEnumerable)Field(Screen, "lines")).Cast<string>().Count(), Is.InRange(1, 3),
                    "The table rules should fit in the information panel before the deal.");
                Assert.That(Name(Rows[(int)Field(Screen, "index")]), Does.Contain("deal"));
                Key(overlay, KeyCode.Z);
                yield return new WaitForSecondsRealtime(.12f);
                Assert.That(Field(Screen, "deal"), Is.Not.Null);
                Assert.That(Pixels(120, 151, 16, 24, 0x05), Is.GreaterThan(80), "Cards launch from a face-down deck");
                if (game == "blackjack")
                {
                    var hand = games.Blackjack;
                    int balance = games.Balance;
                    Key(overlay, KeyCode.Z);
                    yield return new WaitForSecondsRealtime(.15f);
                    Assert.That(games.Blackjack, Is.SameAs(hand), "Skipping must not submit the next move");
                    Assert.That(games.Balance, Is.EqualTo(balance));
                }
                else
                    yield return new WaitForSecondsRealtime(1.45f);
                Assert.That(Field(Screen, "deal"), Is.Null);
                CheckFrame(overlay);
                var notes = ((IEnumerable)Field(Screen, "notes")).Cast<string>().ToList();
                Assert.That(notes, Is.Not.Empty);
                Assert.That(notes.Any(note => note.IndexOfAny("♣♦♥♠".ToCharArray()) >= 0 || note.Contains("盖牌")), Is.False);
                if (game == "blackjack")
                {
                    Assert.That(Pixels(70, 28, 170, 27, 0x30), Is.GreaterThan(150), "Dealer's visible card");
                    Assert.That(Pixels(70, 80, 170, 27, 0x30), Is.GreaterThan(350), "Player's hand");
                    if (games.ActiveGame.HasValue)
                        Assert.That(Pixels(70, 28, 170, 27, 0x05), Is.GreaterThan(100), "Dealer's hidden card");
                }
                else
                {
                    Assert.That(Pixels(164, 92, 84, 23, 0x30), Is.GreaterThan(350), "Player's hole cards");
                    Assert.That(Pixels(5, 92, 144, 23, 0x1c), Is.GreaterThan(50), "Community card slots");
                }
                bool leavingHand = games.ActiveGame.HasValue;
                Key(overlay, KeyCode.X);
                yield return new WaitForSecondsRealtime(.2f);
                if (leavingHand)
                {
                    Assert.That(Name(Rows[(int)Field(Screen, "index")]), Is.EqualTo("tavern-keep-playing"));
                    Key(overlay, KeyCode.RightArrow);
                    Assert.That(Name(Rows[(int)Field(Screen, "index")]), Is.EqualTo("tavern-keep-playing"));
                    Key(overlay, KeyCode.D);
                    Key(overlay, KeyCode.Z);
                    yield return new WaitForSecondsRealtime(.2f);
                }
                Assert.That(Field(Screen, "page"), Is.EqualTo("tavern-room"));
            }
        }

        private static TavernGames SeededTable(int seed, int gold = 100)
        {
            var guest = new CharacterDefinition("guest", "guest", Profession.Warrior, Personality.Frank,
                new Stats(1, 0, 0, 6), 1, new ActionDefinition("basic", "普攻", ActionKind.Attack, TargetRule.FrontEnemy, 0));
            var party = new PartyRun(new[] { new PartyMemberStart("guest", guest, 1, 6) }, Array.Empty<EquipmentDefinition>(), false);
            party.AddGold(gold);
            return new TavernGames(party, new System.Random(seed));
        }

        private static object Sequence(string game, object before, object after) =>
            Presentation("RetroDeal").GetMethod(game, Hidden).Invoke(null, new[] { before, after, 0f, "" });

        private static (int launch, int flip) Motion(object deal, int seat, int index) =>
            ((int, int))Presentation("RetroDeal").GetMethod("Card", Instance).Invoke(deal, new object[] { seat, index });

        [Test]
        public void BlackjackAddsOnlyTheNewCardAndRevealsTheHoleBeforeDealerDraws()
        {
            var table = SeededTable(41);
            Assert.That(table.DealBlackjack(1), Is.True);
            var opening = table.Blackjack;
            Assert.That(Motion(Sequence("Blackjack", null, opening), 1, 1).flip, Is.EqualTo(-1));
            Assert.That(table.PlayBlackjack(BlackjackAction.Hit), Is.True);
            var hit = table.Blackjack;
            var draw = Sequence("Blackjack", opening, hit);
            Assert.That(Motion(draw, 0, 1), Is.EqualTo((-1, -1)));
            Assert.That(Motion(draw, 0, 2).flip, Is.GreaterThan(0));
            Assert.That(Motion(draw, 1, 1).flip, Is.EqualTo(-1));
            Assert.That(table.PlayBlackjack(BlackjackAction.Stand), Is.True);
            var finish = Sequence("Blackjack", hit, table.Blackjack);
            Assert.That(Motion(finish, 1, 1), Is.EqualTo((-1, 0)));
            Assert.That(Motion(finish, 1, 2).launch, Is.GreaterThan(0));
            Assert.That(Motion(finish, 1, 3).launch, Is.GreaterThan(Motion(finish, 1, 2).flip));
        }

        [TestCase(17, 100)]
        [TestCase(45, 2)]
        public void HoldemRevealsEachStreetInOrderAndKeepsFoldedHandsHidden(int seed, int gold)
        {
            var table = SeededTable(seed, gold);
            Assert.That(table.DealHoldem(), Is.True);
            while (table.ActiveGame.HasValue)
            {
                var before = table.Holdem;
                Assert.That(table.PlayHoldem(before.ToCall > 0 ? PokerAction.Call : PokerAction.Check), Is.True);
                var after = table.Holdem;
                var deal = Sequence("Holdem", before, after);
                if (deal == null)
                {
                    Assert.That(after.Board.Count, Is.EqualTo(before.Board.Count));
                    Assert.That(after.Result, Is.EqualTo(TableResult.Playing));
                    continue;
                }
                int last = -1;
                for (int i = 0; i < after.Board.Count; i++)
                {
                    var card = Motion(deal, TavernHoldem.SeatCount, i);
                    if (i < before.Board.Count) Assert.That(card, Is.EqualTo((-1, -1)));
                    else
                    {
                        Assert.That(card.flip, Is.GreaterThan(last));
                        last = card.flip;
                    }
                }
                for (int seat = 1; seat < TavernHoldem.SeatCount; seat++)
                {
                    var other = after.Opponent(seat - 1);
                    var first = Motion(deal, seat, 0);
                    var second = Motion(deal, seat, 1);
                    if (other.Folded || after.Result == TableResult.Playing)
                        Assert.That((first.flip, second.flip), Is.EqualTo((-1, -1)));
                    else if (other.Hand.HasValue)
                    {
                        Assert.That(first.flip, Is.GreaterThan(last));
                        Assert.That(second.flip, Is.GreaterThan(first.flip));
                        last = second.flip;
                    }
                }
            }
            Assert.That(table.Holdem.Board.Count, Is.EqualTo(5));
        }

        [TestCase("MainMenu", "EventSelect", "Fade")]
        [TestCase("EventSelect", "EventSelect", "Fade", true)]
        [TestCase("EventSelect", "EventSelect", "Scroll")]
        [TestCase("EventSelect", "Camp", "Scroll", false, true)]
        [TestCase("Town", "DockShop", "Blinds")]
        [TestCase("TalentMarket", "Town", "Blinds")]
        [TestCase("EventSelect", "EventBattle", "Checker")]
        [TestCase("Town", "BattlePrototype", "Checker")]
        [TestCase("WhisperingGraveyard", "WhisperingGraveyard", "Iris", false, false, true)]
        [TestCase("BloodMoonHunt", "BloodMoonHunt", "Iris")]
        public void IndexedTransitionsKeepDirectionAndFinishOnTheLiveFrame(string from, string to, string style,
            bool newFloor = false, bool reverse = false, bool boss = false)
        {
            var canvas = Activator.CreateInstance(Presentation("NesCanvas"), true);
            var transition = Activator.CreateInstance(Presentation("RetroTransition"), true);
            var direction = Enum.Parse(Presentation("StageTurn"), reverse ? "Reverse" : "Forward");
            var old = (byte[])Field(canvas, "pixels");
            Array.Fill(old, (byte)0x28);
            transition.GetType().GetMethod("Begin", Instance).Invoke(transition,
                new[] { canvas, from, to, newFloor, boss, direction });
            Assert.That(Field(transition, "style").ToString(), Is.EqualTo(style));
            int half = style == "Iris" ? 10 : 8;
            var paint = transition.GetType().GetMethod("Composite", Instance);
            for (int tick = 0; tick <= 2 * half; tick++)
            {
                byte live = (byte)(0x21 + tick % 2);
                Array.Fill(old, live); // Draw over the old buffer, just as the game does.
                paint.Invoke(transition, new object[] { old, 1f / 60 });
                if (tick == 0) Assert.That(Array.TrueForAll(old, b => b == 0x28), Is.True);
                if (tick == 4 && style == "Blinds")
                {
                    bool returning = to == "Town";
                    Assert.That(old[0], Is.EqualTo(returning ? 0x28 : 0x0f));
                    Assert.That(old[15 * 256], Is.EqualTo(returning ? 0x0f : 0x28));
                }
                if (tick == half)
                {
                    if (style == "Scroll")
                    {
                        Assert.That(old[127], Is.EqualTo(reverse ? live : 0x28));
                        Assert.That(old[128], Is.EqualTo(reverse ? 0x28 : live));
                    }
                    else Assert.That(Array.TrueForAll(old, b => b == 0x0f), Is.True);
                }
                if (tick == 2 * half) Assert.That(Array.TrueForAll(old, b => b == live), Is.True);
            }
            Assert.That(Field(transition, "style").ToString(), Is.EqualTo("None"));
            // Even a cold load lasting a full second must leave the wipe visible.
            transition.GetType().GetMethod("Begin", Instance).Invoke(transition,
                new[] { canvas, from, to, newFloor, boss, direction });
            paint.Invoke(transition, new object[] { old, 1f });
            Assert.That(Field(transition, "ticks"), Is.EqualTo(2f));
        }

        // Toggle on the live settlement so the same test can check the original scoreboard afterwards.
        internal static IEnumerator CheckSettlement(VisualElement root, string action,
            params (string id, EquipmentDefinition item)[] rewards)
        {
            int? before = PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetInt(Pref) : null;
            var scoreboard = root.Q("battle-scoreboard");
            var recap = root.Q<Label>("settlement-recovery") ?? root.Q<Label>("settlement-defeat-recap");
            try
            {
                Mode.SetValue(null, true);
                yield return new WaitForSecondsRealtime(.3f);
                var overlay = root.panel.visualTree.Q("retro-screen");
                Assert.That(Rows.Select(Name), Does.Contain(action));
                Assert.That(Rows.Select(Name).All(id => id == action || id?.StartsWith("claim-") == true), Is.True);
                var notes = string.Join("\n", ((IEnumerable)Field(Screen, "notes")).Cast<string>());
                Assert.That(notes, Does.Not.Contain("评分"));
                if (recap != null) Assert.That(notes, Does.Not.Contain(recap.text));
                if (rewards.Length > 0)
                    Assert.That(Name(Rows[(int)Field(Screen, "index")]), Is.EqualTo(rewards[0].id));
                foreach (var (id, item) in rewards)
                {
                    FocusRow(overlay, id);
                    var detail = (string)Field(Screen, "lastText");
                    if (recap != null) Assert.That(detail, Does.Not.Contain(recap.text));
                    Assert.That(detail, Does.Contain(item.Description), item.Name);
                    if (item is SkillBookDefinition) Assert.That(detail, Does.Contain("消耗").Or.Contain("合成专用"));
                    if (id.StartsWith("claim-regular-loot-"))
                        Assert.That(detail, Does.Contain(root.Q<Label>("regular-loot-choice-count").text.Replace(" ", "")));
                    if (id.StartsWith("claim-route-loot-") && root.Q<Label>("loot-choice-count") is {} limit)
                        Assert.That(detail, Does.Contain(limit.text.Replace(" ", "")));
                }
            }
            finally { Restore(before); }
            Assert.That(root.Q("battle-scoreboard"), Is.SameAs(scoreboard));
            if (recap != null) Assert.That(root.Q<Label>(recap.name), Is.SameAs(recap));
        }

        internal static IEnumerator CheckTrialPrompt()
        {
            int? before = PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetInt(Pref) : null;
            try
            {
                Mode.SetValue(null, true);
                yield return new WaitForSecondsRealtime(.3f);
                var notes = string.Join("\n", ((IEnumerable)Field(Screen, "notes")).Cast<string>());
                Assert.That(notes, Does.Contain("选择一位可进阶的队员").And.Not.Contain("战斗获得").And.Not.Contain("门外的包裹"));
            }
            finally { Restore(before); }
        }

        internal static IEnumerator CheckLoadout(VisualElement root, RaidPartyManager.Run.PartyRun party)
        {
            int? before = PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetInt(Pref) : null;
            try
            {
                Mode.SetValue(null, true);
                yield return new WaitForSecondsRealtime(.3f);
                var overlay = root.panel.visualTree.Q("retro-screen");
                var screen = overlay.Q<Image>();
                IEnumerator Click(string name)
                {
                    var rows = Rows;
                    int i = Array.FindIndex(rows, r => Name(r) == name && Kind(r) != "unequip");
                    Assert.That(i, Is.GreaterThanOrEqualTo(0), name);
                    var cell = ((IEnumerable)Field(Screen, "grid")).Cast<object>().Single(c => (int)Field(c, "I") == i);
                    var b = screen.worldBound;
                    var point = new Vector2(b.x + b.width * ((int)Field(cell, "X") + 4) / 256,
                        b.y + b.height * ((int)Field(cell, "Y") + 4) / 240);
                    using (var click = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = point, button = 0 }))
                    {
                        click.target = overlay;
                        overlay.SendEvent(click);
                    }
                    yield return new WaitForSecondsRealtime(.2f);
                }

                var items = party.Inventory.Where(i => i.Definition.Effect != EquipmentEffect.TreeRoot).Take(2).ToArray();
                RaidPartyManager.Run.MemberView Guard() => party.Members.Single(m => m.Id == "guard");
                yield return Click(root.Q("edit-item-" + items[0].Id).parent.name);
                Assert.That(Guard().EquipmentIds[0], Is.Null);
                Assert.That(Field(Screen, "loadoutHint"), Is.EqualTo("选装备槽"));
                Key(overlay, KeyCode.Z);
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(Field(Screen, "loadoutHint"), Is.Null);
                Key(overlay, KeyCode.Z);
                yield return new WaitForSecondsRealtime(.2f);
                yield return Click("edit-slot-0");
                Assert.That(Guard().EquipmentIds[0], Is.EqualTo(items[0].Id));
                Assert.That(Field(Screen, "loadoutHint"), Is.Null);
                yield return Click("edit-slot-1");
                yield return Click(root.Q("edit-item-" + items[1].Id).parent.name);
                Assert.That(Guard().EquipmentIds[1], Is.EqualTo(items[1].Id));

                yield return Click("backpack-skill-tab");
                var books = party.SkillBooks.Take(16).ToArray();
                var blocked = books.First(b => !party.CanLearnSkill("guard", 0, b.Id));
                yield return Click(root.Q("edit-book-" + blocked.Id).parent.name);
                yield return Click("skill-slot-0");
                Assert.That(Guard().LearnedSkills[0], Is.Null);
                Assert.That(Field(Screen, "loadoutHint"), Is.EqualTo("无法学习此技能"));
                Assert.That(party.SkillBooks.Any(b => b.Id == blocked.Id), Is.True);
                var first = books.First(b => party.CanLearnSkill("guard", 0, b.Id));
                yield return Click(root.Q("edit-book-" + first.Id).parent.name);
                yield return Click("skill-slot-0");
                Assert.That(Guard().LearnedSkills[0], Is.SameAs(first.Definition));
                Assert.That(party.SkillBooks.Any(b => b.Id == first.Id), Is.False);
                var next = party.SkillBooks.Take(16).First(b => party.CanLearnSkill("guard", 0, b.Id));
                yield return Click("skill-slot-0");
                yield return Click(root.Q("edit-book-" + next.Id).parent.name);
                Assert.That(Guard().LearnedSkills[0], Is.SameAs(next.Definition));
                Assert.That(party.SkillBooks.Any(b => b.Id == next.Id), Is.False);
                Assert.That(Name(Rows[(int)Field(Screen, "index")]), Is.EqualTo("skill-slot-0"));

                // A selection belongs to the current member, even if the same cell is visible on the next tab.
                yield return Click(root.Q("edit-book-" + blocked.Id).parent.name);
                yield return Click("loadout-member-2");
                Assert.That(Field(Screen, "loadoutHint"), Is.Null);
                yield return Click("skill-slot-0");
                Assert.That(Field(Screen, "loadoutHint"), Is.EqualTo("选技能书"));
                var mageBook = party.SkillBooks.Take(16).First(b => party.CanLearnSkill("mage", 0, b.Id));
                yield return Click(root.Q("edit-book-" + mageBook.Id).parent.name);
                Assert.That(party.Members.Single(m => m.Id == "mage").LearnedSkills[0], Is.SameAs(mageBook.Definition));
            }
            finally { Restore(before); }
        }

        internal static void CheckRouteSigns()
        {
            var rows = Rows;
            var signs = rows.Where(r => Name(r)?.StartsWith("route-choice-") == true).ToArray();
            Assert.That(signs, Is.Not.Empty);
            Assert.That(signs.Select(Label), Is.EqualTo(new[] { "普通战" }));
            Assert.That(Array.IndexOf(rows, signs.Last()) + 1, Is.EqualTo(Array.FindIndex(rows, r => Label(r) == "队伍编辑")));
        }

        internal static IEnumerator CheckTownExit(VisualElement root, AdventureRun route)
        {
            int? before = PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetInt(Pref) : null;
            try
            {
                var town = route.Current;
                int day = route.Party.Day;
                Mode.SetValue(null, true);
                yield return new WaitForSecondsRealtime(.3f);
                var overlay = root.panel.visualTree.Q("retro-screen");
                Choose(overlay, "route-choice-0");
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(Label(Field(Screen, "townExit")), Is.EqualTo("宝箱"));
                Assert.That(Field(Screen, "exitYes"), Is.False);
                Key(overlay, KeyCode.Q);
                Assert.That(Field(Screen, "townExit"), Is.Null);
                Assert.That(route.Current, Is.SameAs(town));

                Key(overlay, KeyCode.Q);
                Key(overlay, KeyCode.D);
                Assert.That(Field(Screen, "exitYes"), Is.True);
                Key(overlay, KeyCode.E);
                Assert.That(Field(Screen, "townExit"), Is.Null);
                Assert.That(route.Party.Day, Is.EqualTo(day));
                Key(overlay, KeyCode.Q);
                Assert.That(Field(Screen, "exitYes"), Is.False);
                Key(overlay, KeyCode.S);
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(route.Current, Is.SameAs(town));
                Key(overlay, KeyCode.Q);
                yield return DirectLoad("EventSelect");
                Assert.That(route.Current.Kind, Is.EqualTo(NodeKind.TreasureChest));
                Assert.That(route.Party.Day, Is.EqualTo(day + 1));
            }
            finally { Restore(before); }
        }

        [UnityTest]
        public IEnumerator SidePanelClicksUseTheSameCommandsAsTheKeyboard()
        {
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return new WaitForSecondsRealtime(.7f);
            var menu = Object.FindAnyObjectByType<PrototypeSceneMenu>().GetComponent<UIDocument>().rootVisualElement;
            var overlay = menu.panel.visualTree.Q("retro-screen");
            var guide = Screen.GetType().GetMethod("GuideKey", Instance);
            KeyCode GuideKey(int x, int y) => (KeyCode)guide.Invoke(Screen, new object[] { x, y });
            Assert.That(GuideKey(10, 50), Is.EqualTo(KeyCode.W));
            Assert.That(GuideKey(28, 50), Is.EqualTo(KeyCode.S));
            Key(overlay, KeyCode.M);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("stage"));
            int settings = Array.FindIndex(Rows, row => Name(row) == "open-settings");
            Assert.That(settings, Is.InRange(0, 4));
            var panel = overlay.Q<Image>("retro-shortcuts").worldBound;
            var point = new Vector2(panel.center.x, panel.y + (50 + 19 * settings) * panel.height / 240);
            using (var click = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = point, button = 0 }))
            {
                click.target = overlay;
                overlay.SendEvent(click);
            }
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("run-settings"));
            string music = (string)Field(Rows[1], "value");
            Key(overlay, KeyCode.Alpha2);
            Assert.That(Field(Screen, "index"), Is.EqualTo(1));
            Key(overlay, KeyCode.LeftArrow);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Field(Rows[1], "value"), Is.EqualTo(music));
            Key(overlay, KeyCode.C);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("run-settings"));
            FocusRow(overlay, "settings-open-codex");
            Key(overlay, KeyCode.Return);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("character-codex"));
            Key(overlay, KeyCode.Escape);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("run-settings"));
        }

        [UnityTest]
        public IEnumerator WideFrameAndShortcutsFollowTheVisiblePageAndPartySlots()
        {
            typeof(BattlePrototype).GetMethod("ResetPlaySession", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("Town");
            yield return new WaitForSecondsRealtime(.5f);
            var root = Object.FindAnyObjectByType<DockTown>().GetComponent<UIDocument>().rootVisualElement;
            var overlay = root.panel.visualTree.Q("retro-screen");
            CheckFrame(overlay);
            var wide = overlay.Q("retro-wide-frame").worldBound;
            var game = overlay.Q<Image>("retro-game").worldBound;
            var left = overlay.Q<Image>("retro-keys");
            var right = overlay.Q<Image>("retro-shortcuts");
            Assert.That(wide.width / wide.height, Is.EqualTo(16f / 9f).Within(.01f));
            Assert.That(game.width / game.height, Is.EqualTo(256f / 240f).Within(.01f));
            Assert.That(left.worldBound.xMax, Is.EqualTo(game.xMin).Within(2));
            Assert.That(right.worldBound.xMin, Is.EqualTo(game.xMax).Within(2));
            Assert.That(right.image.filterMode, Is.EqualTo(FilterMode.Point));

            int Cursor() => (int)Field(Screen, "index");
            int party = Array.FindIndex(Rows, row => Label(row) == "队伍编辑");
            Assert.That(party, Is.InRange(4, 7));
            Key(overlay, KeyCode.T);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("stage"));
            Key(overlay, KeyCode.S);
            Assert.That(Cursor(), Is.EqualTo(1));
            Key(overlay, KeyCode.W);
            Assert.That(Cursor(), Is.Zero);
            // Keep the row when possible, but clamp to the final command on a short page.
            for (int i = 0; i < 3; i++) Key(overlay, KeyCode.S);
            Key(overlay, KeyCode.RightArrow);
            Assert.That(Cursor(), Is.EqualTo(Rows.Length - 1));
            Key(overlay, KeyCode.S);
            Assert.That(Cursor(), Is.Zero);
            Key(overlay, KeyCode.RightArrow);
            Assert.That(Cursor(), Is.EqualTo(4));
            Key(overlay, KeyCode.LeftArrow);
            Assert.That(Cursor(), Is.Zero);
            Key(overlay, KeyCode.RightArrow);
            Key(overlay, KeyCode.Alpha9);
            Assert.That(Cursor(), Is.EqualTo(4));
            Key(overlay, KeyCode.Keypad1 + (party - 4));
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("party-editor"));
            Key(overlay, KeyCode.RightArrow);
            Assert.That(Kind(Rows[Cursor()]), Is.EqualTo("portrait"));
            Key(overlay, KeyCode.R);
            Assert.That((IEnumerable)Field(Screen, "destinations"), Is.Empty);
            Key(overlay, KeyCode.D);
            Key(overlay, KeyCode.Q);
            Assert.That((IEnumerable)Field(Screen, "destinations"), Is.Not.Empty);
            Key(overlay, KeyCode.E);
            int seat = (int)Field(Rows.First(row => Kind(row) == "portrait"), "seat");
            Key(overlay, KeyCode.Alpha0 + seat);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("loadout-popup"));
            var page = root.panel.visualTree.Q<Label>("equipment-page");
            Assert.That(page.text, Does.StartWith("1/"));
            // Give even a randomly rolled short description a second page.
            var lines = (IList)Field(Screen, "lines");
            while (lines.Count < 5) lines.Add("说明");
            int selected = Cursor();
            Key(overlay, KeyCode.DownArrow);
            Assert.That(Field(Screen, "leaf"), Is.EqualTo(1));
            Key(overlay, KeyCode.PageUp);
            Assert.That(Field(Screen, "leaf"), Is.Zero);
            Key(overlay, KeyCode.PageDown);
            Assert.That(Field(Screen, "leaf"), Is.EqualTo(1));
            Key(overlay, KeyCode.UpArrow);
            Assert.That(Field(Screen, "leaf"), Is.Zero);
            Assert.That(Cursor(), Is.EqualTo(selected));
            Assert.That(page.text, Does.StartWith("1/"));
            Key(overlay, KeyCode.RightArrow);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(root.panel.visualTree.Q<Label>("equipment-page").text, Does.StartWith("2/"));
            Key(overlay, KeyCode.LeftArrow);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(root.panel.visualTree.Q<Label>("equipment-page").text, Does.StartWith("1/"));
            Key(overlay, KeyCode.F);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Rows.Any(row => Name(row) == "open-character-loadout" && (bool)Field(row, "selected")), Is.True);
            Key(overlay, KeyCode.B);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Rows.Any(row => Label(row) == "装备" && (bool)Field(row, "selected")), Is.True);
            Key(overlay, KeyCode.S);
            if (Name(Rows[Cursor()]) != "open-employee-dossier") Key(overlay, KeyCode.D);
            Assert.That(Name(Rows[Cursor()]), Is.EqualTo("open-employee-dossier"));
            Key(overlay, KeyCode.Q);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Rows.Any(row => Name(row) == "open-employee-dossier" && (bool)Field(row, "selected")), Is.True);
        }

        [UnityTest]
        public IEnumerator TownBackKeyAlsoAsksBeforeLeavingAndAcceptsPointerInput()
        {
            Presentation("AdventureFlow").GetMethod("Reset", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("Town");
            yield return new WaitForSecondsRealtime(.3f);
            var town = Object.FindAnyObjectByType<DockTown>().GetComponent<UIDocument>().rootVisualElement;
            var overlay = town.panel.visualTree.Q("retro-screen");
            var click = Screen.GetType().GetMethod("Click", Instance);
            Key(overlay, KeyCode.E);
            Assert.That(Name(Field(Screen, "townExit")), Is.EqualTo("return-event-select"));
            Key(overlay, KeyCode.Alpha1);
            Assert.That(Field(Screen, "townExit"), Is.Null);
            Key(overlay, KeyCode.E);
            click.Invoke(Screen, new object[] { 88, 119 });
            Assert.That(Field(Screen, "townExit"), Is.Null);
            Key(overlay, KeyCode.E);
            Assert.That(Field(Screen, "exitYes"), Is.False);
            click.Invoke(Screen, new object[] { 168, 119 });
            yield return DirectLoad("EventSelect");
        }

        internal static IEnumerator CheckCampFormation(VisualElement root, int firstItem, MemberView reserve)
        {
            int? before = PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetInt(Pref) : null;
            try
            {
                Mode.SetValue(null, true);
                yield return new WaitForSecondsRealtime(.3f);
                var overlay = root.panel.visualTree.Q("retro-screen");
                var menu = Rows.Select(Name).ToList();
                Assert.That(menu, Does.Not.Contain("return-event-select"));
                Assert.That(Name(Field(Screen, "backCommand")), Is.EqualTo("return-event-select"));
                Assert.That(menu.IndexOf("camp-train"), Is.InRange(0, menu.IndexOf("open-camp-editor") - 1));
                Choose(overlay, "open-camp-editor");
                yield return new WaitForSecondsRealtime(.25f);

                var frame = (Texture2D)overlay.Q<Image>().image;
                Color32 Pixel(int x, int y) => frame.GetPixel(x, frame.height - 1 - y);
                int Seat(object row) => (int)Field(row, "seat");
                var seats = new[] { 1, 3, Rules.Positions + 1 };
                var colors = Enumerable.Range(0, 3).Select(i => Pixel(37, 24 + 19*i)).ToArray();
                Assert.That(colors.Distinct().Count(), Is.EqualTo(3));
                Assert.That(Rows.Where(r => Kind(r) == "portrait").Select(Seat), Is.EquivalentTo(seats));

                // A gap in the front line must not turn the first reserve into slot 3.
                int origin = (int)Field(Screen, "index");
                for (int i = 0; i < 3 && Seat(Rows[(int)Field(Screen, "index")]) != seats[2]; i++)
                    Key(overlay, KeyCode.S);
                Assert.AreEqual("edit-member-" + reserve.Id, Name(Rows[(int)Field(Screen, "index")]));
                var archive = ReadCurrentAndReturn(overlay);
                Assert.That((string)Field(archive[0], "Name"), Is.EqualTo(reserve.Character.Name));
                for (int i = 0; i < 3 && (int)Field(Screen, "index") != origin; i++) Key(overlay, KeyCode.W);
                Assert.AreEqual(origin, Field(Screen, "index"));
                Key(overlay, KeyCode.Z);
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That(Rows.Where(r => (string)Field(r, "section") == "member-tabs").Select(Seat).Take(3),
                    Is.EqualTo(seats), "An empty second position must not renumber the other characters.");
                for (int i = 0; i < 3; i++) Assert.That(Pixel(19 + i*40, 23), Is.EqualTo(colors[i]));
                Assert.That(Seat(Rows.First(r => Kind(r) == "slot")), Is.EqualTo(1));
                // Copies are acquired in roster order but display in formation order, then reserves and loose items.
                int[] owners = { 0, 1, 2, -1 };
                for (int i = 0; i < owners.Length; i++)
                {
                    int cell = i < 3 ? i : firstItem + 3;
                    int owner = owners[i];
                    var row = Rows.Single(r => Name(r) == "bag-cell-" + cell);
                    Assert.That(Seat(row), Is.EqualTo(owner < 0 ? 0 : seats[owner]));
                    var stripe = Pixel(31 + cell%8*30, 116 + cell/8*20);
                    if (owner >= 0) Assert.That(stripe, Is.EqualTo(colors[owner]));
                    else Assert.That(colors.Contains(stripe), Is.False);
                }
            }
            finally { Restore(before); }
        }

        private static void FocusRow(VisualElement overlay, string element)
        {
            var rows = Rows;
            int target = Array.FindIndex(rows, r => Name(r) == element);
            Assert.That(target, Is.GreaterThanOrEqualTo(0), element + " missing from " + string.Join(", ", rows.Select(Name)));
            int current = (int)Field(Screen, "index");
            for (int i = 0; i < (target - current + rows.Length) % rows.Length; i++) Key(overlay, KeyCode.S);
        }

        private static void Choose(VisualElement overlay, string element)
        {
            FocusRow(overlay, element);
            Key(overlay, KeyCode.Z);
        }

        private static void CheckTrade()
        {
            var rows = Rows;
            string menu = string.Join(", ", rows.Select(Label));
            var back = Field(Screen, "backCommand");
            Assert.That(Kind(back), Is.EqualTo("trade-exit"), menu);
            Assert.That((bool)Field(back, "disabled"), Is.False);
            Assert.That(rows.Any(r => Kind(r) == "trade-exit"), Is.False, menu);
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
            var wipe = Field(Presentation("RetroMode").GetField("instance", Hidden).GetValue(null), "transition");
            Assert.That(Field(wipe, "style").ToString(), Is.EqualTo("Blinds"));
            FocusRow(overlay, "open-shop-editor");
            Key(overlay, KeyCode.Q);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("party-editor"));
            CheckGrid();
            string FirstName() => Name(Rows[(int)Field(Screen, "index")]);
            var first = FirstName();
            Key(overlay, KeyCode.D);
            Assert.That(Kind(Rows[(int)Field(Screen, "index")]), Is.EqualTo("move"));
            Key(overlay, KeyCode.A);
            Assert.That(FirstName(), Is.EqualTo(first));
            Key(overlay, KeyCode.S);
            Assert.That(FirstName(), Is.Not.EqualTo(first));
            Key(overlay, KeyCode.W);
            Assert.That(FirstName(), Is.EqualTo(first));
            Key(overlay, KeyCode.Q);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("loadout-popup"));
            CheckGrid();
            Key(overlay, KeyCode.E);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("party-editor"));
            Key(overlay, KeyCode.E);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Field(Screen, "page"), Is.EqualTo("stage"));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("DockShop"));

            void CheckGrid()
            {
                var cells = ((IEnumerable)Field(Screen, "grid")).Cast<object>().ToArray();
                Assert.That(cells.Length, Is.EqualTo(Rows.Length).And.GreaterThan(0));
                Assert.That(Rows.Any(r => Kind(r) == "town-return" || Label(r) is "返回" or "关闭"), Is.False);
            }

            var party = (PartyRun)Field(shop, "party");
            var content = (RaidPartyManager.Content.EncounterData)Field(shop, "content");
            var armor = content.StartingEquipment.First(i => i.Effect == EquipmentEffect.StoneArmor);
            var recipeBook = content.SkillBooks.First(i => i.CanFuse && !i.BossExclusive);
            foreach (string counter in new[] { "shop-books-counter", "shop-counter", "shop-fusion-counter" })
            {
                if (counter == "shop-fusion-counter")
                {
                    party.AddEquipment(armor);
                    party.AddEquipment(armor);
                    for (int i = party.SkillBooks.Count(b => b.Definition.Id == recipeBook.Id); i < 2; i++)
                        party.AddEquipment(recipeBook);
                    party.AddEquipment(new EquipmentDefinition("silk", "丝囊", default, effect: EquipmentEffect.SilkSac));
                }
                Choose(overlay, counter);
                Assert.That(Field(wipe, "style").ToString(), Is.EqualTo("None"));
                yield return null;
                yield return null;
                Assert.That(stage.GetType().GetProperty("CounterReady", Instance).GetValue(stage), Is.True);
                CheckTrade();
                if (counter != "shop-fusion-counter")
                    Assert.That(Rows.Any(r => Kind(r) == "hold"), Is.True);
                else
                {
                    var palette = (Color32[])Presentation("NesCanvas").GetField("Palette", Hidden).GetValue(null);
                    var frame = (Texture2D)overlay.Q<Image>().image;
                    Color32 Background(int i) => frame.GetPixel(7, 239 - (34 + i*16));
                    int recipe = Array.FindIndex(Rows, r => Name(r)?.StartsWith("fuse-item-") == true);
                    Assert.That(recipe, Is.GreaterThanOrEqualTo(0));
                    Choose(overlay, Name(Rows[recipe]));
                    yield return new WaitForSecondsRealtime(.18f);
                    Assert.That(Rows.Count(r => (bool)Field(r, "selected")), Is.EqualTo(1));
                    Assert.That(Background(recipe), Is.EqualTo(palette[0x0b]));
                    Key(overlay, KeyCode.S);
                    yield return new WaitForSecondsRealtime(.14f);
                    Assert.That(Background(recipe), Is.EqualTo(palette[0x0b]));
                    Assert.That(Background(recipe + 1), Is.EqualTo(palette[0x01]));

                    var inventory = party.Inventory.Select(i => i.Id).ToArray();
                    int gold = party.Gold;
                    Key(overlay, KeyCode.W);
                    Key(overlay, KeyCode.Q);
                    yield return new WaitForSecondsRealtime(.16f);
                    AssertCleared();
                    Assert.That(Background(recipe), Is.EqualTo(palette[0x01]));

                    // A click on the green row cancels even after moving the cursor away.
                    Key(overlay, KeyCode.Q);
                    yield return new WaitForSecondsRealtime(.16f);
                    Key(overlay, KeyCode.S);
                    Screen.GetType().GetMethod("Click", Instance).Invoke(Screen, new object[] { 42, 34 + recipe*16 });
                    yield return new WaitForSecondsRealtime(.16f);
                    AssertCleared();

                    // The armor has both a matching pair and a silk catalyst. Only the same row cancels.
                    Choose(overlay, "fuse-item-" + armor.Id);
                    yield return new WaitForSecondsRealtime(.16f);
                    int armorIndex = (int)Field(Screen, "index");
                    Assert.That((string)Field(Screen, "lastText"), Does.Contain("4点护盾"));
                    Assert.That(Name(Rows[armorIndex + 1]), Is.EqualTo(Name(Rows[armorIndex])));
                    Key(overlay, KeyCode.S);
                    Key(overlay, KeyCode.Q);
                    yield return new WaitForSecondsRealtime(.16f);
                    Assert.That((bool)Field(Rows[armorIndex], "selected"), Is.False);
                    Assert.That((bool)Field(Rows[armorIndex + 1], "selected"), Is.True);
                    Assert.That(Rows.Select(Name), Does.Contain("shop-confirm-fusion"));
                    Choose(overlay, "fuse-item-" + recipeBook.Id);
                    yield return new WaitForSecondsRealtime(.16f);
                    Assert.That((string)Field(Screen, "lastText"), Does.Contain(recipeBook.WithQuality(ItemQuality.Gold).Description));
                    var reference = ReadCurrentAndReturn(overlay);
                    var goldBook = recipeBook.WithQuality(ItemQuality.Gold);
                    Assert.That(Field(reference[0], "Name"), Is.EqualTo(goldBook.Name));
                    Assert.That((string)Field(reference[0], "Body"), Does.Contain(goldBook.Description));
                    Assert.That(Rows.Count(r => (bool)Field(r, "selected")), Is.EqualTo(2));
                    Assert.That(Label(Rows.Single(r => Name(r) == "shop-confirm-fusion")), Does.Contain("40"));
                    FocusRow(overlay, "shop-confirm-fusion");
                    Assert.That((string)Field(Screen, "lastText"), Does.Contain("4点护盾")
                        .And.Contain(recipeBook.WithQuality(ItemQuality.Gold).Description));
                    Key(overlay, KeyCode.Q);
                    yield return new WaitForSecondsRealtime(.16f);
                    Assert.That(party.Inventory.Any(i => i.Definition.Id == armor.WithQuality(ItemQuality.Gold).Id), Is.True);
                    Assert.That(party.SkillBooks.Any(i => i.Definition.Id == recipeBook.WithQuality(ItemQuality.Gold).Id), Is.True);
                    Assert.That(Rows.Any(r => (bool)Field(r, "selected")), Is.False);

                    void AssertCleared()
                    {
                        Assert.That(Rows.Any(r => (bool)Field(r, "selected")), Is.False);
                        Assert.That(Rows.Select(Name), Does.Not.Contain("shop-confirm-fusion"));
                        Assert.That(overlay.panel.visualTree.Q("shop-fusion-preview").childCount, Is.Zero);
                        Assert.That(overlay.panel.visualTree.Q<Label>("shop-fusion-status").text, Is.Empty);
                        Assert.That(party.Inventory.Select(i => i.Id), Is.EqualTo(inventory));
                        Assert.That(party.Gold, Is.EqualTo(gold));
                    }
                }
                if (counter == "shop-books-counter")
                {
                    var offers = ((IEnumerable)Field(shop, "offers")).Cast<object>().ToArray();
                    foreach (var row in Rows.Where(r => Kind(r) == "hold"))
                    {
                        Assert.That(Name(Rows[(int)Field(Screen, "index")]), Is.EqualTo(Name(row)));
                        var offer = offers.Single(o => "shop-offer-" + Field(o, "Index") == Name(row));
                        var book = (RaidPartyManager.Domain.SkillBookDefinition)Field(offer, "Item");
                        string text = (string)Field(Screen, "lastText");
                        Assert.That(text, Does.Contain(book.Description), book.Name);
                        Assert.That(text, Does.Contain("消耗").Or.Contain("合成专用"), book.Name);
                        Key(overlay, KeyCode.S);
                    }
                }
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
                Assert.That(Rows.Select(Label), Does.Not.Contain("返回城镇"));
                Assert.That(Kind(Field(Screen, "backCommand")), Is.EqualTo("town-return"));
                Assert.That(Rows.Any(r => Kind(r) == "trade-exit"), Is.False);
            }
            Key(overlay, KeyCode.X);
            yield return DirectLoad("Town");
        }

        [UnityTest]
        public IEnumerator ManualDepartureAndFirstFacilitiesHaveNoTutorialGate()
        {
            var flow = Presentation("AdventureFlow");
            var path = flow.GetField("checkpointPathOverride", Hidden);
            object previousPath = path.GetValue(null);
            string temp = System.IO.Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json");
            path.SetValue(null, temp);
            try
            {
                flow.GetMethod("Reset", Hidden).Invoke(null, null);
                Mode.SetValue(null, true);
                yield return SceneManager.LoadSceneAsync("EventSelect");
                var hub = Object.FindAnyObjectByType<AdventureEventHub>();
                var data = ((AdventureContentAsset)Field(hub, "assets")).EncounterAsset.ToData(retro: true);
                var starters = data.CharacterCatalog.Where(c => c.RosterNumber > 0 && c.Stage == 1).Take(2).ToArray();
                var run = (AdventureRun)flow.GetMethod("StartRoute", Hidden).Invoke(null, new object[] { data, starters, null });
                typeof(AdventureEventHub).GetMethod("ShowRun", Instance).Invoke(hub, new object[] { false });
                yield return new WaitForSecondsRealtime(.75f);
                var guide = Presentation("FirstRunGuide");
                Assert.IsTrue((bool)guide.GetMethod("AtDeparture", Hidden).Invoke(null, new object[] { run.Party }));
                Assert.That(Rows.Select(Name), Does.Contain("route-choice-0").And.Contain("event-party-editor")
                    .And.Not.Contain("skip-departure-guide"));
                Assert.IsNull(hub.GetComponent<UIDocument>().rootVisualElement.Q("departure-guide"));
                var facility = new VisualElement();
                foreach (var name in new[] { "Town", "Camp" })
                {
                    object step = Enum.Parse(Presentation("GuideStep"), name);
                    guide.GetMethod("ShowFacility", Hidden).Invoke(null,
                        new object[] { facility, run, step, Array.Empty<(VisualElement, string)>() });
                    Assert.AreEqual(0, facility.childCount, name);
                }
            }
            finally
            {
                flow.GetMethod("Reset", Hidden).Invoke(null, null);
                path.SetValue(null, previousPath);
                PlayerPrefs.DeleteKey("RaidPartyManager.Guide.v1:" + temp);
                System.IO.File.Delete(temp);
            }
        }

        [UnityTest]
        public IEnumerator NamedRouteSignOpensItsAdvertisedFreeChoiceWithoutAFarewell()
        {
            var flow = Presentation("AdventureFlow");
            var path = flow.GetField("checkpointPathOverride", Hidden);
            object previousPath = path.GetValue(null);
            string temp = System.IO.Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json");
            path.SetValue(null, temp);
            try
            {
                flow.GetMethod("Reset", Hidden).Invoke(null, null);
                Mode.SetValue(null, true);
                yield return SceneManager.LoadSceneAsync("EventSelect");
                var hub = Object.FindAnyObjectByType<AdventureEventHub>();
                var data = ((AdventureContentAsset)Field(hub, "assets")).EncounterAsset.ToData(retro: true);
                var starters = data.CharacterCatalog.Where(c => c.RosterNumber > 0 && c.Stage == 1).Take(2).ToArray();
                var start = (AdventureRun)flow.GetMethod("CreateRun", Hidden)
                    .Invoke(null, new object[] { data, starters, false, new System.Random(5), null });
                var state = start.CaptureProgressCheckpoint();
                state.Stage = 2;
                state.Options = new[] { NodeKind.NormalBattle, NodeKind.Event };
                state.Nodes[1].AdvertisedStoryPlusOne = (int)AdventureEventKind.FoundCoins + 1;
                var run = AdventureRun.RestoreCheckpoint(state, data.CharacterCatalog, data.StartingEquipment.Concat(data.SkillBooks),
                    contractsEnabled: false, retro: true);
                flow.GetField("route", Hidden).SetValue(null, run);
                typeof(AdventureEventHub).GetMethod("ShowRun", Instance).Invoke(hub, new object[] { false });
                var overlay = hub.GetComponent<UIDocument>().rootVisualElement.panel.visualTree.Q("retro-screen");
                yield return new WaitForSecondsRealtime(.75f);
                Assert.That(Label(Rows[1]), Does.Contain("海鸥"));
                // This goes through the actual stale command guard, not a direct route call.
                Key(overlay, KeyCode.Alpha2);
                yield return new WaitForSecondsRealtime(.8f);
                Assert.AreEqual(AdventureEventKind.FoundCoins, run.Current?.Event);
                CollectionAssert.IsSubsetOf(new[] { "event-collect-coins", "event-return-purse" }, Rows.Select(Name));
                Assert.That(Rows.Select(Name), Does.Not.Contain("decline-event"));
                Key(overlay, KeyCode.Alpha2);
                yield return new WaitForSecondsRealtime(.75f);
                Assert.That(run.CourierStatus, Does.Contain("海鸥"));
            }
            finally
            {
                flow.GetMethod("Reset", Hidden).Invoke(null, null);
                path.SetValue(null, previousPath);
                PlayerPrefs.DeleteKey("RaidPartyManager.Guide.v1:" + temp);
                System.IO.File.Delete(temp);
            }
        }

        private static IEnumerator DirectLoad(string scene)
        {
            var operation = (AsyncOperation)typeof(PrototypeSceneMenu).GetField("loadingScene", Hidden).GetValue(null);
            Assert.That(operation, Is.Not.Null, "The scene hand-off must start with the input, without a curtain or turn.");
            yield return operation;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
        }

        [UnityTest]
        public IEnumerator RetroCampPreviewsEachEvolutionBeforeConfirming()
        {
            typeof(BattlePrototype).GetMethod("ResetPlaySession", Hidden).Invoke(null, null);
            Mode.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("Camp");
            var camp = Object.FindAnyObjectByType<CampPrototype>();
            var run = (RaidPartyManager.Run.AdventureRun)Field(camp, "adventure");
            var content = (RaidPartyManager.Content.EncounterData)Field(camp, "content");
            var archer = content.CharacterCatalog.Single(c => c.Id == "WhiteFeatherArcher");
            run.Party.ResetRoster(new[] { new RaidPartyManager.Run.PartyMemberStart("archer", archer, 1, archer.BaseStats.Health) });
            typeof(CampPrototype).GetMethod("Render", Instance).Invoke(camp, null);
            yield return new WaitForSecondsRealtime(.16f);
            var overlay = camp.GetComponent<UIDocument>().rootVisualElement.panel.visualTree.Q("retro-screen");
            Choose(overlay, "camp-evolve");
            yield return new WaitForSecondsRealtime(.16f);
            Choose(overlay, "pick-evolution-member-archer");
            yield return new WaitForSecondsRealtime(.16f);
            var forms = run.EvolutionForms("archer");
            Assert.That(forms.Count, Is.GreaterThan(1));
            foreach (var form in forms)
            {
                Assert.That(Name(Rows[(int)Field(Screen, "index")]), Is.EqualTo("evolve-archer-" + form.Id));
                string text = (string)Field(Screen, "lastText");
                Assert.That(text, Does.Contain("生命" + form.BaseStats.Health).And.Contain("攻击" + form.BaseStats.Attack), form.Name);
                Assert.That(text, Does.Contain("防御" + form.BaseStats.Defense).And.Contain("特防" + form.BaseStats.SpecialDefense), form.Name);
                Assert.That(text, Does.Contain(form.TraitText), form.Name);
                Key(overlay, KeyCode.S);
            }
            Assert.That(run.Party.Members.Single().Character.Id, Is.EqualTo(archer.Id));
            Assert.That(run.CanUseCamp, Is.True);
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
                if (entry == "market-broker")
                {
                    Assert.That(Field(Field(Screen, "state"), "title"), Is.EqualTo("队员转会"));
                    Assert.That((string)Field(Screen, "lastText"), Does.Not.Contain("说书人"));
                }
                if (entry == "market-list-open")
                {
                    Assert.That(Kind(Rows[(int)Field(Screen, "index")]), Is.EqualTo("candidate"));
                    var who = (CharacterDefinition)Field(Rows[(int)Field(Screen, "index")], "applicant");
                    Assert.NotNull(who);
                    var notes = ReadCurrentAndReturn(overlay);
                    Assert.That(notes.Cast<object>().Any(t => (string)Field(t, "Tag") == "性格"), Is.True);
                    Assert.That(notes.Cast<object>().Any(t => (string)Field(t, "Name") == who.Name), Is.True);
                    Key(overlay, KeyCode.Z);
                    yield return new WaitForSecondsRealtime(.16f);
                    Assert.That(Rows.Select(Name), Does.Contain("confirm-market-recruit"));
                    CheckTrade();
                }
                Key(overlay, KeyCode.E);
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
