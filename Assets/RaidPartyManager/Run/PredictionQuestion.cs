using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Run
{
    [Serializable]
    public sealed class PredictionQuestion
    {
        public enum Topic { Boss, Survivor, Mvp, Damage, Healing, Shield, HighScore, Standing, Rounds, Poison, Debuffs, Skills }
        public Topic Kind;
        public string Title, Detail, Subject;
        public string[] Options, Keys;
        public int[] Thresholds;
        public long[] Pools;
        public int Answer = -1;

        // Every option opens with the same virtual liquidity, so the first viewer also sees finite odds.
        public long OddsHundredths(int option) =>
            (Pools.Sum() + (long)AudienceContest.Minimum * Pools.Length) * 100 / (Pools[option] + AudienceContest.Minimum);

        public static PredictionQuestion[] Draw(AdventureRun run, Random random)
        {
            var crew = run.Party.Members.OrderBy(m => m.Position ?? int.MaxValue).ToArray();
            string Display(MemberView m) => crew.Count(p => p.Character.Name == m.Character.Name) == 1
                ? m.Character.Name : m.Character.Name + "（开盘" + (m.Position.HasValue ? m.Position + "号位" : "替补" + (Array.IndexOf(crew, m) + 1)) + "）";
            var stories = new List<PredictionQuestion>();
            if (crew.Length > 0)
            {
                var subject = crew[random.Next(crew.Length)];
                stories.Add(new PredictionQuestion { Kind = Topic.Survivor, Subject = subject.Id,
                    Title = Display(subject) + " 会站到本层最终首领战结束吗？",
                    Detail = "按战斗结束瞬间判定。替补、撤退和倒下均计为否，升阶后仍算同一人。",
                    Options = new[] { "会", "不会" } });
                stories.Add(new PredictionQuestion { Kind = Topic.Mvp, Title = "谁会成为本层的 MVP？",
                    Detail = "累计每场出战评分。并列时先比单场最高分，再按首次出场顺序。新队员归入其他队员。",
                    Keys = crew.Select(m => m.Id).ToArray(),
                    Options = crew.Select(Display).Append("其他队员").ToArray() });
            }
            var bosses = run.Floor switch
            {
                1 => new[] { ("EnemyBlockadeAdmiral", "封港提督"), ("EnemyDrownedLanternRay", "沉灯巨魟") },
                2 => new[] { ("EnemyNamelessKing", "无名葬王"), ("EnemySepulchralMatron", "守墓圣母") },
                3 => new[] { ("EnemyRoyalEngine", "末班皇车"), ("EnemyAstralGovernor", "天球摄政"), ("EnemyCrucibleRegent", "熔心执政官") },
                _ => Array.Empty<(string, string)>()
            };
            if (bosses.Length > 1)
                stories.Add(new PredictionQuestion { Kind = Topic.Boss, Title = "谁会守在本层尽头？",
                    Keys = bosses.Select(b => b.Item1).ToArray(), Options = bosses.Select(b => b.Item2).ToArray() });

            int floor = run.Floor;
            var combat = new List<PredictionQuestion>
            {
                Range(Topic.Damage, "讨伐队能打出多少总伤害？", "计入生命和护盾受到的有效伤害。", 30 * floor, 60 * floor, 100 * floor),
                Range(Topic.Healing, "讨伐队能恢复多少生命？", "只计有效治疗。", 1, 10 * floor, 25 * floor),
                Range(Topic.Shield, "我方护盾能挡下多少伤害？", "", 1, 6 * floor, 15 * floor),
                Range(Topic.Debuffs, "讨伐队能施加多少层负面状态？", "", 1, 8, 20),
                Range(Topic.Standing, "战斗结束时有几名队员站在场上？", "以结算前的出战状态为准。", 1, 2, 3, 4),
                Range(Topic.Rounds, "战斗会打到第几回合？", "", 3, 5, 8),
                new PredictionQuestion { Kind = Topic.HighScore, Title = "我方单人最高评分会落在哪档？",
                    Thresholds = new[] { 60, 80, 100 }, Options = new[] { "低于 6.0", "6.0～7.9", "8.0～9.9", "10.0 满分" } },
                new PredictionQuestion { Kind = Topic.Poison, Title = "讨伐队能打出中毒伤害吗？", Options = new[] { "能", "不能" } },
                Range(Topic.Skills, "讨伐队会施放多少次技能书招式？", "一次施放的多段命中只算一次。", 1, 3, 6)
            };
            foreach (var q in combat) q.Title = "最终首领战 · " + q.Title;
            var choices = stories.OrderBy(_ => random.Next()).Take(2).ToList();
            choices.AddRange(combat.OrderBy(_ => random.Next()).Take(5 - choices.Count));
            foreach (var q in choices) q.Pools = new long[q.Options.Length];
            return choices.ToArray();
        }

        static PredictionQuestion Range(Topic kind, string title, string detail, params int[] starts)
        {
            var labels = new List<string>();
            int low = 0;
            foreach (int start in starts)
            {
                labels.Add(start - 1 == low ? low.ToString() : $"{low}～{start - 1}");
                low = start;
            }
            labels.Add(low + " 及以上");
            return new PredictionQuestion { Kind = kind, Title = title, Detail = detail, Options = labels.ToArray(), Thresholds = starts };
        }

        internal int Resolve(IReadOnlyList<FloorBattleRating> history, BattleResult result, string boss)
        {
            if (Kind == Topic.Mvp)
            {
                var winner = history.SelectMany(f => f.Members).Where(m => !string.IsNullOrEmpty(m.UnitId))
                    .GroupBy(m => m.UnitId).OrderByDescending(g => g.Sum(m => m.ScoreTenths))
                    .ThenByDescending(g => g.Max(m => m.ScoreTenths)).FirstOrDefault();
                if (winner == null) return -1;
                int found = Array.IndexOf(Keys, winner.Key);
                return found < 0 ? Keys.Length : found;
            }
            // An expedition can end before its floor boss. Such questions return the stakes to their owners.
            if (string.IsNullOrEmpty(boss) || result == null) return -1;
            if (Kind == Topic.Boss) return Array.IndexOf(Keys, boss);
            var allies = result.Ratings.Where(r => r.Side == Side.Party).ToArray();
            if (allies.Length == 0) return -1;
            bool Standing(BattleRating r) => !r.Retreated && !r.Fallen && result.HealthById.TryGetValue(r.UnitId, out int hp) && hp > 0;
            if (Kind == Topic.Survivor) return allies.Any(r => r.UnitId == Subject && Standing(r)) ? 0 : 1;
            if (Kind == Topic.Poison) return allies.Any(r => r.PoisonDamage > 0) ? 0 : 1;
            long value = Kind switch
            {
                Topic.Damage => allies.Sum(r => r.Damage),
                Topic.Healing => allies.Sum(r => r.Healing),
                Topic.Shield => allies.Sum(r => r.ShieldAbsorbed),
                Topic.Debuffs => allies.Sum(r => r.DebuffLayers),
                Topic.HighScore => allies.Max(r => r.ScoreTenths),
                Topic.Standing => allies.Count(Standing),
                Topic.Rounds => result.Events.Count(e => e.Kind == BattleEventKind.RoundStarted),
                Topic.Skills => result.Events.Count(e => e.Kind == BattleEventKind.Action && !string.IsNullOrEmpty(e.SkillBookId) && allies.Any(r => r.UnitId == e.ActorId)),
                _ => throw new InvalidOperationException("Unknown prediction.")
            };
            return Thresholds.Count(start => value >= start);
        }
    }
}
