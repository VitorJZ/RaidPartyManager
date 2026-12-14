using System;
using System.Linq;
using System.Collections.Generic;

namespace RaidPartyManager.Domain
{
    public enum PlayerTrait
    {
        None, Warehouse, Scholar, Brawn, Tough, Warded,
        Sturdy, Opener, Vanguard, HelpingHand, Grit,
        Bandages, Rebate, IronGut, RecklessStart, BigMatch,
        LightGear, Distracted, OldWound, SlowHealing, AppearanceFee,
        Watchful, Successor, ShieldPiercer, Unshaken, RearGuard,
        Therapy, Contractor, FrostAffinity, AgileSwap, BackWeighted,
        Finisher, Compensation, CurseWard, Selfless, Warmup,
        LeakyShield, ExposedStart, Disobedient, ColdSensitive, Tuition, Bargaining
    }

    public static class PlayerMarket
    {
        private static readonly (string Name, string Effect, int Percent)[] traits =
        {
            ("", "", 0),
            ("随身库房", "额外获得1个装备栏。", 100),
            ("兼修", "额外获得1个技能栏。", 55),
            ("天生蛮力", "攻击力+1。", 40),
            ("硬骨头", "防御力+1。", 30),
            ("辟邪体质", "特防+1。", 30),
            ("皮实", "最大生命值+2。", 35),
            ("开门红", "每场战斗首次普攻命中时，伤害+2。若同时命中多名敌人，仅对首个目标生效。", 25),
            ("前排担当", "战斗开始时，若自身位于1号位，获得3点护盾。", 25),
            ("搭把手", "第2回合开始时，为身后最近的存活队友恢复2点生命值。", 20),
            ("硬撑", "受到伤害后，若自身存活且生命值不超过一半，获得1层坚毅。每场战斗限1次。", 45),
            ("随身绷带", "战斗胜利时，若自身存活，恢复2点生命值。", 25),
            ("暗拿回扣", "每到1个城镇，首次在商店购买装备时返还2金币。", 15),
            ("铁胃", "每场战斗首次被施加中毒时，抵消其中1层。", 12),
            ("豁命开场", "战斗开始时，失去1点生命值（最低降至1点），并获得1层盛气。", -5),
            ("硬仗奖金", "每场精英战或首领战首次施放技能后，返还1点能量。", 30),
            ("轻装癖", "只穿戴1件装备时，防御力和特防各+1。穿戴至少3件装备时，两者各-1。", 0),
            ("开场走神", "战斗开始时，失去1点能量，最低降至0点。", -18),
            ("旧伤复发", "每场战斗首次因敌人的物理伤害损失生命值后，若自身存活，额外失去1点生命值（最低降至1点）。", -10),
            ("难愈体质", "每场战斗首次在生命值未满时受到治疗，治疗量减少2点，最低为0点。", -12),
            ("到场费", "普通战胜利时，若自身出战且存活，从本场金币奖励中扣除1金币。", -20),
            ("盯梢", "每回合首次普攻命中最后方的敌人时，伤害+1。", 30),
            ("接班人", "每场战斗首次有前方队友倒下时，自身获得1层盛气和2点护盾。", 15),
            ("拆盾手", "无视敌方的护盾。", 65),
            ("见惯阵仗", "每场战斗首次被施加负面状态时，抵消该状态。", 75),
            ("压阵护卫", "战斗开始时，若自身位于4号位，身前最近的存活队友获得2点护盾。", 10),
            ("公费理疗", "营地休息时，自身额外恢复2点生命值。", 8),
            ("委托熟客", "交付城镇委托时，队伍每有1名持有此特性的存活成员，额外获得2金币。", 10),
            ("冰霜亲和", "对冰冻的敌人额外造成50%的伤害。", 45),
            ("临场调位", "战斗开始时，若自身站位与上次出战时不同，获得1层迅捷。", 12),
            ("重心靠后", "位于1号位或2号位时，防御力-1，最低为0点。位于3号位或4号位时，特防+1。", 0),
            ("挑软柿子", "普攻时，若目标生命值不超过一半，伤害+1。否则伤害-1，最低为1点。", 0),
            ("工伤赔偿", "每场战斗首次倒下时，其他存活队友各获得2点护盾。若战斗胜利，从本场金币奖励中扣除最多2金币。", 0),
            ("硬扛诅咒", "每场战斗首次受到诅咒时，若能量不少于1点，消耗1点能量抵消本次诅咒。", 0),
            ("舍己救人", "使用治疗技能时，对队友的治疗量+1，对自身的治疗量-1。", 10),
            ("还在热身", "第1回合无法施放技能。第2回合开始时，若自身存活，获得1层迅捷。", -5),
            ("护盾漏风", "每场战斗首次获得护盾时，获得的护盾减少2点，最低为0点。", -8),
            ("开场露怯", "战斗开始时，自身获得1层破绽。", -15),
            ("不服调度", "战斗开始时，若自身站位与上次出战时不同，获得1层萎靡。", -5),
            ("怕冷", "每场战斗首次被施加寒冷时，额外获得1层寒冷。", -8),
            ("技能外包", "学习技能时，队伍额外支付2金币培训费。金币不足时，无法学习该技能。", -10),
            ("讨价还价", "队伍中每有1份此特性，普通装备和技能书的回收价格提高原价的20%。基础回收价格为原价的50%，可超过原价。", 20),
        };

        // Indexed by roster number. Evolution keeps the family price within 25% of its first form.
        // Prices are for an untrained character before trait and learned-skill premiums.
        private static readonly int[] prices = { 0,
            80, 95, 95, 80, 95, 100, 85, 105, 100,
            80, 95, 100, 80, 90, 100, 70, 85, 85,
            85, 105, 105, 90, 110, 110, 80, 95, 95,
            70, 85, 90, 80, 80, 60, 115, 110, 100, 95,
            85, 105, 110, 115 };
        private static readonly int[] skillRates = { 0, 15, 23, 20, 35, 15, 30, 13, 15, 18, 25, 18, 23, 10, 28, 8, 28, 10, 30, 20, 13, 20, 23, 30, 38, 40, 38, 43, 43, 50, 55, 30, 30, 35, 35, 0, 0, 0, 30 };
        public static int Count(PlayerTrait wanted, PlayerTrait first, PlayerTrait second) =>
            wanted == PlayerTrait.None ? 0 : (first == wanted ? 1 : 0) + (second == wanted ? 1 : 0);

        public static string Describe(PlayerTrait first, PlayerTrait second) => second == PlayerTrait.None
            ? Describe(first) : Describe(first) + "\n" + Describe(second);

        public static Stats GearAndPosition(PlayerTrait trait, int gear, int? position, Stats stats, PlayerTrait second = PlayerTrait.None)
        {
            int light = Count(PlayerTrait.LightGear, trait, second), weighted = Count(PlayerTrait.BackWeighted, trait, second);
            if (light + weighted == 0) return stats;
            int gearBonus = light * (gear == 1 ? 1 : gear >= 3 ? -1 : 0);
            int front = position is 1 or 2 ? -weighted : 0;
            int rear = position is 3 or 4 ? weighted : 0;
            return new Stats(stats.Attack, Math.Max(0, stats.Defense + gearBonus + front),
                Math.Max(0, stats.SpecialDefense + gearBonus + rear), stats.Health);
        }
        public static int TraitCount => traits.Length - 1;
        public static (string Name, string Effect) Details(PlayerTrait trait)
        {
            var entry = traits[(int)trait];
            return (entry.Name, entry.Effect);
        }
        public static string Describe(PlayerTrait trait)
        {
            var entry = Details(trait);
            return trait == PlayerTrait.None ? "特性：无" : $"特性：{entry.Name}　{entry.Effect}";
        }
        public static int BaseValue(CharacterDefinition character) =>
            character.RosterNumber > 0 && character.RosterNumber < prices.Length ? prices[character.RosterNumber] : 18;
        public static double SkillPremium(SkillBookDefinition skill)
        {
            if (skill?.BossExclusive == true) return 100;
            if (skill?.RetroRevision == true)
                switch (skill.SkillEffect)
                {
                    case SkillEffect.DoubleTime: return 16;
                    case SkillEffect.DawnPrelude: return 18;
                    case SkillEffect.ShieldRush: return 22;
                    case SkillEffect.CometArrow: return 23;
                    case SkillEffect.StarChorus: return 30;
                }
            if (skill == null || !skill.Id.StartsWith("skill-book-", StringComparison.Ordinal) ||
                !int.TryParse(skill.Id.Substring(11), out int id) || id < 1 || id >= skillRates.Length) return 0;
            return skillRates[id] * (skill.Cost <= Rules.DefaultEnergy ? 1d : .25d);
        }

        public static int Value(CharacterDefinition character, PlayerTrait trait, IEnumerable<SkillBookDefinition> learned = null,
            int trainingSessions = 0, PlayerTrait second = PlayerTrait.None)
        {
            var skills = (learned ?? Enumerable.Empty<SkillBookDefinition>()).Where(skill => skill != null).ToArray();
            var rates = skills.Where(skill => !skill.BossExclusive).Select(SkillPremium).Where(rate => rate > 0).ToList();
            double total = rates.Count == 0 ? 0 : .6 * rates.Sum() + .4 * rates.Max();
            int ordinary = (int)Math.Round(BaseValue(character) * (1 + (traits[(int)trait].Percent + traits[(int)second].Percent) / 100d) * (1 + total / 100), MidpointRounding.AwayFromZero);
            int trainingPremium = Math.Max(trainingSessions, (int)Math.Round(ordinary * trainingSessions / 10d, MidpointRounding.AwayFromZero));
            int value = (ordinary + trainingPremium) * (1 + skills.Count(skill => skill.BossExclusive));
            return character.IsSuper ? 3 * value : value;
        }
    }
}
