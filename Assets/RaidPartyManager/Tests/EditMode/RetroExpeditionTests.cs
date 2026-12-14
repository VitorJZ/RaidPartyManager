using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEditor;
using static RaidPartyManager.Run.AdventureEventKind;
using static RaidPartyManager.Run.NodeKind;

namespace RaidPartyManager.Tests
{
    public sealed class RetroExpeditionTests
    {
        private EncounterData dock;
        private EquipmentDefinition[] catalogue;

        private static EncounterData Chapter(string name) =>
            AssetDatabase.LoadAssetAtPath<EncounterAsset>($"Assets/RaidPartyManager/PrototypeData/{name}Encounter.asset")
                .ToData(retro: true);

        [OneTimeSetUp]
        public void Load()
        {
            dock = Chapter("Roadside");
            catalogue = dock.StartingEquipment.Concat(dock.SkillBooks)
                .GroupBy(item => item.Id).Select(g => g.First()).ToArray();
        }

        private AdventureRun Create(bool inspect = false, int seed = 17, int gold = 100)
        {
            var crew = dock.Party.Select(u => new PartyMemberStart(u.Id, u.Character, u.Position, u.Stats.Health - 2));
            var party = new PartyRun(crew, RetroBalance.Additions.Where(g => g.Tier is 2 or 3).Take(3), contractsEnabled: false);
            if (gold > 0) party.AddGold(gold);
            return new AdventureRun(party, dock.CharacterCatalog, catalogue, inspect, new Random(seed), retro: true);
        }

        private AdventureRun Restore(AdventureCheckpoint save) => AdventureRun.RestoreCheckpoint(
            UnityEngine.JsonUtility.FromJson<AdventureCheckpoint>(UnityEngine.JsonUtility.ToJson(save)),
            dock.CharacterCatalog, catalogue, contractsEnabled: false, retro: true);

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void RoutesGiveAnEarlyDecisionAndSpaceToRegroup(int floor)
        {
            var random = new Random(1729);
            var layouts = new HashSet<string>();
            for (int trial = 0; trial < 300; trial++)
            {
                var route = new DockRoute(random, retroFloor: floor);
                var nodes = route.Nodes;
                Assert.That(nodes.Count, Is.EqualTo(10));
                Assert.That(nodes[0].Kind, Is.EqualTo(NormalBattle));
                Assert.That(route.Options(2, 0, 0, random), Is.EqualTo(new[] { NormalBattle, Event }));
                Assert.That(nodes[9].Kind, Is.EqualTo(Boss));
                var town = nodes.Single(n => n.Kind == Town);
                Assert.That(town.Number, Is.InRange(2 + floor, floor == 1 ? 5 : 6));
                Assert.That(town.IsFork, Is.EqualTo(floor != 1));
                Assert.That(nodes.Single(n => n.Kind == EliteBattle).Number, Is.GreaterThan(town.Number));
                Assert.That(nodes.Count(n => n.Kind == TreasureChest), Is.EqualTo(1));
                Assert.That(nodes.Count(n => n.Kind == Camp), Is.EqualTo(2));
                Assert.That(nodes.Any(n => n.Number >= 8 && n.Kind == Camp), Is.True);
                bool previousForced = false;
                foreach (var node in nodes)
                {
                    bool forced = node.Kind is NormalBattle or EliteBattle or Boss &&
                        node.Alternative is null or NormalBattle or EliteBattle;
                    Assert.IsFalse(previousForced && forced, $"floor {floor}, trial {trial}, stop {node.Number}");
                    previousForced = forced;
                }
                layouts.Add(string.Join("/", nodes.Select(n => n.Kind)));
            }
            Assert.That(layouts.Count, Is.GreaterThan(6));
        }

        [Test]
        public void PreviewIsStableAcrossRepeatedReadsAndCheckpoint()
        {
            var names = new HashSet<AdventureEventKind>();
            for (int seed = 1; seed <= 48; seed++)
            {
                var save = Create(seed: seed).CaptureProgressCheckpoint();
                save.Stage = 2;
                save.Options = new[] { NormalBattle, Event };
                var run = Restore(save);
                var preview = run.StoryAt(run.RouteChoice(1));
                Assert.That(preview, Is.Not.Null);
                Assert.IsNull(run.StoryAt(run.RouteChoice(0)));
                Assert.AreEqual(preview, run.StoryAt(run.RouteChoice(1)));
                run = Restore(run.CaptureProgressCheckpoint());
                Assert.IsTrue(run.EnterRoute(1));
                Assert.AreEqual(preview, run.Current.Event);
                Assert.IsFalse(run.OfferFarewell);
                names.Add(preview.Value);
            }
            Assert.That(names, Is.EquivalentTo(new[] { LostTraveler, FoundCoins, HatTrick }));
        }

        [Test]
        public void LegacyForkKeepsItsEventWhenThePlayerReturnsToTheRoute()
        {
            var checkpoint = Create().CaptureProgressCheckpoint();
            checkpoint.Stage = 2;
            checkpoint.Nodes[1].StorySeed = 0;
            checkpoint.Options = new[] { NormalBattle, Event };
            var run = Restore(checkpoint);
            Assert.IsNull(run.StoryAt(run.RouteChoice(1)));
            Assert.IsTrue(run.EnterRoute(1));
            Assert.IsTrue(run.Current.Event.HasValue);
        }

        [Test]
        public void GraveSeedIsAdvertisedOnceEvenWhenDeclined()
        {
            var save = Create().CaptureProgressCheckpoint();
            save.Floor = 2;
            save.Stage = 2;
            save.Options = new[] { NormalBattle, Event };
            var run = Restore(save);
            Assert.AreEqual(GraveSeed, run.StoryAt(run.RouteChoice(1)));
            Assert.IsTrue(run.EnterRoute(0));
            Win(run, dock);
            Assert.IsTrue(run.Leave());
            Assert.IsFalse(run.AvailableEvents().Contains(GraveSeed));
            Assert.IsFalse(run.RouteOptions.Select((_, i) => run.StoryAt(run.RouteChoice(i))).Contains(GraveSeed));
        }

        [TestCase(FoundCoins, false)]
        [TestCase(HatTrick, false)]
        [TestCase(LostTraveler, false)]
        [TestCase(Alchemist, false)]
        [TestCase(AscensionTrial, false)]
        [TestCase(GraveSeed, false)]
        [TestCase(TimeOffice, false)]
        [TestCase(GoldStandard, false)]
        [TestCase(WrongSwitch, false)]
        [TestCase(FareGate, false)]
        [TestCase(SeedArchive, false)]
        [TestCase(Investor, true)]
        [TestCase(BoilerUnion, true)]
        [TestCase(SpareHands, true)]
        [TestCase(Ambush, true)]
        [TestCase(TidePact, true)]
        [TestCase(Forge, true)]
        public void FarewellDependsOnTheActualTrade(AdventureEventKind story, bool canPass)
        {
            var run = Create(true, gold: 0);
            Assert.IsTrue(run.Inspect(Event, story));
            Assert.AreEqual(canPass, run.OfferFarewell);
        }

        [TestCase(Ravens, false)]
        [TestCase(Obituary, false)]
        [TestCase(HoundWalk, false)]
        [TestCase(DeadLetters, false)]
        [TestCase(BellRope, true)]
        [TestCase(Pallbearer, true)]
        [TestCase(SoulWard, true)]
        [TestCase(ClaimDesk, true)] // no previous battle, only the exit is available
        public void GraveSignsAlwaysOfferAnActionAndOnlyKeepMeaningfulExits(AdventureEventKind story, bool pass)
        {
            var run = Create(true);
            Assert.IsTrue(run.Inspect(Event, story));
            Assert.IsFalse(run.OfferFarewell);
            var signs = run.GraveChoices();
            Assert.IsNotEmpty(signs);
            Assert.AreEqual(pass, signs.Any(s => s.key == "pass"));
            Assert.IsTrue(run.ChooseGrave(signs.First().key));
            if (story == HoundWalk)
            {
                Assert.AreEqual(3, run.GraveChoices().Count);
                Assert.IsFalse(run.GraveChoices().Any(s => s.key == "pass"));
                Assert.IsTrue(run.ChooseGrave("collar0"));
            }
            if (story == DeadLetters)
            {
                Assert.AreEqual(2, run.GraveChoices().Count);
                Assert.IsTrue(run.ChooseGrave(run.GraveChoices().First().key));
                Assert.IsTrue(run.Current.Resolved);
            }
        }

        [Test]
        public void FreeInspectionDoesNotForceAPurchase()
        {
            var run = Create(true, gold: 0);
            Assert.IsTrue(run.Inspect(Event, Auction));
            Assert.IsTrue(run.GraveChoices().All(x => x.key.StartsWith("peek")));
            Assert.IsTrue(run.ChooseGrave("peek0"));
            Assert.IsTrue(run.ChooseGrave("pass"));
            Assert.IsTrue(run.Current.Resolved);
        }

        [Test]
        public void ForgePreviewsAreOrderIndependentAndConsumeWornGearOnlyOnConfirmation()
        {
            var run = Create(true);
            var party = run.Party;
            var first = party.Inventory[0];
            var other = party.Inventory[1];
            Assert.IsTrue(party.TryEquip(party.Members[0].Id, 0, first.Id));
            Assert.IsTrue(run.Inspect(Event, Forge));
            var item = run.PreviewForge(first.Id, other.Id);
            Assert.NotNull(item);
            Assert.IsNull(run.PreviewForge(first.Id, first.Id));
            Assert.AreSame(item, run.PreviewForge(other.Id, first.Id));
            Assert.IsTrue(item.CanDropInBattle && item.Tier < Math.Min(first.Definition.Tier, other.Definition.Tier));
            Assert.AreEqual(first.Id, party.Members[0].EquipmentIds[0]);
            Assert.IsTrue(run.Forge(other.Id, first.Id));
            Assert.IsFalse(run.Forge(first.Id, other.Id));
            Assert.IsNull(party.Members[0].EquipmentIds[0]);
            Assert.IsFalse(party.Inventory.Any(i => i.Id == first.Id || i.Id == other.Id));
            Assert.AreEqual(1, party.Inventory.Count(i => i.Definition.Id == item.Id));
        }

        [Test]
        public void MechanicalHandsCopyOnlyAnOwnedPatternAndTheNurseryProducesTwoDifferentBottles()
        {
            var run = Create(true);
            Assert.IsTrue(run.Inspect(Event, SpareHands));
            var pattern = run.WorkshopPatterns().First();
            int gold = run.Party.Gold;
            Assert.IsFalse(run.CopyPattern("chorus-drum"));
            Assert.IsTrue(run.CopyPattern(pattern.Id));
            Assert.AreEqual(2, run.Party.Inventory.Count(i => i.Definition.Id == pattern.Id));
            Assert.IsFalse(run.CopyPattern(pattern.Id));
            Assert.AreEqual(gold - 15, run.Party.Gold);
            Assert.IsTrue(run.Inspect(Event, SeedArchive));
            Assert.IsTrue(run.BottlePair());
            Assert.AreEqual(gold - 23, run.Party.Gold);
            Assert.AreEqual(2, run.Party.Inventory.Where(i => i.Definition.IsPotion).Select(i => i.Definition.Id).Distinct().Count());
            Assert.IsFalse(run.BottlePair());
        }

        // Start from the same serialized visit as a player continuing a run.
        private AdventureRun AtStop(int floor, int stage, NodeKind kind, AdventureEventKind? story = null)
        {
            var save = Create().CaptureProgressCheckpoint();
            save.Floor = floor;
            save.Stage = stage;
            save.Options = new[] { kind };
            save.Nodes[stage - 1].Kind = kind;
            save.Nodes[stage - 1].AdvertisedStoryPlusOne = (int?)story + 1 ?? 0;
            var run = Restore(save);
            Assert.IsTrue(run.EnterRoute(0));
            Assert.AreEqual(story, run.Current.Event);
            return run;
        }

        private void Win(AdventureRun run, EncounterData scene, bool casualty = false)
        {
            var enemies = run.PrepareEnemies(scene.EnemyRoster, scene.EnemyFormations);
            var request = run.Party.BeginBattle(enemies, 400, null);
            run.BindBattle(request.Id);
            var hp = request.Combatants.ToDictionary(u => u.Id,
                u => u.Side == Side.Enemy || casualty && u.Position == 1 ? 0 : 1);
            var ratings = request.Combatants.Select(u => new BattleRating
            {
                UnitId = u.Id, CharacterId = u.Character.Id, Side = u.Side,
                Position = u.Position, Name = u.Character.Name, Fallen = hp[u.Id] == 0
            });
            var result = new BattleResult(request.Id, BattleOutcome.Victory, hp, Array.Empty<BattleEvent>(), ratings: ratings);
            Assert.IsTrue(run.Party.TryFinishBattle(result, out _));
            Assert.IsTrue(run.SettleBattle(result, out var gold));
            run.RecordBattleRewards(gold, Array.Empty<EquipmentDefinition>());
            Assert.IsFalse(run.SettleBattle(result, out _));
        }

        private AdventureRun NextBattle(AdventureRun run)
        {
            Assert.IsTrue(run.Leave());
            var save = run.CaptureProgressCheckpoint();
            save.Options = new[] { NormalBattle };
            run = Restore(save);
            Assert.IsTrue(run.EnterRoute(0));
            return run;
        }

        [Test]
        public void ParcelSurvivesSavingThenArrivesExactlyOnce()
        {
            var run = AtStop(1, 2, Event, FoundCoins);
            Assert.IsTrue(run.ReturnPurse());
            Assert.That(run.Current.Message, Does.Not.Match(@"T[0-3]"));
            Assert.IsFalse(run.CollectCoins());
            int count = run.Party.Inventory.Count;
            run = NextBattle(run);
            Assert.That(run.CourierStatus, Does.Contain("海鸥"));
            Win(run, dock);
            Assert.AreEqual(count + 1, run.Party.Inventory.Count);
            Assert.AreEqual(2, run.Party.Inventory.Last().Definition.Tier);
            Assert.That(run.DeliveryNotice, Does.Contain("海鸥"));
            Assert.IsEmpty(run.CourierStatus);
            Assert.IsTrue(run.ClaimReward(0));
            run = NextBattle(run);
            int previous = run.Party.Inventory.Count;
            Win(run, dock);
            Assert.AreEqual(previous, run.Party.Inventory.Count);
        }

        [TestCase(true, 20)]
        [TestCase(false, 28)]
        public void CargoBonusRemembersThePreviousFight(bool casualty, int payout)
        {
            var run = AtStop(1, 4, Event, Investor);
            Assert.IsTrue(run.Donate(10));
            Assert.IsFalse(run.Donate(10));
            run = NextBattle(run);
            Win(run, dock, casualty);
            Assert.That(run.CourierStatus, Does.Contain(payout.ToString()));
            Assert.IsTrue(run.ClaimReward(0));
            run = NextBattle(run);
            int before = run.Party.Gold;
            Win(run, dock);
            Assert.AreEqual(before + payout, run.Party.Gold);
            Assert.IsEmpty(run.CourierStatus);
        }

        [TestCase(1, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(7, true)]
        [TestCase(8, false)]
        public void DressingReplacesJustOneRegularPickAndSurvivesReload(int stage, bool offered)
        {
            var run = AtStop(4, stage, Boss);
            Win(run, Chapter("BloodMoon"));
            run = Restore(run.CaptureProgressCheckpoint());
            var choices = run.Current.Battle.RegularEquipment;
            Assert.AreEqual(1, choices.PicksRemaining);
            Assert.AreEqual(3, choices.Options.Count);
            int gain = run.HuntDressingGain;
            Assert.AreEqual(offered, gain > 0);
            int before = run.Party.Members.Sum(m => m.Health);
            if (offered)
            {
                Assert.IsTrue(run.TradeEquipmentForDressing());
                Assert.IsFalse(choices.Claim(run.Party, 0));
                Assert.AreEqual(before + gain, run.Party.Members.Sum(m => m.Health));
                Assert.IsTrue(run.Party.Members.All(m => m.Health <= m.EffectiveStats.Health));
            }
            else Assert.IsTrue(choices.Claim(run.Party, 0));
            Assert.IsFalse(run.TradeEquipmentForDressing());
            run = Restore(run.CaptureProgressCheckpoint());
            Assert.AreEqual(0, run.HuntDressingGain);
            Assert.IsNull(run.Current.Battle.RegularEquipment);
            Assert.AreEqual(2, run.Current.Rewards.Count);
            Assert.IsTrue(run.Current.Battle.Reward.ClaimGold(run.Party));
            Assert.IsTrue(run.ClaimReward(0));
            Assert.IsTrue(run.Leave());
        }
    }
}
