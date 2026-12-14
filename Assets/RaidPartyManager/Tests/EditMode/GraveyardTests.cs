using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RaidPartyManager.Battle;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace RaidPartyManager.Tests
{
    public sealed class GraveyardTests
    {
        private const string Path = "Assets/RaidPartyManager/PrototypeData/WhisperingGraveyardEncounter.asset";
        private static readonly ActionDefinition Basic = new("basic", "普攻", ActionKind.Attack, TargetRule.FrontEnemy, 0);

        private static EncounterData Load() => AssetDatabase.LoadAssetAtPath<EncounterAsset>(Path).ToData();

        [Test]
        public void GraveyardHasExactlyThirtyDistinctEnemiesWithCorrectRanksAndSlotBudgets()
        {
            var content = Load();
            Assert.That(content.EnemyRoster.Count, Is.EqualTo(30));
            Assert.That(content.EnemyRoster.Select(enemy => enemy.Id).Distinct().Count(), Is.EqualTo(30));
            Assert.That(content.EnemyRoster.Count(enemy => enemy.Rank == EnemyRank.Normal), Is.EqualTo(23));
            Assert.That(content.EnemyRoster.Count(enemy => enemy.Rank == EnemyRank.Elite), Is.EqualTo(5));
            Assert.That(content.EnemyRoster.Count(enemy => enemy.Rank == EnemyRank.Boss), Is.EqualTo(2));
            foreach (var enemy in content.EnemyRoster)
            {
                Assert.That(enemy.PositionSlots, Is.EqualTo(enemy.Rank == EnemyRank.Normal ? 1 : enemy.Rank == EnemyRank.Elite ? 2 : 3));
                Assert.That(enemy.EnemyBehavior, Is.Not.Null, enemy.Name);
                Assert.That(enemy.EnemyBehavior.Actions.Sum(action => action.Weight), Is.EqualTo(100), enemy.Name);
            }
            var dock = AssetDatabase.LoadAssetAtPath<EncounterAsset>("Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset").ToData();
            Assert.That(dock.EnemyRoster.Count, Is.EqualTo(23), "The dock must keep its own region pool.");
            Assert.That(dock.EnemyRoster.Select(enemy => enemy.Id).Intersect(content.EnemyRoster.Select(enemy => enemy.Id)), Is.Empty);
        }

        [Test]
        public void EveryGraveyardEnemyHasImportedTransparentPortraitAndAllRuntimeAnimationAtlases()
        {
            var content = Load();
            foreach (var enemy in content.EnemyRoster)
            {
                var effect = content.BattleEffectFor(enemy.Id, BattleVisualCue.GraveyardSpecial);
                foreach (var texture in new[] { content.PortraitFor(enemy.Id), content.BattleSpriteFor(enemy.Id),
                             content.BattleAttackFor(enemy.Id), content.BattleWalkFor(enemy.Id),
                             content.BattleSpecialFor(enemy.Id, BattleVisualCue.GraveyardSpecial), effect })
                {
                    Assert.That(texture, Is.Not.Null, enemy.Name);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
                    Assert.That(importer.DoesSourceTextureHaveAlpha(), Is.True, enemy.Name);
                    // The new painted FX strips use smooth sampling. The character sheets stay pixel-aligned.
                    Assert.That(importer.filterMode, Is.EqualTo(texture == effect ? FilterMode.Bilinear : FilterMode.Point), texture.name);
                    Assert.That(importer.mipmapEnabled, Is.False, enemy.Name);
                    Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None), enemy.Name);
                }
                Assert.That((content.BattleSpriteFor(enemy.Id).width, content.BattleSpriteFor(enemy.Id).height), Is.EqualTo((3072, 768)));
                Assert.That((content.BattleAttackFor(enemy.Id).width, content.BattleAttackFor(enemy.Id).height), Is.EqualTo((1024, 768)));
                Assert.That((effect.width, effect.height), Is.EqualTo((16 * 192, 192)), enemy.Name);
                Assert.That((content.BattleWalkFor(enemy.Id).width, content.BattleWalkFor(enemy.Id).height), Is.EqualTo((768, 768)));
            }
        }

        [Test]
        public void EveryAuthoredActionCanBeSelectedAndResolvedUsingItsRealProfile()
        {
            foreach (var enemy in Load().EnemyRoster.Where(e => e.Rank != EnemyRank.Boss))
            {
                int cumulative = 0;
                foreach (var action in enemy.EnemyBehavior.Actions)
                {
                    int roll = cumulative + action.Weight / 2;
                    cumulative += action.Weight;
                    var session = new BattleSimulator(random: new FixedRoll(roll)).Start(Request(enemy, helper: true));
                    var events = session.AdvanceRound().ToList();
                    if (action.RequiresCharge)
                    {
                        Assert.That(events.Any(entry => entry.ActionName == action.Name + "·蓄力"), Is.True, enemy.Name);
                        Assert.That(events.Any(entry => entry.ActionName == action.Name), Is.False, enemy.Name);
                        events.AddRange(session.AdvanceRound());
                    }
                    Assert.That(events.Any(entry => entry.ActorId == "enemy" && entry.ActionName == action.Name), Is.True,
                        $"{enemy.Name}: {action.Name}");
                }
            }
        }

        [Test]
        public void HealingWithNoLegalTargetFallsBackToAnAttack()
        {
            var profile = new EnemyBehaviorDefinition(new[] { new EnemyActionDefinition("治疗", 100,
                EnemyActionKind.Heal, EnemyTargetRule.WoundedAlly, 5) });
            var result = new BattleSimulator(random: new FixedRoll()).Start(Request(Enemy(profile))).AdvanceRound();
            Assert.That(result.Any(entry => entry.ActorId == "enemy" && entry.ActionName == "无合法目标·普攻"), Is.True);
            Assert.That(result.Any(entry => entry.ActorId == "enemy" && entry.ActionKind == ActionKind.Heal), Is.False);
        }

        [Test]
        public void ChargedAttackTakesTwoActionsAndStrikesTheRearTarget()
        {
            var profile = new EnemyBehaviorDefinition(new[] { new EnemyActionDefinition("后排重击", 100,
                EnemyActionKind.Attack, EnemyTargetRule.Rear, 3, requiresCharge: true) });
            var session = new BattleSimulator(random: new FixedRoll()).Start(Request(Enemy(profile)));
            var first = session.AdvanceRound();
            Assert.That(first.Any(entry => entry.ActionName == "后排重击"), Is.False);
            Assert.That(first.Any(entry => entry.Countdown?.Kind == BattleCountdownKind.EnemyCharge && entry.Countdown?.Remaining == 1), Is.True);
            var second = session.AdvanceRound();
            Assert.That(second.Single(entry => entry.ActionName == "后排重击").TargetId, Is.EqualTo("rear"));
            Assert.That(second.Any(entry => entry.Countdown?.Kind == BattleCountdownKind.EnemyCharge && entry.Countdown?.Remaining == 0), Is.True);
        }

        [Test]
        public void SingleTargetRulesIgnoreDeadUnitsAndRespectFrontRearAndHealthRatios()
        {
            var frontAttack = new EnemyActionDefinition("前排", 100, EnemyActionKind.Attack, EnemyTargetRule.Front);
            var rearAttack = new EnemyActionDefinition("后排", 100, EnemyActionKind.Attack, EnemyTargetRule.Rear);
            var lowest = new EnemyActionDefinition("低血", 100, EnemyActionKind.Attack, EnemyTargetRule.LowestHealth);
            foreach (var (action, expected) in new[] { (frontAttack, "front"), (rearAttack, "rear"), (lowest, "rear") })
            {
                var enemy = Enemy(new EnemyBehaviorDefinition(new[] { action }));
                var request = new BattleRequest("target", new[] { Dummy("dead", 1, 0), Dummy("front", 2, 999),
                    Dummy("rear", 4, 500), new Combatant("enemy", enemy, Side.Enemy, 1, enemy.BaseStats, enemy.BaseStats.Health) }, 100);
                var result = new BattleSimulator(random: new FixedRoll()).Start(request).AdvanceRound();
                Assert.That(result.Single(entry => entry.ActorId == "enemy" && entry.Kind == BattleEventKind.Action).TargetId,
                    Is.EqualTo(expected));
            }
        }

        [TestCase("Roadside", "潮线拦截", "冰冻", "front", "潮湿遇寒冷")]
        [TestCase("ClockworkCapital", "玻璃温室", "中毒", "rear", "达到 2 层")]
        public void TwoMemberFormationsCanTriggerTheirElementalCombination(string region, string formation,
            string reaction, string target, string detail)
        {
            var data = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                $"Assets/RaidPartyManager/PrototypeData/{region}Encounter.asset").ToData();
            var enemies = data.EnemyFormations.Single(group => group.Name == formation).CreateLineup("enemy", 2);
            var party = new[] { Dummy("front", 1), Dummy("rear", 4) };
            var session = new BattleSimulator(random: new FixedRoll(99)).Start(
                new BattleRequest("combination", party.Concat(enemies), 100));
            var events = session.AdvanceRound();
            Assert.That(events.Any(entry => entry.ActionName == reaction && entry.TargetId == target && entry.Detail == detail), Is.True);
        }

        [TestCase("WhisperingGraveyard", "墓园普通突击", 71, "翻起尸瘴", "守夜骨矢", "front")]
        [TestCase("ClockworkCapital", "焦仓巡守", 99, "焦点校准", "泄压冲锋", "rear")]
        public void AnEnemyCanDesignateAnUnexpectedTargetForItsPartner(string region, string formation, int roll,
            string markerAction, string followup, string target)
        {
            var data = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                $"Assets/RaidPartyManager/PrototypeData/{region}Encounter.asset").ToData();
            var enemies = data.EnemyFormations.Single(group => group.Name == formation).CreateLineup("enemy", 2);
            var guard = Dummy("front", 1);
            var archer = Dummy("rear", 4);
            var party = new[] { new Combatant("front", guard.Character, Side.Party, 1, new Stats(0, 5, 0, 999), 999),
                new Combatant("rear", archer.Character, Side.Party, 4, new Stats(3, 0, 0, 999), 999) };
            var session = new BattleSimulator(random: new FixedRoll(roll)).Start(new BattleRequest("designation", party.Concat(enemies), 100));
            var events = session.AdvanceRound().ToList();
            Assert.That(events.Single(entry => entry.ActionName == markerAction).TargetId, Is.EqualTo(target));
            if (enemies.Any(unit => unit.Character.EnemyBehavior.Actions.Any(action => action.Name == followup && action.RequiresCharge)))
                events.AddRange(session.AdvanceRound());
            Assert.That(events.Single(entry => entry.ActionName == followup).TargetId, Is.EqualTo(target));
        }

        [TestCase("WhisperingGraveyard", "VigilCrossbow", "守夜骨矢", StatusKind.Cursed, 0, "rear", "front")]
        [TestCase("ClockworkCapital", "CokeBoar", "泄压冲锋", StatusKind.Exposed, 99, "rear", "front")]
        [TestCase("ClockworkCapital", "MailSphere", "加急邮包", StatusKind.Exposed, 99, "front", "rear")]
        public void HuntersPrioritizeMarkedOpponentsAndFallBackWhenUnmarked(string region, string id, string action,
            StatusKind mark, int roll, string markedTarget, string fallback)
        {
            var data = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                $"Assets/RaidPartyManager/PrototypeData/{region}Encounter.asset").ToData();
            var hunter = data.EnemyRoster.Single(enemy => enemy.Id == "Enemy" + id);
            foreach (bool marked in new[] { true, false })
            {
                var party = new[] { Dummy("front", 1), Dummy("rear", 4) }.Select(unit =>
                    new Combatant(unit.Id, unit.Character, unit.Side, unit.Position, unit.Stats, unit.Health,
                        startingStatuses: marked && unit.Id == markedTarget ? new Dictionary<StatusKind, int> { [mark] = 2 } : null));
                var enemy = new Combatant("hunter", hunter, Side.Enemy, 1, hunter.BaseStats, hunter.BaseStats.Health);
                var session = new BattleSimulator(random: new FixedRoll(roll)).Start(new BattleRequest("hunt", party.Append(enemy), 100));
                var events = session.AdvanceRound().ToList();
                if (hunter.EnemyBehavior.Actions.Single(candidate => candidate.Name == action).RequiresCharge)
                    events.AddRange(session.AdvanceRound());
                Assert.That(events.Single(entry => entry.ActionName == action).TargetId, Is.EqualTo(marked ? markedTarget : fallback));
            }
        }

        [Test]
        public void GroupAttacksPublishOneActionAndOrderedPerTargetEffects()
        {
            var action = new EnemyActionDefinition("墓园群攻", 100, EnemyActionKind.Attack, EnemyTargetRule.AllEnemies, -3);
            var result = new BattleSimulator(random: new FixedRoll()).Start(Request(Enemy(new EnemyBehaviorDefinition(new[] { action })))).AdvanceRound();
            var attacks = result.Where(entry => entry.ActionName == action.Name).ToArray();
            Assert.That(attacks.Select(entry => entry.TargetId), Is.EqualTo(new[] { "front", "rear" }));
            Assert.That(attacks.Count(entry => entry.Kind == BattleEventKind.Action), Is.EqualTo(1));
        }

        [TestCase("EnemyNamelessKing")]
        [TestCase("EnemySepulchralMatron")]
        public void BossPhaseTriggersOnceAtHalfHealthAndAddsOneAttackPower(string id)
        {
            var boss = Load().EnemyRoster.Single(enemy => enemy.Id == id);
            var healthy = new BattleSimulator(random: new FixedRoll()).Start(Request(boss));
            var half = new BattleSimulator(random: new FixedRoll()).Start(Request(boss, enemyHealth: boss.BaseStats.Health / 2));
            var normal = healthy.AdvanceRound();
            var phased = half.AdvanceRound();
            string attack = boss.EnemyBehavior.Actions[0].Name;
            var hits = normal.Where(entry => entry.ActionName == attack).ToArray();
            Assert.That(hits.Length, Is.EqualTo(boss.PositionSlots));
            Assert.That(phased.Where(entry => entry.ActionName == attack).Select(entry => entry.Amount),
                Is.EqualTo(hits.Select(entry => entry.Amount + 1)));
            Assert.That(phased.Count(entry => entry.VisualCue == BattleVisualCue.GraveyardPhase), Is.EqualTo(1));
            Assert.That(half.AdvanceRound().Any(entry => entry.VisualCue == BattleVisualCue.GraveyardPhase), Is.False);
        }

        [TestCase("WhisperingGraveyard", "EnemyNamelessKing", "葬王点名", "赦免")]
        [TestCase("WhisperingGraveyard", "EnemySepulchralMatron", "守柩祈祷", "护柩回生")]
        [TestCase("ClockworkCapital", "EnemyRoyalEngine", "汽笛鸣响", "终点清场")]
        [TestCase("ClockworkCapital", "EnemyAstralGovernor", "星轨定位", "星光折返")]
        [TestCase("ClockworkCapital", "EnemyCrucibleRegent", "炉温上升", "全城开炉")]
        public void BossPatternsResolveTheirDistinctSecondBeat(string region, string id, string setup, string result)
        {
            var data = AssetDatabase.LoadAssetAtPath<EncounterAsset>($"Assets/RaidPartyManager/PrototypeData/{region}Encounter.asset").ToData();
            var boss = data.EnemyRoster.Single(e => e.Id == id);
            var fight = new BattleSimulator(random: new FixedRoll()).Start(Request(boss, helper: true, enemyHealth: boss.BaseStats.Health - 6));
            var log = Enumerable.Range(0, 5).SelectMany(_ => fight.AdvanceRound()).Where(e => e.ActorId == "enemy").ToArray();
            Assert.That(log.Any(e => e.ActionName == setup), Is.True);
            Assert.That(log.Any(e => e.ActionName == result), Is.True);
        }

        [TestCase(BloodMoonHunt.Wolf)] [TestCase(BloodMoonHunt.Bear)] [TestCase(BloodMoonHunt.Spider)]
        [TestCase(BloodMoonHunt.Bat)] [TestCase(BloodMoonHunt.Knight)] [TestCase(BloodMoonHunt.Twins)]
        [TestCase(BloodMoonHunt.Prophet)] [TestCase(BloodMoonHunt.King)]
        public void EachHuntBossCanPerformAllThreeAuthoredMoves(string id)
        {
            var chapter = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/BloodMoonEncounter.asset").ToData();
            var boss = chapter.EnemyRoster.Single(enemy => enemy.Id == id);
            var moves = boss.EnemyBehavior.Actions.Select(action => action.Name).ToArray();
            Assert.That(moves.Distinct().Count(), Is.EqualTo(3));
            var observed = new HashSet<string>();
            foreach (int seed in new[] { 17, 33, 80, 91 })
            {
                var cast = new List<Combatant> { Dummy("front", 1), Dummy("rear", 4),
                    new Combatant("hunter", boss, Side.Enemy, 1, boss.BaseStats, boss.BaseStats.Health / 2) };
                if (id == BloodMoonHunt.Twins)
                    cast.Add(new Combatant("twin", boss, Side.Enemy, 3, boss.BaseStats, boss.BaseStats.Health));
                var fight = new BattleSimulator(random: new Random(seed)).Simulate(new BattleRequest("hunt", cast, 400));
                observed.UnionWith(fight.Events.Where(e => e.ActorId == "hunter" || e.ActorId == "twin").Select(e => e.ActionName));
                if (moves.All(observed.Contains)) break;
            }
            Assert.That(moves.Where(move => !observed.Contains(move)), Is.Empty, boss.Name);
        }

        [Test]
        public void SilkMotherFillsEmptySlotsAndOnlyOlderSpidersCanAttack()
        {
            var chapter = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/BloodMoonEncounter.asset").ToData();
            var boss = chapter.EnemyRoster.Single(enemy => enemy.Id == BloodMoonHunt.Spider);
            var rearShot = new ActionDefinition("rear", "后排射击", ActionKind.Attack, TargetRule.RearEnemy, 0);
            var archer = new CharacterDefinition("hunter", "hunter", Profession.Archer, Personality.Worrier,
                new Stats(38, 30, 30, 200), 10, rearShot, reach: AttackReach.Ranged);
            var battle = new BattleSimulator(random: new Random(17)).Start(new BattleRequest("silk", new[]
            {
                new Combatant("hunter", archer, Side.Party, 1, archer.BaseStats, archer.BaseStats.Health),
                new Combatant("mother", boss, Side.Enemy, 1, boss.BaseStats, boss.BaseStats.Health)
            }, 400));

            var first = battle.AdvanceRound();
            var hatched = first.Where(e => e.Kind == BattleEventKind.Summoned).ToArray();
            Assert.That(hatched.Select(e => e.Form.Id), Is.EqualTo(new[] { BloodMoonHunt.SilkGuard, BloodMoonHunt.SilkGuard }));
            Assert.That(first.Any(e => e.Kind == BattleEventKind.Action && hatched.Any(h => h.TargetId == e.ActorId)), Is.False);
            var firstSpiders = battle.Formation.Where(u => u.Character.Id == BloodMoonHunt.SilkGuard).ToArray();
            Assert.That(firstSpiders.Select(u => u.Position), Is.EqualTo(new[] { 3, 4 }));

            var second = battle.AdvanceRound();
            Assert.That(second.Any(e => e.Kind == BattleEventKind.Defeated && e.TargetId == firstSpiders[1].Id), Is.True);
            Assert.That(second.Any(e => e.Kind == BattleEventKind.Action && e.ActorId == firstSpiders[0].Id), Is.True);
            var replacement = second.Single(e => e.Kind == BattleEventKind.Summoned);
            Assert.That(battle.Formation.Single(u => u.Id == replacement.TargetId).Position, Is.EqualTo(4));
            Assert.That(second.Any(e => e.Kind == BattleEventKind.Action && e.ActorId == replacement.TargetId), Is.False);
            while (battle.Result == null) battle.AdvanceRound();
            Assert.That(battle.Result.HealthById.Keys, Is.EquivalentTo(new[] { "hunter", "mother" }));
        }

        [Test]
        public void OpeningShieldsAreGrantedOnlyOnce()
        {
            var enemy = Load().EnemyRoster.Single(unit => unit.Id == "EnemyTombShield");
            var battle = new BattleSimulator(random: new FixedRoll()).Start(Request(enemy));
            Assert.That(battle.AdvanceRound().Single(entry => entry.ActionName == "墓园护甲").Amount, Is.EqualTo(4));
            Assert.That(battle.AdvanceRound().Any(entry => entry.ActionName == "墓园护甲"), Is.False);
        }

        [Test]
        public void SeededGraveyardBattlesProduceTheSameEventSequence()
        {
            var enemy = Load().EnemyRoster.Single(unit => unit.Id == "EnemyNamelessKing");
            string[] Replay() => new BattleSimulator(random: new Random(712)).Simulate(Request(enemy)).Events
                .Select(entry => $"{entry.Tick}:{entry.Kind}:{entry.ActorId}:{entry.TargetId}:{entry.ActionName}:{entry.Amount}:{entry.Detail}:{entry.VisualCue}:{entry.Countdown?.Remaining}").ToArray();
            Assert.That(Replay(), Is.EqualTo(Replay()));
        }

        [Test]
        public void GraveyardPresetsUseTheMeasuredFormationsAndDraftOnlyNormalGroups()
        {
            var graveyard = Load();
            Assert.That(graveyard.EnemyFormations.Select(group => group.Rank), Is.EquivalentTo(
                Enumerable.Repeat(EnemyRank.Normal, 3).Concat(Enumerable.Repeat(EnemyRank.Elite, 5))
                    .Concat(Enumerable.Repeat(EnemyRank.Boss, 2))));
            foreach (var group in graveyard.EnemyFormations)
            {
                var units = group.CreateLineup("test-enemy");
                Assert.That(units.SelectMany(unit => Enumerable.Range(unit.Position, unit.Character.PositionSlots)),
                    Is.EqualTo(new[] { 1, 2, 3, 4 }), group.Name);
                Assert.That(units.All(unit => unit.Health == unit.Character.BaseStats.Health), Is.True, group.Name);
            }
            var random = new Random(53);
            var normal = graveyard.EnemyFormations.Where(group => group.Rank == EnemyRank.Normal).ToArray();
            for (int i = 0; i < 12; i++)
            {
                var draft = graveyard.Draft(Side.Enemy, random);
                Assert.That(normal.Any(group => group.Members.Select(member => member.Id).SequenceEqual(
                    draft.Select(unit => unit.Character.Id))), Is.True);
            }
        }

        [Test]
        public void RecordReproducibleDifficultySamples()
        {
            var graveyard = Load();
            var dock = AssetDatabase.LoadAssetAtPath<EncounterAsset>("Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset").ToData();
            var cases = new[] { (Name: "码头普通对照", Formation: dock.EnemyFormations.Single(group => group.Name == "码头巡防")) }
                .Concat(graveyard.EnemyFormations.Select(group => (Name: group.Name, Formation: group))).ToArray();
            var records = new List<string> { "遭遇,队伍,样本数,胜利数,胜率,平均回合,胜利时平均倒下数,胜利时剩余生命比例" };
            foreach (bool prepared in new[] { false, true })
            {
                var names = prepared ? new[] {"KindleGuard", "StarfireMage", "DivinePriest", "EclipseArcher"}
                    : new[] {"CampGuard", "StarMage", "DawnHealer", "SilverArcher"};
                var loadouts = new[] {new[] {"life-pendant", "healing-ring"}, new[] {"red-cord", "fire-ring"},
                    new[] {"life-pendant", "elven-charm"}, new[] {"shortbow", "bludgeon"}};
                var party = names.Select((name, index) =>
                {
                    var character = dock.CharacterCatalog.Single(entry => entry.Id == name);
                    var gear = prepared ? loadouts[index].Select(id => dock.StartingEquipment.First(item => item.Id == id)).ToArray()
                        : Array.Empty<EquipmentDefinition>();
                    var stats = gear.Aggregate(character.BaseStats, (total, item) => total + item.Bonus);
                    return new Combatant("ally-" + index, character, Side.Party, index + 1, stats, stats.Health, gear);
                }).ToArray();
                int maximumHealth = party.Sum(unit => unit.Stats.Health);
                foreach (var fixture in cases)
                {
                    var enemies = fixture.Formation.CreateLineup("sample-enemy");
                    int victories = 0, rounds = 0, defeated = 0, remaining = 0;
                    for (int seed = 0; seed < 100; seed++)
                    {
                        var result = new BattleSimulator(random: new Random(seed)).Simulate(
                            new BattleRequest("difficulty", party.Concat(enemies), 480, characterCatalog: dock.CharacterCatalog));
                        rounds += result.Events.Count(entry => entry.Kind == BattleEventKind.RoundStarted);
                        Assert.That(result.HealthById.Values.All(health => health >= 0), Is.True);
                        if (result.Outcome != BattleOutcome.Victory) continue;
                        victories++;
                        defeated += party.Count(unit => result.HealthById[unit.Id] == 0);
                        remaining += party.Sum(unit => result.HealthById[unit.Id]);
                    }
                    string Number(double value) => value.ToString("0.000", CultureInfo.InvariantCulture);
                    records.Add(string.Join(",", fixture.Name, prepared ? "二阶八件装备" : "一阶未配装", 100,
                        victories, Number(victories / 100d), Number(rounds / 100d),
                        victories > 0 ? Number((double)defeated / victories) : "n.a.",
                        victories > 0 ? Number((double)remaining / victories / maximumHealth) : "n.a."));
                }
            }
            Directory.CreateDirectory("Logs/Graveyard");
            File.WriteAllLines("Logs/Graveyard/Balance.csv", records, new System.Text.UTF8Encoding(true));
            var normal = graveyard.EnemyRoster.Where(unit => unit.Rank == EnemyRank.Normal).ToArray();
            Assert.That(normal.Average(unit => unit.BaseStats.Health), Is.GreaterThan(dock.EnemyRoster
                .Where(unit => unit.Rank == EnemyRank.Normal).Average(unit => unit.BaseStats.Health) * 1.2));
        }

        private static CharacterDefinition Enemy(EnemyBehaviorDefinition profile, int size = 1) => new("fixture", "敌人", Profession.Warrior,
            Personality.Frank, new Stats(8, 1, 1, 100), 10, Basic, rank: EnemyRank.Normal, positionSlots: size, enemyBehavior: profile);

        private static Combatant Dummy(string id, int position, int health = 999, Side side = Side.Party)
        {
            var shield = new ActionDefinition("guard", "守护", ActionKind.Shield, TargetRule.Self, 1, 1);
            var stats = new Stats(0, 2, 2, 999);
            var character = new CharacterDefinition(id, id, Profession.Warrior, Personality.Worrier, stats, 10, Basic, shield);
            return new Combatant(id, character, side, position, stats, health);
        }

        private static BattleRequest Request(CharacterDefinition enemy, bool helper = false, int? enemyHealth = null)
        {
            var entries = new[] { Dummy("front", 1), Dummy("rear", 4),
                new Combatant("enemy", enemy, Side.Enemy, 1, enemy.BaseStats, enemyHealth ?? enemy.BaseStats.Health) }.ToList();
            if (helper) entries.Add(Dummy("helper", 4, 10, Side.Enemy));
            return new BattleRequest("graveyard", entries, 100);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void EnemySizeRepeatsAttacksAndRetargetsWhenTheFrontFalls(int size)
        {
            var enemy = Enemy(null, size);
            var request = new BattleRequest("large-enemy", new[]
            {
                Dummy("front", 2, 1), Dummy("rear", 3),
                new Combatant("enemy", enemy, Side.Enemy, 1, enemy.BaseStats, 100)
            }, 100);
            var events = new BattleSimulator(random: new FixedRoll()).Start(request).AdvanceRound();
            var strikes = events.Where(e => e.ActorId == "enemy" && e.Kind == BattleEventKind.Action).ToArray();
            Assert.That(strikes.Length, Is.EqualTo(size));
            Assert.That(strikes.First().TargetId, Is.EqualTo("front"));
            Assert.That(strikes.Skip(1).Select(e => e.TargetId), Is.All.EqualTo("rear"));
        }

        [TestCase("WhisperingGraveyard", "EnemyPallbearer", 1)]
        [TestCase("WhisperingGraveyard", "EnemyGraveBell", 1)]
        [TestCase("WhisperingGraveyard", "EnemyWeepingGargoyle", 2)]
        [TestCase("ClockworkCapital", "EnemyPressureBishop", 1)]
        [TestCase("ClockworkCapital", "EnemyRoyalEngine", 1)]
        [TestCase("ClockworkCapital", "EnemyCrucibleRegent", 1)]
        public void AreaEnemiesUseTheirRemainingSlotsForBasicAttacks(string region, string id, int expected)
        {
            var chapter = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                $"Assets/RaidPartyManager/PrototypeData/{region}Encounter.asset").ToData();
            var enemy = chapter.EnemyRoster.Single(e => e.Id == id);
            var battle = new BattleSimulator(random: new FixedRoll()).Start(Request(enemy));
            string basic = enemy.EnemyBehavior.Actions[0].Name;
            var actions = battle.AdvanceRound().Where(e => e.ActorId == "enemy" && e.Kind == BattleEventKind.Action).ToArray();
            Assert.That(actions.Length, Is.EqualTo(enemy.PositionSlots));
            Assert.That(actions.Count(e => e.ActionName == basic), Is.EqualTo(expected));
            Assert.That(actions.Skip(expected).Select(e => e.ActionName), Is.All.EqualTo("普攻"));
        }

        [TestCase(EnemyTargetRule.FrontTwo)]
        [TestCase(EnemyTargetRule.RearTwo)]
        [TestCase(EnemyTargetRule.AllEnemies)]
        public void LargeEnemyChargesAndReleasesAnAreaAttackOnlyOnce(EnemyTargetRule rule)
        {
            var move = new EnemyActionDefinition("冲击", 100, EnemyActionKind.Attack, rule,
                requiresCharge: true);
            var battle = new BattleSimulator(random: new FixedRoll()).Start(Request(Enemy(new EnemyBehaviorDefinition(new[] { move }), 3)));
            var first = battle.AdvanceRound();
            Assert.That(first.Count(e => e.ActionName == "冲击·蓄力"), Is.EqualTo(1));
            Assert.That(first.Any(e => e.ActionName == "冲击"), Is.False);
            var release = battle.AdvanceRound().Where(e => e.ActorId == "enemy").ToArray();
            var hits = release.Where(e => e.ActionName == "冲击").ToArray();
            Assert.That(hits.Count(e => e.Kind == BattleEventKind.Action), Is.EqualTo(1));
            Assert.That(hits.Select(e => e.TargetId), Is.EqualTo(new[] { "front", "rear" }));
            Assert.That(release.Where(e => e.Kind == BattleEventKind.Action).Select(e => e.ActionName),
                Is.EqualTo(new[] { "冲击", "普攻", "普攻" }));
            Assert.That(first.Any(e => e.ActorId == "enemy" && e.ActionKind == ActionKind.Attack), Is.False);
            Assert.That(battle.AdvanceRound().Count(e => e.ActionName == "冲击·蓄力"), Is.EqualTo(1));
        }

        [TestCase(BloodMoonHunt.Wolf, "交错撕咬")]
        [TestCase(BloodMoonHunt.Knight, "断颈长枪")]
        [TestCase(BloodMoonHunt.Bear, "棘爪横扫")]
        public void HuntMultiHitsDoNotRepeatEvenWithOnlyOneOpponent(string id, string move)
        {
            var boss = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/BloodMoonEncounter.asset").ToData().EnemyRoster.Single(e => e.Id == id);
            foreach (var targets in new[] { new[] { "front", "rear" }, new[] { "front" } })
            {
                var actors = targets.Select((name, i) => Dummy(name, i + 1)).Append(
                    new Combatant("enemy", boss, Side.Enemy, 1, boss.BaseStats, boss.BaseStats.Health));
                var battle = new BattleSimulator(random: new FixedRoll()).Start(new BattleRequest(id, actors, 100));
                var opening = battle.AdvanceRound().Where(e => e.ActorId == "enemy").ToArray();
                var hits = opening.Where(e => e.ActionName == move || e.ActionName == "无首冲阵").ToArray();
                Assert.That(hits.Count(e => e.Kind == BattleEventKind.Action), Is.EqualTo(1));
                Assert.That(hits.Select(e => e.TargetId), Is.EquivalentTo(targets));
                var followUps = opening.Where(e => e.ActionName == "普攻").ToArray();
                Assert.That(followUps.Length, Is.EqualTo(boss.PositionSlots - 1));
                Assert.That(followUps.Select(e => e.TargetId), Is.All.EqualTo("front"));
                Assert.That(followUps.Select(e => e.DamageForDisplay.Single().Type), Is.All.EqualTo(DamageType.Physical));
                if (id != BloodMoonHunt.Bear) continue;
                Assert.That(battle.AdvanceRound().Any(e => e.ActorId == "enemy" && e.ActionName == "普攻"), Is.False);
                Assert.That(battle.AdvanceRound().Any(e => e.ActorId == "enemy" && e.ActionName == "普攻"), Is.False);
                var slam = battle.AdvanceRound().Where(e => e.ActorId == "enemy" && e.Kind == BattleEventKind.Action);
                Assert.That(slam.Select(e => e.ActionName), Is.EqualTo(new[] { "裂岩重掌", "普攻", "普攻", "普攻" }));
            }
        }

        [Test]
        public void SlotFollowUpsRetargetAfterAnAreaKillAndStopOnLethalThorns()
        {
            var sweep = new EnemyActionDefinition("横扫", 100, EnemyActionKind.Attack, EnemyTargetRule.AllEnemies);
            var enemy = Enemy(new EnemyBehaviorDefinition(new[] { sweep }), 4);
            var rear = Dummy("rear", 3);
            var request = new BattleRequest("sweep", new[]
            {
                Dummy("front", 1, 1),
                new Combatant("rear", rear.Character, Side.Party, 3, rear.Stats, rear.Health,
                    startingStatuses: new Dictionary<StatusKind, int> { [StatusKind.Thorns] = 2 }),
                new Combatant("enemy", enemy, Side.Enemy, 1, enemy.BaseStats, 6)
            }, 100);
            var round = new BattleSimulator(random: new FixedRoll()).Start(request).AdvanceRound();
            Assert.That(round.Where(e => e.ActorId == "enemy" && e.Kind == BattleEventKind.Action)
                .Select(e => (e.ActionName, e.TargetId)), Is.EqualTo(new[] { ("横扫", "front"), ("普攻", "rear") }));
            Assert.That(round.Where(e => e.Kind == BattleEventKind.Effect && e.ActionName == "荆棘")
                .Select(e => e.Amount), Is.EqualTo(new[] { 3, 3 }));
            Assert.That(round.Any(e => e.TargetId == "enemy" && e.Kind == BattleEventKind.Defeated), Is.True);
        }

        [TestCase(BloodMoonHunt.Spider, "收拢猎网", "蛛毒麻痹", 4)]
        [TestCase(BloodMoonHunt.Prophet, "折寿祭仪", "血月咒印", 3)]
        public void HuntAreaStatusesOnlyApplyToTargetsOfTheOpeningStrike(string id, string move, string effect, int turn)
        {
            var chapter = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/BloodMoonEncounter.asset").ToData();
            var boss = chapter.EnemyRoster.Single(e => e.Id == id);
            var battle = new BattleSimulator(random: new FixedRoll(id == BloodMoonHunt.Prophet ? 99 : 0)).Start(Request(boss));
            for (int i = 1; i < turn; i++) battle.AdvanceRound();
            var log = battle.AdvanceRound().Where(e => e.ActorId == "enemy").ToArray();
            Assert.That(log.Where(e => e.Kind == BattleEventKind.Action).Select(e => e.ActionName),
                Is.EqualTo(new[] { move, "普攻" }));
            Assert.That(log.Where(e => e.ActionName == effect).Select(e => e.TargetId),
                Is.EquivalentTo(new[] { "front", "rear" }));
        }

        [Test]
        public void RoyalEngineFollowsItsChargeWithTwoSingleHits()
        {
            var chapter = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/ClockworkCapitalEncounter.asset").ToData();
            var engine = chapter.EnemyRoster.Single(e => e.Id == "EnemyRoyalEngine");
            var battle = new BattleSimulator(random: new FixedRoll()).Start(Request(engine));
            battle.AdvanceRound();
            Assert.That(battle.AdvanceRound().Any(e => e.ActorId == "enemy" && e.ActionName == "普攻"), Is.False);
            var release = battle.AdvanceRound().Where(e => e.ActorId == "enemy" &&
                e.Kind is BattleEventKind.Action or BattleEventKind.Effect && e.ActionKind == ActionKind.Attack);
            Assert.That(release.Select(e => (e.ActionName, e.TargetId)), Is.EqualTo(new[]
            {
                ("终点清场", "front"), ("终点清场", "rear"), ("普攻", "front"), ("普攻", "front")
            }));
        }

        [Test]
        public void AdditionalDamageComponentsOnlyApplyToTheOpeningStrike()
        {
            var attack = new ActionDefinition("burst", "连击", ActionKind.Attack, TargetRule.FrontEnemy, 0,
                additionalDamage: new[] { new DamageComponent(DamageType.Magic) });
            var enemy = new CharacterDefinition("burst", "敌人", Profession.Warrior, Personality.Frank,
                new Stats(8, 0, 0, 100), 10, attack, positionSlots: 3);
            var round = new BattleSimulator(random: new FixedRoll()).Start(Request(enemy)).AdvanceRound();
            Assert.That(round.Where(e => e.ActorId == "enemy" && e.Kind == BattleEventKind.Action)
                .Select(e => e.DamageForDisplay.Count), Is.EqualTo(new[] { 2, 1, 1 }));
        }

        [Test]
        public void EnemyWithItsOwnFollowUpDoesNotMultiplyThePairBySize()
        {
            var enemy = new CharacterDefinition("shooter", "射手", Profession.Archer, Personality.Frank,
                new Stats(8, 0, 0, 100), 10, Basic, trait: CharacterTrait.DoubleShot, positionSlots: 3);
            var events = new BattleSimulator(random: new FixedRoll()).Start(Request(enemy)).AdvanceRound();
            Assert.That(events.Where(e => e.ActorId == "enemy" && e.Kind == BattleEventKind.Action)
                .Select(e => e.ActionName), Is.EqualTo(new[] { "普攻", "白羽追射", "普攻", "普攻" }));
        }

        [Test]
        public void LargeEnemiesOnlyShieldOnceAndStopAttackingWhenThornsKillThem()
        {
            var cover = new EnemyActionDefinition("遮护", 100, EnemyActionKind.Shield, EnemyTargetRule.Self, 2);
            var guardian = Enemy(new EnemyBehaviorDefinition(new[] { cover }), 4);
            var events = new BattleSimulator(random: new FixedRoll()).Start(Request(guardian)).AdvanceRound();
            Assert.That(events.Count(e => e.ActionName == "遮护"), Is.EqualTo(1));

            var hero = Dummy("hero", 1);
            var enemy = Enemy(null, 4);
            var request = new BattleRequest("thorns", new[]
            {
                new Combatant("hero", hero.Character, Side.Party, 1, hero.Stats, hero.Health,
                    startingStatuses: new Dictionary<StatusKind, int> { [StatusKind.Thorns] = 3 }),
                new Combatant("enemy", enemy, Side.Enemy, 1, enemy.BaseStats, 3)
            }, 100);
            var round = new BattleSimulator(random: new FixedRoll()).Start(request).AdvanceRound();
            Assert.That(round.Count(e => e.ActorId == "enemy" && e.Kind == BattleEventKind.Action), Is.EqualTo(1));
            Assert.That(round.Any(e => e.TargetId == "enemy" && e.Kind == BattleEventKind.Defeated), Is.True);
        }

        private sealed class FixedRoll : Random
        {
            private readonly int roll;
            public FixedRoll(int roll = 0) => this.roll = roll;
            public override int Next(int maxValue) => maxValue == 100 ? roll : maxValue - 1;
            public override double NextDouble() => 0.99;
        }
    }
}
