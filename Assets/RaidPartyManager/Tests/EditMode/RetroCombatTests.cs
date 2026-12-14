using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RaidPartyManager.Battle;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using UnityEditor;
using static RaidPartyManager.Domain.BloodMoonHunt;
using static RaidPartyManager.Domain.EquipmentEffect;

namespace RaidPartyManager.Tests
{
    public sealed class RetroCombatTests
    {
        private EncounterData hunt;
        private EncounterData dock;

        [OneTimeSetUp]
        public void Load()
        {
            hunt = Read("BloodMoon");
            dock = Read("Roadside");
        }

        private static EncounterData Read(string name) => AssetDatabase.LoadAssetAtPath<EncounterAsset>(
            $"Assets/RaidPartyManager/PrototypeData/{name}Encounter.asset").ToData(retro: true);

        private Combatant Enemy(string key, int slot = 1)
        {
            var enemy = hunt.EnemyRoster.Single(c => c.Id == key);
            return new Combatant("enemy" + slot, enemy, Side.Enemy, slot, enemy.BaseStats, enemy.BaseStats.Health);
        }

        private EquipmentDefinition Item(EquipmentEffect effect) => dock.StartingEquipment.First(e => e.Effect == effect);

        private static Combatant Fighter(int attack = 1, int slot = 1, EquipmentDefinition[] equipment = null,
            Dictionary<StatusKind, int> statuses = null, SkillEffect spell = SkillEffect.None, int health = 999,
            CharacterTrait trait = CharacterTrait.None, Side side = Side.Party)
        {
            var stats = new Stats(attack, 0, 0, 999);
            var action = new ActionDefinition("test", "普攻", ActionKind.Attack, TargetRule.FrontEnemy, 0);
            var definition = new CharacterDefinition("fixture", "陪练", Profession.Warrior, Personality.Frank,
                stats, 10, action, reach: AttackReach.Melee, trait: trait, traitPower: 1);
            var books = spell == SkillEffect.None ? null : new[] { RetroBalance.Book(new SkillBookDefinition(
                "test-book", "测试技能", "", SkillRequirement.None, 1, 2, spell)) };
            return new Combatant(side + slot.ToString(), definition, side, slot, stats, health, equipment,
                startingStatuses: statuses, learnedSkills: books, bonusEnergy: 4);
        }

        private sealed class CastIfPossible : IDecisionPolicy
        {
            public Decision Choose(DecisionContext context, IReadOnlyList<ActionOption> options)
            {
                for (int i = 0; i < options.Count; i++)
                    if (options[i].Book != null) return new Decision(i, DecisionReason.Default);
                return new Decision(0, DecisionReason.Default);
            }
        }

        private static BattleSession Fight(params Combatant[] units) =>
            new BattleSimulator(new CastIfPossible(), new Random(57)).Start(new BattleRequest("hunt-test", units, 400));

        private CharacterDefinition Hero(string id) => dock.CharacterCatalog.Single(c => c.Id == id);

        private Combatant Adventurer(string id, int position = 1, EquipmentDefinition[] items = null,
            bool super = false, SkillBookDefinition spell = null)
        {
            var hero = Hero(id);
            if (super) hero = SuperTraining.Form(hero, hero.BaseStats + hero.BaseStats);
            return new Combatant(id, hero, Side.Party, position, hero.BaseStats, hero.BaseStats.Health,
                items, learnedSkills: spell == null ? null : new[] { spell });
        }

        [Test]
        public void SpecialtiesBelongToRetroFormsAndSurviveRenamingAndTraining()
        {
            var regular = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset").ToData();
            Assert.IsTrue(regular.CharacterCatalog.All(c => c.Specialty == RetroPassive.None));
            var heroes = dock.CharacterCatalog.Where(c => c.Specialty != RetroPassive.None).ToArray();
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(RetroPassive)).Cast<RetroPassive>()
                .Where(p => p != RetroPassive.None), heroes.Select(h => h.Specialty).Distinct());
            CollectionAssert.AreEquivalent(new[] { "GraveGardener", "RotBloomWitch" },
                heroes.Where(h => h.Specialty == RetroPassive.Nectar).Select(h => h.Id));
            foreach (var hero in heroes)
            {
                var renamed = hero.WithName("新名字").WithPersonality(Personality.Frank);
                Assert.AreEqual(hero.TraitText, renamed.TraitText, hero.Name);
                Assert.AreEqual(hero.Specialty, renamed.Specialty);
                if (!hero.CanSuperTrain) continue;
                var trained = SuperTraining.Form(renamed, renamed.BaseStats + renamed.BaseStats);
                Assert.AreEqual(hero.Specialty, trained.Specialty);
                Assert.AreEqual(trained.TraitText, trained.WithName("再改名").TraitText);
            }
        }

        [Test]
        public void OpeningFundsCountActualItemsNotCapacityAndDoNotReplaceTheGoldReward()
        {
            var gear = Item(StaticPrism);
            var round = Fight(Adventurer("GoldHunter"), Fighter(slot: 2, equipment: new[] { gear }),
                Fighter(slot: 3, equipment: new[] { gear, gear }), Fighter(side: Side.Enemy)).AdvanceRound();
            var gifts = round.Where(e => e.ActionName == "轻装盘缠").ToArray();
            CollectionAssert.AreEquivalent(new[] { "GoldHunter", "Party2" }, gifts.Select(e => e.TargetId));
            Assert.IsTrue(gifts.All(e => e.Amount == 3));
            Assert.AreEqual(5, Hero("GoldHunter").TraitPower);
        }

        [TestCase(49, 0)]
        [TestCase(50, 1)]
        [TestCase(500, 2)]
        public void DividendsOnlyPayTheMerchantAndFirstOtherAlly(int money, int layers)
        {
            var units = new[] { Adventurer("GildedMerchant", 2), Fighter(), Fighter(slot: 3), Fighter(side: Side.Enemy) };
            var battle = new BattleSimulator(random: new Random(3)).Start(new BattleRequest("coins", units, 400, partyGold: money));
            var gifts = battle.AdvanceRound().Where(e => e.ActionName == "开市分红").ToArray();
            Assert.AreEqual(layers == 0 ? 0 : 2, gifts.Length);
            if (layers == 0) return;
            CollectionAssert.AreEquivalent(new[] { "GildedMerchant", "Party1" }, gifts.Select(e => e.TargetId));
            Assert.IsTrue(gifts.All(e => e.StatusStacks.Single(s => s.Kind == StatusKind.Vigor).Layers == layers));
        }

        [Test]
        public void RelicHunterCountsOnlyUpgradedPiecesAndReconPrefersHighestAttackThenFront()
        {
            var item = Item(RivetedShield);
            var gear = new[] { item, item.WithQuality(ItemQuality.Gold), item.WithQuality(ItemQuality.Diamond) };
            var events = Fight(Adventurer("RelicHunter", items: gear), Adventurer("IntelligenceOfficer", 2),
                Fighter(side: Side.Enemy), Fighter(3, 2, side: Side.Enemy), Fighter(3, 3, side: Side.Enemy)).AdvanceRound();
            Assert.AreEqual(2, events.Single(e => e.ActionName == "秘宝余温").StatusStacks.Single(s => s.Kind == StatusKind.Ember).Layers);
            var recon = events.Where(e => e.ActionName == "侦破弱点").ToArray();
            Assert.AreEqual(2, recon.Length);
            Assert.IsTrue(recon.All(e => e.TargetId == "Enemy2"));
        }

        [Test]
        public void SharedDoseCopiesOnlyTheFirstDrinkNotTheBottleOrTheGourd()
        {
            var items = new[] { Item(VigorPotion), Item(ResolvePotion), Item(ZuixianGourd) };
            var events = Fight(Fighter(equipment: items), Adventurer("RadiantMixer", 2), Fighter(slot: 3),
                Fighter(side: Side.Enemy)).AdvanceRound();
            var share = events.Single(e => e.ActionName == "灵辉分饮");
            Assert.AreEqual("RadiantMixer", share.TargetId);
            Assert.AreEqual(3, share.StatusStacks.Single(s => s.Kind == StatusKind.Vigor).Layers);
            Assert.AreEqual(2, events.Count(e => e.ActionName == "醉仙葫芦"));
        }

        [Test]
        public void StarPathsProtectChargeBurnOrRefundOnceWithoutIncreasingTheCap()
        {
            var book = dock.SkillBooks.First(b => b.Cost == 2 && b.Requirement == SkillRequirement.Mage && b.AvailableInRegularPool);
            var session = Fight(Adventurer("StarMage"), Adventurer("StarfireMage", 2),
                Adventurer("Chronomancer", 3, spell: book), Fighter(side: Side.Enemy));
            var first = session.AdvanceRound();
            Assert.AreEqual(3, first.Single(e => e.ActionName == "星辉护体").Amount);
            Assert.AreEqual(1, first.Count(e => e.ActionName == "星火坠落"));
            var energy = first.Single(e => e.ActionName == "时序回流").ActorEnergy.Value;
            Assert.AreEqual(2, energy.Capacity);
            Assert.AreEqual(2, energy.Remaining);
            var second = session.AdvanceRound();
            Assert.IsTrue(second.Any(e => e.SkillBookId == book.Id));
            Assert.IsFalse(second.Any(e => e.ActionName == "时序回流"));
        }

        [Test]
        public void MoonVenomSelectsMostPoisonedAndTicksOldLayersOnlyOnceWithoutConsumingThem()
        {
            var target = Fighter(slot: 2, side: Side.Enemy, statuses: new Dictionary<StatusKind, int> { [StatusKind.Poison] = 9 });
            var session = new BattleSimulator(random: new Random(29)).Start(new BattleRequest("venom", new[]
            {
                Adventurer("EclipseArcher"), Fighter(side: Side.Enemy), target
            }, 400));
            var events = session.AdvanceRound();
            Assert.AreEqual("Enemy2", events.Single(e => e.ActionName == "月蚀催毒").TargetId);
            CollectionAssert.AreEqual(new[] { 6, 12 }, events.Where(e => e.PoisonDamage).Select(e => e.Amount));
            var fresh = Fight(Adventurer("EclipseArcher"), Fighter(side: Side.Enemy)).AdvanceRound();
            Assert.IsFalse(fresh.Any(e => e.ActionName == "月蚀催毒"));
        }

        [TestCase("GraveGardener", false)]
        [TestCase("RotBloomWitch", false)]
        [TestCase("RotBloomWitch", true)]
        public void PoisonBloomUsesOnlyHealthActuallyLostEvenOnLethalPoison(string hero, bool super)
        {
            var enemy = Fighter(health: 24, side: Side.Enemy, statuses: new Dictionary<StatusKind, int>
                { [StatusKind.Poison] = 50, [StatusKind.Stunned] = 2 });
            var events = Fight(Fighter(health: 100), Adventurer(hero, 2, super: super), enemy).AdvanceRound();
            int lost = events.Single(e => e.PoisonDamage && e.Amount > 0).Amount;
            Assert.That(lost, Is.InRange(1, 24));
            var bloom = events.Single(e => e.ActionName == "毒花回春");
            Assert.AreEqual((hero, "Party1", ActionKind.Heal, lost * (super ? 2 : 1)),
                (bloom.ActorId, bloom.TargetId, bloom.ActionKind, bloom.Amount));
        }

        [Test]
        public void PoisonBloomSkipsCursedAlliesAndPicksTheLowestPatientOnceEachRoundBeforeDolls()
        {
            var curse = new Dictionary<StatusKind, int> { [StatusKind.Cursed] = 4 };
            var session = Fight(Fighter(health: 50, statuses: curse), Fighter(slot: 2, health: 200),
                Fighter(slot: 3, health: 100, equipment: new[] { Item(WitchDoctorDoll) }),
                Adventurer("GraveGardener", 4), Fighter(side: Side.Enemy), Fighter(slot: 2, side: Side.Enemy));
            for (int i = 0; i < 2; i++)
            {
                var events = session.AdvanceRound().ToList();
                var bloom = events.Single(e => e.ActionName == "毒花回春");
                Assert.AreEqual("Party3", bloom.TargetId);
                Assert.Less(events.IndexOf(bloom), events.FindIndex(e => e.ActionName == "巫医玩偶"));
                Assert.That(events.Count(e => e.PoisonDamage && e.Amount > 0), Is.GreaterThanOrEqualTo(2));
            }
        }

        [Test]
        public void PoisonBloomIgnoresFriendlyTicksButWorksWithAnEarlyEclipseShot()
        {
            var toxin = new Dictionary<StatusKind, int> { [StatusKind.Poison] = 9 };
            var ally = Fighter(statuses: toxin, health: 200);
            var asleep = Fighter(side: Side.Enemy, statuses: new Dictionary<StatusKind, int> { [StatusKind.Stunned] = 2 });
            var friendly = Fight(ally, Adventurer("GraveGardener", 2), asleep).AdvanceRound();
            Assert.IsTrue(friendly.Any(e => e.PoisonDamage && e.TargetId == ally.Id));
            Assert.IsFalse(friendly.Any(e => e.ActionName == "毒花回春"));

            // Keep the back line at full health so a bypass attack cannot
            // legitimately switch healing to an ally missing just one HP.
            var target = Fighter(side: Side.Enemy, statuses: new Dictionary<StatusKind, int>
                { [StatusKind.Poison] = 9, [StatusKind.Stunned] = 2 });
            var events = Fight(Fighter(health: 600), Adventurer("GraveGardener", 2),
                Adventurer("EclipseArcher", 3), target).AdvanceRound().ToList();
            var heal = events.Single(e => e.ActionName == "毒花回春");
            Assert.AreEqual(("Party1", 6), (heal.TargetId, heal.Amount));
            Assert.Less(events.IndexOf(heal), events.FindLastIndex(e => e.PoisonDamage));
            Assert.GreaterOrEqual(events.Count(e => e.PoisonDamage && e.Amount > 0), 2);
        }

        [Test]
        public void WallOnlyReachesImmediateNeighborsAndFireRequiresAnActualBreak()
        {
            var wall = Fight(Fighter(), Adventurer("ShieldCommander", 2), Fighter(slot: 3), Fighter(slot: 4),
                Fighter(side: Side.Enemy));
            for (int round = 0; round < 2; round++)
                CollectionAssert.AreEquivalent(new[] { "Party1", "Party3" }, wall.AdvanceRound()
                    .Where(e => e.ActionName == "左右列盾" && e.Amount == 2).Select(e => e.TargetId));
            var breaker = Fight(Adventurer("EmberBrawler", items: new[] { Item(RivetedShield) }),
                Fighter(8, side: Side.Enemy));
            Assert.AreEqual(1, breaker.AdvanceRound().Count(e => e.ActionName == "碎甲复燃"));
            Assert.AreEqual(0, breaker.AdvanceRound().Count(e => e.ActionName == "碎甲复燃"));
        }

        [TestCase(false, 1)]
        [TestCase(true, 2)]
        public void PursuitCanRetargetButCannotStartASecondVolley(bool super, int extra)
        {
            var session = Fight(Adventurer("Vanguard", super: super),
                Fighter(1, 1, health: 1, side: Side.Enemy), Fighter(1, 2, health: 1, side: Side.Enemy),
                Fighter(1, 3, health: 1, side: Side.Enemy), Fighter(1, 4, side: Side.Enemy));
            var log = session.AdvanceRound();
            var hits = log.Where(e => e.Kind == BattleEventKind.Effect && e.ActionName == "乘胜追击").ToArray();
            Assert.AreEqual(extra, hits.Length);
            // All three have 1/999 HP. The normal melee strike can bypass slot one.
            // The special follow-up deliberately returns to the foremost survivor.
            CollectionAssert.AreEqual(new[] { "Enemy2", "Enemy1", "Enemy3" }.Take(1 + extra).ToArray(),
                log.Where(e => e.Kind == BattleEventKind.Defeated).Select(h => h.TargetId).ToArray());
            Assert.AreEqual(1 + extra, log.Count(e => e.Kind == BattleEventKind.Defeated));
            var shield = Fight(Adventurer("Vanguard"), Fighter(side: Side.Enemy, equipment: new[] { Item(RivetedShield) }));
            Assert.AreEqual(1, shield.AdvanceRound().Count(e => e.Kind == BattleEventKind.Effect && e.ActionName == "乘胜追击"));
        }

        [Test]
        public void WeaveIsAFallbackAndDoesNotStackWithATemporaryPromotion()
        {
            var weaver = Adventurer("FateWeaver");
            var foe = Fighter(side: Side.Enemy);
            var first = Fight(weaver, Adventurer("RelicHunter", 2), foe).AdvanceRound();
            Assert.AreEqual(2, first.Count(e => e.ActionName == "续织命运"));
            var units = new[] { weaver, Adventurer("GoldHunter", 2), foe };
            var promoted = new BattleSimulator(random: new Random(4)).Start(new BattleRequest(
                "promote", units, 400, characterCatalog: dock.CharacterCatalog)).AdvanceRound();
            Assert.IsTrue(promoted.Any(e => e.ActionName == "本场进阶"));
            Assert.IsFalse(promoted.Any(e => e.ActionName == "续织命运"));
        }

        [Test]
        public void NewRegularBooksAndGearArePresentAndScalableInBothRegions()
        {
            foreach (var data in new[] { dock, hunt })
            foreach (var item in RetroBalance.Additions.Concat(RetroBalance.ExtraBooks))
            {
                var actual = data.StartingEquipment.Concat(data.SkillBooks).First(i => i.Id == item.Id);
                Assert.IsTrue(actual.AvailableInRegularPool && actual.Price > 0 && actual.CanFuse, item.Id);
                var diamond = actual.WithQuality(ItemQuality.Diamond);
                Assert.AreEqual(4, diamond.Multiplier);
                Assert.AreNotEqual(actual.Description, diamond.Description, item.Id);
                Assert.IsNotEmpty(diamond.Description);
            }
        }

        [Test]
        public void ShieldRushIncludesBothExistingAndFreshShields()
        {
            var session = Fight(Fighter(5, equipment: new[] { Item(RivetedShield) }, spell: SkillEffect.ShieldRush),
                                Fighter(side: Side.Enemy));
            var events = session.AdvanceRound();
            var strike = events.Single(e => e.SkillBookId == "test-book" && e.ActionKind == ActionKind.Attack);
            Assert.AreEqual(14, strike.Amount);
            Assert.AreEqual(DamageType.Physical, strike.DamageTaken.Single().Type);
        }

        [TestCase(1, 0)]
        [TestCase(5, 2)]
        [TestCase(8, 2)]
        [TestCase(1500, 0)]
        public void ChimeRequiresSurvivingAnEnemyShieldBreak(int attack, int targets)
        {
            var session = Fight(Fighter(4, equipment: new[] { Item(RivetedShield), Item(ShatterChime) }),
                Fighter(attack, side: Side.Enemy), Fighter(1, slot: 2, side: Side.Enemy));
            var shocks = session.AdvanceRound().Where(e => e.Equipment == ShatterChime).ToArray();
            Assert.AreEqual(targets, shocks.Length);
            foreach (var e in shocks)
            {
                Assert.AreEqual(2, e.Amount);
                Assert.AreEqual(DamageType.True, e.DamageTaken.Single().Type);
            }
        }

        [Test]
        public void FirstSpellPerRoundAndPerCasterAreDifferentClocks()
        {
            var session = Fight(Fighter(4, spell: SkillEffect.DawnPrelude), Fighter(4, 2, spell: SkillEffect.DawnPrelude),
                Fighter(1, 3, new[] { Item(StormFork), Item(DuetScore) }),
                Fighter(side: Side.Enemy), Fighter(slot: 2, side: Side.Enemy, health: 50));
            var first = session.AdvanceRound();
            var fork = first.Single(e => e.Equipment == StormFork);
            Assert.AreEqual("Enemy2", fork.TargetId);
            Assert.AreEqual(3, fork.Amount);
            Assert.AreEqual(4, first.Count(e => e.Equipment == DuetScore));
            var next = session.AdvanceRound();
            Assert.That(next.Any(e => e.Equipment == DuetScore), Is.False);
            Assert.AreEqual(1, next.Count(e => e.Equipment == StormFork));
        }

        [Test]
        public void ChorusPaysOncePerOtherCasterAndHitsAll()
        {
            var session = Fight(Fighter(3, spell: SkillEffect.StoneGuard),
                Fighter(6, slot: 2, spell: SkillEffect.StarChorus),
                Fighter(side: Side.Enemy), Fighter(slot: 2, side: Side.Enemy));
            // The first caster is random. Only count earlier spells, never a
            // future teammate's action, and do not count a second cast twice.
            for (int round = 1; round <= 2; round++)
            {
                var actions = session.AdvanceRound().ToList();
                int guard = actions.FindIndex(e => e.ActorId == "Party1" && e.SkillBookId == "test-book");
                int chorus = actions.FindIndex(e => e.ActorId == "Party2" && e.SkillBookId == "test-book");
                int expected = round > 1 || guard >= 0 && guard < chorus ? 10 : 7;
                var blasts = actions.Where(e => e.ActorId == "Party2" && e.ActionKind == ActionKind.Attack).ToArray();
                Assert.AreEqual(2, blasts.Length);
                Assert.That(blasts.All(e => e.Amount == expected && e.DamageTaken.Single().Type == DamageType.Magic));
            }
        }

        [Test]
        public void ThirdBeatUnitesDifferentAttackersWithoutCountingItsOwnDamage()
        {
            var session = Fight(Fighter(5, spell: SkillEffect.DoubleTime), Fighter(1, 2),
                Fighter(3, 3, new[] { Item(RelayRing), Item(StarShuttle) }, spell: SkillEffect.CometArrow),
                Fighter(side: Side.Enemy), Fighter(slot: 2, side: Side.Enemy));
            var round = session.AdvanceRound();
            var strokes = round.Where(e => e.ActorId == "Party1" && e.ActionKind == ActionKind.Attack).ToArray();
            Assert.AreEqual(2, strokes.Length);
            Assert.That(strokes.All(e => e.Amount == 3));
            Assert.That(round.Count(e => e.Equipment == RelayRing), Is.EqualTo(1));
            var shuttle = round.Single(e => e.Equipment == StarShuttle);
            Assert.AreEqual(5, shuttle.Amount);
            Assert.AreEqual("Enemy2", shuttle.TargetId);
            var comet = round.Single(e => e.ActorId == "Party3" && e.ActionKind == ActionKind.Attack && e.SkillBookId != null);
            Assert.AreEqual("Enemy2", comet.TargetId);
            Assert.AreEqual(9, comet.Amount); // 3 attack in the fixture, 1 vigor, 2 base, 3 beat
        }

        [Test]
        public void DoubleTimeDoesNotFarmTheSecondHitOffADeadTarget()
        {
            // An enemy already below half health would allow the second slot
            // to be targeted first, so make the opening hit lethal at full HP.
            var session = Fight(Fighter(2000, spell: SkillEffect.DoubleTime),
                Fighter(1, side: Side.Enemy), Fighter(1, 2, side: Side.Enemy));
            var hits = session.AdvanceRound().Where(e => e.ActorId == "Party1" && e.ActionKind == ActionKind.Attack &&
                e.Kind == BattleEventKind.Effect);
            Assert.AreEqual("Enemy1", hits.Single().TargetId);
        }

        [TestCase(Wolf, Envoy, "猎阵生隙")]
        [TestCase(Spider, SilkGuard, "血丝断裂")]
        public void LosingAnEscortOpensTheRightWeakness(string hunter, string escort, string effect)
        {
            var session = Fight(Fighter(150), Enemy(escort), Enemy(hunter, 2));
            var round = session.AdvanceRound();
            Assert.That(round.Count(e => e.ActionName == effect && e.TargetId == "enemy2"), Is.EqualTo(1));
            Assert.AreEqual(hunter == Wolf, round.Any(e => e.ActionName == "狼群悲嗥"));
        }

        [Test]
        public void BearStartsWithFiveLayersReflectsThreeAndStopsAfterFiveRoundEnds()
        {
            var bear = Enemy(Bear);
            Assert.That(bear.Character.TraitText, Does.Contain("5层荆棘").And.Not.Contain("99层"));
            var fight = Fight(Fighter(), bear);
            for (int r = 1; r <= 6; r++)
            {
                var events = fight.AdvanceRound();
                if (r == 1)
                {
                    var armor = events.Single(e => e.ActionName == "荆棘披甲");
                    Assert.AreEqual(5, armor.StatusStacks.Single(s => s.Kind == StatusKind.Thorns).Layers);
                }
                var thorns = events.Where(e => e.ActionName == "荆棘").ToArray();
                Assert.AreEqual(r <= 5 ? 1 : 0, thorns.Length, $"round {r}");
                if (r <= 5) Assert.AreEqual(3, thorns[0].Amount);
            }
        }

        [Test]
        public void PrismCountsFiveBearSpikesOnTheOpeningHit()
        {
            var session = Fight(Fighter(45, equipment: new[] { Item(StaticPrism) }), Enemy(Bear));
            var hit = session.AdvanceRound().First(e => e.Kind == BattleEventKind.Action && e.ActorId == "Party1");
            Assert.AreEqual(5, hit.DamageTaken.Count(d => d.Type == DamageType.Lightning));
        }

        [Test]
        public void BreakingTheBearsWardStaggersOnceWithoutAnotherTriggerOnBareHp()
        {
            var session = Fight(Fighter(38), Enemy(Bear));
            var first = session.AdvanceRound();
            Assert.That(first.Count(e => e.ActionName == "棘甲崩裂"), Is.EqualTo(1));
            Assert.That(first.Any(e => e.ActionName == "弱点显露"), Is.True);
            Assert.That(session.AdvanceRound().Any(e => e.ActionName == "棘甲崩裂"), Is.False);
        }

        [Test]
        public void BatHasAnAlternatingHealingWindow()
        {
            var session = Fight(Fighter(), Enemy(Bat));
            for (int r = 1; r <= 4; r++)
            {
                var round = session.AdvanceRound();
                Assert.AreEqual(r % 2 == 1, round.Any(e => e.ActionName == "蝠翼蔽日"));
                Assert.AreEqual(r % 2 == 0, round.Any(e => e.ActionName == "黎明禁疗"));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RiderOnlyStaggersIfTheOpeningChargeWasStopped(bool protectedFront)
        {
            var ward = protectedFront ? new Dictionary<StatusKind, int> { [StatusKind.Invincible] = 2 } : null;
            var session = Fight(Fighter(statuses: ward), Fighter(slot: 2), Enemy(Knight));
            var round = session.AdvanceRound();
            Assert.AreEqual(protectedFront, round.Any(e => e.ActionName == "冲锋受阻"));
            Assert.AreEqual(!protectedFront, round.Any(e => e.ActionName == "无首冲阵"));
        }

        [Test]
        public void SharedDamageCannotKillBothTwinsWithOneHit()
        {
            var session = Fight(Fighter(600), Enemy(Twins), Enemy(Twins, 3));
            var first = session.AdvanceRound();
            Assert.That(first.Count(e => e.ActionName == "双生断契"), Is.EqualTo(1));
            Assert.That(first.Single(e => e.ActionName == "双生共命").TargetHealth, Is.EqualTo(113));
            Assert.That(session.ReadHealth().Single(u => u.Id == "enemy1").Health, Is.Zero);
            Assert.That(session.AdvanceRound().Any(e => e.ActionName is "双生断契" or "双生共命"), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ThirdRoundProphecyCountsOnlyLivingVoices(int count)
        {
            var units = new List<Combatant> { Fighter(), Fighter(slot: 2), Enemy(Prophet) };
            for (int i = 0; i < count; i++) units.Add(Enemy(Envoy, i + 3));
            var session = Fight(units.ToArray());
            for (int i = 1; i <= 4; i++)
            {
                var round = session.AdvanceRound();
                var doom = round.Where(e => e.ActionName == "预言应验").ToArray();
                Assert.AreEqual(i == 3 && count == 0, round.Any(e => e.ActionName == "预言落空"));
                Assert.AreEqual(i == 3 && count > 0 ? 2 : 0, doom.Length);
                foreach (var tick in doom)
                    Assert.AreEqual(count, tick.StatusStacks.Single(s => s.Kind == StatusKind.Doom).Layers);
            }
        }

        [Test]
        public void CrownStopsOnlyOneBlowAndCleansesTheKing()
        {
            var session = Fight(Fighter(600, equipment: new[] { Item(RainStone) }), Enemy(King));
            var round = session.AdvanceRound();
            var crack = round.Single(e => e.ActionName == "王冠碎裂");
            Assert.That(crack.TargetHealth, Is.EqualTo(205));
            Assert.That(crack.StatusStacks?.Any(s => StatusRules.For(s.Kind).Negative), Is.Not.True);
            Assert.That(session.Result, Is.Null);
            Assert.That(session.AdvanceRound().Any(e => e.ActionName == "王冠碎裂"), Is.False);
            Assert.AreEqual(BattleOutcome.Victory, session.Result.Outcome);
        }

        [Test]
        public void FirstHitAndBrittleBonusesDoNotRepeatOnASecondArrow()
        {
            var gear = new[] { Item(BeePin), Item(FrostHammer) };
            var session = Fight(Fighter(5, equipment: gear, trait: CharacterTrait.DoubleShot),
                Fighter(side: Side.Enemy, statuses: new() { [StatusKind.Chill] = 1 }));
            var round = session.AdvanceRound();
            Assert.That(round.Count(e => e.Equipment == BeePin), Is.EqualTo(1));
            var bolt = round.Single(e => e.Equipment == FrostHammer);
            Assert.AreEqual(4, bolt.Amount);
            Assert.AreEqual(DamageType.Lightning, bolt.DamageTaken.Single().Type);
        }

        [Test]
        public void RainSetsUpFreezeOnTheFirstIceRingAttack()
        {
            var session = Fight(Fighter(4, equipment: new[] { Item(RainStone), Item(IceRing) }), Fighter(side: Side.Enemy));
            var round = session.AdvanceRound();
            Assert.That(round.Any(e => e.Equipment == RainStone), Is.True);
            Assert.That(round.Any(e => e.StatusStacks?.Any(s => s.Kind == StatusKind.Frozen) == true), Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BuckleChecksShieldWhenItsOwnSlotResolves(bool shieldFirst)
        {
            var gear = new[] { Item(StoneArmor), Item(ThornBuckle) };
            if (!shieldFirst) Array.Reverse(gear);
            var session = Fight(Fighter(equipment: gear), Fighter(side: Side.Enemy));
            Assert.AreEqual(shieldFirst, session.AdvanceRound().Any(e => e.Equipment == ThornBuckle));
        }

        [Test]
        public void TrialCaskActuallyDrinksAndFeedsTheOtherHerosGourdOnce()
        {
            var session = Fight(Fighter(equipment: new[] { Item(TrialCask) }),
                Fighter(slot: 2, equipment: new[] { Item(ZuixianGourd) }), Fighter(side: Side.Enemy));
            var first = session.AdvanceRound();
            Assert.That(first.Count(e => e.Equipment == ZuixianGourd && e.ActorId == "Party2"), Is.EqualTo(1));
            Assert.That(session.AdvanceRound().Any(e => e.Equipment is ZuixianGourd or TrialCask), Is.False);
        }

        [Test]
        public void FirstSpellTriggersTheDrumAgainAndEverySpellLightsTheLamp()
        {
            var session = Fight(Fighter(7, equipment: new[] { Item(KindlingLamp), Item(ChorusDrum) },
                spell: SkillEffect.WarCry), Fighter(slot: 2), Fighter(side: Side.Enemy));
            var log = Enumerable.Range(1, 4).SelectMany(_ => session.AdvanceRound()).ToArray();
            Assert.That(log.Count(e => e.Equipment == ChorusDrum), Is.EqualTo(4));
            Assert.That(log.Count(e => e.Equipment == KindlingLamp), Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void HealWithWarmBellShieldsOnlyTheActualPatient()
        {
            var session = Fight(Fighter(5, equipment: new[] { Item(WarmBell) }, spell: SkillEffect.FieldMedic),
                Fighter(slot: 2, health: 700), Fighter(side: Side.Enemy));
            var bell = session.AdvanceRound().Single(e => e.Equipment == WarmBell);
            Assert.AreEqual("Party2", bell.TargetId);
            Assert.AreEqual(3, bell.Amount);
        }
    }
}
