using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Battle;
using RaidPartyManager.Presentation;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.Rendering;

namespace RaidPartyManager.Tests
{
    public sealed class AdventureSceneTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
        private static readonly System.Type Flow = typeof(AdventureEventHub).Assembly.GetType("RaidPartyManager.Presentation.AdventureFlow");
        private static readonly PropertyInfo RecruitmentWheelVisibility = typeof(DockShop).GetProperty("RecruitmentWheelVisible", PrivateStatic);
        private static readonly PropertyInfo ContractsFeature = Flow.GetProperty("ContractsEnabled", PrivateStatic);
        private AdventureRun run;
        private string savePath;

        [SetUp]
        public void Reset()
        {
            ContractsFeature.SetValue(null, false);
            ResetAdventureFlow();
            savePath = Path.Combine(Application.temporaryCachePath, $"raid-test-{System.Guid.NewGuid():N}.json");
            Flow.GetField("checkpointPathOverride", PrivateStatic).SetValue(null, savePath);
            typeof(BattlePrototype).GetMethod("ResetPlaySession", PrivateStatic).Invoke(null, null);
        }

        [TearDown]
        public void ClearSceneContext()
        {
            ContractsFeature.SetValue(null, false);
            RecruitmentWheelVisibility.SetValue(null, false);
            Flow.GetMethod("ClearSceneContext", PrivateStatic).Invoke(null, null);
            Flow.GetField("checkpointPathOverride", PrivateStatic).SetValue(null, null);
            PlayerPrefs.DeleteKey("RaidPartyManager.Guide.v1:" + savePath);
            File.Delete(savePath);
            File.Delete(savePath + ".tmp");
        }

        private static void ResetAdventureFlow() => Flow.GetMethod("Reset", PrivateStatic).Invoke(null, null);

        private static AdventureRun CurrentRoute() => (AdventureRun)typeof(AdventureEventHub).GetField("run", Private)
            .GetValue(Object.FindAnyObjectByType<AdventureEventHub>());

        private static void SaveAndExit(VisualElement root)
        {
            Press(root, "open-settings");
            Press(root.Q("run-settings"), "save-and-exit");
        }

        private static void ConfirmFirstPair(VisualElement root, bool skipGuide = true)
        {
            var candidates = root.Q("starter-candidates").Query<Button>().ToList();
            Press(root, candidates[0].name);
            Press(root, candidates[1].name);
            Press(root, "confirm-starters");
            if (root.Q("crew-contract") != null) Press(root, "sign-starters");
            if (skipGuide && root.Q("skip-departure-guide") != null) Press(root, "skip-departure-guide");
        }

        [UnityTest]
        public IEnumerator RetroFinalBattleCountdownStaysBesideTheRouteName()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            var hub = Root<AdventureEventHub>();
            ConfirmFirstPair(hub);
            yield return WaitForRoadstone(hub);
            var assembly = typeof(AdventureEventHub).Assembly;
            var mode = assembly.GetType("RaidPartyManager.Presentation.RetroMode").GetProperty("Enabled", PrivateStatic);
            var previous = mode.GetValue(null);
            bool hadPreference = PlayerPrefs.HasKey("Art.RetroMode");
            try
            {
                mode.SetValue(null, true);
                yield return new WaitForSecondsRealtime(.5f);
                var deadline = hub.Q<Label>("run-payroll-deadline");
                Assert.That(deadline.text, Is.EqualTo($"距离决战 {CurrentRoute().DaysUntilFinalPayroll} 天"));
                var frame = (Texture2D)hub.panel.visualTree.Q("retro-screen").Q<Image>().image;
                var palette = (Color32[])assembly.GetType("RaidPartyManager.Presentation.NesCanvas")
                    .GetField("Palette", PrivateStatic).GetValue(null);
                // 讨伐路线 takes 48 pixels, then a six-pixel gap before the countdown.
                Assert.That(frame.GetPixels(59, 226, 12, 12).Any(pixel => ((Color32)pixel).Equals(palette[0x2c])), Is.True);
                RetroModeTests.CheckRouteSigns();
            }
            finally
            {
                mode.SetValue(null, previous);
                if (!hadPreference)
                {
                    PlayerPrefs.DeleteKey("Art.RetroMode");
                    PlayerPrefs.Save();
                }
            }
        }

        [UnityTest]
        public IEnumerator RetroCampKeepsEquipmentInFormationOrderAndColors()
        {
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var data = ((AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub)).Encounter;
            var crew = data.CharacterCatalog.Where(c => c.RosterNumber > 0 && c.PositionSlots == 1).Take(3);
            run.Party.ResetRoster(crew.Select((c, i) => new PartyMemberStart("crew-" + i, c, i + 1, c.BaseStats.Health)));
            Assert.That(run.Party.TryPlace("crew-1", null), Is.True);
            var item = data.StartingEquipment.First(e => !e.IsPotion && e.Effect != EquipmentEffect.TreeRoot);
            int first = run.Party.Inventory.Count;
            foreach (var member in run.Party.Members)
                Assert.That(run.Party.TryEquip(member.Id, 0, run.Party.AddEquipment(item).Id), Is.True);
            run.Party.AddEquipment(item);
            Press(Root<AdventureEventHub>(), "inspect-node-Camp");
            yield return WaitScene("Camp");
            yield return RetroModeTests.CheckCampFormation(Root<CampPrototype>(), first,
                run.Party.Members.Single(m => !m.Position.HasValue));
        }

        private IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu"); yield return null;
            yield return OpenInspectionHub();
            run = (AdventureRun)typeof(AdventureEventHub).GetField("run", Private).GetValue(Object.FindAnyObjectByType<AdventureEventHub>());
        }

        private static IEnumerator OpenInspectionHub()
        {
            Flow.GetMethod("OpenHub", PrivateStatic, null, System.Type.EmptyTypes, null).Invoke(null, null);
            yield return WaitScene("EventSelect");
        }

        [UnityTest]
        public IEnumerator CodexRecordsWhatThePlayerSeesAndLetsThemReadAllFourChapters()
        {
            const string key = "RaidPartyManager.CharacterCodex.v1";
            string prior = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            var resetCodex = typeof(BattlePrototype).Assembly.GetType("RaidPartyManager.Presentation.CharacterCodexProgress")
                .GetMethod("ResetCache", PrivateStatic);
            PlayerPrefs.DeleteKey(key);
            resetCodex.Invoke(null, null);
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                var menu = Root<PrototypeSceneMenu>();
                Press(menu, "open-codex");
                Assert.That(menu.Q("character-codex").Q("codex-empty"), Is.Not.Null);
                Assert.That(menu.Q<Button>("codex-contents").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(menu.Q<Button>("codex-prev-page").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(menu.Q<Button>("codex-next-page").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(menu.Q<Button>("close-codex").style.display.value, Is.Not.EqualTo(DisplayStyle.None));
                Press(menu, "codex-chapter-enemies");
                Assert.That(menu.Q<Button>("codex-next-page").enabledInHierarchy, Is.False);
                Press(menu, "close-codex");
                Press(menu, "open-route");
                yield return WaitScene("EventSelect");
                var hub = Root<AdventureEventHub>();
                ConfirmFirstPair(hub);
                run = CurrentRoute();
                var companion = run.Party.Members[0].Character;
                var assets = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private)
                    .GetValue(Object.FindAnyObjectByType<AdventureEventHub>());
                var gear = assets.Encounter.StartingEquipment.First(item => item.Effect == EquipmentEffect.LifePendant);
                var book = assets.Encounter.SkillBooks.First();
                run.Party.AddEquipment(gear);
                run.Party.AddEquipment(book);
                yield return WaitForRoadstone(hub);
                Press(hub, "route-choice-0");
                yield return WaitScene("BattlePrototype");
                var enemy = run.Current.Battle.Enemies[0].Character;
                float deadline = Time.realtimeSinceStartup + 10;
                while (!PlayerPrefs.GetString(key).Split('\n').Contains(enemy.Id) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(PlayerPrefs.GetString(key).Split('\n'), Does.Contain(enemy.Id));
                var battle = Root<BattlePrototype>();
                Press(battle, "open-settings");
                Press(battle, "settings-open-codex");
                var codex = battle.Q("character-codex");
                Assert.That(codex, Is.Not.Null);
                yield return null;
                Assert.That(codex.Q("codex-left").worldBound.x, Is.LessThan(codex.Q("codex-right").worldBound.x));
                var tome = codex.Q("codex-book").worldBound;
                Assert.That(codex.Q<Button>("close-codex").worldBound.center.x, Is.GreaterThan(tome.xMax));
                Assert.That(codex.Q<Button>("codex-next-page").worldBound.center.x, Is.GreaterThan(tome.xMax));
                Assert.That(codex.Q<Button>("close-codex").worldBound.y, Is.LessThan(codex.Q<Button>("codex-next-page").worldBound.y));
                Assert.That(battle.Q("run-settings").enabledInHierarchy, Is.False);
                var scene = Object.FindAnyObjectByType<BattlePrototype>();
                var playbackIndex = typeof(BattlePrototype).GetField("eventIndex", Private);
                var pausedAt = playbackIndex.GetValue(scene);
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(playbackIndex.GetValue(scene), Is.EqualTo(pausedAt));

                var search = codex.Q<TextField>("codex-search");
                search.value = "没有的条目";
                Assert.That(codex.Q("codex-empty"), Is.Not.Null);
                Assert.That(codex.Q<Button>("codex-next-page").enabledInHierarchy, Is.False);
                search.value = companion.Name;
                Assert.That(codex.Q("codex-entry-" + companion.Id), Is.Not.Null);
                Press(codex, "codex-entry-" + companion.Id);
                Assert.That(codex.Q<Label>("codex-name").text, Is.EqualTo(companion.Name));
                Assert.That(codex.Q<Image>("codex-portrait").image, Is.Not.Null);
                Assert.That(codex.Q<Label>("codex-biography").text, Is.Not.Empty);
                Assert.That(codex.Q<Label>("codex-stat-health").text, Is.EqualTo(companion.BaseStats.Health.ToString()));
                Assert.That(codex.Q<Button>("codex-contents").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(codex.Q<Button>("codex-contents").worldBound.center.x, Is.LessThan(tome.xMin));
                codex.GetType().GetMethod("ShowPage", Private).Invoke(codex, new object[] { 0 });
                Assert.That(codex.Q<Button>("codex-prev-page").style.display.value, Is.EqualTo(DisplayStyle.None));
                string page = codex.Q<Label>("codex-page-number").text;
                Press(codex, "codex-next-page");
                Assert.That(codex.Q("codex-turn-shadow"), Is.Not.Null);
                Assert.That(codex.Q<Button>("codex-prev-page").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(codex.Q<Button>("codex-prev-page").worldBound.center.x, Is.LessThan(tome.xMin));
                Assert.That(codex.Q<Label>("codex-page-number").text, Is.Not.EqualTo(page));
                Press(codex, "codex-prev-page");
                Assert.That(codex.Q<Label>("codex-page-number").text, Is.EqualTo(page));
                Press(codex, "codex-contents");
                Assert.That(codex.Q<TextField>("codex-search").value, Is.EqualTo(companion.Name));
                Press(codex, "codex-chapter-enemies");
                Assert.That(codex.Q<TextField>("codex-search").value, Is.Empty);
                Press(codex, "codex-entry-" + enemy.Id);
                Assert.That(codex.Q<Label>("codex-name").text, Is.EqualTo(enemy.Name));
                Assert.That(codex.Q<Label>("codex-trait").text, Is.EqualTo(enemy.TraitText));
                Assert.That(codex.Query<Label>().ToList().Any(label => label.text == "战斗机制"), Is.True);
                Assert.That(codex.Q<Label>("codex-biography").text, Is.Not.Empty);
                Press(codex, "codex-contents");
                Press(codex, "codex-chapter-equipment");
                Press(codex, "codex-entry-" + gear.Id);
                Assert.That(codex.Q<Image>("codex-item-art").image, Is.Not.Null);
                Assert.That(codex.Q<Label>("codex-item-effect").text, Is.EqualTo(gear.Description));
                Assert.That(codex.Q<Label>("codex-item-biography")?.text, Is.Not.Null.And.Not.Empty);
                Press(codex, "codex-contents");
                Press(codex, "codex-chapter-skills");
                Press(codex, "codex-entry-" + book.Id);
                Assert.That(codex.Q<Label>("codex-skill-rules").text, Does.Contain("能量"));
                Assert.That(codex.Q<Label>("codex-item-biography")?.text, Is.Not.Null.And.Not.Empty);
                var pages = (ICollection)codex.GetType().GetField("leaves", Private).GetValue(codex);
                codex.GetType().GetMethod("ShowPage", Private).Invoke(codex, new object[] { pages.Count - 1 });
                Assert.That(codex.Q<Button>("codex-next-page").style.display.value, Is.EqualTo(DisplayStyle.None));
                Press(codex, "close-codex");
                Assert.That(battle.Q("run-settings").enabledInHierarchy, Is.True);
                Press(battle, "save-and-exit");
                yield return WaitScene("MainMenu");

                resetCodex.Invoke(null, null);
                Press(Root<PrototypeSceneMenu>(), "open-settings");
                Press(Root<PrototypeSceneMenu>(), "settings-open-codex");
                codex = Root<PrototypeSceneMenu>().Q("character-codex");
                Press(codex, "codex-chapter-enemies");
                Assert.That(codex.Q("codex-entry-" + enemy.Id), Is.Not.Null);
                Press(codex, "close-codex");
            }
            finally
            {
                if (prior != null) PlayerPrefs.SetString(key, prior);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                resetCodex.Invoke(null, null);
            }
        }

        [UnityTest]
        public IEnumerator MainMenuTagsSwaySeparatelyAndReturnToRestAfterOpeningPanels()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var root = Root<PrototypeSceneMenu>();
            var codex = root.Q<Button>("open-codex");
            var settings = root.Q<Button>("open-settings");
            var quit = root.Q<Button>("quit-game");
            var route = root.Q<Button>("open-route");
            Assert.That(route.Q<Image>("open-route-icon").image, Is.Not.Null);
            Assert.That(codex.Q<Image>("open-codex-icon").image, Is.Not.Null);
            Assert.That(settings.Q<Image>("open-settings-icon").image, Is.Not.Null);
            Assert.That(quit.Q<Image>("quit-game-icon").image, Is.Not.Null);

            bool staggered = false, routeFirst = false, quitLast = false;
            float deadline = Time.realtimeSinceStartup + 5;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                float difference = Mathf.Abs(codex.style.rotate.value.angle.value - settings.style.rotate.value.angle.value);
                if (difference > .15f) staggered = true;
                var first = route.parent.style.opacity.value;
                var book = codex.parent.style.opacity.value;
                var last = quit.parent.style.opacity.value;
                Assert.That(first, Is.GreaterThanOrEqualTo(book));
                Assert.That(book, Is.GreaterThanOrEqualTo(last));
                routeFirst |= first > 0 && book == 0;
                quitLast |= book > 0 && last == 0;
                if (last >= 1 && quit.parent.style.scale.value.value.x == 1) break;
            }
            Assert.That(staggered, Is.True);
            Assert.That(routeFirst && quitLast, Is.True);
            Assert.That(route.parent.style.opacity.value, Is.EqualTo(1));
            Assert.That(settings.parent.style.opacity.value, Is.EqualTo(1));
            Assert.That(settings.pickingMode, Is.EqualTo(PickingMode.Position));
            Assert.That(codex.worldBound.xMax, Is.LessThan(settings.worldBound.xMin));
            Assert.That(settings.worldBound.xMax, Is.LessThan(quit.worldBound.xMin));
            Assert.That(quit.worldBound.xMax, Is.LessThanOrEqualTo(root.worldBound.xMax));
            if (root.layout.width >= root.layout.height)
                Assert.That(route.worldBound.xMax, Is.LessThan(codex.worldBound.xMin));

            Press(root, "quit-game");
            Assert.That(root.Q<Button>("confirm-quit-game").text, Is.EqualTo("确定退出"));
            Assert.That(root.Q("main-menu").enabledInHierarchy, Is.False);
            Press(root, "cancel-quit-game");
            Assert.That(root.Q("quit-game-confirmation"), Is.Null);
            Assert.That(root.Q("main-menu").enabledInHierarchy, Is.True);
            codex.Focus();
            Assert.That(codex.style.scale.value.value.x, Is.EqualTo(1.06f).Within(.001f));
            Press(root, "open-codex");
            Assert.That(codex.style.scale.value.value.x, Is.EqualTo(1f).Within(.001f));
            Press(root, "close-codex");
            Assert.That(codex.style.scale.value.value.x, Is.EqualTo(1f).Within(.001f));

            settings.Focus();
            Assert.That(settings.style.scale.value.value.x, Is.EqualTo(1.06f).Within(.001f));
            Press(root, "open-settings");
            Assert.That(settings.style.scale.value.value.x, Is.EqualTo(1f).Within(.001f));
            Press(root, "settings-quit-game");
            Assert.That(root.Q("run-settings").enabledInHierarchy, Is.False);
            Press(root, "cancel-quit-game");
            Assert.That(root.Q("run-settings").enabledInHierarchy, Is.True);
            Press(root, "close-settings");
            Assert.That(settings.style.scale.value.value.x, Is.EqualTo(1f).Within(.001f));
        }

        [UnityTest]
        public IEnumerator SharedFacilitiesPlayTheActiveRegionsMusic()
        {
            yield return OpenMenu();
            var destination = Flow.GetField("destination", PrivateStatic);
            var source = GameObject.Find("Game audio").GetComponents<AudioSource>().Single(s => s.loop);
            var facilities = new[] { ("Town", "Town"), ("DockShop", "Shop"), ("TalentMarket", "TalentMarket"), ("Camp", "Camp") };
            foreach (string region in new[] { "Dock", "Graveyard", "Capital" })
            {
                destination.SetValue(null, "EventSelect");
                yield return SceneManager.LoadSceneAsync("EventSelect");
                yield return WaitForMusic(region + "-Exploration");
                Assert.That(run.Inspect(NodeKind.Town), Is.True);
                foreach (var (scene, setting) in facilities)
                {
                    destination.SetValue(null, scene);
                    yield return SceneManager.LoadSceneAsync(scene);
                    yield return WaitForMusic(region + "-" + setting);
                }
                Assert.That(run.Leave(), Is.True);
                if (region != "Capital") Assert.That(run.NextFloor(), Is.True);
            }
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForMusic("amb_main_menu_march");

            IEnumerator WaitForMusic(string expected)
            {
                float deadline = Time.realtimeSinceStartup + 5;
                while ((source.clip?.name != expected || !source.isPlaying) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(source.clip?.name, Is.EqualTo(expected));
                Assert.That(source.isPlaying, Is.True, expected);
                Assert.That(source.clip.loadType, Is.EqualTo(AudioClipLoadType.Streaming), expected);
            }
        }

        [UnityTest]
        public IEnumerator NewExpeditionKeepsTheEmployeeDossierWithContractsHidden()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");

            var root = Root<AdventureEventHub>();
            ConfirmFirstPair(root);
            Assert.That(root.Q("crew-contract"), Is.Null);
            Assert.That(CurrentRoute().Party.ContractsEnabled, Is.False);
            Assert.That(CurrentRoute().Party.Gold, Is.EqualTo(100));
            Assert.That(root.Q<Button>("run-wallet"), Is.Null);
            Assert.That(root.Q("run-wallet").Q<Label>("adventure-gold").text, Does.Not.Contain("欠薪"));

            Press(root, "event-party-editor");
            Assert.That(root.Q("roster-display"), Is.Null);
            Assert.That(root.Q("roster-repay-wages"), Is.Null);
            Press(root, "edit-member-" + CurrentRoute().Party.Members[0].Id);
            Press(root, "open-employee-dossier");
            var dossier = root.Q("employee-dossier");
            Assert.That(dossier, Is.Not.Null);
            Assert.That(dossier.Q("employee-open-contract"), Is.Null);
            Assert.That(dossier.Query<Label>().ToList().Any(label => label.text.Contains("工龄")), Is.True);
        }

        [UnityTest]
        public IEnumerator TalentMarketTrainerFusesTwoTerminalPerformersForFiftyGold()
        {
            yield return OpenMenu();
            Press(Root<AdventureEventHub>(), "inspect-node-Town");
            yield return WaitScene("Town");
            var shape = UnityEngine.Resources.Load<Texture2D>("SuperTraining/Apparatus");
            Assert.That(shape.width, Is.EqualTo(shape.height * 4));
            var pair = run.Party.Members.Take(2).ToArray();
            var terminal = run.Current.Recruits.First(c => c.CanSuperTrain && c.Stage == 2);
            foreach (var member in pair) Assert.That(run.Party.TryChangeForm(member.Id, terminal), Is.True);
            run.Party.AddGold(50);
            var books = Enumerable.Range(0, 3).Select(i => new SkillBookDefinition("test-super-" + i, "测试技能" + i,
                "", SkillRequirement.None, 1, 3)).ToArray();
            for (int i = 0; i < books.Length; i++)
                Assert.That(run.Party.TryLearnSkill(pair[i / 2].Id, i % 2, run.Party.AddEquipment(books[i]).Id), Is.True);
            int balance = run.Party.Gold;
            Press(Root<DockTown>(), "town-service-Recruit");
            yield return CheckMarketTurn(false);
            var root = Root<TalentMarket>();
            var trainer = root.Q<Button>("market-super-trainer");
            float deadline = Time.realtimeSinceStartup + 5f;
            while (root.Q("curtain-input-shield") != null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            var hit = root.panel.Pick(trainer.worldBound.center);
            Assert.That(hit == trainer || trainer.Contains(hit), Is.True, $"Trainer {trainer.worldBound} was covered by {hit?.name} at {hit?.worldBound}.");
            Press(root, "market-super-trainer");
            Press(root, "training-pair-0");
            Assert.That(root.Q<Button>("confirm-super-training").enabledSelf, Is.False);
            root.Q<Toggle>("keep-" + books[0].Id).value = true;
            Assert.That(root.Q<Button>("confirm-super-training").enabledSelf, Is.False);
            root.Q<Toggle>("keep-" + books[2].Id).value = true;
            Assert.That(root.Q<Button>("confirm-super-training").enabledSelf, Is.True);
            Press(root, "confirm-super-training");
            Assert.That(run.Party.Gold, Is.EqualTo(balance - 50));
            Assert.That(run.Party.Members.Single(m => m.Id == pair[0].Id).Character.IsSuper, Is.True);
            Assert.That(root.Q("confirm-super-training"), Is.Null);
            Press(root, "dismiss-paper");
            Press(root, "close-town-recruit");
            yield return CheckMarketTurn(true);
            Press(Root<DockTown>(), "town-service-Camp");
            yield return WaitScene("Camp");
            yield return null;
            var motes = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
                .Where(mote => mote.name.StartsWith("超级粒子") && mote.enabled).ToArray();
            Assert.That(motes.Length, Is.EqualTo(4));
            // The ink shader retains the original ID and adds a suffix. With no GPU
            // available the same atlas is used directly.
            Assert.That(motes.Select(mote => mote.sprite.texture.name).Distinct().Single(),
                Is.EqualTo(terminal.Id + " (Miniature)").Or.EqualTo(terminal.Id));
            var position = motes[0].transform.localPosition;
            yield return null;
            Assert.That(motes[0].transform.localPosition, Is.Not.EqualTo(position));
        }

        [UnityTest]
        public IEnumerator TalentMarketWithContractsHiddenChargesOnlyTheRecruitmentPrice()
        {
            yield return OpenMenu();
            Press(Root<AdventureEventHub>(), "inspect-node-Town");
            yield return WaitScene("Town");
            var candidate = run.Current.Recruits.Single(c => run.TownRecruitPricePercent(c) == 50);
            int price = run.TownRecruitPrice(candidate);
            run.Party.AddGold(price);
            int balance = run.Party.Gold;
            Press(Root<DockTown>(), "town-service-Recruit");
            yield return WaitScene("TalentMarket");

            var root = Root<TalentMarket>();
            Assert.That(root.Q<Label>("town-price-" + candidate.Id).text, Is.EqualTo($"特价 {price}"));
            Press(root, "town-recruit-" + candidate.Id);
            Assert.That(root.Q("crew-contract"), Is.Null);
            Press(root, "confirm-market-recruit");
            Assert.That(run.Party.Members.Any(m => m.Character.Id == candidate.Id), Is.True);
            Assert.That(run.Party.Gold, Is.EqualTo(balance - price));
            Assert.That(root.Q("market-recruit-confirmation"), Is.Null);
        }

        [UnityTest]
        public IEnumerator EightSpectatorsDiscussThenLeaveViaTheLeftAisle()
        {
            yield return OpenMenu();
            Press(Root<AdventureEventHub>(), "inspect-node-Town");
            yield return WaitScene("Town");
            yield return WaitForShow();
            var house = Object.FindAnyObjectByType<DockPlayhouse>();
            var stalls = house.transform.Find("Stalls");
            var crowd = stalls.GetComponent("TheatreAudience");
            var seats = stalls.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("Seat ")).ToArray();
            var original = Resources.Load<GameObject>("MistDockPlayhouse").transform.Find("Stalls");
            Assert.That(seats.Length, Is.EqualTo(original.GetComponentsInChildren<MeshRenderer>().Length));
            foreach (var chair in seats)
            {
                var mark = original.Find(chair.transform.parent.name + "/" + chair.name);
                Assert.That(chair.transform.localPosition, Is.EqualTo(mark.localPosition));
                Assert.That(chair.transform.localRotation, Is.EqualTo(mark.localRotation));
                Assert.That(chair.transform.localScale, Is.EqualTo(mark.localScale));
            }
            var occupied = seats.Where(r => r.transform.childCount > 0).ToArray();
            Assert.That(occupied, Has.Length.EqualTo(8));
            Assert.That(occupied.All(r => r.transform.parent.name == "Front row"), Is.True);
            Assert.That(occupied.Select(r => r.name), Is.EquivalentTo(new[]
            {
                "Seat L4", "Seat L3", "Seat L2", "Seat L1", "Seat R1", "Seat R2", "Seat R3", "Seat R4"
            }));
            var cast = (string[])crowd.GetType().GetField("occupants", Private).GetValue(crowd);
            foreach (var (side, saveSlot) in new[] { ("L4", 2), ("R4", 5) })
            {
                var sitter = stalls.Find("Front row/Seat " + side).GetChild(0).GetComponent<MeshRenderer>();
                var paint = new MaterialPropertyBlock();
                sitter.GetPropertyBlock(paint);
                Assert.That(paint.GetTexture("_MainTex").name, Is.EqualTo(cast[saveSlot]));
            }
            string[] Names() => occupied.Select(r => r.transform.GetChild(0).name).ToArray();
            Assert.That(Names().Distinct().Count(), Is.EqualTo(8));
            Assert.That(Resources.LoadAll<Texture2D>("Audience"), Has.Length.EqualTo(20));
            var type = crowd.GetType();
            var now = Time.unscaledTimeAsDouble;
            type.GetMethod("StartFarewell", Private).Invoke(crowd, new object[] { now });
            var before = Names();
            yield return null;
            var bubble = (VisualElement)type.GetField("bubble", Private).GetValue(crowd);
            Assert.That(bubble.Query<Label>().ToList().Last().text, Is.Not.Empty);
            Assert.That(bubble.pickingMode, Is.EqualTo(PickingMode.Ignore));
            string speaker = bubble.Q<Label>().text;
            var figure = occupied.Select(r => r.transform.GetChild(0)).Single(f => f.name == speaker);
            var head = Camera.main.WorldToViewportPoint(figure.TransformPoint(Vector3.up * .49f));
            bool inView = head.z > 0 && new Rect(0, 0, 1, 1).Contains(head);
            Assert.That(Root<DockTown>().Q("audience-speech"), Is.EqualTo(inView ? bubble : null));
            float backOfChair = figure.parent.GetComponent<MeshFilter>().sharedMesh.bounds.max.z;
            var advance = type.GetMethod("AdvanceConversation", Private);
            advance.Invoke(crowd, new object[] { now });
            if (type.GetField("exchange", Private).GetValue(crowd).ToString() == "Argument")
                advance.Invoke(crowd, new object[] { now });
            var walk = type.GetMethod("Walk", Private);
            float from = Camera.main.WorldToViewportPoint(figure.position).x;
            walk.Invoke(crowd, new object[] { now + .3 });
            Assert.That(Camera.main.WorldToViewportPoint(figure.position).x, Is.LessThan(from));
            Assert.That(figure.localPosition.z, Is.GreaterThan(backOfChair), "Depart along the stage side of the seat backs.");
            var ink = new MaterialPropertyBlock();
            figure.GetComponent<MeshRenderer>().GetPropertyBlock(ink);
            Assert.That(ink.GetVector("_MainTex_ST").w, Is.Zero, "The fourth row contains the walking cycle.");
            walk.Invoke(crowd, new object[] { now + 6 });
            Assert.That(Camera.main.WorldToViewportPoint(figure.position).x, Is.LessThan(0));
            walk.Invoke(crowd, new object[] { now + 6.25 });
            Assert.That(figure.localPosition.z, Is.GreaterThan(backOfChair), "Incoming spectators use the same aisle.");
            walk.Invoke(crowd, new object[] { now + 12 });
            Assert.That(Names().Except(before).Count(), Is.EqualTo(1));
            Assert.That(Names().Distinct().Count(), Is.EqualTo(8));
            Assert.That(figure.localPosition.x, Is.Zero.Within(.001f));
        }

        [UnityTest]
        public IEnumerator AudienceKeepsWalkingAndIdlingAsTheTownTurnsIntoTheMarket()
        {
            yield return OpenMenu();
            Press(Root<AdventureEventHub>(), "inspect-node-Town");
            yield return WaitScene("Town");
            yield return WaitForShow();
            var stalls = Object.FindAnyObjectByType<DockPlayhouse>().transform.Find("Stalls");
            var crowd = stalls.GetComponent("TheatreAudience");
            var type = crowd.GetType();
            var now = Time.unscaledTimeAsDouble;
            type.GetMethod("StartFarewell", Private).Invoke(crowd, new object[] { now });
            var advance = type.GetMethod("AdvanceConversation", Private);
            advance.Invoke(crowd, new object[] { now });
            if (type.GetField("exchange", Private).GetValue(crowd).ToString() == "Argument")
                advance.Invoke(crowd, new object[] { now });
            var figures = stalls.GetComponentsInChildren<MeshRenderer>().Where(r => r.transform.parent.name.StartsWith("Seat ")).ToArray();
            var walker = figures.Single(r => r.transform.localPosition.z > .5f);
            var seated = figures.Where(r => r != walker).ToArray();
            var paint = new MaterialPropertyBlock();
            float Frame(MeshRenderer r) { r.GetPropertyBlock(paint); return paint.GetVector("_MainTex_ST").z; }
            var initial = seated.Select(Frame).ToArray();
            Press(Root<DockTown>(), "town-service-Recruit");
            var moving = typeof(DockPlayhouse).GetProperty("Moving", PrivateStatic);
            bool animated = false, advanced = false;
            var deadline = Time.realtimeSinceStartup + 8;
            while ((bool)moving.GetValue(null) && Time.realtimeSinceStartup < deadline)
            {
                animated |= seated.Where((r, i) => Frame(r) != initial[i]).Any();
                advanced |= walker.transform.localPosition.x < -.1f;
                yield return null;
            }
            yield return WaitScene("TalentMarket");
            Assert.That(animated && advanced, Is.True, "Both seated and walking spectators must animate during the turn.");
            Assert.That(walker.transform.localPosition.z, Is.GreaterThan(.5f), "Rebinding the new stage must not reseat the walker.");
        }

        [UnityTest]
        public IEnumerator TownRemainsSharpAcrossTheStageAndDuringCloseups()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Requires a graphics device.");
            yield return OpenMenu();
            Press(Root<AdventureEventHub>(), "inspect-node-Town");
            yield return WaitScene("Town");
            yield return WaitForShow();
            var camera = Camera.main;
            var reference = new GameObject("Reference lens").AddComponent<Camera>();
            const int height = 720;
            int width = Mathf.RoundToInt(height * camera.aspect);
            var target = RenderTexture.GetTemporary(width, height, 24);
            var readback = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var projection = camera.projectionMatrix;
            var party = Object.FindAnyObjectByType<DockTown>().GetComponentsInChildren<MeshRenderer>()
                .Where(actor => actor.enabled && actor.name.StartsWith("Company ")).ToArray();
            var positions = party.Select(actor => actor.transform.position).ToArray();
            try
            {
                reference.CopyFrom(camera);
                reference.enabled = false;
                reference.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                Assert.That(party, Is.Not.Empty);
                for (int shot = 0; shot < 3; shot++)
                {
                    reference.projectionMatrix = camera.projectionMatrix;
                    var sharp = Photograph(reference);
                    var stage = Photograph(camera);
                    foreach (var actor in party)
                    {
                        var bounds = actor.bounds;
                        float foot = camera.WorldToViewportPoint(bounds.min).y;
                        float head = camera.WorldToViewportPoint(bounds.max).y;
                        Assert.That(Detail(stage, foot, head), Is.EqualTo(Detail(sharp, foot, head)).Within(.12), actor.name);
                    }
                    if (shot == 0)
                    {
                        Assert.That(Detail(stage, .82f, .98f) / Detail(sharp, .82f, .98f), Is.EqualTo(1).Within(.05), "Distant scenery");
                        Assert.That(Detail(stage, .02f, .12f) / Detail(sharp, .02f, .12f), Is.EqualTo(1).Within(.05), "Near seating");
                        for (int i = 0; i < 4; i++)
                        {
                            var sign = GameObject.Find($"Hanging placard {i}/Carved walnut face").GetComponent<MeshRenderer>().bounds;
                            var min = camera.WorldToViewportPoint(sign.min);
                            var max = camera.WorldToViewportPoint(sign.max);
                            double original = Detail(sharp, min.y, max.y, min.x, max.x);
                            Assert.That(Detail(stage, min.y, max.y, min.x, max.x), Is.GreaterThan(original * .82), "Town sign " + i);
                        }
                        foreach (var actor in party) actor.transform.position += Vector3.up * 2.1f;
                    }
                    else if (shot == 1)
                    {
                        var closeup = Matrix4x4.Scale(new Vector3(1.25f, 1.25f, 1));
                        closeup.m13 = -.62f;
                        camera.projectionMatrix = closeup * projection;
                    }
                }
            }
            finally
            {
                for (int i = 0; i < party.Length; i++) party[i].transform.position = positions[i];
                camera.targetTexture = previous;
                camera.projectionMatrix = projection;
                reference.targetTexture = null;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(reference.gameObject);
                Object.Destroy(readback);
            }

            Color32[] Photograph(Camera lens)
            {
                lens.targetTexture = target;
                lens.Render();
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                return readback.GetPixels32();
            }

            double Detail(Color32[] pixels, float bottom, float top, float left = 0f, float right = 1f)
            {
                double sum = 0;
                int first = Mathf.Clamp(Mathf.RoundToInt(height * bottom), 1, height);
                int last = Mathf.Clamp(Mathf.RoundToInt(height * top), 1, height);
                int start = Mathf.Clamp(Mathf.RoundToInt(width * left), 1, width);
                int end = Mathf.Clamp(Mathf.RoundToInt(width * right), 1, width);
                for (int y = first; y < last; y++)
                for (int x = start; x < end; x++)
                {
                    int i = y * width + x;
                    sum += Mathf.Abs(pixels[i].g - pixels[i - 1].g) + Mathf.Abs(pixels[i].g - pixels[i - width].g);
                }
                return sum / ((last - first) * (end - start));
            }
        }


        [UnityTest]
        public IEnumerator TownFlyBeamStaysAboveTheFrameAsTheAspectChanges()
        {
            yield return OpenMenu();
            Press(Root<AdventureEventHub>(), "inspect-node-Town");
            yield return WaitScene("Town");
            yield return WaitForShow();
            var town = Object.FindAnyObjectByType<DockTown>();
            var set = town.transform.Find("Service theatre");
            var beam = set.Find("Town sign fly beam").GetComponent<MeshRenderer>();
            var ropes = set.GetComponentsInChildren<MeshRenderer>().Where(m => m.name == "Sign cord").ToArray();
            Assert.That(ropes.Length, Is.EqualTo(8));
            var camera = Camera.main;
            try
            {
                foreach (float aspect in new[] { 4f / 3, 16f / 9, 21f / 9, 9f / 16 })
                {
                    camera.aspect = aspect;
                    yield return null;
                    var bounds = beam.bounds;
                    Assert.That(camera.WorldToViewportPoint(new Vector3(0, bounds.min.y, bounds.max.z)).y,
                        Is.GreaterThan(1.04f), "The underside must be above the top of the frame.");
                    foreach (var rope in ropes)
                    {
                        Assert.That(rope.bounds.max.y, Is.EqualTo(bounds.min.y).Within(.01f));
                        Assert.That(camera.WorldToViewportPoint(rope.bounds.min).y, Is.InRange(.5f, .92f));
                    }
                }
            }
            finally { camera.ResetAspect(); }
        }

        [UnityTest]
        public IEnumerator BrokerDialogueSwapsBustsAndClosesAfterThreeRejectedOffers()
        {
            yield return OpenMenu();
            Press(Root<AdventureEventHub>(), "inspect-node-Town"); yield return WaitScene("Town");
            Press(Root<DockTown>(), "town-service-Recruit"); yield return WaitScene("TalentMarket");
            var root = Root<TalentMarket>();
            Assert.That(root.Q<Button>("market-broker").text, Is.EqualTo("要做比交易吗？"));
            Press(root, "market-broker");
            var portrait = root.Q<Image>("broker-portrait");
            yield return null;
            Assert.That(portrait.image.name, Is.EqualTo("BrokerPortraits"));
            Assert.That(portrait.worldBound.center.x, Is.GreaterThan(root.worldBound.center.x));
            Assert.That(root.Q("broker-options").worldBound.center.x, Is.LessThan(root.worldBound.center.x));
            Assert.That(portrait.worldBound.height, Is.GreaterThan(root.worldBound.height * .6f));
            Press(root, "broker-member-" + run.Party.Members[0].Id);
            var asking = root.Q<IntegerField>("broker-asking");
            int opening = asking.value;
            Press(root, "broker-raise-15");
            Assert.That(asking.value, Is.GreaterThan(opening));
            int gentle = asking.value;
            Press(root, "broker-raise-45");
            Assert.That(asking.value, Is.GreaterThan(gentle));
            Assert.That(run.Current.BrokerRefusals, Is.Zero);
            for (int i = 0; i < 3; i++)
            {
                var previous = portrait.sourceRect;
                root.Q<IntegerField>("broker-asking").value = 100000;
                Press(root, "broker-offer");
                Assert.That(portrait.sourceRect, Is.Not.EqualTo(previous));
            }
            Assert.That(root.Q("broker-asking"), Is.Null);
            Press(root, "broker-leave");
            Assert.That(root.Q("market-dialogue"), Is.Null);
            Assert.That(root.Q<Button>("market-broker").enabledInHierarchy, Is.False);
        }

        [UnityTest]
        public IEnumerator MarketShowsEightPerformersAndSignsMultipleCandidatesBeforeReturning()
        {
            ContractsFeature.SetValue(null, true);
            yield return OpenMenu();
            Press(Root<AdventureEventHub>(), "inspect-node-Town"); yield return WaitScene("Town");
            var candidates = run.Current.Recruits.Select(c => c.Id).ToArray();
            int firstPrice = run.TownRecruitPrice(run.Current.Recruits[0]);
            int secondPrice = run.TownRecruitPrice(run.Current.Recruits[1]);
            run.Party.AddGold(firstPrice + secondPrice + 250);
            int day = run.Party.Day, balance = run.Party.Gold;
            int members = run.Party.Members.Count;
            Press(Root<DockTown>(), "town-service-Recruit");
            yield return CheckMarketTurn(false);
            var root = Root<TalentMarket>();
            Press(root, "close-town-recruit");
            yield return CheckMarketTurn(true);
            Assert.That(run.CanUseTown(TownService.Recruit), Is.True);
            Press(Root<DockTown>(), "town-service-Recruit");
            yield return CheckMarketTurn(false);
            root = Root<TalentMarket>();
            Assert.That(run.Current.Recruits.Select(c => c.Id), Is.EqualTo(candidates));
            Assert.That(run.Party.Day, Is.EqualTo(day));
            Assert.That(run.Party.Gold, Is.EqualTo(balance));
            var entries = root.Query<Button>().ToList().Where(b => b.name?.StartsWith("town-recruit-") == true).ToArray();
            Assert.That(entries.Length, Is.EqualTo(8));
            var theatre = Object.FindAnyObjectByType<TalentMarket>().transform.Find("Service theatre");
            Assert.That(theatre.Find("Registry desk"), Is.Not.Null);
            Assert.That(theatre.Find("Contract board"), Is.Not.Null);
            var bodies = Enumerable.Range(0, 8).Select(i => theatre.Find("Market performer " + i).GetComponent<MeshRenderer>()).ToArray();
            var placards = Enumerable.Range(0, 8).Select(i => theatre.Find("Price placard " + i).GetComponent<MeshRenderer>()).ToArray();
            Assert.That(bodies.All(b => b.enabled), Is.True);
            var depth = bodies[0].bounds.center.z;
            Assert.That(depth, Is.LessThan(-4.65f));
            Assert.That(bodies.All(b => Mathf.Approximately(b.bounds.center.z, depth)), Is.True);
            Assert.That(bodies.All(b => Mathf.Abs(b.bounds.min.y) < .06f), Is.True);
            Assert.That(bodies.Select(b => b.bounds.center.x), Is.Ordered.Ascending);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (root.Q("curtain-input-shield") != null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            for (int i = 0; i < entries.Length; i++)
            {
                var bounds = bodies[i].bounds;
                var price = root.Q<Label>("town-price-" + candidates[i]);
                var offered = run.Current.Recruits[i];
                string caption = run.TownRecruitPricePercent(offered) < 100 ? "特价" : "价格";
                Assert.That(price.text, Is.EqualTo($"{caption} {run.TownRecruitPrice(offered)}"));
                Assert.That(placards[i].bounds.center.z, Is.LessThan(bounds.center.z));
                Assert.That(placards[i].bounds.center.x, Is.EqualTo(bounds.center.x));
                Assert.That(Camera.main.WorldToViewportPoint(bounds.min).x, Is.GreaterThan(0f));
                Assert.That(Camera.main.WorldToViewportPoint(bounds.max).x, Is.LessThan(1f));
                var centre = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, bounds.center, Camera.main);
                var target = root.panel.Pick(centre);
                Assert.That(target == entries[i] || entries[i].Contains(target), Is.True, entries[i].name);
                if (i > 0) Assert.That(entries[i - 1].worldBound.xMax, Is.LessThanOrEqualTo(entries[i].worldBound.xMin));
            }
            var candidate = run.Current.Recruits[0];
            var profile = root.Q<Label>("market-candidate-profile");
            yield return null;
            foreach (var entry in entries)
            {
                using var departure = PointerLeaveEvent.GetPooled(new Event { type = EventType.MouseMove });
                Send(entry, departure);
            }
            Assert.That(profile.style.display.value, Is.EqualTo(DisplayStyle.None));
            using (var enter = PointerEnterEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = entries[0].worldBound.center }))
                Send(entries[0], enter);
            Assert.That(profile.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(profile.text, Does.Contain(candidate.Name).And.Contain("生命"));
            Assert.That(profile.text, Does.Not.Contain("身价"));
            using (var leave = PointerLeaveEvent.GetPooled(new Event { type = EventType.MouseMove }))
                Send(entries[0], leave);
            Assert.That(profile.style.display.value, Is.EqualTo(DisplayStyle.None));
            Press(root, entries[0].name);
            yield return null;
            var paperView = root.Q<ScrollView>("contract-paper");
            var close = paperView.Q<Button>("dismiss-paper");
            var corner = close.worldBound.center;
            paperView.scrollOffset = new Vector2(0, 300);
            yield return null;
            Assert.That(close.worldBound.center, Is.EqualTo(corner));
            Assert.That(close.panel.Pick(corner), Is.SameAs(close));
            Press(root, "dismiss-paper");
            Assert.That(root.Q("crew-contract"), Is.Null);
            Assert.That(run.Party.Gold, Is.EqualTo(balance));
            Press(root, entries[0].name);
            Assert.That(root.Q("contract-paper").Query<Label>().ToList().Any(l => l.text.Contains($"人才市场转会费　{firstPrice} 金币")), Is.True);
            root.Q<IntegerField>().value = 0;
            Assert.That(root.Q<Button>("sign-crew-contract").enabledInHierarchy, Is.False);
            root.Q<IntegerField>("contract-duration").value = 15;
            yield return null;
            Assert.That(root.Q("contract-paper").resolvedStyle.backgroundImage.texture, Is.Not.Null);
            var kill = root.Q<Toggle>("bonus-kill");
            var amount = root.Q<IntegerField>("bonus-kill-amount");
            Assert.That(amount.enabledInHierarchy, Is.False);
            kill.value = true;
            Assert.That(root.Q<Button>("sign-crew-contract").enabledInHierarchy, Is.False);
            amount.value = 9;
            root.Q<Toggle>("bonus-appearance").value = true;
            root.Q<IntegerField>("bonus-appearance-amount").value = 4;
            root.Q<Toggle>("bonus-appearance").value = false;
            var feeField = root.Q<LongField>("contract-signing-fee");
            int agreedWage = CrewContract.ExpectedWage(candidate, run.Party.TalentFor(candidate),
                trainingSessions: run.Party.TownCandidateTraining(candidate).Sessions);
            int minimum = CrewContract.MinimumWage(agreedWage, new PerformanceBonuses { Kill = 9 },
                EmployeeAttributes.Starting);
            feeField.value = (minimum - 1) * 15;
            if (minimum > 1)
            {
                Press(root, "sign-crew-contract");
                Assert.That(root.Q<Label>("contract-preview").text, Does.Contain("拒绝"));
            }
            else Assert.That(root.Q<Button>("sign-crew-contract").enabledInHierarchy, Is.False);
            Assert.That(run.Current.Recruits.Any(c => c.Id == candidate.Id), Is.True);
            feeField.value = agreedWage * 15;
            Vector3 firstMark = bodies[0].transform.position;
            Press(root, "sign-crew-contract");
            var signed = run.Party.Members.Single(m => m.Character.Id == candidate.Id).Contract;
            Assert.That(signed.DailyWage, Is.EqualTo(agreedWage));
            Assert.That(signed.AgreedRates.Kill, Is.EqualTo(9));
            Assert.That(signed.AgreedRates.Appearance, Is.Zero);
            Assert.That(run.Party.Members.Single(m => m.Character.Id == candidate.Id).Contract.EndDay, Is.EqualTo(run.Party.Day + 15));
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("TalentMarket"));
            Assert.That(root.Q("crew-contract"), Is.Null);
            Assert.That(root.Q<Button>("town-recruit-" + candidate.Id), Is.Null);
            Assert.That(root.Q<Label>("town-price-" + candidate.Id), Is.Null);
            Assert.That(bodies[0].enabled, Is.True);
            Assert.That(placards[0].enabled, Is.True);
            Assert.That(root.Q<Label>("run-gold").text, Does.Contain((balance - firstPrice - signed.BaseTotal).ToString()));

            Press(root, "town-recruit-" + candidates[1]);
            Press(root, "close-contract");
            Assert.That(root.Q("crew-contract"), Is.Null);
            Assert.That(bodies[1].enabled, Is.True);
            Assert.That(run.Party.Members.Count, Is.EqualTo(members + 1));
            Press(root, "town-recruit-" + candidates[1]);
            Assert.That(root.Q<IntegerField>("contract-duration").value, Is.EqualTo(12));
            root.Q<Toggle>("installment-enabled").value = true;
            root.Q<IntegerField>("installment-count").value = 3;
            root.Q<IntegerField>("installment-days").value = 7;
            Assert.That(root.Q<Button>("sign-crew-contract").enabledInHierarchy, Is.False);
            root.Q<IntegerField>("installment-days").value = 4;
            Assert.That(root.Q("installment-amount"), Is.Null);
            Assert.That(root.Q<Label>("contract-payment-schedule").text, Does.Contain($"第 {day + 4} 天"));
            var second = run.Current.Recruits.First(c => c.Id == candidates[1]);
            const int deposit = 2;
            root.Q<LongField>("contract-signing-fee").value = deposit;
            Press(root, "sign-crew-contract");
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("TalentMarket"));
            Assert.That(root.Q("crew-contract"), Is.Null);
            Assert.That(root.Q<Button>("town-recruit-" + candidates[1]), Is.Null);
            Assert.That(root.Q<Button>("town-recruit-" + candidates[2]), Is.Not.Null);
            Assert.That(bodies[1].enabled, Is.True);
            Assert.That(run.Current.Recruits.Select(c => c.Id), Is.EqualTo(candidates.Skip(2)));
            Assert.That(run.Party.Members.Count, Is.EqualTo(members + 2));
            Assert.That(run.Party.Gold, Is.EqualTo(balance - firstPrice - secondPrice - signed.BaseTotal -
                deposit));
            Assert.That(run.Party.Members.Single(m => m.Character.Id == candidates[1]).Contract.NextDueDay, Is.EqualTo(day + 4));
            Assert.That(root.Q<Button>("run-wallet"), Is.Null);
            Assert.That(run.Party.Expenses.Any(expense => expense.Reason.Contains(second.Name + " · 签字费") &&
                expense.Amount == deposit), Is.True);
            Assert.That(run.Party.Day, Is.EqualTo(day));
            var market = Object.FindAnyObjectByType<TalentMarket>();
            var encounter = ((AdventureContentAsset)typeof(TalentMarket).GetField("assets", Private).GetValue(market)).Encounter;
            bool synthesized = encounter.BattleWalkFor(candidate.Id) == null;
            var travel = encounter.BattleWalkFor(candidate.Id) ?? encounter.BattleSpriteFor(candidate.Id);
            var ink = new MaterialPropertyBlock();
            float exitDeadline = Time.realtimeSinceStartup + 6f;
            bool sawFall = false, sawWalk = false, sawNextCel = false;
            Vector4 firstCel = default;
            Vector3[] firstStride = null;
            var registered = Resources.Load<Texture2D>("Rig2D/" + candidate.Id + "/atlas");
            while (bodies[0].enabled && Time.realtimeSinceStartup < exitDeadline)
            {
                float angle = Vector3.Angle(placards[0].transform.up, Vector3.up);
                sawFall |= angle > 0 && angle < 87f;
                bodies[0].GetPropertyBlock(ink);
                var uv = ink.GetVector("_MainTex_ST");
                var cel = synthesized ? ink.GetVector("_Walk") : uv;
                if (registered != null && ink.GetTexture("_MainTex") == registered &&
                    bodies[0].transform.position.x < firstMark.x && bodies[0].transform.position.z < firstMark.z)
                {
                    var model = bodies[0].GetComponent<MeshFilter>().sharedMesh;
                    Assert.That(model.name, Is.EqualTo("Rig2D " + candidate.Id));
                    Assert.That(uv, Is.EqualTo(new Vector4(1, 1, 0, 0)));
                    var vertices = model.vertices;
                    Assert.That(vertices.Length, Is.GreaterThan(100));
                    firstStride ??= vertices;
                    sawWalk = true;
                    sawNextCel |= vertices.Where((p, k) => (p - firstStride[k]).sqrMagnitude > .00001f).Take(8).Count() == 8;
                }
                if (travel != null && ink.GetTexture("_MainTex") == travel && uv.x < 0 &&
                    bodies[0].transform.position.x < firstMark.x && bodies[0].transform.position.z < firstMark.z)
                {
                    if (!sawWalk) firstCel = cel;
                    sawWalk = true;
                    sawNextCel |= cel != firstCel;
                }
                yield return null;
            }
            Assert.That(sawFall, Is.True, "The signed candidate's placard should visibly tip.");
            Assert.That(sawWalk && sawNextCel, Is.True, "The signed candidate should take multiple steps facing left.");
            Assert.That(bodies[0].enabled, Is.False);
            Assert.That(Camera.main.WorldToViewportPoint(bodies[0].bounds.max).x, Is.LessThanOrEqualTo(0));
            Assert.That(placards[0].enabled, Is.False);
            Assert.That(bodies[2].enabled && placards[2].enabled, Is.True);
            Press(root, "close-town-recruit");
            yield return CheckMarketTurn(true);
            root = Root<DockTown>();
            Assert.That(root.Q<Button>("town-service-Recruit").enabledInHierarchy, Is.True);
            var guard = run.Party.Members.First(m => m.Position.HasValue);
            Assert.That(run.Party.TrySendAway(guard.Id), Is.True);
            typeof(PartyRun).GetProperty(nameof(PartyRun.Day)).SetValue(run.Party, guard.Contract.EndDay - 3);
            Press(root, "open-town-editor");
            Assert.That(root.Q("editor-positions").childCount, Is.EqualTo(4));
            Assert.That(root.Q("reserve-positions").childCount, Is.EqualTo(3));
            Assert.That(root.Q("contract-remaining"), Is.Null);
            Press(root, "roster-display");
            var reminders = root.Query<Label>("contract-remaining").ToList();
            Assert.That(reminders.Count, Is.EqualTo(7));
            var expiring = reminders.First(row => row.text == "合约剩余 3 天");
            Assert.That((Color32)expiring.style.color.value, Is.EqualTo(new Color32(255, 115, 103, 255)));
            Assert.That(reminders.Any(row => row.text.StartsWith("合约剩余") && row.text != expiring.text &&
                row.style.color.value != expiring.style.color.value), Is.True);
            Press(root, "roster-display");
            Assert.That(root.Q("contract-remaining"), Is.Null);
            var teamButton = root.Q<Button>("open-town-editor");
            Assert.That(teamButton.tooltip, Does.Contain(guard.Character.Name));
            Assert.That(teamButton.style.backgroundColor.value.r, Is.GreaterThan(teamButton.style.backgroundColor.value.g));
            var reserve = root.Q<Button>("edit-member-" + guard.Id);
            using (var right = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, button = 1, mousePosition = reserve.worldBound.center }))
                Send(reserve, right);
            Assert.That(root.Q<Button>("sign-crew-contract").text, Is.EqualTo("签署续约合同"));
            root.Q<LongField>("contract-signing-fee").value = 12 * CrewContract.ExpectedWage(guard.Character, guard.Trait, guard.LearnedSkills);
            Press(root, "sign-crew-contract");
            Assert.That(teamButton.tooltip, Does.Not.Contain(guard.Character.Name));
            Assert.That(run.Party.Members.Single(m => m.Id == guard.Id).ContractEndDay, Is.EqualTo(guard.Contract.EndDay + 12));
        }

        private static IEnumerator CheckMarketTurn(bool returning)
        {
            float until = Time.realtimeSinceStartup + 10f;
            float roll = 0;
            while (Mathf.Abs(roll) < .25f && Time.realtimeSinceStartup < until)
            {
                yield return null;
                var cloth = GameObject.Find("Travelling backcloth");
                if (cloth != null) roll = cloth.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_Roll");
            }
            Assert.That(returning ? -roll : roll, Is.GreaterThanOrEqualTo(.25f));
            var shaft = GameObject.Find("Semicircular deck shaft").transform;
            Assert.That(returning ? -shaft.right.y : shaft.right.y, Is.GreaterThan(0));
            yield return WaitForShow();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(returning ? "Town" : "TalentMarket"));
            if (!returning) yield return WaitForRoadstone(Root<TalentMarket>(), "town-return-sign");
        }

        [UnityTest]
        public IEnumerator ClockworkCapitalOpensTheCityEventAndBattleStages()
        {
            yield return OpenMenu();
            var root = Root<AdventureEventHub>();
            foreach (string retired in new[] { "Sponsorship", "WeepingWall", "LostFreight", "StreetCurrent", "SilentOrchestra" })
                Assert.That(root.Q("inspect-event-" + retired), Is.Null);
            Press(root, "inspect-event-FareGate");
            yield return null;
            Assert.That(GameObject.Find("Service theatre/Terminus"), Is.Not.Null);
            Assert.That(root.Q<Label>("event-description").text, Does.Contain("9 金币"));
            var visit = CurrentRoute();
            int before = visit.Party.Gold;
            Press(root, "capital-1");
            Assert.That(visit.Party.Gold, Is.EqualTo(before + 9));
            Assert.That(visit.Current.Resolved, Is.True);
            ResetAdventureFlow();
            yield return SceneManager.LoadSceneAsync("ClockworkCapital");
            yield return null;
            Assert.That(Object.FindAnyObjectByType<BattlePrototype>(), Is.Not.Null);
            Assert.That(GameObject.Find("Cyclorama"), Is.Not.Null);
            var floor = Resources.Load<Texture2D>("Miniatures/Set/IronDeck");
            Assert.That(floor.wrapModeU, Is.EqualTo(TextureWrapMode.Repeat));
            Assert.That(floor.wrapModeV, Is.EqualTo(TextureWrapMode.Repeat));
            Press(Root<BattlePrototype>(), "start");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WhiteFeatherArcherUsesAnimatedFrontInTheTalentMarket()
        {
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var assets = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub);
            var archer = assets.Encounter.CharacterCatalog.Single(c => c.Id == "WhiteFeatherArcher");
            Press(Root<AdventureEventHub>(), "inspect-node-Town");
            yield return WaitScene("Town");
            var town = Object.FindAnyObjectByType<DockTown>();
            var townRun = (AdventureRun)typeof(DockTown).GetField("run", Private).GetValue(town);
            var ownedArcher = townRun.Party.Members.FirstOrDefault(m => m.Character.Id == archer.Id);
            if (ownedArcher != null)
            {
                var replacement = assets.Encounter.CharacterCatalog.First(c => c.Profession == Profession.Archer &&
                    c.Stage == 1 && c.Id != archer.Id);
                Assert.That(townRun.Party.TryReplaceMember(ownedArcher.Id, replacement), Is.True);
            }
            typeof(AdventureVisit).GetProperty(nameof(AdventureVisit.Recruits)).SetValue(townRun.Current, new[] { archer });
            Press(Root<DockTown>(), "town-service-Recruit");
            yield return WaitScene("TalentMarket");
            yield return WaitForShow();
            var theatre = Object.FindAnyObjectByType<TalentMarket>().transform.Find("Service theatre");
            var body = theatre.Find("Market performer 0").GetComponent<MeshRenderer>();
            var atlas = Resources.Load<Texture2D>($"RecruitmentFront/{archer.RosterNumber:00}");
            Assert.That(atlas, Is.Not.Null);
            var paint = new MaterialPropertyBlock();
            body.GetPropertyBlock(paint);
            Assert.That(paint.GetTexture("_MainTex"), Is.SameAs(atlas));
            var first = paint.GetVector("_MainTex_ST");
            Assert.That(first.x, Is.EqualTo(.25f));
            yield return new WaitForSecondsRealtime(.20f);
            body.GetPropertyBlock(paint);
            Assert.That(paint.GetVector("_MainTex_ST"), Is.Not.EqualTo(first));
        }

        [UnityTest]
        public IEnumerator BothWardPatientsWalkToTheirOwnBedBeforeTheHealthPreview()
        {
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var assets = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub);
            var archer = assets.Encounter.CharacterCatalog.Single(c => c.Id == "WhiteFeatherArcher");
            if (run.Party.Members.All(m => m.Character.Id != archer.Id))
                Assert.That(run.Party.TryRecruit(archer), Is.True);
            var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-SoulWard");
            yield return WaitForShow();
            run = CurrentRoute();
            var members = new[] { run.Party.Members[0], run.Party.Members.Single(m => m.Character.Id == archer.Id) };
            Assert.That(GameObject.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.name == "Linen mattress"), Is.EqualTo(2));
            foreach (var member in members)
            {
                Press(root, "grave-member-" + member.Id);
                var patient = GameObject.Find("Service theatre/Ward patient " + member.Id).GetComponent<MeshRenderer>();
                var start = patient.transform.position;
                var paint = new MaterialPropertyBlock();
                bool animated = member.Character.Id == archer.Id;
                string folder = animated ? "WardPatients/Animated" : "WardPatients";
                var lying = Resources.Load<Texture2D>($"{folder}/{member.Character.RosterNumber}");
                Assert.That(lying, Is.Not.Null);
                float timeout = Time.realtimeSinceStartup + 6;
                do
                {
                    yield return null;
                    patient.GetPropertyBlock(paint);
                } while ((paint.GetTexture("_MainTex") != lying || root.Q<Button>("grave-pass") == null) && Time.realtimeSinceStartup < timeout);
                Assert.That(paint.GetTexture("_MainTex"), Is.SameAs(lying));
                Assert.That(Vector3.Distance(start, patient.transform.position), Is.GreaterThan(1));
                Assert.That(run.Party.Members.First(m => m.Id == member.Id).Health, Is.EqualTo(member.Health));
                if (animated)
                {
                    var first = paint.GetVector("_MainTex_ST");
                    Assert.That(first.x, Is.EqualTo(.25f));
                    var onBed = patient.transform.position;
                    yield return new WaitForSecondsRealtime(.31f);
                    patient.GetPropertyBlock(paint);
                    Assert.That(paint.GetVector("_MainTex_ST"), Is.Not.EqualTo(first));
                    Assert.That(patient.transform.position, Is.EqualTo(onBed));
                }
            }
            Assert.That(root.Q<Button>("grave-stitch"), Is.Not.Null);
            Press(root, "grave-stitch");
            Assert.That(run.Current.Resolved, Is.True);
        }

        [UnityTest]
        public IEnumerator GravePressAndFemaleStorytellerRevealTheSelectedOutcome()
        {
            yield return OpenMenu();
            var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-Obituary");
            yield return null;
            var theatre = Object.FindAnyObjectByType<AdventureEventHub>().transform.Find("Service theatre");
            var actor = theatre.Find("Dock storyteller").GetComponent<MeshRenderer>();
            var press = theatre.Find("Event prop Obituary").GetComponent<MeshRenderer>();
            var costume = new MaterialPropertyBlock();
            actor.GetPropertyBlock(costume);
            Assert.That(costume.GetTexture("_MainTex").name, Is.EqualTo("GraveChronicler"));
            Assert.That(Resources.Load<Texture2D>("StoryEvents/Storyteller"), Is.Null);
            Press(root, "grave-retract");
            var frames = new HashSet<int>();
            var gestures = new HashSet<int>();
            var props = new MaterialPropertyBlock();
            float until = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < until && root.Q<Button>("finish-event") == null)
            {
                press.GetPropertyBlock(props);
                actor.GetPropertyBlock(costume);
                frames.Add(Cel(props));
                gestures.Add(Cel(costume));
                yield return null;
            }
            int Cel(MaterialPropertyBlock paint)
            {
                Vector4 uv = paint.GetVector("_MainTex_ST");
                return (3 - Mathf.RoundToInt(4 * uv.w)) * 4 + Mathf.RoundToInt(4 * uv.z);
            }
            Assert.That(frames, Does.Contain(15));
            Assert.That(frames.Count, Is.GreaterThanOrEqualTo(8));
            Assert.That(gestures.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(CurrentRoute().Current.Message, Does.Contain("抽掉了姓名"));
            Assert.That(root.Q<Button>("finish-event"), Is.Not.Null);
            Press(root, "finish-event");
            yield return WaitForEventExit(root);
        }

        [UnityTest]
        public IEnumerator GraveSeedWindowOffersGoldOrTheSeed()
        {
            yield return OpenMenu();
            var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-GraveSeed");
            yield return WaitForShow();
            Assert.That(root.Q<Button>("grave-seed-gold"), Is.Not.Null);
            Assert.That(root.Q<Button>("grave-seed-item"), Is.Not.Null);
            Assert.That(GameObject.Find("Cemetery greenhouse"), Is.Not.Null);
            int gold = run.Party.Gold;
            Press(root, "grave-seed-item");
            Assert.That(run.Current.Resolved, Is.True);
            Assert.That(run.Party.Gold, Is.EqualTo(gold));
            Assert.That(run.Party.Inventory.Count(item => item.Definition.Effect == EquipmentEffect.StrangeSeed), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator AudienceCommentsOnTheChosenCapitalEventAndAnotherSpectatorAnswers()
        {
            yield return OpenMenu();
            var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-ElectionPress");
            yield return WaitForShow();
            Press(root, "capital-1");
            Label Words() => root.Q("audience-speech")?.Query<Label>().ToList().Last();
            float deadline = Time.realtimeSinceStartup + 4;
            while (Time.realtimeSinceStartup < deadline && Words()?.text.Contains("投给公共诊所") != true) yield return null;
            Assert.That(Words()?.text, Does.Contain("投给公共诊所"));
            var first = root.Q("audience-speech").Q<Label>().text;
            deadline = Time.realtimeSinceStartup + 6;
            while (Time.realtimeSinceStartup < deadline && root.Q("audience-speech")?.Q<Label>().text == first) yield return null;
            Assert.That(Words(), Is.Not.Null);
            Assert.That(root.Q("audience-speech").Q<Label>().text, Is.Not.EqualTo(first));
            Assert.That(Words().text.Contains("带着伤") || Words().text.Contains("诊所"), Is.True, "The reply should discuss the clinic vote.");
        }

        [UnityTest]
        public IEnumerator MatureGraveSeedPlaysTheRecruitmentSceneBeforeVictoryRewards()
        {
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var assets = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub);
            var content = assets.Encounter;
            var party = new PartyRun(content.Party.Take(2).Select(unit => new PartyMemberStart(unit.Id,
                unit.Character, unit.Position, unit.Health)), System.Array.Empty<EquipmentDefinition>());
            var start = new AdventureRun(party, content.CharacterCatalog, content.StartingEquipment, false,
                new System.Random(62), foundingGrant: true).CheckpointForExit();
            start.Floor = 2;
            start.Stage = 2;
            start.GraveSeedStage = 2;
            start.Options = new[] { NodeKind.NormalBattle, NodeKind.Event };
            var seeded = AdventureRun.RestoreCheckpoint(start, content.CharacterCatalog, content.StartingEquipment);
            Assert.That(seeded.EnterRoute(1) && seeded.TakeGraveSeedReward(true) && seeded.CloseVisit(), Is.True);
            var seed = seeded.Party.Inventory.Single(i => i.Definition.Effect == EquipmentEffect.StrangeSeed);
            Assert.That(seeded.Party.TryEquip(seeded.Party.Members[0].Id, 1, seed.Id), Is.True);
            for (int i = 0; i < 2; i++)
            {
                var camp = seeded.CheckpointForExit();
                camp.Options = new[] { NodeKind.Camp };
                seeded = AdventureRun.RestoreCheckpoint(camp, content.CharacterCatalog, content.StartingEquipment);
                Assert.That(seeded.EnterRoute(0) && seeded.Leave(), Is.True);
            }
            var checkpoint = seeded.CheckpointForExit();
            checkpoint.Options = new[] { NodeKind.NormalBattle };
            PlayerPrefs.SetInt("RaidPartyManager.Guide.v1:" + savePath, 127);
            File.WriteAllText(savePath, JsonUtility.ToJson(checkpoint));
            ResetAdventureFlow();

            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            run = CurrentRoute();
            AddTestWeapons();
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene("WhisperingGraveyard");
            FastBattle();

            var battle = Root<BattlePrototype>();
            float until = Time.realtimeSinceStartup + 25;
            while (battle.Q("gardener-recruitment") == null && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(battle.Q("gardener-recruitment"), Is.Not.Null);
            Assert.That(battle.Q("victory-rewards"), Is.Null);
            var figures = battle.Q("gardener-recruitment").Query<Image>().ToList();
            Assert.That(figures.Count, Is.EqualTo(3));
            Assert.That(figures.All(image => image.image != null), Is.True);
            Assert.That(run.Party.Members.Any(member => member.Character.Id == AdventureRun.GraveGardenerId), Is.True);
            yield return WaitSettlement();
            Assert.That(battle.Q("gardener-recruitment"), Is.Null);
            Assert.That(battle.Q("victory-rewards"), Is.Not.Null);
            ClaimBonusLoot(battle);
            if (battle.Q<Button>("claim-gold") != null) Press(battle, "claim-gold");
            Press(battle, "claim-route-loot-0");
            var autosave = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            Assert.That(autosave.FinishVisit, Is.True);
            Assert.That(autosave.Party.Gold, Is.EqualTo(run.Party.Gold));
            Assert.That(autosave.Party.Members.Any(member => member.Character == AdventureRun.GraveGardenerId), Is.True);
        }

        [UnityTest]
        public IEnumerator TidePactWindowTradesTheTwoSelectedItems()
        {
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var art = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub);
            var content = art.Encounter;
            var gear = run.Party.AddEquipment(content.StartingEquipment.First(i => i.Effect == EquipmentEffect.LifePendant));
            var book = run.Party.AddEquipment(content.SkillBooks.First());
            var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-TidePact");
            yield return null;
            Assert.That(root.Q<Button>("sign-tide-pact").enabledInHierarchy, Is.False);
            root.Q<DropdownField>("tide-gear").value = gear.Definition.Name;
            root.Q<DropdownField>("tide-book").value = book.Definition.Name;
            int books = run.Party.SkillBooks.Count;
            Press(root, "sign-tide-pact");
            var singer = run.Party.Members.Single(m => m.Character.Id == AdventureRun.TideSingerId);
            Assert.That(singer.Contract.Days, Is.EqualTo(99));
            Assert.That(singer.Contract.BaseTotal, Is.Zero);
            Assert.That(run.Party.SkillBooks.Count, Is.EqualTo(books - 1));
            Assert.That(root.Q("sign-tide-pact"), Is.Null);
        }

        [UnityTest]
        public IEnumerator AllEventWindowsAndIndependentTownCampShopScenesWorkFromTheMenu()
        {
            yield return OpenMenu();
            foreach (AdventureEventKind kind in System.Enum.GetValues(typeof(AdventureEventKind)))
            {
                var root = Root<AdventureEventHub>();
                Press(root, "inspect-event-" + kind);
                if (kind == AdventureEventKind.RecruitmentWheel)
                {
                    yield return WaitScene("DockShop");
                    yield return WaitForShow();
                    Press(Root<DockShop>(), "return-event-select");
                    yield return WaitScene("EventSelect");
                    run = CurrentRoute();
                    continue;
                }
                yield return null;
                Assert.That(root.Q("event-window"), Is.Not.Null, kind.ToString());
                var speech = root.Q("storyteller-speech");
                var description = speech.Q<Label>("event-description");
                var options = root.Q("event-options");
                Assert.That(root.Q("event-illustration"), Is.Null);
                Assert.That(root.Q("event-panel"), Is.Null);
                Assert.That(description.text.Length, Is.GreaterThan(10));
                var theatre = Object.FindAnyObjectByType<AdventureEventHub>().transform.Find("Service theatre");
                var storyteller = theatre.Find("Dock storyteller").GetComponent<MeshRenderer>();
                var costume = new MaterialPropertyBlock();
                storyteller.GetPropertyBlock(costume);
                string voice = CapitalStories.Contains(kind) ? CapitalStories.For(kind).District switch
                    { 0 => "LostTraveler", 1 => "Forge", _ => "Investor" } : GraveStories.Contains(kind) || kind == AdventureEventKind.GraveSeed ? "GraveChronicler" : kind == AdventureEventKind.TidePact ? "LostTraveler" : kind.ToString();
                Assert.That(costume.GetTexture("_MainTex"), Is.SameAs(Resources.Load<Texture2D>("StoryEvents/Cast/" + voice)));
                if (kind == AdventureEventKind.Auction)
                {
                    Assert.That(options, Is.Null);
                    Assert.That(root.Q<Button>("close-event"), Is.Null);
                    var chestArt = new System.Collections.Generic.HashSet<Texture>();
                    var ink = new MaterialPropertyBlock();
                    for (int slot = 0; slot < 3; slot++)
                    {
                        theatre.Find("Auction case " + slot).GetComponent<MeshRenderer>().GetPropertyBlock(ink);
                        chestArt.Add(ink.GetTexture("_MainTex"));
                    }
                    Assert.That(chestArt.Count, Is.EqualTo(3));
                    float closeUpBy = Time.realtimeSinceStartup + 9f;
                    while (!root.Q<Button>("auction-case-0").enabledInHierarchy && Time.realtimeSinceStartup < closeUpBy) yield return null;
                    var first = root.Q<Button>("auction-case-0");
                    Assert.That(root.panel.Pick(first.worldBound.center), Is.SameAs(first));
                    Assert.That(root.panel.Pick(first.worldBound.min + Vector2.one * 2), Is.SameAs(root.Q("auction-floor")));
                    int purse = run.Party.Gold;
                    Assert.That(run.ChooseGrave("buy0"), Is.False);
                    Press(root, "auction-case-0");
                    Assert.That(run.AuctionInspected, Is.Zero);
                    Assert.That(run.Party.Gold, Is.EqualTo(purse));
                    Assert.That(description.text, Does.Contain("下一次"));
                    Press(root, "auction-floor");
                    yield return new WaitForSecondsRealtime(1f);
                    Press(root, "auction-case-1");
                    yield return new WaitForSecondsRealtime(1f);
                    int cost = run.AuctionPriceAt(1);
                    Press(root, "auction-case-1");
                    Assert.That(run.Current.Resolved, Is.True);
                    Assert.That(run.Party.Gold, Is.EqualTo(purse - cost));
                    Assert.That(run.ChooseGrave("buy2"), Is.False);
                    Press(root, "auction-floor");
                    yield return new WaitForSecondsRealtime(1f);
                    Press(root, "auction-floor");
                    yield return WaitForEventExit(root);
                    run = CurrentRoute();
                    continue;
                }
                if (kind == AdventureEventKind.LostTraveler)
                {
                    foreach (var traveler in run.Current.Recruits)
                    {
                        var option = root.Q<Button>("event-profession-" + traveler.Profession);
                        using var hover = PointerEnterEvent.GetPooled(new Event { type = EventType.MouseMove,
                            mousePosition = option.worldBound.center });
                        Send(option, hover);
                        Assert.That(root.Q("character-choice-preview"), Is.Null);
                        Assert.That(speech.Query<Label>().ToList().Any(label => label.text.Contains(traveler.Name)), Is.False);
                    }
                }
                if (kind == AdventureEventKind.SoulWard)
                    Assert.That(theatre.Find("Ward cot frame"), Is.Not.Null);
                else if (kind == AdventureEventKind.GraveSeed)
                    Assert.That(theatre.Find("Cemetery greenhouse"), Is.Not.Null);
                else if (kind == AdventureEventKind.TidePact)
                    Assert.That(theatre.Find("Deep sea visitor").GetComponent<MeshRenderer>(), Is.Not.Null);
                else
                {
                    var prop = theatre.Find("Event prop " + kind).GetComponent<MeshRenderer>();
                    var block = new MaterialPropertyBlock();
                    prop.GetPropertyBlock(block);
                    Assert.That(block.GetTexture("_MainTex").name, Is.EqualTo(kind.ToString()));
                }
                if (kind == AdventureEventKind.HatTrick) Assert.That(root.Q("hat-game").Q("hat-2"), Is.Not.Null);
                Assert.That(options.Query<Button>().ToList().All(button => button.GetType().Name == "HangingSign"), Is.True);
                Assert.That(root.Q<Button>("close-event").text, Is.Empty);
                AssertNoVisibleTiers(root);
                if (kind == AdventureEventKind.DeadLetters)
                {
                    Assert.That(description.text, Does.Contain("第一封"));
                    Press(root, "grave-letter0");
                    float deadline = Time.realtimeSinceStartup + 5f;
                    while (root.Q("grave-letter1") == null && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(description.text, Is.EqualTo(run.Current.Message));
                    Assert.That(description.text, Does.Contain("下一封"));
                }
                if (kind == AdventureEventKind.Alchemist)
                {
                    var labels = root.Q("event-options").Query<Label>().ToList().Select(label => label.text).ToArray();
                    foreach (var potion in run.Current.Potions)
                    {
                        Assert.That(labels.Contains(potion.Name), Is.False);
                        Assert.That(labels.Contains(potion.Description), Is.False);
                    }
                }
                Press(root, "close-event");
                yield return WaitForEventExit(root);
                run = CurrentRoute();
            }
            var party = run.Party;
            Press(Root<AdventureEventHub>(), "inspect-node-Camp"); yield return WaitScene("Camp");
            Assert.That(typeof(CampPrototype).GetField("run", Private).GetValue(Object.FindAnyObjectByType<CampPrototype>()), Is.SameAs(party));
            yield return CheckEditorTopBar(Root<CampPrototype>(), "open-camp-editor", "run-gold", party.Gold);
            Press(Root<CampPrototype>(), "camp-rest");
            Assert.That(Root<CampPrototype>().Q<Button>("camp-rest").enabledInHierarchy, Is.False);
            Press(Root<CampPrototype>(), "return-event-select"); yield return WaitScene("EventSelect");

            yield return OpenShopFromInspection();
            var stock = run.Current.Stock;
            int chosen = Enumerable.Range(0, stock.Count).OrderBy(i => stock[i].Price).First();
            int gold = party.Gold, price = stock[chosen].Price;
            int copiesBefore = party.Inventory.Concat(party.SkillBooks).Count(item => item.Definition.Id == stock[chosen].Item.Id);
            Assert.That(Root<DockShop>().Q<Label>("shop-gold").text, Is.EqualTo($"金币  {gold}"));
            var shopRoot = Root<DockShop>();
            Assert.That(shopRoot.Q("shop-recruit-open"), Is.Null);
            Press(shopRoot, stock[chosen].Item is SkillBookDefinition ? "shop-books-counter" : "shop-counter");
            var offerView = shopRoot.Q("shop-offer-" + chosen);
            float readyBy = Time.realtimeSinceStartup + 5;
            while (offerView.pickingMode != PickingMode.Position && Time.realtimeSinceStartup < readyBy) yield return null;
            Assert.That(offerView.pickingMode, Is.EqualTo(PickingMode.Position));
            Vector2 offerPosition = offerView.worldBound.center;
            Down(offerView);
            yield return new WaitForSecondsRealtime(.65f);
            Up(shopRoot, offerPosition);
            var counterBackdrop = shopRoot.Q("shop-counter-background");
            Down(counterBackdrop);
            Up(shopRoot, offerPosition);
            yield return new WaitForSecondsRealtime(.56f);
            Assert.That(stock[chosen].Sold, Is.True);
            Assert.That(party.Gold, Is.EqualTo(gold - price + (stock[chosen].Item is SkillBookDefinition ? 0 : 2 * party.Members.Count(m => m.Trait == PlayerTrait.Rebate))));
            Assert.That(party.Inventory.Concat(party.SkillBooks).Count(item => item.Definition.Id == stock[chosen].Item.Id), Is.EqualTo(copiesBefore + 1));
            yield return CheckEditorTopBar(shopRoot, "open-shop-editor", "shop-gold", party.Gold);
            AssertNoVisibleTiers(shopRoot);
            Press(shopRoot, "return-event-select"); yield return WaitScene("Town");
            Press(Root<DockTown>(), "return-event-select"); yield return WaitScene("EventSelect");

            Press(Root<AdventureEventHub>(), "inspect-node-Town"); yield return WaitScene("Town");
            yield return CheckEditorTopBar(Root<DockTown>(), "open-town-editor", "run-gold", party.Gold);
            yield return WaitForShow(); // The curtain intercepts input until the town entrance finishes.
            var flats = Object.FindAnyObjectByType<DockTown>().transform.Find("Service theatre");
            var tavernFacade = new MaterialPropertyBlock();
            flats.Find("Facility 3").GetComponent<MeshRenderer>().GetPropertyBlock(tavernFacade);
            Assert.That(tavernFacade.GetTexture("_MainTex").name, Is.EqualTo("DockTavern"));
            var trader = new MaterialPropertyBlock();
            flats.Find("Resident 1").GetComponent<MeshRenderer>().GetPropertyBlock(trader);
            Assert.That(trader.GetTexture("_MainTex"), Is.SameAs(Resources.Load<Texture2D>("StoryEvents/Cast/BrokerIdle")));
            var beforeMotion = new float[4];
            float Cel(int i)
            {
                var block = new MaterialPropertyBlock();
                flats.Find("Resident " + i).GetComponent<MeshRenderer>().GetPropertyBlock(block);
                return block.GetVector("_MainTex_ST").z;
            }
            for (int i=0;i<4;i++)
            {
                var building = flats.Find("Facility " + i);
                var placard = flats.Find("Hanging placard " + i);
                Assert.That(placard.position.z, Is.LessThan(building.position.z));
                Assert.That(placard.position.y, Is.GreaterThan(3.5f));
                var service = Root<DockTown>().Q<Button>("town-service-" + (TownService)i);
                Assert.That(service.text, Is.EqualTo(new[] { "人才市场", "商店", "营地", "酒馆" }[i]));
                Assert.That(service.panel.Pick(service.worldBound.center), Is.SameAs(service));
                Assert.That(flats.Find("Resident " + i).position.z, Is.LessThan(building.position.z));
                beforeMotion[i] = Cel(i);
            }
            var moved = new bool[4];
            float until = Time.realtimeSinceStartup + 1.6f;
            while (Time.realtimeSinceStartup < until && moved.Any(v => !v))
            {
                yield return null;
                for (int i=0;i<4;i++) moved[i] |= Cel(i) != beforeMotion[i];
            }
            Assert.That(moved.All(v => v), Is.True);
            Press(Root<DockTown>(), "town-service-Camp"); yield return WaitScene("Camp");
            Press(Root<CampPrototype>(), "return-event-select"); yield return WaitScene("Town");
            Assert.That(run.CanUseCamp, Is.True);
            Press(Root<DockTown>(), "town-service-Camp"); yield return WaitScene("Camp");
            var trainee = run.TrainingCandidates.First();
            Press(Root<CampPrototype>(), "camp-train");
            Press(Root<CampPrototype>(), "train-" + trainee.Id);
            Assert.That(run.Party.Members.Single(m => m.Id == trainee.Id).Training.Sessions,
                Is.EqualTo(trainee.Training.Sessions + 1));
            Assert.That(Root<CampPrototype>().Q<Button>("camp-rest").enabledInHierarchy, Is.False);
            yield return WaitForRoadstone(Root<CampPrototype>(), "town-return-sign");
            Press(Root<CampPrototype>(), "return-event-select"); yield return WaitScene("Town");
            Assert.That(run.Current.UsedServices.Count, Is.EqualTo(1));
            yield return WaitForShow();
            var facilities = Root<DockTown>();
            Assert.That(facilities.Q<Button>("town-service-Camp").enabledInHierarchy, Is.False);
            int tavernDay = party.Day;
            Press(facilities, "town-service-Tavern");
            yield return WaitScene("Tavern");
            yield return WaitForShow();
            var tavern = Root<TavernRoom>();
            Assert.That(tavern.Q("tavern-legacy-commission"), Is.Null);
            var blackjack = tavern.Q<Button>("tavern-seat-blackjack");
            Assert.That(blackjack.panel.Pick(blackjack.worldBound.center), Is.SameAs(blackjack));
            Assert.That(GameObject.Find("Service theatre/Blackjack table").GetComponent<MeshFilter>().sharedMesh.vertexCount,
                Is.GreaterThan(8));
            Assert.That(GameObject.Find("Service theatre/Holdem table"), Is.Not.Null);
            for (int i = 1; i <= 3; i++)
                Assert.That(GameObject.Find($"Service theatre/Poker guest {i}").GetComponent<MeshRenderer>().sharedMaterial.mainTexture, Is.Not.Null);
            var dealer = GameObject.Find("Service theatre/Storyteller dealer");
            Assert.That(dealer, Is.Not.Null);
            Assert.That(dealer.GetComponent<MeshRenderer>().sharedMaterial.mainTexture?.name, Is.EqualTo("StorytellerDealer"));
            Vector3 wideEye = Camera.main.transform.position;
            Down(blackjack);
            Up(blackjack, blackjack.worldBound.center);
            yield return WaitForTavernControl(tavern, "tavern-blackjack-deal-1");
            Assert.That(Camera.main.transform.position.z, Is.GreaterThan(wideEye.z + 4));
            int openingGold = party.Gold;
            Press(tavern, "tavern-blackjack-deal-1");
            var games = run.OpenTavern();
            if (games.ActiveGame.HasValue) Assert.That(party.Gold, Is.EqualTo(openingGold - 1));
            Assert.That(GameObject.Find("Service theatre/Face-up card"), Is.Not.Null);
            Press(tavern, "tavern-stand-up");
            if (games.ActiveGame.HasValue) Press(tavern, "tavern-confirm-leave");
            yield return WaitForTavernControl(tavern, "tavern-seat-holdem");
            Assert.That(Vector3.Distance(Camera.main.transform.position, wideEye), Is.LessThan(.01f));
            Press(tavern, "tavern-seat-holdem");
            yield return WaitForTavernControl(tavern, "tavern-holdem-deal");
            openingGold = party.Gold;
            Press(tavern, "tavern-holdem-deal");
            Assert.That(party.Gold, Is.EqualTo(openingGold - 1));
            int turns = 0;
            while (tavern.Q<Button>("tavern-holdem-pass") != null)
            {
                Assert.That(turns++, Is.LessThan(12));
                Press(tavern, "tavern-holdem-pass");
            }
            Assert.That(games.Holdem.Board.Count, Is.EqualTo(5));
            Assert.That(party.Gold, Is.EqualTo(openingGold - games.Holdem.PlayerCommitted + games.Holdem.PlayerPayout));
            Assert.That(party.Day, Is.EqualTo(tavernDay));
            Press(tavern, "tavern-stand-up");
            yield return WaitForTavernControl(tavern, "return-event-select");
            yield return WaitForRoadstone(tavern, "town-return-sign");
            Press(tavern, "return-event-select");
            yield return WaitScene("Town");
            var townStock = run.Current.Stock;
            for (int visit = 0; visit < 2; visit++)
            {
                Press(Root<DockTown>(), "town-service-Shop"); yield return WaitScene("DockShop");
                Assert.That(run.Current.Stock, Is.SameAs(townStock));
                Press(Root<DockShop>(), "return-event-select"); yield return WaitScene("Town");
            }
            Press(Root<DockTown>(), "return-event-select"); yield return WaitScene("EventSelect");
            Assert.That(run.Current, Is.Null);

        }

        [UnityTest]
        public IEnumerator TavernPreservesLegacyCommissionProgressAndPayout()
        {
            yield return OpenMenu();
            yield return OpenShopFromInspection();
            Press(Root<DockShop>(), "return-event-select");
            yield return WaitScene("Town");
            var town = Root<DockTown>();
            Assert.That(town.Q("run-commission-progress").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(run.AcceptCommission(run.Current.Commissions[0].Id), Is.True);
            Press(town, "town-service-Tavern");
            yield return WaitScene("Tavern");
            yield return WaitForShow();
            var tavern = Root<TavernRoom>();
            Press(tavern, "tavern-legacy-commission");
            var progress = $"委托 0/{run.Commission.Target} · {run.Commission.Title}";
            Assert.That(tavern.Q<Label>("run-commission-progress").text, Is.EqualTo(progress));
            Press(tavern, "dismiss-paper");
            yield return WaitForRoadstone(tavern, "town-return-sign");
            Press(tavern, "return-event-select");
            yield return WaitScene("Town");

            Press(Root<DockTown>(), "town-service-Shop");
            yield return WaitScene("DockShop");
            var shop = Root<DockShop>();
            Assert.That(shop.Q<Label>("run-commission-progress").text, Is.EqualTo(progress));
            typeof(AdventureRun).GetProperty(nameof(AdventureRun.QuestProgress)).SetValue(run, run.Commission.Target);
            Press(shop, "return-event-select");

            yield return WaitScene("Town");
            town = Root<DockTown>();
            Assert.That(town.Q<Label>("run-commission-progress").text, Does.EndWith("可领奖"));
            int beforeReward = run.Party.Gold, payout = run.TownQuestGold;
            Press(town, "town-service-Tavern");
            yield return WaitScene("Tavern");
            yield return WaitForShow();
            tavern = Root<TavernRoom>();
            Press(tavern, "tavern-legacy-commission");
            Press(tavern, "town-quest-act");
            Assert.That(run.QuestActive, Is.False);
            Assert.That(run.Party.Gold, Is.EqualTo(beforeReward + payout));
            Assert.That(tavern.Q("tavern-legacy-commission"), Is.Null);
            Assert.That(tavern.Q("reward-flight").Q("reward-gold-icon"), Is.Not.Null);
            Assert.That(tavern.Q("run-commission-progress").style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [UnityTest]
        public IEnumerator SavingAtTheTavernResumesTheSamePaidHandAtTheTable()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");

            var saved = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            saved.Options = new[] { NodeKind.Town };
            saved.Nodes[saved.Stage - 1] = new RouteCheckpointNode { Kind = NodeKind.Town, Replaces = -1 };
            File.WriteAllText(savePath, JsonUtility.ToJson(saved));
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene("Town");
            yield return WaitForShow();

            Press(Root<DockTown>(), "town-service-Tavern");
            yield return WaitScene("Tavern");
            yield return WaitForShow();
            var view = Root<TavernRoom>();
            Press(view, "tavern-seat-holdem");
            yield return WaitForTavernControl(view, "tavern-holdem-deal");
            var active = (AdventureRun)Flow.GetProperty("Active", PrivateStatic).GetValue(null);
            int opening = active.Party.Gold;
            Press(view, "tavern-holdem-deal");
            Assert.That(active.Party.Gold, Is.EqualTo(opening - 1));
            var cards = active.OpenTavern().Holdem.Player.Select(card => (card.Rank, card.Suit)).ToArray();
            var opponents = active.OpenTavern().OpponentIds.ToArray();
            Assert.That(opponents.Distinct().Count(), Is.EqualTo(3));
            Assert.That(JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath)).Party.Gold, Is.EqualTo(opening - 1));
            SaveAndExit(view);
            yield return WaitScene("MainMenu");

            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("Tavern");
            view = Root<TavernRoom>();
            yield return WaitForTavernControl(view, "tavern-holdem-pass");
            active = (AdventureRun)Flow.GetProperty("Active", PrivateStatic).GetValue(null);
            Assert.That(active.Party.Gold, Is.EqualTo(opening - 1));
            Assert.That(active.OpenTavern().Holdem.Player.Select(card => (card.Rank, card.Suit)), Is.EqualTo(cards));
            Assert.That(active.OpenTavern().OpponentIds, Is.EqualTo(opponents));
        }

        private static IEnumerator WaitForTavernControl(VisualElement view, string id)
        {
            float deadline = Time.realtimeSinceStartup + 5;
            while (view.Q<Button>(id) == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(view.Q<Button>(id), Is.Not.Null, id);
        }

        [UnityTest]
        public IEnumerator CampOffersEvolutionRestAndTrainingAsExclusiveActions()
        {
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var assets = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub);
            var archer = assets.Encounter.CharacterCatalog.Single(character => character.Id == "WhiteFeatherArcher");
            if (run.Party.Members.All(member => member.Character.Id != archer.Id))
                Assert.That(run.Party.TryRecruit(archer), Is.True);
            Press(Root<AdventureEventHub>(), "inspect-node-Camp");
            yield return WaitScene("Camp");
            var root = Root<CampPrototype>();
            var actions = new[] { "camp-evolve", "camp-rest", "camp-train" };
            Assert.That(root.Q("camp-recruit"), Is.Null);
            Press(root, "camp-evolve");
            Press(root, "close-camp-choice");
            Assert.That(actions.All(id => root.Q<Button>(id).enabledInHierarchy), Is.True);
            var candidate = run.EvolutionCandidates.Single(member => member.Character.Id == archer.Id);
            var forms = run.EvolutionForms(candidate.Id);
            var form = forms.Single(branch => branch.Id == "StarWeaver");
            Press(root, "camp-evolve");
            yield return null;
            AssertCharacterPreview(root, "pick-evolution-member-" + candidate.Id, candidate.Character);
            Press(root, "pick-evolution-member-" + candidate.Id);
            Assert.That(run.Current.Resolved, Is.False);
            yield return null;
            Assert.That(forms.Count, Is.EqualTo(4));
            foreach (var choice in forms)
            {
                var button = root.Q<Button>($"evolve-{candidate.Id}-{choice.Id}");
                Assert.That(button.Q<Image>().image.name, Is.EqualTo(choice.Id + "-Expressive"));
            }
            string branch = "evolve-" + candidate.Id + "-" + form.Id;
            AssertCharacterPreview(root, branch, form);
            Press(root, branch);
            Assert.That(root.Q("character-choice-preview"), Is.Null);
            var evolved = run.Party.Members.Single(member => member.Id == candidate.Id);
            Assert.That(evolved.Character.Id, Is.EqualTo(form.Id));
            Assert.That(evolved.Health, Is.EqualTo(evolved.EffectiveStats.Health), "Evolution restores the member to full health.");
            Assert.That(run.Current.Resolved, Is.True);
            Assert.That(actions.All(id => !root.Q<Button>(id).enabledInHierarchy), Is.True);
        }

        private static readonly int[] WheelFloors = { 1, 2, 3 };

        [UnityTest]
        public IEnumerator FallingRecruitmentWheelPreservesItsDrawAndReturnsToTheRoute([ValueSource(nameof(WheelFloors))] int floor)
        {
            ContractsFeature.SetValue(null, floor != 2);
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var content = ((AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub)).Encounter;
            var party = new PartyRun(content.Party.Take(2).Select(unit => new PartyMemberStart(unit.Id,
                unit.Character, unit.Position, unit.Health)), System.Array.Empty<EquipmentDefinition>());
            party.AddGold(250);
            var journey = new AdventureRun(party, content.CharacterCatalog, content.StartingEquipment, false, new System.Random(62));
            var start = journey.CheckpointForExit();
            start.Floor = floor;
            start.GraveSeedStage = 5;
            start.Options = new[] { NodeKind.Event };
            for (start.Seed = 0; start.Seed < 500; start.Seed++)
            {
                var trial = AdventureRun.RestoreCheckpoint(start, content.CharacterCatalog, content.StartingEquipment);
                if (trial.EnterRoute(0) && trial.AtRecruitmentWheel) break;
            }
            Assert.That(start.Seed, Is.LessThan(500));
            File.WriteAllText(savePath, JsonUtility.ToJson(start));
            PlayerPrefs.SetInt("RaidPartyManager.Guide.v1:" + savePath, 127);
            ResetAdventureFlow();

            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            run = CurrentRoute();
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene("DockShop");
            var root = Root<DockShop>();
            Assert.That(root.Q("shop-stock"), Is.Null);
            Assert.That(root.Q("wheel-event-title"), Is.Not.Null);
            var fixture = GameObject.Find("Recruitment wheel fixture").transform;
            string backdrop = floor switch { 1 => "Distant harbour", 2 => "Yew walk", _ => "Terminus" };
            Assert.That(fixture.parent.Find(backdrop), Is.Not.Null);
            float initialY = fixture.localPosition.y;
            Assert.That(initialY, Is.GreaterThan(5));
            Assert.That(root.Q("shop-recruit-draw"), Is.Null);
            var arrived = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            Assert.That(arrived.HasWheelVisit && !arrived.WheelLanded, Is.True);
            Assert.That(arrived.SeenEvents, Has.Member(AdventureEventKind.RecruitmentWheel));
            float deadline = Time.realtimeSinceStartup + 5;
            bool fell = false;
            while (!run.Current.WheelLanded && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                fell |= fixture.localPosition.y < initialY - .1f && fixture.localPosition.y > 2;
            }
            Assert.That(fell && run.Current.WheelLanded, Is.True);
            float landedY = fixture.localPosition.y;
            int gold = run.Party.Gold, day = run.Party.Day;
            Press(root, "shop-recruit-draw");
            var paid = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            string candidate = run.Current.ShopRecruitment.Candidates.Single().Id;
            Assert.That(paid.WheelLanded && paid.WheelVisit.Candidates.Single() == candidate, Is.True);
            Assert.That(run.Party.Gold, Is.EqualTo(gold - 15));
            Assert.That(paid.BeforeVisitJson, Is.Not.Empty);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("DockShop");
            root = Root<DockShop>();
            run = (AdventureRun)typeof(DockShop).GetField("adventure", Private).GetValue(Object.FindAnyObjectByType<DockShop>());
            Assert.That(GameObject.Find("Recruitment wheel fixture").transform.localPosition.y, Is.EqualTo(landedY));
            Assert.That(run.Party.Day, Is.EqualTo(day));
            Assert.That(run.Party.Gold, Is.EqualTo(gold - 15));
            Assert.That(run.Current.ShopRecruitment.NextPrice, Is.EqualTo(20));
            var actor = root.Q("shop-recruit-actor-" + candidate);
            Assert.That(actor, Is.Not.Null);
            if (floor is 2 or 3)
            {
                yield return new WaitForSecondsRealtime(.6f);
                Assert.That(actor.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                var position = actor.worldBound.center;
                Down(actor);
                yield return new WaitForSecondsRealtime(.65f);
                Up(root.Q("shop-recruit-actors"), position);
                if (floor == 3) Press(root, "sign-crew-contract");
                else Assert.That(root.Q("crew-contract"), Is.Null);
                Assert.That(run.Current.Resolved && run.Current.ShopRecruitment.Signed, Is.True);
                Assert.That(JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath)).FinishVisit, Is.True);
                Press(root, "return-event-select");
            }
            else Press(root, "leave-wheel-event");
            yield return WaitScene("EventSelect");
            run = CurrentRoute();
            Assert.That(run.Current, Is.Null);
            Assert.That(run.CompletedNodes, Is.EqualTo(1));
            Assert.That(run.AvailableEvents(), Has.No.Member(AdventureEventKind.RecruitmentWheel));
            Assert.That(Root<AdventureEventHub>().Q("dock-route-signs"), Is.Not.Null);
        }

        private static readonly string[] FeaturedWheelPortraits = { "AbyssKeeper", "StarWeaver", "DivinePriest" };

        [UnityTest]
        public IEnumerator WheelCandidatesKeepPaintedProportions([ValueSource(nameof(FeaturedWheelPortraits))] string featured)
        {
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var content = ((AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub)).Encounter;
            var guard = content.CharacterCatalog.Single(c => c.Id == "CampGuard");
            var party = new PartyRun(new[] { new PartyMemberStart(guard.Id, guard, 1, guard.BaseStats.Health) },
                System.Array.Empty<EquipmentDefinition>());
            var saved = new AdventureRun(party, content.CharacterCatalog, content.StartingEquipment, false).CheckpointForExit();
            var drawn = new[] { "GoldHunter", "WhiteFeatherArcher", featured };
            saved.Options = new[] { NodeKind.Event };
            saved.Choice = 0;
            saved.HasWheelVisit = saved.WheelLanded = true;
            saved.WheelVisit = new RecruitmentCheckpoint { Candidates = drawn,
                Slots = drawn.Concat(new[] { "IntelligenceOfficer", "StarMage", "DawnHealer", "HeavyWarrior", "SilverArcher" }).ToArray() };
            File.WriteAllText(savePath, JsonUtility.ToJson(saved));
            ResetAdventureFlow();
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("DockShop");
            yield return new WaitForSecondsRealtime(.6f);

            var scenery = Object.FindAnyObjectByType<DockShop>().transform.Find("Service theatre");
            float floor = GameObject.Find("Mist Dock Playhouse/Half-round stage/Deck and joists").GetComponent<Renderer>().bounds.max.y;
            foreach (var id in drawn)
            {
                var actor = scenery.Find("Recruit front " + id);
                var artwork = Resources.Load<Texture2D>($"RecruitmentFront/{content.CharacterCatalog.Single(c => c.Id == id).RosterNumber:00}");
                // Crown and soles measured on the painted resting cel (256 pixels high).
                var (crown, sole) = id switch { "AbyssKeeper" => (47, 250), "StarWeaver" => (17, 250),
                    "DivinePriest" => (28, 251), "WhiteFeatherArcher" => (13, 252), _ => (13, 251) };
                float height = actor.localScale.y;
                Assert.That(height * (sole - crown) / 256f, Is.EqualTo(1.36f).Within(.015f), id);
                Assert.That(actor.position.y + height * (.5f - sole / 256f), Is.EqualTo(floor).Within(.01f), id);
                Assert.That(actor.localScale.x / height, Is.EqualTo((float)artwork.width / artwork.height).Within(.001f), id);
            }
        }

        [UnityTest]
        public IEnumerator ShopKeepsDrawnActorsOnstageAndSignsOneByLongPress()
        {
            ContractsFeature.SetValue(null, true);
            RecruitmentWheelVisibility.SetValue(null, true);
            yield return OpenMenu();
            yield return OpenShopFromInspection();
            var root = Root<DockShop>();
            run.Party.AddGold(120);
            int startingGold = run.Party.Gold;
            var member = run.Party.Members.Last();
            var camera = Camera.main;
            var wide = camera.transform.position;
            Press(root, "shop-recruit-open");
            yield return new WaitForSecondsRealtime(.52f);
            Assert.That(camera.transform.position.z, Is.GreaterThan(wide.z + 1.7f));
            Assert.That(root.Q("shop-recruit-candidates"), Is.Null);
            Assert.That(root.Q("shop-recruit-close"), Is.Null);
            Assert.That(root.Q<Label>("shop-price-digit-0").text + root.Q<Label>("shop-price-digit-1").text, Is.EqualTo("15"));
            Press(root, "shop-recruit-draw");
            yield return new WaitForSecondsRealtime(1.55f);
            var recruit = run.Current.ShopRecruitment.Candidates.Single();
            int wedge = run.Current.ShopRecruitment.Slots.ToList().IndexOf(recruit);
            var rotor = Object.FindAnyObjectByType<DockShop>().transform.Find("Service theatre/Recruitment wheel fixture/Recruitment wheel rotor");
            Assert.That(rotor, Is.Not.Null);
            var portrait = rotor.Find($"Recruitment wedge {wedge}/Recruitment portrait {wedge}").GetComponent<MeshRenderer>();
            var material = new MaterialPropertyBlock();
            portrait.GetPropertyBlock(material);
            Assert.That(material.GetFloat("_Desaturation"), Is.EqualTo(1));
            var sector = portrait.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(sector.vertexCount, Is.GreaterThan(4));
            var crop = material.GetVector("_MainTex_ST");
            var artwork = material.GetTexture("_MainTex");
            Vector3 edge = sector.vertices[1] - sector.vertices[0];
            Vector2 uv = sector.uv[1] - sector.uv[0];
            Assert.That(Mathf.Abs(uv.x * crop.x * artwork.width / edge.x),
                Is.EqualTo(Mathf.Abs(uv.y * crop.y * artwork.height / edge.y)).Within(.01f));
            var stage = Object.FindAnyObjectByType<DockShop>().transform.Find("Service theatre");
            Assert.That(stage.Find("Recruitment wheel fixture/Price housing"), Is.Null);
            Assert.That(stage.Find("Recruitment wheel fixture/Wheel foot"), Is.Null);
            var body = stage.Find("Recruit front " + recruit.Id).GetComponent<MeshRenderer>();
            float enteringX = body.transform.position.x;
            yield return new WaitForSecondsRealtime(1.22f);
            Assert.That(body.transform.position.x, Is.LessThan(enteringX - .5f));
            var deck = GameObject.Find("Mist Dock Playhouse/Half-round stage/Deck and joists").GetComponent<MeshRenderer>().bounds;
            Assert.That(body.transform.position.z - deck.min.z, Is.InRange(.38f, .8f));
            Assert.That(camera.WorldToViewportPoint(body.bounds.center).x, Is.InRange(.08f, .64f));
            var atlas = Resources.Load<Texture2D>($"RecruitmentFront/{recruit.RosterNumber:00}");
            Assert.That(atlas, Is.Not.Null);
            Assert.That(body.transform.localScale.x / body.transform.localScale.y,
                Is.EqualTo((float)atlas.width / atlas.height).Within(.001f));
            body.GetPropertyBlock(material);
            Assert.That(material.GetTexture("_MainTex"), Is.SameAs(atlas));
            Assert.That(material.GetVector("_MainTex_ST").x, Is.EqualTo(.25f).Within(.001f));
            Vector4 firstPose = material.GetVector("_MainTex_ST");
            yield return new WaitForSecondsRealtime(.23f);
            body.GetPropertyBlock(material);
            Assert.That(material.GetVector("_MainTex_ST"), Is.Not.EqualTo(firstPose));
            Vector2 empty = root.worldBound.min + Vector2.Scale(root.worldBound.size, new Vector2(.05f, .25f));
            using (var blank = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 0, mousePosition = empty }))
                Send(root.Q("shop-recruit-window"), blank);
            var mark = body.transform.position;
            float pulledBackAt = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < pulledBackAt + .52f)
            {
                yield return null;
                Assert.That(body.enabled, Is.True, "The drawn actor must stay visible during the camera move.");
            }
            Assert.That(Vector3.Distance(camera.transform.position, wide), Is.LessThan(.1f));
            Assert.That(body.transform.position, Is.EqualTo(mark));
            string actorId = "shop-recruit-actor-" + recruit.Id;
            Assert.That(root.Q(actorId).resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            yield return HoldToRecruit();
            Press(root, "close-contract");

            Press(root, "shop-recruit-open");
            Press(root, "shop-recruit-draw");
            yield return new WaitForSecondsRealtime(1.55f);
            Assert.That(run.Current.ShopRecruitment.Candidates.Select(candidate => candidate.Id).Distinct().Count(), Is.EqualTo(2));
            Assert.That(root.Q<Label>("shop-gold").text, Is.EqualTo($"金币  {startingGold - 35}"));
            Assert.That(root.Q<Label>("shop-price-digit-0").text + root.Q<Label>("shop-price-digit-1").text, Is.EqualTo("25"));
            yield return null;
            AssertCharacterPreview(root, actorId, recruit);
            var target = root.Q(actorId);
            Down(target);
            Assert.That(target.Q("shop-recruit-hold-progress").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Up(root.Q("shop-recruit-actors"), target.worldBound.center);
            yield return new WaitForSecondsRealtime(.61f);
            Assert.That(root.Q("shop-recruit-replacement"), Is.Null);
            Assert.That(root.Q("crew-contract"), Is.Null);
            Assert.That(run.Current.ShopRecruitment.Signed, Is.False);
            yield return HoldToRecruit();
            Press(root, "sign-crew-contract");
            Assert.That(run.Party.Members.Single(entry => entry.Character.Id == recruit.Id).Contract, Is.Not.Null);
            Assert.That(run.Party.Members.Single(entry => entry.Character.Id == recruit.Id).Position, Is.Null);
            Assert.That(root.Q<Button>("shop-recruit-open").enabledInHierarchy, Is.False);
            Assert.That(root.Q("shop-recruit-window"), Is.Null);
            Assert.That(run.Party.Gold, Is.EqualTo(startingGold - 35 -
                run.Party.Members.Single(m => m.Character.Id == recruit.Id).Contract.BaseTotal));

            IEnumerator HoldToRecruit()
            {
                var candidate = root.Q(actorId);
                var position = candidate.worldBound.center;
                Down(candidate);
                yield return new WaitForSecondsRealtime(.65f);
                Up(root.Q("shop-recruit-actors"), position);
                Assert.That(root.Q("crew-contract"), Is.Not.Null);
            }
        }

        private static void AssertCharacterPreview(VisualElement root, string option, CharacterDefinition expected)
        {
            var anchor = root.Q(option);
            using var hover = PointerEnterEvent.GetPooled(new Event { type = EventType.MouseMove,
                mousePosition = anchor.worldBound.center });
            Send(anchor, hover);
            var preview = root.Q("character-choice-preview");
            Assert.That(preview, Is.Not.Null);
            Assert.That(preview.Q<Label>("character-preview-name").text, Is.EqualTo(expected.Name));
            Assert.That(preview.Q<Label>("character-preview-stats").text, Does.Contain("特防"));
            Assert.That(preview.Q<Label>("character-preview-trait")?.text, Is.EqualTo("被动：" + expected.TraitText));
        }

        private static IEnumerator CheckEditorTopBar(VisualElement root, string openEditor, string goldLabel, int gold)
        {
            var topBar = root.Q("run-top-bar");
            Assert.That(topBar.Q<Label>(goldLabel).text, Is.EqualTo($"金币  {gold}"));
            Press(root, openEditor);
            yield return null;
            var editor = root.Q("party-editor");
            Assert.That(root.Q("run-top-bar"), Is.SameAs(topBar));
            Assert.That(topBar.enabledInHierarchy, Is.True);
            Assert.That(topBar.worldBound.yMax, Is.EqualTo(editor.worldBound.yMin).Within(1f));
            Press(topBar, "open-settings");
            Assert.That(editor.enabledInHierarchy, Is.False);
            Press(root, "close-settings");
            Assert.That(editor.enabledInHierarchy, Is.True);
            Press(editor, "back-party-editor");
            Assert.That(root.Q("party-editor"), Is.Null);
        }

        [UnityTest]
        public IEnumerator ForgeSignsKeepTheirPageWhenChoosingTwoItems()
        {
            yield return OpenMenu();
            var root = Root<AdventureEventHub>();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var content = ((AdventureContentAsset)typeof(AdventureEventHub).GetField("assets",Private).GetValue(hub)).Encounter;
            var input = content.StartingEquipment.Last(e => e.Tier == 3);
            for (int i = 0; i < 14; i++) run.Party.AddEquipment(input);
            Press(root, "inspect-event-Forge");
            yield return WaitForShow();
            IEnumerator ClickBoard(Button board)
            {
                var at = board.worldBound.center;
                Down(board); Up(board, at);
                yield return new WaitForSecondsRealtime(.8f);
            }
            yield return ClickBoard(root.Q<Button>("later-event-options"));
            yield return null;
            var choices = root.Q("event-options").Query<Button>().ToList()
                .Where(b => b.name.StartsWith("forge-item-") && b.resolvedStyle.display == DisplayStyle.Flex).Take(2).ToArray();
            Assert.That(choices.Length, Is.EqualTo(2));
            string second = choices[1].name;
            yield return ClickBoard(choices[0]);
            yield return null;
            Assert.That(root.Q<Button>(second).resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            yield return ClickBoard(root.Q<Button>(second));
            yield return null;
            yield return ClickBoard(root.Q<Button>("earlier-event-options"));
            yield return null;
            var earlier = root.Q<Button>("earlier-event-options");
            Assert.That(earlier.enabledSelf, Is.False);
            Assert.That(earlier.resolvedStyle.opacity, Is.LessThan(1f), "A pager that was clicked must still dim when disabled.");
            var confirm = root.Q<Button>("event-forge-confirm");
            Assert.That(confirm.enabledInHierarchy, Is.True);
            Assert.That(confirm.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        }

        [UnityTest]
        public IEnumerator EventSignClickSelectsOnceAndReleasingOutsideCancels()
        {
            yield return OpenMenu();
            var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-FoundCoins");
            yield return WaitForShow();
            var choice = root.Q<Button>("event-collect-coins");
            int gold = run.Party.Gold;
            var origin = choice.worldBound.center;
            Down(choice); Up(choice, origin + Vector2.down * (choice.worldBound.height + 10));
            Assert.That(root.panel.visualTree.Q("retracting-sign"), Is.Null);
            Assert.That(run.Party.Gold, Is.EqualTo(gold));
            var frame = root.panel.visualTree.worldBound;
            var beam = GameObject.Find("Mist Dock Playhouse/Portal and traveller rail/Header lower edge").transform;
            float beamY = frame.yMin + frame.height * (1 - Camera.main.WorldToViewportPoint(beam.position).y);
            Assert.That(choice.Q("sign-rope").worldBound.yMin, Is.EqualTo(beamY).Within(1));
            Down(choice); Up(choice, origin);
            Assert.That(run.Current.Resolved, Is.False);
            Assert.That(root.panel.visualTree.Q("retracting-sign"), Is.Not.Null);
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(run.Party.Gold, Is.GreaterThan(gold));
            yield return WaitForEventExit(root);
            Assert.That(CurrentRoute().Current, Is.Null);
            Assert.That(CurrentRoute().Party.Gold, Is.EqualTo(gold));
            Assert.That(File.Exists(savePath), Is.False);
        }

        [UnityTest]
        public IEnumerator ApothecaryTableOffersThreePhysicalBottlesAndReturnsToTheWideShot()
        {
            yield return OpenMenu();
            var root = Root<AdventureEventHub>();
            Press(root,"inspect-event-Alchemist");
            var eye = Camera.main.transform.position;
            var visit = run.Current;
            var stage = Object.FindAnyObjectByType<AdventureEventHub>().transform.Find("Service theatre");
            var choices = root.Q("potion-table").Query<Button>().ToList();
            Assert.That(choices,Has.Count.EqualTo(3));
            float deadline = Time.realtimeSinceStartup + 6;
            while (!choices[1].enabledInHierarchy && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Camera.main.transform.position.z,Is.GreaterThan(eye.z+4));
            var target = stage.Find("Apothecary bottle 1").GetComponent<Renderer>();
            var screen = root.panel.visualTree.worldBound;
            var projected = Camera.main.WorldToViewportPoint(target.bounds.center);
            Assert.That(choices[1].worldBound.Contains(screen.min + new Vector2(projected.x*screen.width,(1-projected.y)*screen.height)),Is.True);
            int before = run.Party.Inventory.Count(i => i.Definition.Id == visit.Potions[1].Id);
            Press(root,"event-potion-1");
            Assert.That(run.Party.Inventory.Count(i => i.Definition.Id == visit.Potions[1].Id),Is.EqualTo(before+1));
            Assert.That(target.enabled,Is.False);
            Assert.That(visit.Resolved,Is.True);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(Camera.main.transform.position.z,Is.GreaterThan(eye.z+.05f));
            yield return WaitForEventExit(root);
            Assert.That(CurrentRoute().Current,Is.Null);
        }

        [UnityTest]
        public IEnumerator LeavingTheHatTableRestoresTheWideShotBeforeTheNextEvent()
        {
            yield return OpenMenu();
            var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-HatTrick");
            Vector3 wide = Camera.main.transform.position;
            float until = Time.realtimeSinceStartup + 6;
            while (!root.Q<Button>("hat-start").enabledInHierarchy && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.That(Camera.main.transform.position.z, Is.GreaterThan(wide.z + 4));
            var arrow = root.Q<Button>("close-event");
            Down(arrow); Up(arrow, arrow.worldBound.center);
            Assert.That(root.Q("hat-game"), Is.Not.Null);
            yield return WaitForEventExit(root);
            Press(root, "inspect-event-FoundCoins");
            yield return WaitForShow();
            Assert.That(Vector3.Distance(Camera.main.transform.position,wide), Is.LessThan(.02f));
            Assert.That(root.Q("hat-game"), Is.Null);
        }

        [UnityTest]
        public IEnumerator HatGameActuallyMovesOnScreenThenAwardsTheTrackedItem()
        {
            yield return OpenMenu(); var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-HatTrick"); yield return null;
            Assert.That(root.Q("hat-target-item"), Is.Null);
            Assert.That(root.Q("hat-game").Query<Label>().ToList().Any(label => label.text == run.Current.HatRewards[0].Name), Is.False);
            int items = run.Party.Inventory.Count + run.Party.SkillBooks.Count;
            Press(root, "hat-0"); Assert.That(run.Current.Resolved, Is.False);
            var first = run.Current.HatSwaps[0];
            var movingHat = root.Q<Button>("hat-" + first.First);
            var table = Object.FindAnyObjectByType<AdventureEventHub>().transform.Find("Service theatre/Hat table top");
            Assert.That(table, Is.Not.Null);
            var camera = Camera.main;
            Vector3 wide = camera.transform.position;
            float arrivalDeadline = Time.realtimeSinceStartup + 5;
            while (!root.Q<Button>("hat-start").enabledInHierarchy && Time.realtimeSinceStartup < arrivalDeadline)
                yield return null;
            Assert.That(camera.transform.position.z, Is.GreaterThan(wide.z + 4));
            Assert.That(camera.WorldToViewportPoint(table.position).x, Is.InRange(.43f,.57f));
            float before = movingHat.worldBound.center.x;
            Press(root, "hat-start");
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(Mathf.Abs(movingHat.worldBound.center.x - before), Is.GreaterThan(10), "The hat must visibly animate, not just change its hidden result.");
            float deadline = Time.realtimeSinceStartup + 8;
            while (run.Current.HatStep < run.Current.HatSwaps.Count && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(run.Current.HatStep, Is.EqualTo(7));
            Press(root, "hat-0");
            Assert.That(run.Current.HatWon, Is.True);
            Assert.That((run.Party.Inventory.Count + run.Party.SkillBooks.Count), Is.EqualTo(items + 1));
            Assert.That(root.Query<Image>("hat-revealed-item").ToList().Count, Is.EqualTo(3));
            yield return null;
            var revealed = root.Query<Image>("hat-revealed-item").ToList();
            for (int slot = 0; slot < revealed.Count; slot++)
            {
                var item = revealed[slot];
                var reward = run.Current.HatRewards[run.Current.HatPositions[slot]];
                using (var enter = PointerEnterEvent.GetPooled(new Event
                    { type = EventType.MouseMove, mousePosition = item.worldBound.center }))
                    Send(item, enter);
                yield return null;
                var tooltip = root.Q("equipment-tooltip");
                Assert.That(tooltip, Is.Not.Null, $"Missing details for hat position {slot}.");
                Assert.That(tooltip.Q<Label>("equipment-tooltip-name").text, Is.EqualTo(reward.Name));
                Assert.That(tooltip.Q<Label>("equipment-tooltip-description").text, Is.EqualTo(reward.Description));
                var tooltipArtwork = tooltip.Q("equipment-tooltip-art").Q<Image>();
                Assert.That(tooltipArtwork.image, Is.SameAs(item.image));
                if (reward is SkillBookDefinition)
                {
                    var symbol = item.Q<Image>("skill-scroll-symbol");
                    Assert.That(symbol, Is.Not.Null);
                    Assert.That(tooltipArtwork.Q<Image>("skill-scroll-symbol").image, Is.SameAs(symbol.image));
                }
                using (var leave = PointerLeaveEvent.GetPooled(new Event
                    { type = EventType.MouseMove, mousePosition = item.worldBound.center }))
                    Send(item, leave);
                Assert.That(root.Q("equipment-tooltip"), Is.Null);
            }
            float retreatDeadline = Time.realtimeSinceStartup + 5;
            while (Vector3.Distance(wide,camera.transform.position) > .02f && Time.realtimeSinceStartup < retreatDeadline)
                yield return null;
            Assert.That(Vector3.Distance(wide,camera.transform.position), Is.LessThan(.02f));
            yield return WaitForEventExit(root);
            Assert.That(root.Q("equipment-tooltip"), Is.Null, "Closing the event must remove its hover panel.");
        }

        [UnityTest]
        public IEnumerator InspectingALockedChestDiscardsTheAbsentCompanionAfterExit()
        {
            yield return OpenMenu(); var root = Root<AdventureEventHub>();
            string id = run.Party.Members.First().Id;
            Press(root, "inspect-event-LockedChest");
            Assert.That(root.Q("leave-companion-" + id), Is.Null);
            Press(root, "chest-skip");
            yield return WaitForEventExit(root);
            Assert.That(root.Q("event-window"), Is.Null);
            Assert.That(run.Party.Members.Any(m => m.IsAway), Is.False);

            run = CurrentRoute();
            Press(root, "inspect-event-LockedChest");
            Press(root, "chest-choose-companion");
            var activeEvent = root.Q("event-window");
            var topBar = root.Q("run-top-bar");
            Assert.That(topBar.Q<Label>("adventure-gold").text, Is.EqualTo($"金币  {run.Party.Gold}"));
            Assert.That(topBar.Q<Button>("event-party-editor").Q("team-icon"), Is.Not.Null);
            var beforeSupply = run.Party.Inventory.Select(item => item.Id).ToArray();
            var beforeBooks = run.Party.SkillBooks.Select(item => item.Id).ToArray();
            Press(root, "event-party-editor");
            Assert.That(root.Q("party-editor"), Is.Not.Null);
            Assert.That(root.Q<Button>("leave-companion-" + id).enabledInHierarchy, Is.False);
            var supplies = run.Party.Inventory.GroupBy(item => item.Definition.Id).ToArray();
            var books = run.Party.SkillBooks.GroupBy(item => item.Definition.Id).ToArray();
            var content = ((AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private)
                .GetValue(Object.FindAnyObjectByType<AdventureEventHub>())).Encounter;
            var catalogue = content.StartingEquipment.Concat(content.SkillBooks).Append(content.VictoryReward)
                .Where(item => item != null && !item.BossExclusive);
            Assert.That(supplies.Select(g => g.Key), Is.EquivalentTo(catalogue
                .Where(item => item is not SkillBookDefinition).Select(item => item.Id).Distinct()));
            Assert.That(books.Select(g => g.Key), Is.EquivalentTo(catalogue.OfType<SkillBookDefinition>()
                .Select(item => item.Id).Distinct()));
            Assert.That(supplies.Select(group => group.Count()), Is.All.EqualTo(4));
            Assert.That(books.Select(group => group.Count()), Is.All.EqualTo(4));
            Press(root, "back-party-editor");
            Assert.That(run.Party.Inventory.Select(item => item.Id), Is.EqualTo(beforeSupply));
            Assert.That(run.Party.SkillBooks.Select(item => item.Id), Is.EqualTo(beforeBooks));
            Assert.That(root.Q("event-window"), Is.SameAs(activeEvent));
            Assert.That(root.Q<Button>("leave-companion-" + id).enabledInHierarchy, Is.True);
            Assert.That(run.Party.Members.Any(m => m.IsAway), Is.False);
            Press(root, "chest-back");
            Assert.That(root.Q("leave-companion-" + id), Is.Null);
            Press(root, "chest-choose-companion");
            Press(root, "leave-companion-" + id);
            Assert.That(run.Party.Members.Single(m => m.Id == id).IsAway, Is.True);
            yield return WaitForEventExit(root);
            Assert.That(CurrentRoute().Party.Members.Any(m => m.IsAway), Is.False);
            Assert.That(CurrentRoute().CompletedNodes, Is.Zero);
            Assert.That(root.Q("adventure-party").Query<Label>().ToList().Any(l => l.text.Contains("守候宝箱")), Is.False);
        }

        [UnityTest]
        public IEnumerator TrialRehearsalAllowsChoosingAnEvolutionBeforeDiscardingTheResult()
        {
            yield return OpenMenu(); AddTestWeapons();
            var root = Root<AdventureEventHub>();
            Press(root, "inspect-event-AscensionTrial");
            Assert.That(run.EvolutionCandidates.Count, Is.GreaterThan(0));
            var gift = root.Q<Button>("event-trial-gift");
            Assert.That(gift.Query<Image>().ToList().All(image => image.parent.name == "sign-rope"), Is.True,
                "Only the sign's hanging rings may be visible. The gift stays wrapped until chosen.");
            yield return WaitForShow();
            var scenery = GameObject.Find("Event backcloth");
            var deck = GameObject.Find("Service theatre/Stage floor");
            var eventScene = SceneManager.GetActiveScene();
            Press(root, "event-trial-battle");
            float timeout = Time.realtimeSinceStartup + 5;
            while (root.Q("battle-phase") == null && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(SceneManager.GetActiveScene(),Is.EqualTo(eventScene));
            Assert.That(GameObject.Find("Event backcloth"),Is.SameAs(scenery));
            Assert.That(GameObject.Find("Service theatre/Stage floor"),Is.SameAs(deck));
            Assert.That(GameObject.Find("Dock storyteller").GetComponent<MeshRenderer>().enabled,Is.False);
            Assert.That(root.Q<Button>("start"),Is.Null);
            FastBattle(); Assert.That(run.Current.Battle.Enemies.Count, Is.EqualTo(1));
            yield return WaitSettlement();
            var battle = Root<BattlePrototype>();
            Assert.That(battle.Q("evolution-choices"), Is.Null);
            ClaimBonusLoot(battle);
            Press(battle, "claim-gold");
            timeout = Time.realtimeSinceStartup + 5;
            while (root.Q("evolution-choices") == null && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(SceneManager.GetActiveScene(),Is.EqualTo(eventScene));
            var candidates = run.EvolutionCandidates;
            Assert.That(root.Q("evolution-choices").Query<Button>().ToList().Select(button => button.name),
                Is.EquivalentTo(candidates.Select(member => $"pick-evolution-member-{member.Id}")));
            yield return RetroModeTests.CheckTrialPrompt();
            var member = candidates.First();
            var forms = run.EvolutionForms(member.Id);
            string old = member.Character.Id;

            Press(root, $"pick-evolution-member-{member.Id}");
            Assert.That(run.Current.Resolved, Is.False);
            Assert.That(run.Party.Members.Single(m => m.Id == member.Id).Character.Id, Is.EqualTo(old));
            Assert.That(root.Q("evolution-choices").Query<Button>().ToList().Select(button => button.name),
                Is.EquivalentTo(forms.Select(form => $"evolve-{member.Id}-{form.Id}").Append("back-to-evolution-members")));
            Press(root, "back-to-evolution-members");
            Assert.That(run.Current.EvolutionMemberId, Is.Null);
            Press(root, $"pick-evolution-member-{member.Id}");
            Press(root, $"evolve-{member.Id}-{forms[0].Id}");
            string evolved = run.Party.Members.Single(m => m.Id == member.Id).Character.Id;
            Assert.That(evolved, Is.EqualTo(forms[0].Id));
            Assert.That(run.Current.Resolved, Is.True);
            yield return WaitForEventExit(root);
            Assert.That(CurrentRoute(), Is.Not.SameAs(run));
            Assert.That(CurrentRoute().CompletedNodes, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FirstDepartureTeachesRealLoadoutAndContractActionsBeforeShowingTheRoad()
        {
            ContractsFeature.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            var root = Root<AdventureEventHub>();
            ConfirmFirstPair(root, skipGuide: false);
            Assert.That(root.Q("departure-guide"), Is.Not.Null);
            Assert.That(root.Q("dock-route-signs"), Is.Null);
            var party = CurrentRoute().Party;
            var member = party.Members.First();
            Press(root, "event-party-editor");
            Press(root, "edit-member-" + member.Id);
            Assert.That(root.Q("edit-slot-0").style.borderTopColor.value, Is.EqualTo((Color)new Color32(190, 201, 212, 255)));
            Assert.That(root.Q("skill-slot-0").style.borderTopColor.value, Is.EqualTo((Color)new Color32(231, 182, 77, 255)));
            void Submit(string name)
            {
                using var evt = NavigationSubmitEvent.GetPooled();
                Send(root.Q(name), evt);
            }
            Submit("edit-slot-0");
            Submit("bag-cell-0");
            Assert.That(party.Members.First().EquipmentIds[0], Is.Not.Null);
            Press(root, "backpack-skill-tab");
            var book = (SkillBookDefinition)party.SkillBooks.Single().Definition;
            Assert.That(party.Members.All(m => book.CanLearn(m.Character)), Is.True);
            Press(root, "backpack-equipment-tab");
            Press(root, "backpack-skill-tab");
            Assert.That(party.SkillBooks.Count, Is.EqualTo(1));
            Submit("skill-slot-0");
            Submit("book-cell-0");
            Assert.That(party.Members.First().LearnedSkills[0], Is.SameAs(book));
            Press(root, "close-character-details");
            Press(root, "back-party-editor");
            Assert.That(root.Q("dock-route-signs"), Is.Null);
            SaveAndExit(root);
            yield return WaitScene("MainMenu");
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            root = Root<AdventureEventHub>();
            Assert.That(root.Q("dock-route-signs"), Is.Null);
            Press(root, "event-party-editor");
            Press(root, "edit-member-" + member.Id);
            Press(root, "open-employee-dossier");
            Press(root, "employee-open-contract");
            Assert.That(root.Q("crew-contract"), Is.Not.Null);
            Press(root, "dismiss-paper");
            Press(root, "close-character-details");
            Press(root, "back-party-editor");
            Assert.That(root.Q("departure-guide").Q<Label>().text, Does.Contain("石路牌"));
            yield return WaitForRoadstone(root);
            Press(root, "route-choice-0");
            yield return WaitScene("BattlePrototype");
            var battle = Root<BattlePrototype>();
            Press(battle, "open-settings");
            Press(battle.Q("run-settings"), "abandon-run");
            yield return WaitScene("MainMenu");
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            root = Root<AdventureEventHub>();
            ConfirmFirstPair(root, skipGuide: false);
            Assert.That(root.Q("departure-guide"), Is.Null);
            Assert.That(root.Q("dock-route-signs"), Is.Not.Null);
        }

        // A rig paints a mesh via generateVisualContent. Its walk clock advances
        // even though there is no Image or sourceRect on that path.
        private static (Rect cel, float phase) WalkerFrame(VisualElement walker)
        {
            var rig = walker.Children().FirstOrDefault(e => e.name?.StartsWith("menu-rig-") == true);
            if (rig == null)
            {
                var sprite = walker.Q<Image>();
                Assert.That(sprite, Is.Not.Null, "Missing menu artwork for " + walker.name);
                return (sprite.sourceRect, 0);
            }
            var view = rig.GetType().GetField("view", Private).GetValue(rig);
            var sample = view.GetType().GetProperty("Sample", Private).GetValue(view);
            Assert.That(sample.GetType().GetField("Action").GetValue(sample).ToString(), Is.EqualTo("Walk"));
            return (default, (float)sample.GetType().GetField("Phase").GetValue(sample));
        }

        [UnityTest]
        public IEnumerator MenuWalkCycleChangesTheRenderedSprite()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Requires UI rendering.");
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var document = Object.FindAnyObjectByType<PrototypeSceneMenu>().GetComponent<UIDocument>();
            var march = document.rootVisualElement.Q("menu-march");
            march.Q("menu-promenade-strip").visible = false;
            var walkers = march.Children().Where(child => child.name?.StartsWith("menu-walker-") == true).ToArray();
            var walker = walkers.First();
            foreach (var lead in march.Children().Where(e => e.name?.StartsWith("menu-rig-") == true))
                lead.visible = false;
            foreach (var other in walkers.Skip(1))
                other.visible = false;
            var previousTarget = document.panelSettings.targetTexture;
            var target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            document.panelSettings.targetTexture = target;
            try
            {
                yield return new WaitForSecondsRealtime(.12f);
                var first = CaptureWalker();
                var originalCel = WalkerFrame(walker);
                yield return new WaitForSecondsRealtime(.18f);
                var second = CaptureWalker();

                Assert.That(WalkerFrame(walker), Is.Not.EqualTo(originalCel));
                Assert.That(second.Where((pixel, index) => !pixel.Equals(first[index])).Count(), Is.GreaterThan(50),
                    "The walk cycle must change rendered pixels when it advances.");
            }
            finally
            {
                document.panelSettings.targetTexture = previousTarget;
                Object.Destroy(pixels);
                Object.Destroy(target);
            }

            Color32[] CaptureWalker()
            {
                var active = RenderTexture.active;
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = active;
                return pixels.GetPixels32();
            }
        }

        [UnityTest]
        public IEnumerator NewRouteDraftsTwoOfFourAndUsesOnlyTheRolledGear()
        {
            ContractsFeature.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var menu = Root<PrototypeSceneMenu>();
            var march = menu.Q("menu-march");
            var defaultWalkers = march.Children().Where(child => child.name?.StartsWith("menu-walker-") == true).ToArray();
            var showcase = march.Children().Where(e => e.name == "menu-rig-StarMage").ToArray();
            Assert.That(defaultWalkers.Length + showcase.Length, Is.EqualTo(2));
            Assert.That(defaultWalkers, Is.Not.Empty);
            var strip = march.Q("menu-promenade-strip");
            Assert.That(strip.Q<Image>().image.name, Is.EqualTo("MistboundPromenade"));
            // MenuRig starts at Idle. Wait for the scheduled first layout before measuring.
            yield return new WaitForSecondsRealtime(.12f);
            float scrollBefore = strip.style.translate.value.x.value;
            var firstCel = WalkerFrame(defaultWalkers[0]);
            // A slow first layout can land on the same cel after a whole walk cycle.
            // Observe both changes as the panel ticks instead of sampling a single instant.
            float walkDeadline = Time.realtimeSinceStartup + 1.3f;
            while ((WalkerFrame(defaultWalkers[0]) == firstCel || strip.style.translate.value.x.value >= scrollBefore) &&
                   Time.realtimeSinceStartup < walkDeadline)
                yield return null;
            Assert.That(strip.style.translate.value.x.value, Is.LessThan(scrollBefore));
            Assert.That(WalkerFrame(defaultWalkers[0]), Is.Not.EqualTo(firstCel));
            Press(menu, "open-route");
            yield return WaitScene("EventSelect");

            var root = Root<AdventureEventHub>();
            Assert.That(root.Q("dock-route-signs"), Is.Null);
            var candidates = root.Q("starter-candidates").Query<Button>().ToList();
            Assert.That(candidates.Count, Is.EqualTo(4));
            var definitions = candidates.Select(button => (CharacterDefinition)button.userData).ToArray();
            Assert.That(definitions.All(character => character.Stage == 1), Is.True);
            Assert.That(definitions.Select(character => character.Id).Distinct().Count(), Is.EqualTo(4));
            Assert.That(definitions.Any(character => character.Profession == Profession.Warrior), Is.True);

            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var content = ((AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub)).Encounter;
            var random = new System.Random(917);
            var draw = Flow.GetMethod("DrawStarters", PrivateStatic);
            var drafts = Enumerable.Range(0, 64)
                .Select(_ => (CharacterDefinition[])draw.Invoke(null, new object[] { content, random })).ToArray();
            Assert.That(drafts.All(draft => draft.Any(character => character.Profession == Profession.Warrior)), Is.True);
            Assert.That(drafts.Any(draft => draft.Count(character => character.Profession == Profession.Warrior) > 1), Is.True);
            Assert.That(drafts.SelectMany(draft => draft).Any(character => character.EvolutionIds.Count == 0), Is.True);
            Assert.That(root.Q<Button>("confirm-starters").enabledInHierarchy, Is.False);

            Press(root, candidates[0].name);
            Assert.That(root.Q<Button>("confirm-starters").enabledInHierarchy, Is.False);
            Press(root, candidates[1].name);
            Assert.That(candidates[2].enabledInHierarchy, Is.False);
            Press(root, candidates[0].name);
            Assert.That(root.Q<Button>("confirm-starters").enabledInHierarchy, Is.False);
            Press(root, candidates[2].name);
            Press(root, "confirm-starters");
            Assert.That(root.Q("crew-contract"), Is.Not.Null);
            Press(root, "dismiss-paper");
            Assert.That(root.Q("crew-contract"), Is.Null);
            Press(root, "confirm-starters");
            Press(root, "sign-starters");

            var party = CurrentRoute().Party;
            var members = party.Members.OrderBy(member => member.Position).ToArray();
            Assert.That(members.Select(member => member.Character.Id), Is.EqualTo(new[] { definitions[1].Id, definitions[2].Id }));
            Assert.That(members.Select(member => member.Position.Value), Is.EqualTo(new[] { 1, 2 }));
            foreach (var member in members)
            {
                var ratings = member.EmployeeAttributes;
                Assert.That(new[] { ratings.Loyalty, ratings.Obedience, ratings.PayPreference, ratings.PlayingTime,
                    ratings.Hardiness }, Is.All.InRange(3, 5));
                Assert.That(ratings.Satisfaction, Is.EqualTo(3));
            }
            Assert.That(members.All(member => member.EquipmentIds.All(item => item == null)), Is.True);
            Assert.That(party.Gold, Is.EqualTo(100));
            Assert.That(members.All(m => m.Contract.BasePaid), Is.True);
            Assert.That(root.Q<Label>("adventure-gold").text, Is.EqualTo("金币  100"));
            Assert.That(party.Inventory.Count, Is.EqualTo(2));
            Assert.That(party.Inventory.All(item => !item.Definition.IsPotion && item.Definition.Tier is 1 or 2), Is.True);
            Assert.That(party.SkillBooks, Is.Empty);
            var gear = party.Inventory.Select(item => item.Definition.Id).ToArray();
            Assert.That(gear.Distinct().Count(), Is.EqualTo(2));
            Assert.That(root.Q("run-backpack-items").childCount, Is.EqualTo(2));
            AssertNoVisibleTiers(root);

            Press(root, "event-party-editor");
            Assert.That(party.Inventory.Count, Is.EqualTo(2));
            Assert.That(party.SkillBooks, Is.Empty);
            Press(root, "edit-member-" + members[0].Id);
            Press(root, "open-employee-dossier");
            Assert.That(root.Q("employee-dossier"), Is.Not.Null);
            Press(root, "employee-open-contract");
            Assert.That(root.Q<Button>("sign-crew-contract").text, Is.EqualTo("签署续约合同"));
            Assert.That(root.Q("sell-member"), Is.Null);
            Assert.That(root.Q("renew-contract"), Is.Null);
            Assert.That(root.Q<LongField>("contract-signing-fee").enabledInHierarchy, Is.True);
            int newWage = party.ExpectedDailyWage(members[0].Id) + 1;
            party.AddGold(12 * newWage);
            root.Q<LongField>("contract-signing-fee").value = 12 * newWage;
            Press(root, "sign-crew-contract");
            Assert.That(root.Q("employee-dossier"), Is.Not.Null);
            Assert.That(party.Members.Single(member => member.Id == members[0].Id).Renewals.Single().DailyWage, Is.EqualTo(newWage));
            Press(root, "close-character-details");
            Press(root, "back-party-editor");
            SaveAndExit(root);
            yield return WaitScene("MainMenu");
            menu = Root<PrototypeSceneMenu>();
            var savedWalkers = menu.Q("menu-march").Children().Where(child => child.name?.StartsWith("menu-walker-") == true);
            // The showcased leader is a direct child, never a second copy in the row.
            var savedLead = menu.Q("menu-march").Children().SingleOrDefault(e => e.name == "menu-rig-StarMage");
            Assert.That(savedWalkers.Select(walker => walker.name), Is.EqualTo(members
                .Where(member => savedLead == null || member.Character.Id != "StarMage")
                .Select(member => "menu-walker-" + member.Character.Id)));
            Assert.That(menu.Q<Label>("menu-run-progress").text, Does.Contain("第 1 天"));

            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            var restored = CurrentRoute().Party;
            Assert.That(restored.Gold, Is.EqualTo(100));
            Assert.That(Root<AdventureEventHub>().Q("starter-draft"), Is.Null);
            Assert.That(restored.Members.Select(member => member.Character.Id),
                Is.EqualTo(members.Select(member => member.Character.Id)));
            Assert.That(restored.Members.Select(member => member.EmployeeAttributes),
                Is.EqualTo(members.Select(member => member.EmployeeAttributes)));
            Assert.That(restored.Members.Single(member => member.Id == members[0].Id).Renewals.Single().DailyWage, Is.EqualTo(newWage));
            Assert.That(restored.Inventory.Select(item => item.Definition.Id), Is.EqualTo(gear));
        }

        [UnityTest]
        public IEnumerator MainMenuOffersContinueAndNewForASavedExpedition() => ContinueOrStartNew(saveToDisk: true);

        [UnityTest]
        public IEnumerator MainMenuOffersContinueAndNewForAnActiveExpedition() => ContinueOrStartNew(saveToDisk: false);

        [UnityTest]
        public IEnumerator RetroSaveRestoresItsRulesBeforeEnteringAndCannotSwitchOnTheRoad()
        {
            var mode = Flow.Assembly.GetType("RaidPartyManager.Presentation.RetroMode");
            var enabled = mode.GetProperty("Enabled", PrivateStatic);
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                var menu = Root<PrototypeSceneMenu>();
                Press(menu, "menu-switch-mode");
                Press(menu, "open-route");
                yield return WaitScene("EventSelect");
                var hub = Object.FindAnyObjectByType<AdventureEventHub>();
                var data = ((AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private)
                    .GetValue(hub)).EncounterAsset.ToData(retro: true);
                var starters = data.CharacterCatalog.Where(c => c.RosterNumber > 0 && c.Stage == 1).Take(2).ToArray();
                var route = (AdventureRun)Flow.GetMethod("StartRoute", PrivateStatic)
                    .Invoke(null, new object[] { data, starters, null });
                Assert.IsNull(Flow.GetMethod("SaveAndExit", PrivateStatic).Invoke(null, new object[] { route.Party }));
                yield return WaitScene("MainMenu");
                Assert.AreEqual(CampaignMode.Retro, JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath)).Mode);
                ResetAdventureFlow();
                menu = Root<PrototypeSceneMenu>();
                Press(menu, "menu-switch-mode");
                Assert.That(enabled.GetValue(null), Is.False);
                Assert.AreEqual("继续复古讨伐", menu.Q<Button>("open-route").text);
                Press(menu, "open-route");
                yield return WaitScene("EventSelect");
                Assert.IsTrue(CurrentRoute().RetroStories);
                Assert.IsNull(Root<AdventureEventHub>().Q("menu-switch-mode"));
                mode.GetMethod("ChooseFromMenu", PrivateStatic).Invoke(null, new object[] { false });
                Assert.That(enabled.GetValue(null), Is.True);
            }
            finally { enabled.SetValue(null, false); }
        }

        private IEnumerator ContinueOrStartNew(bool saveToDisk)
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var menu = Root<PrototypeSceneMenu>();
            Assert.That(menu.Q<Button>("open-route").text, Is.EqualTo("开始讨伐"));
            Assert.That(menu.Q("new-route"), Is.Null);
            Assert.That(menu.Q("open-battle"), Is.Null);
            Assert.That(menu.Q("open-events"), Is.Null);
            Press(menu, "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            var original = CurrentRoute();
            original.Party.AddGold(47);
            var members = original.Party.Members.Select(member => member.Character.Id).ToArray();
            var hub = Root<AdventureEventHub>();
            Press(hub, "open-settings");
            Press(hub, "settings-quit-game");
            Assert.That(hub.Q<Button>("confirm-quit-game").text, Is.EqualTo("保存并退出游戏"));
            Press(hub, "cancel-quit-game");
            Press(hub, "close-settings");
            Assert.That(File.Exists(savePath), Is.False);
            if (saveToDisk)
                SaveAndExit(Root<AdventureEventHub>());
            else
            {
                Press(Root<AdventureEventHub>(), "open-settings");
                Press(Root<AdventureEventHub>(), "return-main-menu");
            }
            yield return WaitScene("MainMenu");
            Assert.That(File.Exists(savePath), Is.EqualTo(saveToDisk));
            string saved = saveToDisk ? File.ReadAllText(savePath) : null;
            if (saveToDisk) ResetAdventureFlow();

            menu = Root<PrototypeSceneMenu>();
            Assert.That(menu.Q<Button>("open-route").text, Is.EqualTo("继续讨伐"));
            Assert.That(menu.Q<Button>("new-route").text, Is.EqualTo("开始新讨伐"));
            Press(menu, "quit-game");
            Assert.That(menu.Q<Button>("confirm-quit-game").text, Is.EqualTo(saveToDisk ? "确定退出" : "保存并退出游戏"));
            Press(menu, "cancel-quit-game");
            Assert.That(File.Exists(savePath), Is.EqualTo(saveToDisk));
            Press(menu, "new-route");
            Assert.That(menu.Q("new-route-confirmation"), Is.Not.Null);
            Press(menu, "cancel-new-route");
            Assert.That(menu.Q("new-route-confirmation"), Is.Null);
            Assert.That(menu.Q("main-menu").enabledInHierarchy, Is.True);
            if (saveToDisk) Assert.That(File.ReadAllText(savePath), Is.EqualTo(saved));
            // Changing the next run's mode must never reinterpret a live or saved expedition.
            Press(menu, "menu-switch-mode");
            Assert.That(menu.Q<Button>("open-route").text, Is.EqualTo("继续正常讨伐"));
            Press(menu, "open-route");
            yield return WaitScene("EventSelect");
            Assert.That(Root<AdventureEventHub>().Q("starter-draft"), Is.Null);
            Assert.That(CurrentRoute().Party.Gold, Is.EqualTo(147));
            Assert.That(CurrentRoute().RetroStories, Is.False);
            Assert.That(Root<AdventureEventHub>().panel.visualTree.Q("retro-screen"), Is.Null);
            Assert.That(CurrentRoute().Party.Members.Select(member => member.Character.Id), Is.EqualTo(members));

            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");
            File.WriteAllText(savePath + ".tmp", "interrupted save");
            menu = Root<PrototypeSceneMenu>();
            Press(menu, "new-route");
            Press(menu, "confirm-new-route");
            yield return WaitScene("EventSelect");
            Assert.That(Root<AdventureEventHub>().Q("starter-draft"), Is.Not.Null);
            Assert.That(File.Exists(savePath), Is.False);
            Assert.That(File.Exists(savePath + ".tmp"), Is.False);
            ConfirmFirstPair(Root<AdventureEventHub>());
            var fresh = CurrentRoute();
            Assert.That(fresh, Is.Not.SameAs(original));
            Assert.That(fresh.Party.Gold, Is.EqualTo(100));
            Assert.That(fresh.Floor, Is.EqualTo(1));
            Assert.That(fresh.CompletedNodes, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SaveDuringBattleRestoresThePreviousStopAndLetsThePlayerChangeBranches()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            var assets = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private)
                .GetValue(Object.FindAnyObjectByType<AdventureEventHub>());
            var fork = CurrentRoute().CaptureProgressCheckpoint();
            fork.Stage = 2;
            fork.CompletedNodes = 1;
            fork.Current = new CheckpointStop { Number = 1, Kind = NodeKind.NormalBattle };
            fork.Party.Day++;
            fork.Options = new[] { NodeKind.NormalBattle, NodeKind.Camp };
            File.WriteAllText(savePath, JsonUtility.ToJson(fork));
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            run = CurrentRoute();

            var holder = run.Party.Members.First();
            var potion = run.Party.AddEquipment(assets.Encounter.StartingEquipment.First(item => item.IsPotion));
            Assert.That(run.Party.TryEquip(holder.Id, 0, potion.Id), Is.True);
            var previous = run.RouteCurrent;
            int completed = run.CompletedNodes;
            int gold = run.Party.Gold;
            int day = run.Party.Day;
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene("BattlePrototype");
            var battle = Root<BattlePrototype>();
            Assert.That(battle.Q("start"), Is.Null);
            float deadline = Time.realtimeSinceStartup + 8;
            while (run.Party.Inventory.Any(item => item.Id == potion.Id) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(run.Party.Inventory.Any(item => item.Id == potion.Id), Is.False);

            SaveAndExit(battle);
            yield return WaitScene("MainMenu");
            Assert.That(File.Exists(savePath), Is.True);
            Assert.That(Root<PrototypeSceneMenu>().Q<Button>("open-route").text, Is.EqualTo("继续讨伐"));
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            run = CurrentRoute();
            var map = Root<AdventureEventHub>().Q("dock-route-signs");
            Assert.That(run.CompletedNodes, Is.EqualTo(completed));
            Assert.That(run.Current, Is.Null);
            Assert.That(run.RouteCurrent, Is.EqualTo(previous));
            Assert.That(run.Party.Day, Is.EqualTo(day));
            Assert.That(run.Party.Gold, Is.EqualTo(gold));
            Assert.That(run.Party.Members.First().EquipmentIds[0], Is.EqualTo(potion.Id));
            Assert.That(run.Party.Inventory.Any(item => item.Id == potion.Id), Is.True);
            Assert.That(map.Q<Button>("route-choice-0"), Is.Not.Null);
            Assert.That(map.Q<Button>("route-choice-1"), Is.Not.Null);
            yield return WaitForRoadstone(map);
            Press(map, "route-choice-1");
            yield return WaitScene("Camp");
            Assert.That(run.Current.Kind, Is.EqualTo(NodeKind.Camp));
            Assert.That(run.Party.Day, Is.EqualTo(day + 1));
        }

        [UnityTest]
        public IEnumerator SavingDuringFinalBossReturnsToThePreviousStop() => RetryFinalBoss(legacySave: false);

        [UnityTest]
        public IEnumerator LegacyFinalBossSaveReturnsToThePreviousStopWithoutAdvancingTheDay() => RetryFinalBoss(legacySave: true);

        private IEnumerator RetryFinalBoss(bool legacySave)
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            var content = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private)
                .GetValue(Object.FindAnyObjectByType<AdventureEventHub>());
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");

            var saved = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            saved.Floor = 4;
            saved.Stage = DockRoute.Stages;
            saved.Current = new CheckpointStop { Number = saved.Stage - 1, Kind = NodeKind.Camp };
            saved.CompletedNodes = (saved.Floor - 1) * DockRoute.Stages + saved.Stage - 1;
            int savedDay = saved.CompletedNodes + (legacySave ? 2 : 1);
            saved.Party.PayrollPausedDays += savedDay - saved.Party.Day;
            saved.Party.Day = savedDay;
            saved.Choice = legacySave ? 0 : -1;
            saved.HasFinalBossPreparation = legacySave;
            saved.Options = new[] { NodeKind.Boss };
            File.WriteAllText(savePath, JsonUtility.ToJson(saved));
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            run = CurrentRoute();
            var previous = run.RouteCurrent;
            int completed = run.CompletedNodes;
            int day = run.Party.Day;
            int bossDay = legacySave ? day : day + 1;
            int gold = run.Party.Gold;
            var holder = run.Party.Members.First();
            var potion = run.Party.AddEquipment(content.Encounter.StartingEquipment.First(item => item.IsPotion));
            Assert.That(run.Party.TryEquip(holder.Id, 0, potion.Id), Is.True);
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), legacySave ? "route-node-current" : "route-choice-0");
            yield return WaitScene("BloodMoonHunt");

            var root = Root<BattlePrototype>();
            Assert.That(root.Q("start"), Is.Null);
            Assert.That(run.Current.Battle.RequestId, Is.Not.Null, "The Boss should start upon entering.");
            Assert.That(run.Party.Day, Is.EqualTo(bossDay));
            var bossId = run.Current.Battle.Enemies.Single(enemy => enemy.Character.Rank == EnemyRank.Boss).Character.Id;
            var music = GameObject.Find("Game audio").GetComponents<AudioSource>().Single(source => source.loop);
            Assert.That(music.clip?.name, Is.EqualTo("EnemyNamelessKing"), "The Boss track should start with the entrance.");
            float timeout = Time.realtimeSinceStartup + 12;
            while (run.Party.Inventory.Any(item => item.Id == potion.Id) && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(run.Party.Inventory.Any(item => item.Id == potion.Id), Is.False);
            Assert.That(music.clip?.name, Is.EqualTo("EnemyNamelessKing"));
            Assert.That(music.isPlaying, Is.True);
            SaveAndExit(root);
            yield return WaitScene("MainMenu");
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");

            run = CurrentRoute();
            Assert.That(run.Current, Is.Null);
            Assert.That(run.RouteCurrent, Is.EqualTo(previous));
            Assert.That(run.CompletedNodes, Is.EqualTo(completed));
            Assert.That(run.Party.Day, Is.EqualTo(day));
            Assert.That(run.Party.Gold, Is.EqualTo(gold));
            Assert.That(run.Party.Members.First().EquipmentIds[0], Is.EqualTo(potion.Id));
            Assert.That(run.Party.Inventory.Any(item => item.Id == potion.Id), Is.True);
            Assert.That(run.CheckpointForExit().HasFinalBossPreparation, Is.EqualTo(legacySave));

            var map = Root<AdventureEventHub>();
            yield return WaitForRoadstone(map);
            Press(map, legacySave ? "route-node-current" : "route-choice-0");
            yield return WaitScene("BloodMoonHunt");
            Assert.That(Root<BattlePrototype>().Q("start"), Is.Null);
            Assert.That(run.Current.Battle.RequestId, Is.Not.Null);
            Assert.That(run.Current.Battle.Enemies.Single(enemy => enemy.Character.Rank == EnemyRank.Boss).Character.Id, Is.EqualTo(bossId));
            Assert.That(run.Party.Day, Is.EqualTo(bossDay));
            Assert.That(music.clip?.name, Is.EqualTo("EnemyNamelessKing"));
        }

        [UnityTest]
        public IEnumerator APartyWipeShowsBothSidesRatingsBeforeReturningAndClearsTheCheckpoint() => WipeReturnsToMenu(false);

        [UnityTest]
        public IEnumerator GraveyardBossDefeatShowsTheFloorChartUntilExit() => WipeReturnsToMenu(true);

        private IEnumerator WipeReturnsToMenu(bool boss)
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");
            Assert.That(File.Exists(savePath), Is.True);
            if (boss)
            {
                var saved = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
                saved.Floor = 2;
                saved.Stage = DockRoute.Stages;
                saved.Options = new[] { NodeKind.Boss };
                File.WriteAllText(savePath, JsonUtility.ToJson(saved));
                ResetAdventureFlow();
            }
            File.WriteAllText(savePath + ".tmp", "interrupted save");
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");

            run = CurrentRoute();
            var original = run.Party.Members.First().Character;
            var weak = new CharacterDefinition(original.Id, original.Name, Profession.Warrior, Personality.Worrier,
                new Stats(1, 0, 0, 1), 1, new ActionDefinition("basic", "普攻", ActionKind.Attack, TargetRule.FrontEnemy, 0));
            run.Party.ResetRoster(new[] { new PartyMemberStart("last-ally", weak, 1, 1) });
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene(boss ? "WhisperingGraveyard" : "BattlePrototype");
            if (boss)
            {
                string bossId = run.Current.Battle.Enemies.Single(enemy => enemy.Character.Rank == EnemyRank.Boss).Character.Id;
                var music = GameObject.Find("Game audio").GetComponents<AudioSource>().Single(source => source.loop);
                Assert.That(music.clip?.name, Is.EqualTo(bossId));
            }
            FastBattle();

            var battle = Root<BattlePrototype>();
            float deadline = Time.realtimeSinceStartup + 15;
            while (battle.Q("defeat-ratings") == null && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(battle.Q("battle-scoreboard"), Is.Not.Null);
            Assert.That(battle.Q("floor-rating-chart") != null, Is.EqualTo(boss));
            yield return RetroModeTests.CheckSettlement(battle, "leave-battle-ratings");
            if (boss)
            {
                Assert.That(run.FloorBattles.Single().Kind, Is.EqualTo(NodeKind.Boss));
                Assert.That(battle.Q<Label>("floor-rating-point-0").text,
                    Is.EqualTo((run.FloorBattles[0].ScoreFor("last-ally").Value / 10m).ToString("0.0")));
            }
            Assert.That(battle.Q<Button>("battle-rating-last-ally"), Is.Not.Null);
            Assert.That(battle.Q("battle-scoreboard").Query<Button>().ToList().Count, Is.GreaterThan(1));
            Assert.That(run.Failed, Is.True);
            Assert.That(File.Exists(savePath), Is.False);
            Assert.That(File.Exists(savePath + ".tmp"), Is.False);
            Press(battle, "leave-battle-ratings");
            yield return WaitScene("MainMenu");
            Assert.That(Root<PrototypeSceneMenu>().Q<Button>("open-route").text, Is.EqualTo("开始讨伐"));
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            Assert.That(Root<AdventureEventHub>().Q("starter-draft"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator AbandoningDuringBattleClearsSavedAndActiveProgress()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");

            ConfirmFirstPair(Root<AdventureEventHub>());
            CurrentRoute().Party.AddGold(47);
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");
            Assert.That(Root<PrototypeSceneMenu>().Q<Button>("open-route").text, Is.EqualTo("继续讨伐"));
            Assert.That(File.Exists(savePath), Is.True);
            File.WriteAllText(savePath + ".tmp", "interrupted save");

            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            var abandoned = CurrentRoute();
            Assert.That(abandoned.Party.Gold, Is.EqualTo(147));
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene("BattlePrototype");
            var battle = Root<BattlePrototype>();
            Press(battle, "open-settings");
            Press(battle.Q("run-settings"), "abandon-run");
            yield return WaitScene("MainMenu");

            Assert.That(File.Exists(savePath), Is.False);
            Assert.That(File.Exists(savePath + ".tmp"), Is.False);
            Assert.That(abandoned.Failed, Is.True);
            var menu = Root<PrototypeSceneMenu>();
            Assert.That(menu.Q<Button>("open-route").text, Is.EqualTo("开始讨伐"));
            Press(menu, "open-route");
            yield return WaitScene("EventSelect");

            ConfirmFirstPair(Root<AdventureEventHub>());
            var fresh = CurrentRoute();
            Assert.That(fresh, Is.Not.SameAs(abandoned));
            Assert.That(fresh.Floor, Is.EqualTo(1));
            Assert.That(fresh.CompletedNodes, Is.Zero);
            Assert.That(fresh.Current, Is.Null);
            Assert.That(fresh.Party.Gold, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator EventCompletionAutosavesTheRewardAndOnlyOffersTheNextNode()
        {
            ContractsFeature.SetValue(null, true);
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var assets = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub);
            var content = assets.Encounter;
            var gear = content.StartingEquipment.Concat(content.SkillBooks).ToArray();
            AdventureCheckpoint beforeEvent = null;
            for (int seed = 0; seed < 256 && beforeEvent == null; seed++)
            {
                var party = new PartyRun(content.Party.Select(unit => new PartyMemberStart(unit.Id,
                    unit.Character, unit.Position, unit.Health)), gear.Take(1));
                party.AddGold(30);
                var seeded = new AdventureRun(party, content.CharacterCatalog, gear, false, new System.Random(seed),
                    foundingGrant: true);
                seeded.EnterRoute(0);
                var enemies = seeded.PrepareEnemies(content.EnemyRoster, content.EnemyFormations);
                seeded.BindBattle("fixture");
                Assert.That(seeded.SettleBattle(new BattleResult("fixture", BattleOutcome.Victory,
                    enemies.ToDictionary(enemy => enemy.Id, _ => 0), System.Array.Empty<BattleEvent>()), out _), Is.True);
                Assert.That(seeded.ClaimReward(0) && seeded.CloseVisit(), Is.True);
                int eventOption = seeded.RouteOptions.ToList().IndexOf(NodeKind.Event);
                if (eventOption >= 0 && seeded.EnterRoute(eventOption) && seeded.Current.Event == AdventureEventKind.FoundCoins)
                    beforeEvent = seeded.CheckpointForExit();
            }
            Assert.That(beforeEvent, Is.Not.Null);
            beforeEvent.Party.Day = beforeEvent.Party.Members[0].Contract.EndDay - 4;
            File.WriteAllText(savePath, JsonUtility.ToJson(beforeEvent));
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");

            var root = Root<AdventureEventHub>();
            run = CurrentRoute();
            string eventSign = "route-choice-" + beforeEvent.Choice;
            var node = (RouteStop)root.Q<Button>(eventSign).userData;
            yield return WaitForRoadstone(root);
            Press(root, eventSign);
            Assert.That(run.Current.Event, Is.EqualTo(AdventureEventKind.FoundCoins));
            yield return WaitForShow();
            root = Root<AdventureEventHub>();
            int beforeCoins = run.Party.Gold;
            Press(root, "event-collect-coins");
            Assert.That(run.Current.Resolved, Is.True);
            Assert.That(root.Q<Button>("finish-event"), Is.Null);
            int rewardGold = run.Party.Gold;
            Assert.That(rewardGold - beforeCoins, Is.InRange(10, 20));
            var autosave = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            Assert.That(autosave.FinishVisit, Is.True);
            Assert.That(autosave.Party.Gold, Is.EqualTo(rewardGold));
            Assert.That(root.Q("reward-flight").Q("reward-gold-icon"), Is.Not.Null);
            var teamIcon = root.Q("team-icon");
            Assert.That(run.Party.NeedsRenewal, Is.True);
            yield return WaitForPulse(teamIcon);
            yield return new WaitForSecondsRealtime(3.2f);
            yield return WaitForPulse(teamIcon);
            var audio = GameObject.Find("Game audio").GetComponent(
                typeof(AdventureEventHub).Assembly.GetType("RaidPartyManager.Presentation.GameAudio"));
            var cues = (System.Collections.IDictionary)audio.GetType().GetField("lastPlayed", Private).GetValue(audio);
            var cue = System.Enum.Parse(typeof(AdventureEventHub).Assembly.GetType("RaidPartyManager.Presentation.SoundCue"), "UiContractExpiryWarning");
            Assert.That(cues.Contains(cue), Is.True);
            var played = cues[cue];
            root.Q("run-top-bar").GetType().GetMethod("Refresh").Invoke(root.Q("run-top-bar"), null);
            Assert.That(cues[cue], Is.EqualTo(played));
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;

            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            run = CurrentRoute();
            root = Root<AdventureEventHub>();
            Assert.That(run.Current, Is.Null);
            Assert.That(run.CompletedNodes, Is.EqualTo(node.Number));
            Assert.That(run.Stage, Is.EqualTo(node.Number + 1));
            Assert.That(run.Party.Gold, Is.EqualTo(rewardGold));
            Assert.That(run.RouteCurrent.Lane, Is.EqualTo(node.Lane));
            Assert.That(root.Q<Button>("route-node-current"), Is.Null);
            Assert.That(root.Q("event-window"), Is.Null);
            Assert.That(root.Q<Button>("route-choice-0"), Is.Not.Null);

            SaveAndExit(root);
            yield return WaitScene("MainMenu");
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            Assert.That(CurrentRoute().CompletedNodes, Is.EqualTo(node.Number));
            Assert.That(CurrentRoute().Party.Gold, Is.EqualTo(rewardGold));

            root = Root<AdventureEventHub>();
            run = CurrentRoute();
            teamIcon = root.Q("team-icon");
            yield return WaitForPulse(teamIcon);
            Assert.That(cues[cue], Is.EqualTo(played), "Resuming a save should restore the visual reminder without replaying the event sound.");

            var expiring = run.Party.Members.Where(member => member.ContractEndDay - run.Party.Day <= 3).ToArray();
            Assert.That(expiring.Length, Is.GreaterThan(1));
            run.Party.AddGold(1000);
            Press(root, "event-party-editor");
            for (int index = 0; index < expiring.Length; index++)
            {
                string memberId = expiring[index].Id;
                using (var rightClick = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, button = 1 }))
                    Send(root.Q("edit-member-" + memberId), rightClick);
                root.Q<LongField>("contract-signing-fee").value = 12 * (run.Party.ExpectedDailyWage(memberId) + 1);
                Press(root, "sign-crew-contract");
                Assert.That(run.Party.Members.Single(member => member.Id == memberId).ContractEndDay - run.Party.Day, Is.GreaterThan(3));
                if (index < expiring.Length - 1) yield return WaitForPulse(teamIcon);
            }
            Press(root, "back-party-editor");
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.That(run.Party.NeedsRenewal, Is.False);
            Assert.That(teamIcon.resolvedStyle.opacity, Is.EqualTo(1f));
            Assert.That(root.Q<Button>("event-party-editor").tooltip, Is.EqualTo("编队 · 右击队员查看合约"));

            static IEnumerator WaitForPulse(VisualElement icon)
            {
                float deadline = Time.realtimeSinceStartup + 2;
                while (icon.resolvedStyle.opacity >= .8f && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(icon.resolvedStyle.opacity, Is.LessThan(.8f));
            }
        }

        [UnityTest]
        public IEnumerator FirstVictoryKeepsThePaintedFloorAndPropsBehindTheRouteSigns()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Checking the scenery requires a graphics device.");
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            run = CurrentRoute();
            AddTestWeapons();
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene("BattlePrototype");
            FastBattle();
            yield return WaitSettlement();
            var live = Object.FindAnyObjectByType<BattlePrototype>().transform.Find("Paper Theatre");
            var floor = live.Find("Stage floor").GetComponent<MeshRenderer>();
            var crane = live.Find("Right wing").GetComponent<MeshRenderer>();
            var before = RenderFloorAndCrane(floor, crane);

            var rewards = Root<BattlePrototype>();
            Press(rewards, "claim-route-loot-0");
            ClaimBonusLoot(rewards);
            Press(rewards, "claim-gold");
            yield return WaitScene("EventSelect");
            Assert.That(Root<AdventureEventHub>().Q("route-choice-0"), Is.Not.Null);
            var snapshot = GameObject.Find("Travelling dock set").GetComponentsInChildren<MeshRenderer>();
            var after = RenderFloorAndCrane(snapshot.Single(r => r.name == "Stage floor"),
                snapshot.Single(r => r.name == "Right wing"));
            int changed = before.Zip(after, (a, b) => Mathf.Abs(a.r - b.r) > 24 ||
                Mathf.Abs(a.g - b.g) > 24 || Mathf.Abs(a.b - b.b) > 24).Count(different => different);
            Assert.That(before.Count(c => c.g > 15 && c.r < 240), Is.GreaterThan(before.Length / 10),
                "The reference must contain painted scenery.");
            Assert.That(changed, Is.LessThan(before.Length / 50),
                "Unloading the battle must preserve the timber grain, crane artwork and its transparent outline.");
        }

        private static Color32[] RenderFloorAndCrane(MeshRenderer floor, MeshRenderer crane)
        {
            var camera = Camera.main;
            var target = RenderTexture.GetTemporary(384, 216, 24);
            var readback = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previousTarget = camera.targetTexture;
            var activeTarget = RenderTexture.active;
            int floorLayer = floor.gameObject.layer, craneLayer = crane.gameObject.layer, mask = camera.cullingMask;
            var background = camera.backgroundColor;
            try
            {
                floor.gameObject.layer = crane.gameObject.layer = 30;
                camera.cullingMask = 1 << 30;
                camera.backgroundColor = Color.magenta;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                return readback.GetPixels32();
            }
            finally
            {
                floor.gameObject.layer = floorLayer;
                crane.gameObject.layer = craneLayer;
                camera.cullingMask = mask;
                camera.backgroundColor = background;
                camera.targetTexture = previousTarget;
                RenderTexture.active = activeTarget;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(readback);
            }
        }

        [UnityTest]
        public IEnumerator HuntKingWaitsForPayrollAndDismissesOnlyTheUnpaidMember()
        {
            ContractsFeature.SetValue(null, true);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");
            var saved = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            saved.Floor = 4;
            saved.Stage = DockRoute.Stages;
            saved.Choice = 0;
            saved.Options = new[] { NodeKind.Boss };
            saved.HasFinalBossPreparation = true;
            saved.Party.Gold = 15;
            int day = saved.Party.Day;
            var employee = saved.Party.Members[0];
            employee.Contract = new CrewContract
            {
                DeferredTerms = true, StartDay = day, EndDay = day + 60, DailyWage = 1,
                Rates = new PerformanceBonuses
                {
                    Installments = new WageInstallments { Enabled = true, Count = 1, IntervalDays = 60 }
                }
            };
            var teammate = saved.Party.Members[1];
            teammate.Contract = new CrewContract
            {
                DeferredTerms = true, StartDay = day, EndDay = day + 60, DailyWage = 1, SigningFee = 50,
                Rates = employee.Contract.Rates
            };
            File.WriteAllText(savePath, JsonUtility.ToJson(saved));
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-node-current");
            yield return WaitScene("BloodMoonHunt");
            var scene = Object.FindAnyObjectByType<BattlePrototype>();
            var route = (AdventureRun)typeof(BattlePrototype).GetField("adventure", Private).GetValue(scene);
            Assert.That(route.Party.Day, Is.EqualTo(day));
            var root = Root<BattlePrototype>();
            Assert.That(root.Q("battle-phase"), Is.Null);
            Assert.That(root.Q("payroll-panel"), Is.Not.Null);
            var deadline = root.Q<Label>("run-payroll-deadline");
            Assert.That(deadline.text, Is.EqualTo("今日决战"));
            Press(root, "dismiss-paper");
            using (var hover = PointerEnterEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = deadline.worldBound.center }))
                Send(deadline, hover);
            var hint = root.Q<Label>("run-final-battle-hint");
            Assert.That(hint?.text, Does.Contain($"第 {route.Party.Day} 天决战").And.Contain("决战开打前要还清所有欠薪"));
            using (var leave = PointerLeaveEvent.GetPooled(new Event { type = EventType.MouseMove }))
                Send(deadline, leave);
            Assert.That(root.Q("run-final-battle-hint"), Is.Null);
            Press(root, "open-party-editor");
            var editor = root.Q("party-editor");
            Assert.That(editor.style.backgroundImage.value.texture.name, Is.EqualTo("ChartRoom"));
            Press(root, "roster-display");
            Assert.That(editor.style.backgroundImage.value.texture.name, Does.StartWith("PartyContractsBackdrop"));
            yield return null;
            var employeeCard = root.Q<Button>("edit-member-" + employee.Id);
            Down(employeeCard);
            Up(employeeCard, employeeCard.worldBound.center);
            Assert.That(root.Q<Button>("sign-crew-contract").text, Is.EqualTo("签署续约合同"));
            Press(root, "dismiss-paper");
            Press(root, "roster-repay-wages");
            root.Q<DropdownField>("payroll-member").index = 1;
            root.Q<IntegerField>("payroll-amount").value = 5;
            Press(root, "payroll-pay");
            Assert.That(route.Party.Gold, Is.EqualTo(10));
            Assert.That(route.Party.WageBalanceFor(employee.Id), Is.EqualTo(60));
            Assert.That(route.Party.WageBalanceFor(teammate.Id), Is.EqualTo(5));
            root.Q<IntegerField>("payroll-amount").value = 5;
            Press(root, "payroll-pay");
            Assert.That(route.Party.WageBalanceFor(teammate.Id), Is.Zero);

            Press(root, "dismiss-paper");
            Press(root, "back-party-editor");
            Press(root, "start");
            Assert.That(root.Q<Button>("confirm-final-payroll").text, Does.Contain("1 人离队"));
            Press(root, "confirm-final-payroll");
            Assert.That(route.Party.Members.Select(member => member.Id), Is.EqualTo(new[] { teammate.Id }));
            Assert.That(root.Q("battle-phase"), Is.Not.Null);
            Assert.That(route.Party.PayrollDebt, Is.EqualTo(60));
            Assert.That(root.Q("run-payroll-deadline").style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [UnityTest]
        public IEnumerator SilkMotherPresentsNewSpidersAndReplacesAFallenOneInItsSlot()
        {
            yield return SceneManager.LoadSceneAsync("BloodMoonHunt");
            yield return null;
            yield return WaitForShow();
            var scene = Object.FindAnyObjectByType<BattlePrototype>();
            var type = typeof(BattlePrototype);
            var content = (EncounterData)type.GetField("content", Private).GetValue(scene);
            var mother = content.EnemyRoster.Single(character => character.Id == BloodMoonHunt.Spider);
            var guard = mother.EnemyBehavior.Reinforcement;
            var model = content.Party.First().Character;
            var attack = new ActionDefinition("rear", "后排射击", ActionKind.Attack, TargetRule.RearEnemy, 0);
            var archer = new CharacterDefinition(model.Id, model.Name, Profession.Archer, model.Personality,
                new Stats(38, 30, 30, 200), 10, attack, reach: AttackReach.Ranged);
            type.GetField("run", Private).SetValue(scene, new PartyRun(
                new[] { new PartyMemberStart("hunter", archer, 1, 200) }, System.Array.Empty<EquipmentDefinition>()));
            type.GetField("enemyRun", Private).SetValue(scene, new PartyRun(
                new[] { new PartyMemberStart("mother", mother, 1, mother.BaseStats.Health),
                    new PartyMemberStart("first-guard", guard, 3, guard.BaseStats.Health),
                    new PartyMemberStart("second-guard", guard, 4, guard.BaseStats.Health) }, System.Array.Empty<EquipmentDefinition>()));
            type.GetMethod("ResetDemo", Private).Invoke(scene, new object[] { false });
            FastBattle();
            var root = Root<BattlePrototype>();
            Press(root, "start");

            Image SpiderAt(int slot) => root.Q("enemy-position-" + slot)?.Q<Image>("battle-sprite");
            float deadline = Time.realtimeSinceStartup + 12;
            var first = SpiderAt(4);
            Assert.That(first?.image?.name, Is.EqualTo("BloodSilkGuard-Combat-8f"));
            Assert.That(SpiderAt(3)?.image?.name, Is.EqualTo("BloodSilkGuard-Combat-8f"));

            while (ReferenceEquals(first, SpiderAt(4)) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SpiderAt(4), Is.Not.SameAs(first));
            Assert.That(SpiderAt(4)?.image?.name, Is.EqualTo("BloodSilkGuard-Combat-8f"));
            Assert.That(root.Q("enemy-position-4").Q<Label>("health-value").text, Is.EqualTo("28 / 28"));
        }

        [UnityTest]
        public IEnumerator RestoredHuntRewardsLetThePlayerPickOneRegularItemAndOneExclusive()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");

            var saved = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            saved.Floor = 4;
            saved.Stage = 4;
            saved.Choice = 0;
            saved.Options = new[] { NodeKind.Boss };
            saved.Nodes[3] = new RouteCheckpointNode { Kind = NodeKind.Boss, Replaces = -1 };
            saved.HasBattleReward = true;
            saved.BattleReward = new BattleRewardCheckpoint
            {
                Kind = NodeKind.Boss, Gold = 43, Items = System.Array.Empty<string>(),
                Choices = new[] { "hunt-moonbat", "skill-book-42" },
                RegularChoices = new[] { "bludgeon", "counter-horn", "arcane-crystal" }
            };
            File.WriteAllText(savePath, JsonUtility.ToJson(saved));
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("BloodMoonHunt");
            yield return WaitForShow();

            var root = Root<BattlePrototype>();
            var run = CurrentBattleRoute();
            var regular = run.Current.Battle.RegularEquipment;
            int gearBefore = run.Party.Inventory.Count;
            Assert.That(root.Q("regular-loot-choices").childCount, Is.EqualTo(3));
            Assert.That(root.Q<Label>("regular-loot-choice-count").text, Does.Contain("3 选 1"));
            Assert.That(root.Q("settlement-recovery"), Is.Null);
            Assert.That(regular.Options.Take(2).Select(item => item.Id), Is.EqualTo(saved.BattleReward.RegularChoices.Skip(1)));
            Assert.That(regular.Options.Select(item => item.Tier), Is.All.LessThanOrEqualTo(2));
            Assert.That(root.Q<Label>("loot-choice-count").text, Does.Contain("2 选 1"));
            Assert.That(root.Q("claim-route-loot-2"), Is.Null);
            int books = run.Party.SkillBooks.Count;
            yield return RetroModeTests.CheckSettlement(root, "claim-gold",
                ("claim-route-loot-0", run.Current.Rewards[0]), ("claim-route-loot-1", run.Current.Rewards[1]),
                ("claim-regular-loot-0", regular.Options[0]));
            Press(root, "claim-route-loot-1");
            Assert.That(run.Party.SkillBooks.Count, Is.EqualTo(books + 1));
            Assert.That(root.Q("loot-choice-count"), Is.Null);
            Assert.That(root.Q("regular-loot-choices").childCount, Is.EqualTo(3));
            Press(root, "claim-regular-loot-2");
            Assert.That(root.Q("regular-loot-choices"), Is.Null);
            Assert.That(root.Q("regular-loot-choice-count"), Is.Null);
            Assert.That(run.Party.Inventory.Count, Is.EqualTo(gearBefore + 1));
            Assert.That(root.Q("claim-gold"), Is.Not.Null);
        }

        private static readonly bool[] FinaleContractModes = { false, true };

        [UnityTest]
        public IEnumerator HuntKingRewardsLeadToFiveSecondsBehindTheClosedCurtain(
            [ValueSource(nameof(FinaleContractModes))] bool contracts)
        {
            ContractsFeature.SetValue(null, contracts);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");
            var saved = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            saved.Floor = 4;
            saved.Stage = DockRoute.Stages;
            saved.Choice = 0;
            saved.Options = new[] { NodeKind.Boss };
            saved.HasBattleReward = true;
            saved.BattleReward = new BattleRewardCheckpoint
            {
                Kind = NodeKind.Boss, Resolved = true, Gold = 5,
                Items = System.Array.Empty<string>(), Choices = System.Array.Empty<string>()
            };
            saved.Party.Gold = 0;
            saved.Party.PayrollDebt = 60;
            File.WriteAllText(savePath, JsonUtility.ToJson(saved));
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("BloodMoonHunt");
            var root = Root<BattlePrototype>();
            yield return WaitForShow();
            Assert.That(root.panel.visualTree.Q("campaign-finale"), Is.Null);
            Assert.That(root.Q("battle-scoreboard").Q("battle-scoreboard-header"), Is.Null);
            Press(root, "claim-gold");
            float deadline = Time.realtimeSinceStartup + 6;
            while (root.panel.visualTree.Q("campaign-finale") == null && Time.realtimeSinceStartup < deadline) yield return null;
            var finale = root.panel.visualTree.Q("campaign-finale");
            Assert.That(finale, Is.Not.Null);
            float showUntil = Time.realtimeSinceStartup + 4.8f;
            var battleScreen = root.Q("battle-screen");
            Assert.That(finale.parent, Is.SameAs(root));
            Assert.That(root.IndexOf(finale), Is.GreaterThan(root.IndexOf(battleScreen)));
            Assert.That(battleScreen.style.opacity.value, Is.Zero);
            var title = finale.Q<Image>("campaign-finale-title");
            Assert.That(title?.image?.name, Is.EqualTo("CampaignFinaleTitle"));
            Assert.That(title.tooltip, Is.EqualTo("感谢游玩"));
            Assert.That(finale.Q<Label>("campaign-payroll-summary")?.text, Is.EqualTo(contracts ? "仍欠工资 55 金币" : null));
            Assert.That(finale.Query<Label>().ToList().Any(label => label.text.Contains("剩余")), Is.False);
            var folds = new MaterialPropertyBlock();
            var house = Object.FindAnyObjectByType<DockPlayhouse>();
            var cast = Object.FindAnyObjectByType<BattlePrototype>().transform.Find("Paper Theatre")
                .GetComponentsInChildren<MeshRenderer>().Where(renderer => renderer.enabled && renderer.name == "battle-sprite").ToArray();
            Assert.That(cast, Is.Not.Empty, "The actors should still be drawn on stage under the closed curtains.");
            foreach (string curtainName in new[] { "Curtain L", "Curtain R" })
            {
                var curtain = house.transform.Find(curtainName).GetComponent<MeshRenderer>();
                curtain.GetPropertyBlock(folds);
                Assert.That(folds.GetFloat("_Travel"), Is.Zero, curtainName);
            }
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                AssertCurtainOccludesCast(cast);
            yield return null;
            Assert.That(title.worldBound.width, Is.GreaterThan(0));
            Assert.That(title.worldBound.center.x, Is.EqualTo(finale.worldBound.center.x).Within(1f));
            while (Time.realtimeSinceStartup < showUntil)
            {
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("BloodMoonHunt"));
                yield return null;
            }
            yield return WaitScene("MainMenu");
            Assert.That(File.Exists(savePath), Is.False);
            Assert.That(Root<PrototypeSceneMenu>().Q<Button>("open-route").text, Is.EqualTo("开始讨伐"));
        }

        private static void AssertCurtainOccludesCast(MeshRenderer[] cast)
        {
            var camera = Camera.main;
            var target = RenderTexture.GetTemporary(384, Mathf.RoundToInt(384 / camera.aspect), 24);
            var screenshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var originalVisibility = cast.Select(actor => actor.forceRenderingOff).ToArray();
            try
            {
                camera.targetTexture = target;
                var closed = ReadFrame();
                foreach (var actor in cast) actor.forceRenderingOff = true;
                var withoutCast = ReadFrame();
                int changed = closed.Zip(withoutCast, (a, b) => Mathf.Abs(a.r - b.r) > 8 ||
                    Mathf.Abs(a.g - b.g) > 8 || Mathf.Abs(a.b - b.b) > 8).Count(different => different);
                Assert.That(changed, Is.LessThan(closed.Length / 1000), "No character should show through the closed curtain.");
            }
            finally
            {
                for (int i = 0; i < cast.Length; i++) cast[i].forceRenderingOff = originalVisibility[i];
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(screenshot);
            }

            Color32[] ReadFrame()
            {
                camera.Render();
                RenderTexture.active = target;
                screenshot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                return screenshot.GetPixels32();
            }
        }

        [UnityTest]
        public IEnumerator MarketExitReturnsToTheRouteAndLegacyTownSavesStillOpen()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");

            var checkpoint = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            checkpoint.Floor = 2;
            checkpoint.Stage = 3;
            checkpoint.CompletedNodes = 12;
            checkpoint.Options = null;
            checkpoint.Nodes[2] = new RouteCheckpointNode { Kind = NodeKind.Town, Replaces = -1 };
            File.WriteAllText(savePath, JsonUtility.ToJson(checkpoint));
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            var journey = CurrentRoute();
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene("Town");
            Press(Root<DockTown>(), "town-service-Recruit");
            yield return WaitScene("TalentMarket");
            var root = Root<TalentMarket>();
            string[] Offers() => Root<TalentMarket>().Query<Label>().ToList()
                .Where(label => label.name?.StartsWith("town-price-") == true)
                .Select(label => label.name + "=" + label.text).ToArray();
            var offers = Offers();
            Assert.That(offers.Length, Is.GreaterThan(0));
            var original = journey.CaptureProgressCheckpoint();
            original.ShopVisit.InTalentMarket = true;
            SaveAndExit(root);
            yield return WaitScene("MainMenu");
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            Assert.That(CurrentRoute().Current, Is.Null);
            Assert.That(CurrentRoute().Party.Day, Is.EqualTo(checkpoint.Party.Day));
            Assert.That(Root<AdventureEventHub>().Q<Button>("route-choice-0"), Is.Not.Null);

            // Older saves recorded the town visit but omitted the facility.
            File.WriteAllText(savePath, JsonUtility.ToJson(original).Replace("\"InTalentMarket\":true,", ""));
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("Town");
            Press(Root<DockTown>(), "town-service-Recruit");
            yield return WaitScene("TalentMarket");
            Assert.That(Offers(), Is.EqualTo(offers));
            SaveAndExit(Root<TalentMarket>());
            yield return WaitScene("MainMenu");

            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("TalentMarket");
            Assert.That(Offers(), Is.EqualTo(offers));
            Assert.That(Root<TalentMarket>().resolvedStyle.opacity, Is.GreaterThan(.95f));
            var active = (AdventureRun)Flow.GetProperty("Active", PrivateStatic).GetValue(null);
            Assert.That((active.Party.Day, active.Party.Gold), Is.EqualTo((original.Party.Day, original.Party.Gold)));
            Assert.That(active.IsInspection, Is.False);
            Press(Root<TalentMarket>(), "close-town-recruit");
            yield return WaitScene("Town");
            Assert.That(Root<DockTown>().Q<Button>("town-service-Recruit").enabledInHierarchy, Is.True);
        }

        private IEnumerator OpenGraveyardTownBeforeChest()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");

            // Resume at a town followed by a chest to exercise the nested service and route exits together.
            var saved = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            saved.Floor = 2;
            saved.Stage = 3;
            saved.CompletedNodes = 12;
            saved.Options = null;
            saved.Nodes[2] = new RouteCheckpointNode { Kind = NodeKind.Town, Replaces = -1 };
            saved.Nodes[3] = new RouteCheckpointNode { Kind = NodeKind.TreasureChest, Replaces = -1 };
            File.WriteAllText(savePath, JsonUtility.ToJson(saved));
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            yield return WaitForRoadstone(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "route-choice-0");
            yield return WaitScene("Town");
        }

        [UnityTest]
        public IEnumerator RetroTownRequiresConfirmationBeforeAdvancingTheDay()
        {
            yield return OpenGraveyardTownBeforeChest();
            var town = Root<DockTown>();
            Press(town, "dismiss-facility-guide");
            var route = (AdventureRun)Flow.GetProperty("Active", PrivateStatic).GetValue(null);
            yield return RetroModeTests.CheckTownExit(town, route);
        }

        [UnityTest]
        public IEnumerator GraveyardTownServicesAndTreasureUseTheSameDistrict()
        {
            yield return OpenGraveyardTownBeforeChest();
            AssertTexture("Cemetery square", "MourningSquare");
            var lamp = GameObject.Find("Service theatre/Miniature scenery/Pendulum").transform;
            var angle = lamp.localRotation;
            yield return new WaitForSecondsRealtime(.32f);
            Assert.That(lamp.localRotation, Is.Not.EqualTo(angle));
            string[] facades = { "HiringOffice", "Chandlery", "KeepersRest", "GraveyardTavern" };
            for (int i = 0; i < facades.Length; i++) AssertTexture("Facility " + i, facades[i]);

            var route = (AdventureRun)Flow.GetProperty("Active", PrivateStatic).GetValue(null);
            Assert.That(Root<DockTown>().Q("town-guide"), Is.Not.Null);
            Press(Root<DockTown>(), "dismiss-facility-guide");
            var visit = route.Current;
            int townDay = route.Party.Day;
            var art = (AdventureContentAsset)Flow.GetField("routeArt", PrivateStatic).GetValue(null);
            Press(Root<DockTown>(), "town-service-Shop");
            yield return WaitScene("DockShop");
            AssertTexture("Cemetery chandlery", "WakeShop");
            AssertTexture("Shop route sign return-event-select/Route emblem", TownEmblem().name);
            ClickFacilityExit(Root<DockShop>());
            yield return WaitScene("Town");

            Press(Root<DockTown>(), "town-service-Recruit");
            yield return WaitScene("TalentMarket");
            AssertTexture("Cemetery vestry", "VestryHall");
            ClickFacilityExit(Root<TalentMarket>());
            yield return WaitScene("Town");

            Press(Root<DockTown>(), "town-service-Camp");
            yield return WaitScene("Camp");
            AssertTexture("Cemetery vigil", "WatchCloister");
            Assert.That(Root<CampPrototype>().Q("camp-guide"), Is.Not.Null);
            Press(Root<CampPrototype>(), "dismiss-facility-guide");
            ClickFacilityExit(Root<CampPrototype>());
            yield return WaitScene("Town");
            var townRoot = Root<DockTown>();
            Assert.That(townRoot.Q("town-guide"), Is.Null);
            Press(townRoot, "town-service-Tavern");
            yield return WaitScene("Tavern");
            yield return WaitForShow();
            ClickFacilityExit(Root<TavernRoom>());
            yield return WaitScene("Town");
            townRoot = Root<DockTown>();
            yield return WaitForRoadstone(townRoot);
            Assert.That(route.Current, Is.SameAs(visit));
            Assert.That(route.Party.Day, Is.EqualTo(townDay));
            var onward = townRoot.Q<Button>("route-choice-0");
            Assert.That(townRoot.panel.Pick(onward.worldBound.center), Is.SameAs(onward));
            Down(onward);
            Up(onward, onward.worldBound.center);
            yield return WaitScene("EventSelect");
            AssertTexture("Stage floor", "StoneDeck");
            Assert.That(GameObject.Find("Service theatre/Graveyard treasure chest"), Is.Not.Null);
            Assert.That(route.Current.Kind, Is.EqualTo(NodeKind.TreasureChest));
            Assert.That(route.Party.Day, Is.EqualTo(townDay + 1));
            var townAutosave = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            Assert.That(townAutosave.CompletedNodes, Is.EqualTo(route.CompletedNodes));
            Assert.That(townAutosave.Party.Day, Is.EqualTo(townDay));
            Assert.That(townAutosave.Stage, Is.EqualTo(route.Stage));
            Assert.That(townAutosave.Choice, Is.EqualTo(-1));

            yield return WaitForShow();
            var chestRoot = Root<AdventureEventHub>();
            var latch = chestRoot.Q<Button>("open-treasure-chest");
            int goldBeforeOpening = route.Party.Gold;
            Down(latch);
            Up(latch, latch.worldBound.center);
            int goldAfterOpening = route.Party.Gold;
            Assert.That(goldAfterOpening - goldBeforeOpening, Is.InRange(20, 25));
            Assert.That(chestRoot.Q("reward-flight").Q("reward-gold-icon"), Is.Not.Null);
            float chestDeadline = Time.realtimeSinceStartup + 3f;
            while (chestRoot.Q<Button>("chest-reward-0")?.enabledInHierarchy != true &&
                Time.realtimeSinceStartup < chestDeadline) yield return null;
            var prize = chestRoot.Q<Button>("chest-reward-0");
            Assert.That(prize?.enabledInHierarchy, Is.True);
            Down(prize);
            Up(prize, prize.worldBound.center);
            Assert.That(route.Current.Resolved, Is.True);
            var chestAutosave = JsonUtility.FromJson<AdventureCheckpoint>(File.ReadAllText(savePath));
            Assert.That(chestAutosave.FinishVisit, Is.True);
            Assert.That(chestAutosave.Party.Gold, Is.EqualTo(goldAfterOpening));

            void ClickFacilityExit(VisualElement root)
            {
                Assert.That(root.Q("dock-route-signs"), Is.Null);
                var buttons = root.Q("town-return-sign").Query<Button>().ToList();
                Assert.That(buttons, Has.Count.EqualTo(1));
                ClickTownSign(root, buttons[0]);
            }

            Texture2D TownEmblem() => (Texture2D)Flow.Assembly.GetType("RaidPartyManager.Presentation.MiniatureInk")
                .GetMethod("Paint", PrivateStatic).Invoke(null, new object[] { art.NodeIcon(NodeKind.Town) });

            void ClickTownSign(VisualElement root, Button button)
            {
                Assert.That(button.Q<Image>("route-node-icon").image, Is.SameAs(TownEmblem()));
                Assert.That(button.tooltip, Is.EqualTo("点击返回城镇"));
                Assert.That(button.worldBound.center.x, Is.EqualTo(root.worldBound.center.x).Within(2), button.name);
                Assert.That(button.worldBound.center.y, Is.LessThan(root.worldBound.yMin + root.worldBound.height * .35f), button.name);
                Assert.That(root.panel.Pick(button.worldBound.center), Is.SameAs(button), button.name);
                Down(button);
                Up(button, button.worldBound.center);
            }

            void AssertTexture(string mesh, string expected)
            {
                var obj = GameObject.Find("Service theatre/" + mesh);
                Assert.That(obj, Is.Not.Null, mesh);
                var ink = new MaterialPropertyBlock();
                obj.GetComponent<MeshRenderer>().GetPropertyBlock(ink);
                Assert.That(ink.GetTexture("_MainTex").name, Is.EqualTo(expected), mesh);
            }
        }


        [UnityTest]
        public IEnumerator RoadstoneFallsBeforeSelectionAndShakesTheRenderedViewOnImpact()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            var root = Root<AdventureEventHub>();
            ConfirmFirstPair(root);
            float deadline = Time.realtimeSinceStartup + 8;
            while (GameObject.Find("Right stone signpost/Foot") == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            var foot = GameObject.Find("Right stone signpost/Foot").GetComponent<Renderer>();
            var deck = Object.FindAnyObjectByType<DockPlayhouse>().transform.Find("Half-round stage/Deck and joists").GetComponent<Renderer>();
            Assert.That(foot.bounds.min.y, Is.GreaterThan(deck.bounds.max.y + 1));
            Assert.That(root.Q<Button>("route-choice-0").enabledInHierarchy, Is.False);
            yield return WaitForRoadstone(root);
            Assert.That(foot.bounds.min.y, Is.EqualTo(deck.bounds.max.y).Within(.005f));

            var eye = Camera.main;
            var resting = eye.projectionMatrix;
            Matrix4x4 duringRender = resting;
            void Observe(Camera camera) { if (camera == eye) duringRender = eye.projectionMatrix; }
            void ObservePipeline(ScriptableRenderContext context, Camera camera) => Observe(camera);
            var originalTarget = eye.targetTexture;
            var target = RenderTexture.GetTemporary(eye.pixelWidth, eye.pixelHeight, 24);
            RenderPipelineManager.beginCameraRendering += ObservePipeline;
            Camera.onPreRender += Observe;
            try
            {
                eye.targetTexture = target;
                eye.Render();
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= ObservePipeline;
                Camera.onPreRender -= Observe;
                eye.targetTexture = originalTarget;
                RenderTexture.ReleaseTemporary(target);
            }
            Assert.That(duringRender, Is.Not.EqualTo(resting));
            Assert.That(eye.projectionMatrix, Is.EqualTo(resting));
        }

        [UnityTest]
        public IEnumerator HoveringTopBarEquipmentAcrossABattleNodeRebuildKeepsRoundOnePlayable()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            var map = Root<AdventureEventHub>();
            ConfirmFirstPair(map);
            run = CurrentRoute();
            var item = run.Party.AddEquipment(new EquipmentDefinition("hover-shield", "行军盾", new Stats(0, 1, 0, 0)));
            Press(map, "event-party-editor");
            Press(map, "back-party-editor");
            string tileName = "run-backpack-item-" + item.Id;

            VisualElement Hover(VisualElement root)
            {
                var tile = root.Q(tileName);
                Assert.That(tile, Is.Not.Null);
                using var enter = PointerEnterEvent.GetPooled(new Event
                    { type = EventType.MouseMove, mousePosition = tile.worldBound.center });
                Send(tile, enter);
                var tip = root.Q("equipment-tooltip");
                Assert.That(tip?.Q<Label>("equipment-tooltip-name")?.text, Is.EqualTo("行军盾"));
                return tip;
            }

            yield return WaitForRoadstone(map);
            var mapTip = Hover(map);
            Press(map, "route-choice-0");
            float limit = Time.realtimeSinceStartup + 12;
            while (SceneManager.GetActiveScene().name != "BattlePrototype" && Time.realtimeSinceStartup < limit)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("BattlePrototype"));
            var battle = Root<BattlePrototype>();
            while (!(battle.Q(tileName)?.worldBound.width > 0) && Time.realtimeSinceStartup < limit)
                yield return null;
            Assert.That(mapTip.panel, Is.Null);
            Assert.That(battle.Q<Label>("battle-phase")?.text, Is.EqualTo("入场"));

            var entranceTip = Hover(battle);
            while (battle.Q<Label>("battle-phase")?.text == "入场" && Time.realtimeSinceStartup < limit)
                yield return null;
            Assert.That(battle.Q<Label>("battle-phase")?.text, Is.EqualTo("第 1 回合"));
            Assert.That(entranceTip.panel, Is.Null);
            var roundTip = Hover(battle);
            var currentTile = battle.Q(tileName);
            using var leave = PointerLeaveEvent.GetPooled(new Event
                { type = EventType.MouseMove, mousePosition = currentTile.worldBound.max + Vector2.one });
            Send(currentTile, leave);
            Assert.That(roundTip.panel, Is.Null);
            Assert.That(battle.Q("equipment-tooltip"), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TenNodeRouteCanCompleteIncludingLootAndTheFinalBoss()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            ConfirmFirstPair(Root<AdventureEventHub>());
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            run = (AdventureRun)typeof(AdventureEventHub).GetField("run", Private).GetValue(hub);
            var mapArt = (AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub);
            Assert.That(run.IsInspection, Is.False);
            AddTestWeapons(forFullRoute: true);
            bool tookRightBranch = false, checkedLeftTurn = false;
            bool sawPact = false;
            for (int visit = 1; visit <= DockRoute.Stages + 1; visit++)
            {
                var previousVisit = run.Current;
                int stage = run.Stage + (previousVisit == null || previousVisit.Kind == NodeKind.Town ? 0 : 1);
                var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
                var map = root.Q("dock-route-signs");
                Assert.That(root.Q("dock-route"), Is.Null);
                Assert.That(map, Is.Not.Null);
                yield return WaitForShow();
                yield return null;
                var choices = map.Query<Button>().ToList();
                var kinds = previousVisit == null ? run.RouteOptions : run.FollowingOptions;
                Assert.That(choices, Has.Count.EqualTo(kinds.Count));
                for (int i = 0; i < choices.Count; i++)
                {
                    var stop = (RouteStop)choices[i].userData;
                    Assert.That(choices[i].text, Is.Empty);
                    Assert.That(choices[i].Q<Label>(), Is.Null);
                    string caption = (string)Flow.GetMethod("NodeName", PrivateStatic).Invoke(null, new object[] { kinds[i] });
                    Assert.That(choices[i].tooltip, Is.EqualTo((choices.Count > 1 && i == 0 ? "向左 · " : "向右 · ") + caption));
                    Assert.That(stop.Number, Is.EqualTo(stage));
                    Assert.That(stop.Kind, Is.EqualTo(kinds[i]));
                    string direction = choices.Count > 1 && i == 0 ? "Left arrow" : "Right arrow";
                    string arrowPath = (direction == "Left arrow" ? "Left" : "Right") + " stone signpost/" + direction;
                    float visibleBy = Time.realtimeSinceStartup + 3f;
                    while ((GameObject.Find(arrowPath) == null || !choices[i].enabledSelf) && Time.realtimeSinceStartup < visibleBy) yield return null;
                    var arrow = GameObject.Find(arrowPath);
                    Assert.That(arrow, Is.Not.Null);
                    var foot = arrow.transform.parent.Find("Foot").GetComponent<Renderer>().bounds;
                    var deck = Object.FindAnyObjectByType<DockPlayhouse>().transform
                        .Find("Half-round stage/Deck and joists").GetComponent<Renderer>().bounds;
                    Assert.That(foot.min.y, Is.EqualTo(deck.max.y).Within(.005f));
                    Assert.That(foot.min.z - deck.min.z, Is.InRange(0f, foot.size.z));
                    var ink = new MaterialPropertyBlock();
                    arrow.transform.Find("Route emblem").GetComponent<MeshRenderer>().GetPropertyBlock(ink);
                    Assert.That(ink.GetTexture("_MainTex"), Is.SameAs(mapArt.NodeIcon(stop.Kind.Value)));
                    Assert.That(choices[i].Q("sign-rope"), Is.Null);
                    Assert.That(root.panel.Pick(choices[i].worldBound.center), Is.SameAs(choices[i]));
                }
                if (choices.Count == 2)
                {
                    Assert.That(choices[0].worldBound.center.x, Is.LessThan(choices[1].worldBound.center.x));
                }
                int choiceIndex = choices.Count == 2 && !tookRightBranch ? 1 : 0;
                tookRightBranch |= choiceIndex == 1;
                var selected = (RouteStop)choices[choiceIndex].userData;
                var seat = Camera.main.transform.position;
                var sign = choices[choiceIndex];
                Assert.That(root.panel.Pick(sign.worldBound.center), Is.SameAs(sign));
                Down(sign);
                Up(sign, sign.worldBound.center);
                float selectionDeadline = Time.realtimeSinceStartup + 3f;
                while (run.Current == previousVisit && Time.realtimeSinceStartup < selectionDeadline) yield return null;
                var kind = run.Current.Kind;
                Assert.That(kind, Is.EqualTo(selected.Kind));
                if (previousVisit?.Kind == NodeKind.Town)
                {
                    Assert.That(sawPact, Is.False);
                    Assert.That(run.Current.Event, Is.EqualTo(AdventureEventKind.TidePact));
                    sawPact = true;
                }
                bool left = choices.Count == 2 && choiceIndex == 0;
                if (stage == 1 || left && !checkedLeftTurn)
                {
                    checkedLeftTurn |= left;
                    float deadline = Time.realtimeSinceStartup + 6;
                    var turning = default(GameObject);
                    while (turning == null && Time.realtimeSinceStartup < deadline)
                    {
                        yield return null;
                        turning = GameObject.Find("Travelling backcloth");
                        if (turning != null && Mathf.Abs(turning.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_Roll")) < .1f)
                            turning = null;
                    }
                    Assert.That(turning, Is.Not.Null, "The first battle should arrive on the same stage.");
                    var cloth = turning.GetComponent<MeshRenderer>().sharedMaterial;
                    Assert.That(cloth.GetTexture("_MainTex"), Is.Not.Null);
                    Assert.That(cloth.GetTexture("_NextTex"), Is.Not.Null);
                    Assert.That(Vector3.Distance(Camera.main.transform.position, seat), Is.LessThan(.001f));
                    var shaft = GameObject.Find("Semicircular deck shaft").transform;
                    Assert.That(shaft.forward, Is.EqualTo(Vector3.forward));
                    Assert.That(left ? -shaft.right.y : shaft.right.y, Is.GreaterThan(0), "The chosen side should rise.");
                    var foldingSign = GameObject.Find((left ? "Left" : "Right") + " stone signpost");
                    Assert.That(foldingSign, Is.Not.Null);
                    Assert.That(foldingSign.transform.IsChildOf(shaft), Is.True);
                    Assert.That(foldingSign.transform.parent.name, Is.EqualTo("Roadstone hinge"));
                    Assert.That(Vector3.Angle(foldingSign.transform.parent.up, shaft.up), Is.GreaterThan(85));
                    Assert.That(Vector3.Dot(shaft.Find("Reverse face").up, shaft.up), Is.LessThan(-.999f));
                    var floorBounds = Object.FindAnyObjectByType<DockPlayhouse>().transform.Find(
                        "Half-round stage/Deck and joists").GetComponent<Renderer>().bounds;
                    Assert.That(shaft.position.x, Is.EqualTo(floorBounds.center.x).Within(.001f));
                    Assert.That(shaft.position.z, Is.EqualTo(floorBounds.min.z).Within(.001f));
                }
                if (run.AtRecruitmentWheel)
                {
                    yield return WaitScene("DockShop");
                    float readyBy = Time.realtimeSinceStartup + 5;
                    root = Root<DockShop>();
                    while (root.Q("leave-wheel-event") == null && Time.realtimeSinceStartup < readyBy) yield return null;
                    Press(root, "leave-wheel-event");
                    yield return WaitScene("EventSelect");
                }
                else if (kind == NodeKind.Event)
                {
                    yield return WaitForShow();
                    root = Root<AdventureEventHub>();
                    Assert.That(root.Q("dock-route-signs"), Is.Null);
                    Assert.That(root.Q("event-window"), Is.Not.Null);
                    Assert.That(root.Q("close-event"), Is.Null);
                    Press(root, run.Current.Event == AdventureEventKind.LockedChest ? "chest-skip" : "decline-event");
                }
                else if (kind == NodeKind.TreasureChest)
                {
                    Assert.That(choices, Has.Count.EqualTo(1));
                    Assert.That(stage, Is.InRange(3, 8));
                    yield return WaitForShow();
                    root = Root<AdventureEventHub>();
                    var window = root.Q("event-window");
                    Assert.That(window.Q("event-panel"), Is.Null);
                    var chest = GameObject.Find("Harbour treasure chest").GetComponent<MeshRenderer>();
                    var ink = new MaterialPropertyBlock();
                    chest.GetPropertyBlock(ink);
                    Assert.That(ink.GetTexture("_MainTex").name,Is.EqualTo("HarbourChest-Closed"));
                    Assert.That(window.Q("chest-reward-0"), Is.Null);
                    var latch = window.Q<Button>("open-treasure-chest");
                    yield return null;
                    Down(latch); Up(latch,latch.worldBound.center);
                    Assert.That(window.Q("chest-reward-0"), Is.Null);
                    float openingDeadline = Time.realtimeSinceStartup + 3f;
                    while (window.Q("chest-reward-0")?.enabledInHierarchy != true && Time.realtimeSinceStartup < openingDeadline)
                        yield return null;
                    chest.GetPropertyBlock(ink);
                    Assert.That(ink.GetTexture("_MainTex").name, Is.EqualTo("HarbourChest-Open"));
                    Assert.That(window.Q("dock-route-signs"), Is.Null);
                    Assert.That(window.Query<Button>().ToList().Count(button => button.name?.StartsWith("chest-reward-") == true),
                        Is.EqualTo(3));
                    yield return null;
                    int items = run.Party.Inventory.Count + run.Party.SkillBooks.Count;
                    var origin = window.Q("chest-reward-1").Q<Image>().worldBound.center;
                    var prize = window.Q<Button>("chest-reward-1");
                    Assert.That(prize.Q("sign-rope"),Is.Null);
                    Down(prize); Up(prize,prize.worldBound.center);
                    Assert.That(run.Party.Inventory.Count + run.Party.SkillBooks.Count, Is.EqualTo(items + 1));
                    Assert.That(window.Q("chest-reward-0"), Is.Null);
                    var rewardTile = root.Q("run-backpack-items").Children().Last();
                    Assert.That(rewardTile.name, Is.EqualTo("run-backpack-item-" + run.Party.BackpackItems.Last().Id));
                    Assert.That(rewardTile.style.opacity.value, Is.Zero);
                    var flight = root.Q("reward-flight");
                    bool movedTowardBackpack = false;
                    float flightDeadline = Time.realtimeSinceStartup + 2f;
                    while (flight.panel != null && Time.realtimeSinceStartup < flightDeadline)
                    {
                        yield return null;
                        if (flight.panel != null && flight.resolvedStyle.opacity > 0.3f)
                        {
                            var destination = rewardTile.worldBound.center;
                            Assert.That(flight.worldBound.center.y, Is.GreaterThanOrEqualTo(destination.y - 1f));
                            movedTowardBackpack |= Vector2.Distance(flight.worldBound.center, destination) <
                                Vector2.Distance(origin, destination) * 0.8f;
                        }
                    }
                    Assert.That(movedTowardBackpack, Is.True);
                    Assert.That(rewardTile.style.opacity.value, Is.EqualTo(1));
                    Assert.That(window.Q("finish-event"), Is.Null);
                }
                else if (kind == NodeKind.Camp)
                {
                    yield return WaitScene("Camp");
                    Assert.That(Root<CampPrototype>().Q("return-event-select"), Is.Null);
                }
                else if (kind == NodeKind.Town)
                {
                    yield return WaitScene("Town");
                    Assert.That(Root<DockTown>().Q("return-event-select"), Is.Null);
                }
                else
                {
                    yield return WaitScene("BattlePrototype"); FastBattle();
                    if (sawPact)
                        Assert.That(run.Current.Battle.Enemies.Sum(enemy => enemy.Character.PositionSlots), Is.EqualTo(Rules.Positions));
                    var battleScene = Object.FindAnyObjectByType<BattlePrototype>();
                    var room = (ScriptableObject)typeof(BattlePrototype).GetField("bossRoom", Private).GetValue(battleScene);
                    if (kind == NodeKind.Boss)
                        Assert.That(room?.name, Is.EqualTo(run.Current.Battle.Enemies.First(e => e.Character.Rank == EnemyRank.Boss).Character.Id));
                    else
                        Assert.That(room, Is.Null);
                    Assert.That(Root<BattlePrototype>().Q("start"), Is.Null);
                    yield return WaitSettlement();
                    Assert.That(run.Failed, Is.False);
                    var battle = Root<BattlePrototype>();
                    var chart = battle.Q("floor-rating-chart");
                    if (kind == NodeKind.Boss)
                    {
                        Assert.That(chart, Is.Not.Null);
                        Assert.That(run.FloorBattles.Last().Kind, Is.EqualTo(NodeKind.Boss));
                        Assert.That(run.FloorBattles.Count, Is.GreaterThan(1));
                        var selector = chart.Q<DropdownField>("floor-rating-series");
                        Assert.That(selector, Is.Not.Null);
                        AssertSeries(null);
                        string member = run.FloorBattles[0].Members[0].UnitId;
                        selector.value = member;
                        AssertSeries(member);
                        selector.value = string.Empty;

                        void AssertSeries(string id)
                        {
                            var scores = run.FloorBattles.Select(fight => fight.ScoreFor(id)).ToArray();
                            for (int i = 0; i < scores.Length; i++)
                                Assert.That(chart.Q<Label>("floor-rating-point-" + i).text,
                                    Is.EqualTo(scores[i] is int value ? (value / 10m).ToString("0.0") : "—"));
                            var mean = BattleRating.AverageTenths(scores).Value;
                            Assert.That(chart.Q<Label>("floor-rating-average").text, Does.EndWith((mean / 10m).ToString("0.0")));
                        }
                    }
                    else Assert.That(chart, Is.Null);
                    if (stage == 1)
                    {
                        yield return null;
                        var gear = battle.Q<Button>("open-settings");
                        Assert.That(gear.enabledInHierarchy, Is.True);
                        Assert.That(gear.worldBound.yMax, Is.LessThanOrEqualTo(battle.Q("victory-rewards").worldBound.yMin));
                        Press(battle, "open-settings");
                        Assert.That(battle.Q<Button>("claim-route-loot-0").enabledInHierarchy, Is.False);
                        Press(battle, "close-settings");

                        RemoveTestWeapons();
                        int pendingGold = run.Current.Battle.Reward.Gold;
                        var pendingChoices = run.Current.Rewards.Select(item => item.Id).ToArray();
                        yield return OpenMenuWithLegacyProgress(run);
                        ResetAdventureFlow();
                        Press(Root<PrototypeSceneMenu>(), "open-route");
                        yield return WaitScene("BattlePrototype");
                        battle = Root<BattlePrototype>();
                        run = CurrentBattleRoute();
                        Assert.That(battle.Q("victory-rewards"), Is.Not.Null);
                        Assert.That(run.Current.Battle.Reward.Gold, Is.EqualTo(pendingGold));
                        Assert.That(run.Current.Rewards.Select(item => item.Id), Is.EqualTo(pendingChoices));
                    }
                    int gold = run.Party.Gold;
                    int itemCount = run.Party.Inventory.Count + run.Party.SkillBooks.Count;
                    if (kind is NodeKind.EliteBattle or NodeKind.Boss)
                        Assert.That(battle.Q<Button>("claim-route-loot-1"), Is.Not.Null);
                    Press(battle, "claim-route-loot-0");
                    Assert.That(battle.Q("claim-route-loot-1"), Is.Null);
                    Assert.That(run.Party.Inventory.Count + run.Party.SkillBooks.Count, Is.EqualTo(itemCount + 1));
                    Assert.That(run.Party.Gold, Is.EqualTo(gold));
                    Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("BattlePrototype"));
                    ClaimBonusLoot(battle);
                    if (stage == 1)
                    {
                        int unclaimedGold = run.Current.Battle.Reward.Gold;
                        var ratings = run.Current.Battle.Ratings.ToArray();
                        int itemsAfterClaim = run.Party.Inventory.Count + run.Party.SkillBooks.Count;
                        yield return OpenMenuWithLegacyProgress(run);
                        ResetAdventureFlow();
                        Press(Root<PrototypeSceneMenu>(), "open-route");
                        yield return WaitScene("BattlePrototype");
                        battle = Root<BattlePrototype>();
                        run = CurrentBattleRoute();
                        Assert.That(run.Party.Gold, Is.EqualTo(gold));
                        Assert.That(run.Party.Inventory.Count + run.Party.SkillBooks.Count, Is.EqualTo(itemsAfterClaim));
                        Assert.That(run.Current.Battle.Reward.Gold, Is.EqualTo(unclaimedGold));
                        Assert.That(run.Current.Battle.Ratings, Is.EqualTo(ratings));
                        foreach (var rating in ratings)
                            Assert.That(battle.Q<Button>("battle-rating-" + rating.UnitId), Is.Not.Null, rating.Name);
                        Assert.That(battle.Q("victory-rewards"), Is.Not.Null);
                        Assert.That(battle.Q("claim-route-loot-0"), Is.Null);
                        Assert.That(battle.Q("claim-gold"), Is.Not.Null);
                        AddTestWeapons(forFullRoute: true);
                    }
                    Press(battle, "claim-gold");
                    Assert.That(run.Party.Gold, Is.GreaterThan(gold));
                }
                if (kind is NodeKind.NormalBattle or NodeKind.EliteBattle or NodeKind.Boss)
                    yield return WaitScene("EventSelect");
                else
                {
                    var currentPanel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
                    float untilSigns = Time.realtimeSinceStartup + 6;
                    while (currentPanel.Q("dock-route-signs") == null && Time.realtimeSinceStartup < untilSigns)
                        yield return null;
                    Assert.That(currentPanel.Q("dock-route-signs"), Is.Not.Null, kind.ToString());
                }
                if (stage < DockRoute.Stages)
                    Assert.That((run.RouteDestination ?? run.RouteCurrent).Lane, Is.EqualTo(selected.Lane));
            }
            Assert.That(sawPact, Is.True);
            Assert.That(tookRightBranch && checkedLeftTurn, Is.True, "Both choices should be exercised on the route.");
            Assert.That(run.CompletedNodes, Is.EqualTo(DockRoute.Stages + 1));
            Assert.That(run.InGraveyard && run.Floor == 2, Is.True);
            Assert.That(run.FloorBattles, Is.Empty);
            Assert.That(run.Stage, Is.EqualTo(1));
            int dayAtGate = run.Party.Day;
            RemoveTestWeapons();
            int finalGold = run.Party.Gold;
            var rewardIds = run.Party.Inventory.Concat(run.Party.SkillBooks).Select(item => item.Id).ToArray();
            var backpackOrder = run.Party.BackpackItems.Select(item => item.Id).ToArray();
            SaveAndExit(Root<AdventureEventHub>());
            yield return WaitScene("MainMenu");
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            run = CurrentRoute();
            Assert.That(run.CompletedNodes, Is.EqualTo(DockRoute.Stages + 1));
            Assert.That(run.Floor, Is.EqualTo(2));
            Assert.That(run.Party.Day, Is.EqualTo(dayAtGate));
            Assert.That(run.Party.Gold, Is.EqualTo(finalGold));
            Assert.That(run.Party.Inventory.Concat(run.Party.SkillBooks).Select(item => item.Id), Is.EquivalentTo(rewardIds));
            Assert.That(run.Party.BackpackItems.Select(item => item.Id), Is.EqualTo(backpackOrder));
            var newFloor = Root<AdventureEventHub>().Q("dock-route-signs");
            Assert.That(newFloor.Q("route-next-floor"), Is.Null);
            Assert.That(newFloor.Q<Label>("route-region").text, Does.Contain("低语墓园"));
            Assert.That(GameObject.Find("Cemetery gate"), Is.Not.Null);
            Assert.That(run.RouteCurrent.Number, Is.Zero);
            Assert.That(run.Party.ContractsEnabled, Is.False);
            Assert.That(run.Party.CanAdvanceDay, Is.True);
            AddTestWeapons(forFullRoute: true);
            yield return WaitForRoadstone(newFloor);
            Press(newFloor, "route-choice-0");
            yield return WaitScene("WhisperingGraveyard");
            Assert.That(run.Party.Day, Is.EqualTo(dayAtGate + 1));
            Assert.That(run.Current.Battle.Enemies.All(e => e.Character.EnemyBehavior != null), Is.True);
            FastBattle();
            yield return WaitSettlement();
            RemoveTestWeapons();
            yield return OpenMenuWithLegacyProgress(run);
            ResetAdventureFlow();
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("WhisperingGraveyard");
            var graveBattle = Root<BattlePrototype>();
            run = CurrentBattleRoute();
            Assert.That(run.Floor, Is.EqualTo(2));
            Assert.That(run.Party.Day, Is.EqualTo(dayAtGate + 1));
            Assert.That(graveBattle.Q("victory-rewards"), Is.Not.Null);
            Press(graveBattle, "claim-route-loot-0");
            ClaimBonusLoot(graveBattle);
            Press(graveBattle, "claim-gold");
            yield return WaitScene("EventSelect");
            Assert.That(run.Stage, Is.EqualTo(2));

            var routeRoot = Root<AdventureEventHub>();
            Press(routeRoot, "open-settings");
            Press(routeRoot.Q("run-settings"), "reset-adventure");
            ConfirmFirstPair(routeRoot);
            var resetRun = (AdventureRun)typeof(AdventureEventHub).GetField("run", Private)
                .GetValue(Object.FindAnyObjectByType<AdventureEventHub>());
            Assert.That(resetRun.Floor, Is.EqualTo(1));
            Assert.That(resetRun.CompletedNodes, Is.Zero);
            Assert.That(routeRoot.Q("run-settings"), Is.Null);
            Assert.That(routeRoot.Q("dock-route-signs").Q("route-choice-0"), Is.Not.Null);
        }

        private IEnumerator OpenMenuWithLegacyProgress(AdventureRun run)
        {
            File.WriteAllText(savePath, JsonUtility.ToJson(run.CaptureProgressCheckpoint()));
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
        }

        [UnityTest]
        public IEnumerator NineEquipmentSlotsAndBothSkillSlotsAreVisibleAndPickableInFormation()
        {
            yield return OpenMenu();
            var hub = Object.FindAnyObjectByType<AdventureEventHub>();
            var content = ((AdventureContentAsset)typeof(AdventureEventHub).GetField("assets", Private).GetValue(hub)).Encounter;
            var singer = content.CharacterCatalog.Single(c => c.Id == "Chant");
            var party = new PartyRun(new[] { new PartyMemberStart("singer", singer, 1, singer.BaseStats.Health) },
                System.Array.Empty<EquipmentDefinition>());
            var saved = new AdventureRun(party, content.CharacterCatalog, content.StartingEquipment, false).CheckpointForExit();
            var member = saved.Party.Members.Single();
            member.Super = true;
            member.SuperHealth = member.Health;
            member.Trait = member.SecondTrait = PlayerTrait.Warehouse;
            member.EmployeeAttributes.PlayingTime = 5;
            member.Slots = new string[9];
            File.WriteAllText(savePath, JsonUtility.ToJson(saved));
            ResetAdventureFlow();
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press(Root<PrototypeSceneMenu>(), "open-route");
            yield return WaitScene("EventSelect");
            var root = Root<AdventureEventHub>();
            Press(root, "event-party-editor");
            Press(root, "edit-member-singer");
            yield return null;

            var profile = root.Q("character-profile");
            var gear = Enumerable.Range(0, 9).Select(i => root.Q("edit-slot-" + i)).ToArray();
            var skills = Enumerable.Range(0, 2).Select(i => root.Q("skill-slot-" + i)).ToArray();
            Assert.That(gear[0].worldBound.yMin, Is.EqualTo(skills[0].worldBound.yMin).Within(1f));
            Assert.That(gear.Max(slot => slot.worldBound.xMax), Is.LessThan(skills.Min(slot => slot.worldBound.xMin)));
            foreach (var column in new[] { gear, skills })
            {
                float previousBottom = profile.worldBound.yMin;
                foreach (var slot in column)
                {
                    Assert.That(slot.worldBound.yMin, Is.GreaterThan(previousBottom));
                    Assert.That(slot.worldBound.yMax, Is.LessThanOrEqualTo(profile.worldBound.yMax));
                    Assert.That(root.panel.Pick(slot.worldBound.center), Is.SameAs(slot));
                    previousBottom = slot.worldBound.yMax;
                }
            }
        }

        private static void ClaimBonusLoot(VisualElement battle)
        {
            foreach (string button in battle.Q("victory-rewards").Query<Button>().ToList()
                .Where(view => view.name?.StartsWith("claim-loot-") == true).Select(view => view.name).ToArray())
                Press(battle, button);
        }

        private static AdventureRun CurrentBattleRoute() => (AdventureRun)typeof(BattlePrototype).GetField("adventure", Private)
            .GetValue(Object.FindAnyObjectByType<BattlePrototype>());

        private void RemoveTestWeapons()
        {
            foreach (var member in run.Party.Members)
                Assert.That(run.Party.TryEquip(member.Id, 0, null), Is.True);
            var testWeapons = run.Party.Inventory.Where(item => item.Definition.Id == "test-power")
                .Select(item => item.Id).ToArray();
            Assert.That(run.Party.TryConsumeItems(testWeapons), Is.True);
        }

        private void AddTestWeapons(bool forFullRoute = false)
        {
            // A route test must reach the next map even with two wounded starters facing a full formation.
            var stats = forFullRoute ? new Stats(100, 100, 100, 0) : new Stats(100, 0, 0, 0);
            foreach (var member in run.Party.Members)
                run.Party.TryEquip(member.Id, 0, run.Party.AddEquipment(new EquipmentDefinition("test-power", "测试武器", stats)).Id);
            if (forFullRoute) run.Party.Rest(1);
        }

        [UnityTest]
        public IEnumerator LoadingAnAdventureBattlePreservesWoundsAndCampRestHealsOnlyOnce()
        {
            yield return OpenMenu();
            var enemyDefinition = new CharacterDefinition("durable", "test", Profession.Warrior, Personality.Stoic,
                new Stats(1, 999, 999, 9999), 10,
                new ActionDefinition("basic", "test", ActionKind.Attack, TargetRule.FrontEnemy, 0));
            var enemy = new Combatant("durable", enemyDefinition, Side.Enemy, 1, enemyDefinition.BaseStats, 9999);
            var request = run.Party.BeginBattle(new[] { enemy }, 10, null);
            var wounded = request.Combatants.First(u => u.Side == Side.Party && u.Health > 1);
            int health = wounded.Health - 1;
            var finalHealth = request.Combatants.ToDictionary(u => u.Id, u => u.Id == wounded.Id ? health : u.Health);
            var result = new BattleResult(request.Id, BattleOutcome.Timeout, finalHealth, System.Array.Empty<BattleEvent>());
            Assert.That(run.Party.TrySettle(result, out _), Is.True);
            Press(Root<AdventureEventHub>(), "inspect-node-NormalBattle"); yield return WaitScene("BattlePrototype");
            Assert.That(run.Party.Members.Single(m => m.Id == wounded.Id).Health, Is.EqualTo(health),
                "Entering a route battle must not use the rehearsal's full-health reset.");
            Press(Root<BattlePrototype>(), "open-settings");
            Press(Root<BattlePrototype>(), "return-main-menu"); yield return WaitScene("MainMenu");
            yield return OpenInspectionHub();
            Press(Root<AdventureEventHub>(), "finish-event");
            yield return WaitForEventExit(Root<AdventureEventHub>());
            Press(Root<AdventureEventHub>(), "inspect-node-Camp"); yield return WaitScene("Camp");
            Press(Root<CampPrototype>(), "camp-rest");
            Assert.That(run.Party.Members.Single(m => m.Id == wounded.Id).Health, Is.GreaterThan(health));
            Assert.That(Root<CampPrototype>().Q<Button>("camp-rest").enabledInHierarchy, Is.False);
        }

        private static void FastBattle() => typeof(BattlePrototype).GetField("attackAnimationTimeScale", Private)
            .SetValue(Object.FindAnyObjectByType<BattlePrototype>(), 0.05f);

        private static IEnumerator WaitSettlement()
        {
            float deadline = Time.realtimeSinceStartup + 25;
            while (Root<BattlePrototype>().Q<Label>("battle-phase")?.text != "战斗结算" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Root<BattlePrototype>().Q<Label>("battle-phase").text, Is.EqualTo("战斗结算"));
        }

        private static VisualElement Root<T>() where T : MonoBehaviour =>
            Object.FindAnyObjectByType<T>().GetComponent<UIDocument>().rootVisualElement;

        private static IEnumerator WaitForEventExit(VisualElement root)
        {
            float until = Time.realtimeSinceStartup + 4;
            while (root.panel != null && root.Q("event-window") != null && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(root.panel == null || root.Q("event-window") == null);
        }

        [UnityTest]
        public IEnumerator DockChangesSceneryBehindOnePairOfTravellers()
        {
            yield return OpenMenu();
            var map = Root<AdventureEventHub>();
            Press(map, "inspect-event-FoundCoins");
            var house = Object.FindAnyObjectByType<DockPlayhouse>();
            Assert.That(house, Is.Not.Null);
            var camera = Camera.main;
            var seat = camera.transform.position;
            var lens = camera.projectionMatrix;
            var opening = house.transform.Find("Half-round stage/Backcloth opening");
            var rear = camera.WorldToViewportPoint(opening.position);
            foreach (string part in new[] { "Port gallery", "Starboard gallery", "Fly loft" })
            {
                var bounds = house.transform.Find("Half-round stage/" + part).GetComponent<MeshRenderer>().bounds;
                Assert.That(bounds.size.z, Is.GreaterThan(8), part);
                Assert.That(bounds.min.z, Is.LessThan(0), part);
                Assert.That(bounds.max.z, Is.EqualTo(opening.position.z).Within(.21f), part);
            }
            void AssertSightline(Transform service)
            {
                camera = Camera.main;
                Assert.That(Vector3.Distance(camera.transform.position, seat), Is.LessThan(.001f));
                Assert.That(Quaternion.Angle(camera.transform.rotation, Quaternion.identity), Is.LessThan(.01f));
                Assert.That(camera.projectionMatrix, Is.EqualTo(lens));
                Assert.That(Vector3.Distance(camera.WorldToViewportPoint(opening.position), rear), Is.LessThan(.001f));
                var floor = service.Find("Stage floor").GetComponent<Renderer>().bounds;
                var boards = house.transform.Find("Half-round stage/Deck and joists").GetComponent<Renderer>().bounds;
                Assert.That(floor.min.z, Is.EqualTo(boards.min.z).Within(.0002f));
                Assert.That(floor.max.z, Is.EqualTo(opening.position.z).Within(.0002f));
                Assert.That(floor.center.y - boards.max.y, Is.EqualTo(.001f).Within(.0002f));
            }
            AssertSightline(Object.FindAnyObjectByType<AdventureEventHub>().transform.Find("Service theatre"));
            var right = house.transform.Find("Curtain R").GetComponent<MeshRenderer>();
            var left = house.transform.Find("Curtain L").GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            float Travel(MeshRenderer r) { r.GetPropertyBlock(block); return block.GetFloat("_Travel"); }
            Assert.That(Travel(right), Is.Zero);
            var stalls = house.transform.Find("Stalls");
            Assert.That(stalls.childCount, Is.EqualTo(2));
            var chair = stalls.GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.That(chair.bounds.size.z, Is.GreaterThan(.4f));
            bool intermediate = false;
            float expiry = Time.realtimeSinceStartup + 4;
            while (Travel(right) < 1 && Time.realtimeSinceStartup < expiry)
            {
                intermediate |= Travel(right) > .05f && Travel(right) < .95f;
                Assert.That(Travel(left), Is.EqualTo(Travel(right)));
                yield return null;
            }
            Assert.That(intermediate, Is.True);
            Assert.That(Travel(right), Is.EqualTo(1));
            Press(map, "close-event");
            Assert.That(map.Q("event-window"), Is.Not.Null);
            bool closing = false;
            while (house.gameObject.activeSelf && Time.realtimeSinceStartup < expiry)
            {
                closing |= Travel(right) > .05f && Travel(right) < .95f;
                Assert.That(map.Q("adventure-screen").style.display.value, Is.EqualTo(DisplayStyle.None));
                yield return null;
            }
            Assert.That(closing, Is.True);
            Assert.That(Travel(right), Is.Zero);
            yield return WaitForEventExit(map);
            yield return OpenShopFromInspection();
            Assert.That(Object.FindAnyObjectByType<DockPlayhouse>(), Is.SameAs(house));
            Assert.That(GameObject.Find("Shop route sign return-event-select/Carved plank"), Is.Not.Null);
            AssertSightline(Object.FindAnyObjectByType<DockShop>().transform.Find("Service theatre"));
        }

        private static IEnumerator OpenShopFromInspection()
        {
            var hub = Root<AdventureEventHub>();
            Assert.That(hub.Q("inspect-node-Shop"), Is.Null);
            Press(hub, "inspect-node-Town");
            yield return WaitScene("Town");
            Press(Root<DockTown>(), "town-service-Shop");
            yield return WaitScene("DockShop");
        }

        private static IEnumerator WaitForRoadstone(VisualElement root, string container = "dock-route-signs")
        {
            float deadline = Time.realtimeSinceStartup + 12;
            while (root.Q(container)?.Q<Button>()?.enabledInHierarchy != true && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(root.Q(container)?.Q<Button>()?.enabledInHierarchy, Is.True);
        }

        private static IEnumerator WaitForShow()
        {
            var property = typeof(DockPlayhouse).GetProperty("Moving", PrivateStatic);
            float until = Time.realtimeSinceStartup + 9;
            yield return null;
            while ((bool)property.GetValue(null) && Time.realtimeSinceStartup < until) yield return null;
            Assert.That((bool)property.GetValue(null), Is.False, "The change of scenery must release the stage.");
        }

        private static IEnumerator WaitScene(string name)
        {
            float deadline = Time.realtimeSinceStartup + 6;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null; yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
            if (Flow.GetProperty("OnRoute", PrivateStatic).GetValue(null) is true) yield return WaitForShow();
            if (name is "TalentMarket" or "DockShop" or "Camp")
            {
                var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
                if (root.Q("town-return-sign") != null) yield return WaitForRoadstone(root, "town-return-sign");
            }
        }

        private static void AssertNoVisibleTiers(VisualElement root) => Assert.That(root.Query<Label>().ToList()
            .Any(l => Regex.IsMatch(l.text ?? "", @"\bT[0-3]\b")), Is.False);

        private static void Press(VisualElement root, string name)
        {
            var button = root.Q<Button>(name); Assert.That(button, Is.Not.Null, name);
            Assert.That(button.enabledInHierarchy, Is.True, name);
            using var evt = NavigationSubmitEvent.GetPooled(); Send(button, evt);
        }

        private static void Down(VisualElement element)
        {
            using var evt = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 0, mousePosition = element.worldBound.center });
            Send(element, evt);
        }

        private static void Up(VisualElement root, Vector2 point)
        {
            using var evt = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, button = 0, mousePosition = point }); Send(root, evt);
        }

        private static void Send(VisualElement element, EventBase evt) { evt.target = element; element.SendEvent(evt); }
    }
}
