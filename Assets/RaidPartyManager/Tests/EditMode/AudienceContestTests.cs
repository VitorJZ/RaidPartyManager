using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace RaidPartyManager.Tests
{
    public sealed class AudienceContestTests
    {
        EncounterData dock;
        EquipmentDefinition[] items;
        AdventureRun run;

        static EncounterData Content(string region) => AssetDatabase.LoadAssetAtPath<EncounterAsset>(
            $"Assets/RaidPartyManager/PrototypeData/{region}Encounter.asset").ToData();

        [SetUp]
        public void Prepare()
        {
            dock = Content("Roadside");
            items = dock.StartingEquipment.Concat(dock.SkillBooks).GroupBy(x => x.Id).Select(g => g.First()).ToArray();
            var team = new PartyRun(dock.Party.Take(2).Select(u => new PartyMemberStart(u.Id, u.Character, u.Position, u.Health)),
                Array.Empty<EquipmentDefinition>(), false);
            run = new AdventureRun(team, dock.CharacterCatalog, items, false, new Random(19));
        }

        AdventureRun Restore(AdventureCheckpoint checkpoint) => AdventureRun.RestoreCheckpoint(
            JsonUtility.FromJson<AdventureCheckpoint>(JsonUtility.ToJson(checkpoint)), dock.CharacterCatalog, items, false);

        [Test]
        public void EachFloorDrawsFiveDistinctQuestionsUsingItsOwnBossesAndCrew()
        {
            for (int floor = 1; floor <= 4; floor++)
            {
                var seed = run.CaptureProgressCheckpoint();
                seed.Floor = floor;
                var chapter = Restore(seed);
                var seen = new HashSet<PredictionQuestion.Topic>();
                var region = Content(new[] { "Roadside", "WhisperingGraveyard", "ClockworkCapital", "BloodMoon" }[floor - 1]);
                for (int draw = 0; draw < 64; draw++)
                {
                    var qs = PredictionQuestion.Draw(chapter, new Random(draw));
                    Assert.That(qs.Select(q => q.Kind).Distinct().Count(), Is.EqualTo(5));
                    foreach (var q in qs)
                    {
                        seen.Add(q.Kind);
                        Assert.That(q.Options.Length, Is.GreaterThanOrEqualTo(2));
                        if (q.Kind == PredictionQuestion.Topic.Boss)
                            CollectionAssert.AreEquivalent(region.EnemyRoster.Where(c => c.Rank == EnemyRank.Boss).Select(c => c.Id), q.Keys);
                        if (q.Kind == PredictionQuestion.Topic.Survivor) Assert.That(q.Options.Length, Is.EqualTo(2));
                        if (q.Kind == PredictionQuestion.Topic.Mvp) Assert.That(q.Options.Length, Is.EqualTo(3));
                    }
                }
                Assert.That(seen.Contains(PredictionQuestion.Topic.Boss), Is.EqualTo(floor < 4));
                Assert.That(seen.Count, Is.EqualTo(floor == 4 ? 11 : 12));
            }
        }

        [Test]
        public void SharedOddsReserveForMissingQuestionsAndSaveKeepsReceipts()
        {
            var m = run.OpenAudienceMarket();
            var b = run.Predictions;
            var a = b.Admit(m, "a", "前排", "Fan");
            var c = b.Admit(m, "c", "后排", "Doctor");
            Assert.That(b.Admit(m, "c", "前排", "Doctor"), Is.Null);
            Assert.That(b.Admit(m, "a", "前排", "Fan"), Is.SameAs(a));
            Assert.That(a.Chips, Is.EqualTo(10000));
            var q = m.Questions[0];
            var odds = q.OddsHundredths(0);
            Assert.That(b.Bet(1, "a", 0, 0, 0, 99), Is.Not.Null);
            Assert.That(b.Bet(1, "a", 0, 0, 0, 9601), Is.Not.Null);
            Assert.That(b.Bet(1, "a", 0, 0, 0, long.MaxValue), Is.Not.Null);
            Assert.That(b.Bet(1, "a", 0, 0, 0, 9599), Is.Null);
            Assert.That(b.Bet(1, "a", 0, 0, 0, 9599), Is.Not.Null, "replayed HTTP request");
            Assert.That(b.Bet(1, "a", 1, 0, 0, 1), Is.Null);
            Assert.That(q.OddsHundredths(0), Is.LessThan(odds));
            var before = q.OddsHundredths(0);
            Assert.That(b.Bet(1, "c", 0, 0, 1, 9600), Is.Null);
            Assert.That(q.OddsHundredths(0), Is.GreaterThan(before));
            b.Lock(m);
            b.Lock(m);
            Assert.That(m.Entries.All(e => e.Slips.Skip(1).All(s => s.Automatic && s.Total == 100)));
            Assert.That(a.Chips + c.Chips, Is.Zero);
            Assert.That(b.Bet(1, "c", 1, 0, 0, 1), Is.Not.Null);
            Assert.That(b.Admit(m, "late", "迟到", "Doctor"), Is.Null);
            var restored = Restore(run.CaptureProgressCheckpoint());
            var restoredBook = restored.Predictions;
            var rm = restored.OpenAudienceMarket();
            Assert.That(rm.Id, Is.EqualTo(m.Id));
            Assert.That(restoredBook.Named("前排").Chips, Is.Zero);
            CollectionAssert.AreEqual(q.Pools, rm.Questions[0].Pools);
            Assert.That(rm.EntryFor("a").Slips[0].Total, Is.EqualTo(9600));
        }

        [Test]
        public void SevenHuntsStayOpenUntilKingAndFinalBattlePaysOnce()
        {
            var saved = run.CaptureProgressCheckpoint();
            saved.Floor = 4;
            for (int n = 0; n < saved.Nodes.Length; n++)
                saved.Nodes[n] = new RouteCheckpointNode { Kind = BloodMoonHunt.BossAt(n + 1) != null ? NodeKind.Boss : NodeKind.Town };
            saved.Options = new[] { NodeKind.Boss };
            run = Restore(saved);
            var board = run.OpenAudienceMarket();
            var book = run.Predictions;
            var viewer = book.Admit(board, "a", "观众甲", "Fan");
            Assert.That(run.EnterRoute(0), Is.True);
            Assert.That(board.Locked, Is.False);
            var beforeKing = run.CheckpointForExit();
            beforeKing.Stage = DockRoute.Stages;
            run = Restore(beforeKing);
            book = run.Predictions;
            board = run.OpenAudienceMarket();
            viewer = book.Named("观众甲");
            Assert.That(board.Locked, Is.False);
            Assert.That(run.EnterRoute(0), Is.True);
            Assert.That(board.Locked, Is.True);
            Assert.That(viewer.Chips, Is.EqualTo(9500));
            var hunt = Content("BloodMoon");
            var enemies = run.PrepareEnemies(hunt.EnemyRoster, hunt.EnemyFormations);
            var request = run.Party.BeginBattle(enemies, 500, null);
            run.BindBattle(request.Id);
            var hp = request.Combatants.ToDictionary(u => u.Id, u => u.Side == Side.Party ? 1 : 0);
            var ratings = request.Combatants.Select(u => new BattleRating
            { UnitId = u.Id, Name = u.Character.Name, Side = u.Side, ScoreTenths = 80, HealthDamage = 65 }).ToArray();
            var result = new BattleResult(request.Id, BattleOutcome.Victory, hp,
                new[] { new BattleEvent(0, BattleEventKind.RoundStarted) }, ratings: ratings);
            Assert.That(run.Party.TryFinishBattle(result, out _), Is.True);
            Assert.That(run.SettleBattle(result, out _), Is.True);
            Assert.That(board.Settled, Is.True);
            Assert.That(board.Questions.All(q => q.Answer >= 0 && q.Answer < q.Options.Length));
            long expected = board.Questions.Select((q, i) => board.EntryFor("a").Slips[i].Stakes[q.Answer] * q.OddsHundredths(q.Answer) / 100).Sum();
            Assert.That(viewer.Prizes, Is.EqualTo(expected));
            book.Settle(board, run.FloorBattles, result, BloodMoonHunt.King);
            Assert.That(viewer.Prizes, Is.EqualTo(expected));
            Assert.That(book.Champions().Single().Name, Is.EqualTo("观众甲"));
        }

        [Test]
        public void AnswersUseActualCombatFactsAndTheSameOddsBothPhonesSawAtLock()
        {
            var board = run.OpenAudienceMarket();
            var all = Enumerable.Range(0, 96).SelectMany(i => PredictionQuestion.Draw(run, new Random(i)))
                .GroupBy(q => q.Kind).Select(g => g.First()).ToArray();
            board.Questions = all;
            var crew = run.Party.Members;
            string a = crew[0].Id, b = crew[1].Id;
            var earlier = JsonUtility.FromJson<FloorBattleRating>("{}");
            earlier.Members = new[] { new FloorMemberRating { UnitId = a, ScoreTenths = 75 },
                new FloorMemberRating { UnitId = b, ScoreTenths = 100 } };
            var last = JsonUtility.FromJson<FloorBattleRating>("{}");
            last.Members = new[] { new FloorMemberRating { UnitId = a, ScoreTenths = 89 },
                new FloorMemberRating { UnitId = b, ScoreTenths = 41 } };
            var ratings = new[] { new BattleRating { UnitId = a, Side = Side.Party, HealthDamage = 45, ShieldDamage = 15,
                Healing = 10, ShieldAbsorbed = 6, ScoreTenths = 89, DebuffLayers = 8, PoisonDamage = 2 },
                new BattleRating { UnitId = b, Side = Side.Party, Fallen = true, ScoreTenths = 41 },
                new BattleRating { UnitId = "enemy", Side = Side.Enemy, HealthDamage = 900, ScoreTenths = 100 } };
            var events = Enumerable.Range(0, 5).Select(i => new BattleEvent(i, BattleEventKind.RoundStarted))
                .Append(new BattleEvent(7, BattleEventKind.Action, a, a, skillBookId: "storm"))
                .Append(new BattleEvent(7, BattleEventKind.SkillVisual, a, b, skillBookId: "storm"))
                .Append(new BattleEvent(7, BattleEventKind.Effect, a, b, skillBookId: "storm")).ToArray();
            var result = new BattleResult("final", BattleOutcome.Victory, new Dictionary<string,int> { [a] = 1, [b] = 0 },
                events, ratings: ratings);
            var book = run.Predictions;
            book.Admit(board, "fan", "甲", "Fan");
            book.Admit(board, "critic", "乙", "Critic");
            int bossQuestion = Array.FindIndex(all, q => q.Kind == PredictionQuestion.Topic.Boss);
            Assert.IsNull(book.Bet(1, "fan", 0, bossQuestion, 0, 300));
            Assert.IsNull(book.Bet(1, "critic", 0, bossQuestion, 1, 800));
            book.Lock(board);
            var boss = all[bossQuestion];
            long writtenOdds = boss.OddsHundredths(0);
            Assert.AreEqual(325, writtenOdds);
            book.Settle(board, new[] { earlier, last }, result, boss.Keys[0]);
            Assert.AreEqual(975, board.EntryFor("fan").Slips[bossQuestion].Prize);
            Assert.Zero(board.EntryFor("critic").Slips[bossQuestion].Prize);
            foreach (var q in all)
            {
                int expected = q.Kind switch
                {
                    PredictionQuestion.Topic.Boss => 0,
                    PredictionQuestion.Topic.Mvp => Array.IndexOf(q.Keys, a),
                    PredictionQuestion.Topic.Survivor => q.Subject == a ? 0 : 1,
                    PredictionQuestion.Topic.Damage or PredictionQuestion.Topic.Healing or PredictionQuestion.Topic.Shield or
                        PredictionQuestion.Topic.Debuffs or PredictionQuestion.Topic.HighScore or PredictionQuestion.Topic.Rounds => 2,
                    PredictionQuestion.Topic.Standing or PredictionQuestion.Topic.Skills => 1,
                    PredictionQuestion.Topic.Poison => 0,
                    _ => -1
                };
                Assert.AreEqual(expected, q.Answer, q.Title);
            }
        }

        [Test]
        public void EarlyLossRefundsUnplayedBossQuestionsAndUnusedChipsCarryToNextFloor()
        {
            var board = run.OpenAudienceMarket();
            var book = run.Predictions;
            var first = book.Admit(board, "a", "甲", "Fan");
            book.Settle(board, Array.Empty<FloorBattleRating>(), null, null);
            Assert.That(board.Questions.All(q => q.Answer == -1));
            Assert.That(first.Chips, Is.EqualTo(10000));
            Assert.That(first.Prizes, Is.Zero);
            var next = run.CaptureProgressCheckpoint();
            next.Floor = 2;
            var restored = Restore(next);
            board = restored.OpenAudienceMarket();
            var same = restored.Predictions.Admit(board, "a", "甲", "Fan");
            Assert.That(same.Chips, Is.EqualTo(20000));
            Assert.That(restored.Predictions.Admit(board, "b", "乙", "Doctor").Chips, Is.EqualTo(10000));
        }
    }
}
