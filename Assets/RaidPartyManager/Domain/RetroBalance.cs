using System;
using System.Collections.Generic;
using System.Linq;
using static RaidPartyManager.Domain.EquipmentEffect;
using static RaidPartyManager.Domain.SkillEffect;

namespace RaidPartyManager.Domain
{
    // Project the same authored content into the console edition. Never edit a shared
    // asset or a saved instance in place. Catalogue IDs also identify old save entries.
    public static class RetroBalance
    {
        public static readonly IReadOnlyList<EquipmentDefinition> Additions = Array.AsReadOnly(new[]
        {
            Piece("rain-stone", "积雨石", RainStone, 3, 21, new Stats(0, 0, 1, 0)),
            Piece("bee-pin", "蜂刺徽针", BeePin, 3, 23),
            Piece("kindling-lamp", "引火灯", KindlingLamp, 2, 36),
            Piece("warm-bell", "回春铃", WarmBell, 2, 39),
            Piece("thorn-buckle", "荆棘盾扣", ThornBuckle, 2, 33, new Stats(0, 0, 0, 3)),
            Piece("frost-hammer", "裂冰锤", FrostHammer, 1, 52, new Stats(1, 0, 0, 0)),
            Piece("trial-cask", "试饮酒桶", TrialCask, 1, 54),
            Piece("chorus-drum", "战歌鼓", ChorusDrum, 0, 78),
            Piece("riveted-shield", "铆钉圆盾", RivetedShield, 3, 23),
            Piece("shatter-chime", "碎盾风铃", ShatterChime, 2, 36, new Stats(0, 0, 0, 2)),
            Piece("storm-fork", "唤雷音叉", StormFork, 2, 39),
            Piece("duet-score", "合奏乐谱", DuetScore, 1, 56),
            Piece("relay-ring", "接力指环", RelayRing, 3, 24, new Stats(1, 0, 0, 0)),
            Piece("star-shuttle", "追星飞梭", StarShuttle, 1, 55)
        });

        public static readonly IReadOnlyList<SkillBookDefinition> ExtraBooks = Array.AsReadOnly(new[]
        {
            Scroll("shield-rush", "冲城盾击", ShieldRush, SkillRequirement.Melee, 1, 2),
            Scroll("dawn-prelude", "破晓前奏", DawnPrelude, SkillRequirement.Support, 1, 3),
            Scroll("star-chorus", "群星合鸣", StarChorus, SkillRequirement.Mage, 2, 1),
            Scroll("comet-arrow", "彗星贯射", CometArrow, SkillRequirement.Archer, 2, 2),
            Scroll("double-time", "疾风二拍", DoubleTime, SkillRequirement.None, 1, 3)
        });

        private static SkillBookDefinition Scroll(string id, string name, SkillEffect effect,
            SkillRequirement requirement, int cost, int tier)
        {
            var book = new SkillBookDefinition(id, name, "", requirement, cost, tier, effect, retroRevision: true);
            return new SkillBookDefinition(id, name, FusionEffects.Describe(book, 1, default),
                requirement, cost, tier, effect, retroRevision: true);
        }

        private static EquipmentDefinition Piece(string id, string name, EquipmentEffect effect,
            int tier, int price, Stats bonus = default)
        {
            var item = new EquipmentDefinition(id, name, bonus, effect: effect, tier: tier, price: price);
            return new EquipmentDefinition(id, name, bonus, FusionEffects.Describe(item, 1, bonus), effect, tier, price);
        }

        public static EquipmentDefinition Gear(EquipmentDefinition item)
        {
            if (item == null || !item.AvailableInRegularPool) return item;
            var bonus = item.Effect switch
            {
                Bludgeon or PoisonRecipe => new Stats(1, 0, 0, 0),
                WitchDoctorDoll or MurkyWater => new Stats(0, 0, 0, 2),
                _ => default
            };
            if (bonus.Attack == 0 && bonus.Health == 0) return item;
            var stats = item.Bonus + bonus;
            return new EquipmentDefinition(item.Id, item.Name, stats, FusionEffects.Describe(item, 1, stats),
                item.Effect, item.Tier, item.Price, item.CanDropInBattle);
        }

        public static SkillBookDefinition Book(SkillBookDefinition book)
        {
            if (book.BossExclusive) return book;
            int cost = book.SkillEffect switch
            {
                FleshFeast => 1,
                HookArrow or TwinCover or FieldMedic => 2,
                NightWatch => 3,
                Intercept => 4,
                SiegeBolt or BackPay => 5,
                ThunderVerdict => 6,
                _ => book.Cost
            };
            bool changed = book.SkillEffect is WarCry or HeroicAnthem or StoneGuard;
            if (!changed && cost == book.Cost) return book;
            var revised = new SkillBookDefinition(book.Id, book.Name, book.Description, book.Requirement, cost,
                book.Tier, book.SkillEffect, retroRevision: true);
            return !changed ? revised : new SkillBookDefinition(book.Id, book.Name, FusionEffects.Describe(revised, 1, default),
                book.Requirement, cost, book.Tier, book.SkillEffect, retroRevision: true);
        }

        public static CharacterDefinition Character(CharacterDefinition c)
        {
            var stats = c.Id switch
            {
                "Chant" => new Stats(3, 0, 0, 20),
                "GoldHunter" => new Stats(4, 0, 0, 12),
                "GildedMerchant" or "RelicHunter" => new Stats(5, 1, 1, 13),
                "DawnHealer" => new Stats(3, 1, 2, 10),
                "RadiantMixer" => new Stats(5, 1, 2, 11),
                "ShieldCommander" => new Stats(4, 4, 4, 14),
                "EnemyDrownedLanternRay" => new Stats(6, 2, 3, 50),
                BloodMoonHunt.Envoy => new Stats(8, 3, 3, 42),
                BloodMoonHunt.Wolf => new Stats(10, 4, 4, 155),
                BloodMoonHunt.Bear => new Stats(11, 5, 5, 188),
                BloodMoonHunt.Spider => new Stats(13, 5, 5, 215),
                BloodMoonHunt.Bat => new Stats(14, 5, 6, 224),
                BloodMoonHunt.Knight => new Stats(15, 6, 6, 255),
                BloodMoonHunt.Twins => new Stats(15, 6, 6, 226),
                _ => c.BaseStats
            };
            var behavior = c.EnemyBehavior;
            var text = c.CoreTraitText;
            if (behavior != null && BloodMoonHunt.IsBoss(c.Id))
            {
                behavior = new EnemyBehaviorDefinition(behavior.Actions,
                    c.Id == BloodMoonHunt.Bear ? HuntTactics.BearWard : behavior.OpeningShield,
                    behavior.PhaseThresholdPercent, behavior.PhaseAttackBonus, behavior.Reinforcement, retroHunt: true);
                // The bear's authored text describes the classic opening stack.
                string rule = HuntTactics.For(c.Id).Rule;
                text = c.Id == BloodMoonHunt.Bear ? rule : text + rule;
            }
            if (c.Id == BloodMoonHunt.Envoy && behavior != null)
            {
                var actions = behavior.Actions.Select(a => a.Kind is EnemyActionKind.Heal or EnemyActionKind.Shield
                    ? new EnemyActionDefinition(a.Name, a.Weight, a.Kind, a.Target, a.Kind == EnemyActionKind.Heal ? 6 : 5,
                        a.DamageType, a.Status, a.Layers, a.RequiresCharge, a.DelayDecay) : a);
                behavior = new EnemyBehaviorDefinition(actions, behavior.OpeningShield,
                    behavior.PhaseThresholdPercent, behavior.PhaseAttackBonus, behavior.Reinforcement);
                text = "可造成魔法伤害，或对攻击力最高的对手施加1层萎靡。支援时，为生命值比例最低的友方恢复6点生命值或提供5点护盾。";
            }
            var specialty = c.RosterNumber > 0 ? RetroPassives.For(c.Id) : RetroPassive.None;
            if (stats.Equals(c.BaseStats) && c.InnateSpells.Count == 0 && behavior == c.EnemyBehavior && c.Specialty == specialty) return c;
            return new CharacterDefinition(c.Id, c.Name, c.Profession, c.Personality, stats, c.ActionInterval,
                c.BasicAttack, c.Skill, c.RosterNumber, c.Stage, c.Reach, c.Trait, c.TraitPower, text,
                c.BattleFormId, c.EvolutionIds, c.Rank, c.PositionSlots, behavior, c.InnateSpells.Select(Book), specialty);
        }
    }
}
