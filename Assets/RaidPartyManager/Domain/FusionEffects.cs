using System;
using System.Collections.Generic;
using static RaidPartyManager.Domain.EquipmentEffect;

namespace RaidPartyManager.Domain
{
    internal static class FusionEffects
    {
        internal static bool CanUpgrade(EquipmentDefinition item)
        {
            if (item.Quality == ItemQuality.Diamond) return false;
            if (item is SkillBookDefinition book) return book.SkillEffect is not (SkillEffect.None or SkillEffect.MoonKiss);
            if (item.Quality == ItemQuality.Gold && item.Effect is (PanaceaBottle or ElvenCharm)) return false;
            var bonus = item.Bonus;
            if (bonus.Attack + (long)bonus.Defense + bonus.SpecialDefense + bonus.Health > 0) return true;
            return EquipmentText(item.Effect, item.Multiplier * 2) != null;
        }

        internal static string Describe(EquipmentDefinition item, int m, Stats bonus)
        {
            if (item is SkillBookDefinition book) return SkillText(book, m);
            string effect = EquipmentText(item.Effect, m);
            // Some older saves contain enhanced items that no longer have a recipe.
            effect ??= item.Effect switch
            {
                FireRing or LightningRing => item.Description + $"普通攻击的基础伤害变为原来的{m}倍。",
                RebelEarring => $"装备者的治疗改为对1名敌人造成魔法伤害，基础伤害等于原治疗量的{m}倍。",
                _ => item.Description
            };
            var parts = new List<string>();
            if (bonus.Attack > 0) parts.Add($"攻击力+{bonus.Attack}");
            if (bonus.Defense > 0) parts.Add($"防御力+{bonus.Defense}");
            if (bonus.SpecialDefense > 0) parts.Add($"特防+{bonus.SpecialDefense}");
            if (bonus.Health > 0) parts.Add($"最大生命值+{bonus.Health}");
            if (parts.Count == 0) return effect;
            string stats = string.Join("，", parts) + "。";
            return item.Effect == None || string.IsNullOrEmpty(effect) ? stats : stats + effect;
        }

        internal static string EquipmentText(EquipmentEffect effect, int m) => effect switch
        {
            RainStone => $"开战时，对最前方的{m}名敌人各施加1层潮湿。",
            BeePin => $"每回合首次攻击命中时，施加{m}层中毒。",
            KindlingLamp => $"施放技能后，获得{2 * m}层余烬。",
            WarmBell => $"每回合首次使友方恢复生命值时，为该友方提供{3 * m}点护盾。可作用于自身。",
            ThornBuckle => $"回合开始时，若已有护盾，获得{m}层荆棘。",
            FrostHammer => $"每回合首次攻击命中带寒冷或冰冻的目标时，追加{4 * m}点雷电伤害。",
            TrialCask => $"第1回合开始时，触发{m}次盛气药水的效果。酒桶不会消耗。",
            ChorusDrum => $"战斗开始和本场首次施放技能后，全体友方各获得{m}层盛气。",
            RivetedShield => $"开战时获得{5 * m}点护盾。",
            ShatterChime => $"每回合首次被敌方击破护盾且存活时，对全体敌人造成{2 * m}点真实伤害。",
            StormFork => $"每回合我方首次施法后，对生命值最低的敌人造成{3 * m}点雷电伤害。",
            DuetScore => $"本场每名友方首次施法后，自身获得{m}层盛气和{2 * m}点护盾。",
            RelayRing => $"全队普攻每命中3次，自身获得{m}层盛气。",
            StarShuttle => $"全队普攻每命中3次，对最后方的敌人造成{5 * m}点真实伤害。",
            WolfEye => $"每次攻击时，对同一目标追加{m}次攻击。追加攻击不会再次触发赤瞳。",
            ThornPaw => $"战斗开始时，获得{10 * m}层荆棘。",
            HeadlessCrown => $"战斗开始时，获得{3 * m}层无敌。无敌期间免疫所有伤害，回合结束时减少1层。",
            CrimsonHourglass => $"回合结束时，每名友方从攻击力、防御力、特防中随机提高2项，每项+{m}，持续至战斗结束。",
            StaticPrism => $"攻击时，装备者和目标身上的状态合计每有1层，额外造成{m}次雷电伤害，每次1点。",
            ThunderEye => $"造成的雷电伤害+{2 * m}。",
            WindChime => $"每次造成伤害时，伤害+{m}。",
            EchoChalice => $"能量上限+{2 * m}。",
            IceRing => $"攻击命中后，对目标及其前后相邻的敌人各施加{m}层寒冷。",
            LifePendant => $"回合结束时，恢复{2 * m}点生命值。",
            ElvenCharm => $"受到致命伤害时，抵挡该次伤害并将生命值恢复至最大生命值的{Math.Min(100, 50 * m)}%。触发后消耗。",
            HealingRing => $"装备者受到的治疗量变为原来的{2 * m}倍。",
            WindGlove when 30 * m >= 100 => "普通攻击后，必定再攻击1次，并有20%概率再攻击1次。",
            WindGlove => $"普通攻击后，有{30 * m}%概率再攻击1次。",
            GreedyHand => $"装备者的攻击力、防御力和特防分别变为友方对应属性最高值的{m}倍。",
            GuardianBanner => $"后方所有队友的防御力提高，提高值为装备者防御力的{m}倍。",
            ScarletRose => $"将装备者的防御力和特防转为攻击力。每转化1点，攻击力+{m}。",
            ImperialSeal => $"装备者的攻击力变为场上所有同职业单位攻击力总和的{m}倍，包含自己和敌人。",
            VigorPotion => $"获得{3 * m}层盛气。",
            SwiftPotion => $"获得{3 * m}层迅捷。",
            ResolvePotion => $"获得{3 * m}层坚毅。",
            GreedPotion => $"获得{m}层贪婪。",
            ThornsPotion => $"获得{2 * m}层荆棘。",
            PurityPotion => $"获得{2 * m}层纯净。",
            RecruitmentNotice => $"战斗开始时，召唤至多{m}名援军填补空位。成功召唤后消耗。战斗结束时，存活的援军加入队伍。",
            RubyPendant => $"攻击造成物理伤害时，恢复相当于实际物理伤害{50 * m}%的生命值，向下取整。",
            ArcaneCrystal => $"造成魔法伤害时，恢复相当于实际魔法伤害{50 * m}%的生命值，向下取整。",
            WitchDoctorDoll => $"场上任意单位受到中毒伤害时，装备者恢复相当于实际中毒伤害{m}倍的生命值。",
            EagleEye => $"攻击时，装备者与目标之间每有1个单位，本次攻击的攻击力+{2 * m}。",
            FirstFire => $"回合结束时，获得{m}层余烬。",
            RitualMask => $"回合结束时，双方的回合结束效果额外结算{m}次，包括被动、装备效果、中毒伤害和状态衰减。",
            MurkyWater => $"装备者每喝1瓶药水，额外触发{m}次该药水的效果。",
            InsightTotem => $"回合开始时，对1名敌人施加{m}层破绽。",
            Bludgeon => $"本场战斗首次攻击时，对目标施加{m}层受伤。",
            LoneWolf => $"我方每有1个空位，装备者造成的伤害+{50 * m}%。",
            PoisonRecipe => $"施加中毒时，额外施加{2 * m}层中毒。",
            CounterHorn => $"受到攻击时，对攻击者反击{m}次。反击不会触发反击。",
            Bagua => $"在奇数号位时，攻击命中后对目标施加{m}层寒冷。在偶数号位时，攻击额外造成{3 * m}点火焰伤害。",
            Megaphone => $"回合结束时，随机传给有空装备栏的队友。回合开始时，本场每传递过1次，当前装备者就获得{m}点攻击力并恢复{m}点生命值。",
            TreeRoot => $"装备后无法卸下，装备者不能换位。每次恢复生命值时，对全体敌人各造成相当于实际恢复量{m}倍的雷电伤害。",
            ExecutionMask => $"每回合首次攻击时，额外造成目标最大生命值{10 * m}%的真实伤害，向下取整，至少1点。同时装备多个面具时，只取伤害最高的一件。",
            PanaceaBottle => "每瓶药水使用后必定保留，下回合可再次使用。",
            LionGoldStatue => $"队伍每拥有1枚金币，相邻队友造成的伤害+{m}%。",
            MoneyTreeBranch => $"每次攻击时，获得{2 * m}枚金币。",
            HarborWhistle => $"每回合首次攻击时，对最后方的敌人造成{4 * m}点雷电伤害。",
            SunkenFrostChain => $"战斗开始时，对全体敌人各施加{2 * m}层寒冷。",
            FacelessCrown => $"战斗开始时，获得{5 * m}点护盾。本场首次低于50%最大生命值时，再获得{5 * m}点护盾和{2 * m}层盛气。",
            ColdSoulReliquary => $"战斗开始时，装备者获得{5 * m}点护盾，相邻队友各获得{3 * m}点护盾。护盾耗尽前，受护者攻击命中后对目标施加{2 * m}层寒冷。多个圣匣的寒冷效果只取最高值。",
            StoneArmor => $"回合开始时，获得{2 * m}点护盾。",
            PressureGovernor => $"战斗开始时，获得{10 * m}点护盾和{2 * m}层盛气。",
            CelestialGyro => $"回合开始时，获得{m}层盛气和{3 * m}点护盾。",
            CrucibleHeart => $"回合结束时，恢复{4 * m}点生命值。",
            ZuixianGourd => $"任意友方（含自己）每触发1次药水效果，装备者本场战斗攻击力+{2 * m}。多个葫芦可叠加，增幅无上限。",
            _ => null
        };

        private static string SkillText(SkillBookDefinition book, int m)
        {
            string Attack(int coefficient, int flat) => $"（{coefficient * m}×攻击力+{flat * m}）";
            return book.SkillEffect switch
            {
                SkillEffect.ShieldRush => $"自身获得{4 * m}点护盾，再对最前方敌人造成（{(m == 1 ? "" : m + "×")}攻击力+当前护盾）点物理伤害。",
                SkillEffect.DawnPrelude => $"最前方的2名友方各获得{3 * m}点护盾和{m}层盛气。",
                SkillEffect.StarChorus => $"对全体敌人造成{Attack(1, 1)}点魔法伤害。本场每有1名其他友方施过法，伤害+{3 * m}。",
                SkillEffect.CometArrow => $"对最后方敌人造成{Attack(1, 2)}点真实伤害。本场全队普攻每命中3次，伤害+{3 * m}。",
                SkillEffect.DoubleTime => $"对同一目标连续普攻{2 * m}次，每次攻击力减半，向上取整。",
                SkillEffect.WarCry when book.RetroRevision => $"获得{m}层盛气，下一次攻击造成{2 * m}倍伤害。",
                SkillEffect.WarCry => $"下一次攻击造成{2 * m}倍伤害。",
                SkillEffect.BlazingFire => $"对全体敌人各造成{Attack(1, 1)}点火焰伤害。",
                SkillEffect.AbsoluteZero => $"对最多{2 * m}名敌人各施加1层冰冻。",
                SkillEffect.Sunshine => $"全体友方各恢复{3 * m}点生命值。",
                SkillEffect.StoneGuard when book.RetroRevision => $"获得{3 * m}点护盾。接下来{m}次受到超过7点的伤害时，免疫该次伤害。",
                SkillEffect.StoneGuard => $"接下来{m}次受到超过7点的伤害时，免疫该次伤害。",
                SkillEffect.HealingHands => $"为1名友方恢复{10 * m}点生命值。",
                SkillEffect.SweepNextAttack => $"下一次攻击改为攻击全体敌人，对每名敌人造成{m}倍伤害。",
                SkillEffect.LightningWhip => $"对1名敌人造成{3 * m}点雷电伤害。每有1名存活的敌人，额外对同一目标造成1次该伤害。",
                SkillEffect.ToxicMist => $"对1名敌人施加中毒，层数等于自身攻击力的{m}倍。若友方有能中毒且可被治疗的巫医玩偶装备者，有30%概率改为对其施加中毒，可选中自身。",
                SkillEffect.FleshFeast => $"吞食1具敌人的尸体，自身最大生命值永久+{m}，并恢复{3 * m}点生命值。",
                SkillEffect.Sidestep => $"自身获得{2 * m}层迅捷和{2 * m}层盛气。",
                SkillEffect.GoldenBell => $"从本回合起，全体友方免疫来自敌人的伤害，持续{m}回合。",
                SkillEffect.FieryEyes => $"对全体敌人各施加{m}层破绽。",
                SkillEffect.CrimsonReap => $"对1名敌人造成自身攻击力{m}倍的真实伤害，并恢复等同于目标实际损失的生命值。",
                SkillEffect.HeroicAnthem when book.RetroRevision => $"清除全体友方的负面状态。每为一人清除1种，该友方获得{3 * m}点护盾。",
                SkillEffect.HeroicAnthem => $"全体友方各获得{m}层纯净，清除其他状态。",
                SkillEffect.Intimidate => $"对全体敌人各施加{m}层眩晕。",
                SkillEffect.Earthquake => $"对1名敌人及其相邻敌人各造成{Attack(1, 3)}点物理伤害。",
                SkillEffect.CloudPiercer => $"对1名敌人造成真实伤害。目标当前生命值每满5点，造成{m}点伤害，至少造成{m}点。",
                SkillEffect.HookArrow => $"对最后方的敌人造成{Attack(1, 3)}点物理伤害。若目标存活，再施加{m}层破绽。",
                SkillEffect.TwinCover => $"自身和身后最近的队友各获得{4 * m}点护盾。若该队友的生命值不超过一半，改为给该队友{7 * m}点护盾。",
                SkillEffect.FieldMedic => $"清除1名友方的中毒和诅咒，再为其恢复{8 * m}点生命值。每清除1种状态，额外恢复{2 * m}点生命值。",
                SkillEffect.ColdTide => $"对全体敌人各造成{Attack(1, 1)}点魔法伤害，再对存活的目标各施加{2 * m}层寒冷。",
                SkillEffect.BronzeMirror => $"自身获得{20 * m}点护盾。该护盾抵挡敌人造成的伤害时，对伤害来源造成等量伤害。",
                SkillEffect.NightWatch => $"全体友方各恢复{3 * m}点生命值。接下来2个回合开始时，全体友方各再恢复{2 * m}点生命值。",
                SkillEffect.SiegeBolt => $"移除1名敌人的全部护盾，对其造成{Attack(2, 4)}点物理伤害，对其相邻敌人各造成{Attack(1, 2)}点物理伤害。",
                SkillEffect.Intercept => $"本回合和下回合，替队友承受最多{3 * m}次敌方单体攻击。每次仅承受25%的伤害。",
                SkillEffect.BackPay => $"使1名倒下的队友以{Math.Min(100, 40 * m)}%最大生命值复活，并获得{5 * m}点护盾。该队友能量清零，本回合无法行动。",
                SkillEffect.ThunderVerdict => $"蓄力至下回合开始。若自身仍能攻击且未被眩晕或冰冻，对全体敌人各造成{Attack(2, 6)}点雷电伤害。",
                SkillEffect.BlockadeSalvo => $"对最后方的2名敌人各造成{Attack(1, 3)}点物理伤害，再对存活的目标各施加{m}层破绽。",
                SkillEffect.DeepwaterSurge => $"对1名敌人造成{Attack(1, 3)}点魔法伤害。若目标存活，再施加{3 * m}层寒冷。无论目标是否倒下，其余敌人各获得{m}层寒冷。",
                SkillEffect.BurialEdict => $"对最前方的敌人造成{Attack(2, 2)}点物理伤害，再对全体存活的敌人各施加{2 * m}层诅咒。",
                SkillEffect.LongNightPrayer => $"清除全体友方的负面状态，再为每名友方恢复{5 * m}点生命值并提供{5 * m}点护盾。",
                SkillEffect.ExpressClearance => $"对最前方的2名敌人各造成{Attack(1, 4)}点物理伤害，再对存活的目标各施加{2 * m}层破绽。",
                SkillEffect.MeridianTransit => $"对全体敌人各造成{Attack(1, 2)}点魔法伤害。",
                SkillEffect.AnnealingOrder => $"全体友方各恢复{4 * m}点生命值并获得{6 * m}点护盾。",
                SkillEffect.VenomSurge => $"消耗全部剩余能量。每消耗1点能量，对全体敌人各施加{3 * m}层中毒，自身获得{m}层中毒。",
                SkillEffect.BloodHunt => $"下一次攻击造成伤害时，自身最大生命值和当前生命值各增加目标实际损失生命值的{m}倍，持续至战斗结束。",
                SkillEffect.FuryRiposte => $"下一次受到攻击时，对攻击者造成自身攻击力{3 * m}倍的真实伤害。",
                SkillEffect.ScarletWeb => $"消耗全部剩余能量。每消耗1点能量，对同一名敌人施加{m}层眩晕。首次施加时，本回合结束不减少层数。",
                SkillEffect.ReturnFromDeath => $"使1名倒下的队友以{Math.Min(100, 50 * m)}%最大生命值复活。该队友的攻击力变为原来的{2 * m}倍，持续至战斗结束。",
                SkillEffect.TwinHunt => $"在己方空位召唤最多{m}个自身的分身，持续至战斗结束。",
                SkillEffect.DoomProphecy => $"对1名敌人施加{m}层终焉诅咒。回合开始时，目标受到自身最大生命值{10 * m}%的真实伤害。同一目标只保留较高层数。",
                _ => book.Description
            };
        }
    }
}
