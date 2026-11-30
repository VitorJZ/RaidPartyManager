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
            var bonus = item.Bonus;
            if (bonus.Attack + (long)bonus.Defense + bonus.SpecialDefense + bonus.Health > 0) return true;
            if (item.Quality == ItemQuality.Gold && item.Effect is (PanaceaBottle or ElvenCharm)) return false;
            return EquipmentText(item.Effect, item.Multiplier * 2) != null;
        }

        internal static string Describe(EquipmentDefinition item, int m, Stats bonus)
        {
            if (item is SkillBookDefinition book) return SkillText(book, m);
            string effect = EquipmentText(item.Effect, m);
            // Some older saves contain enhanced items that no longer have a recipe.
            effect ??= item.Effect switch
            {
                FireRing or LightningRing => item.Description + $"。装备者攻击的基础伤害为原来的{m}倍。",
                RebelEarring => $"治疗改为造成相当于治疗量{m}倍的伤害。",
                _ => item.Description
            };
            var parts = new List<string>();
            if (bonus.Attack > 0) parts.Add($"攻击力+{bonus.Attack}");
            if (bonus.Defense > 0) parts.Add($"防御+{bonus.Defense}");
            if (bonus.SpecialDefense > 0) parts.Add($"特防+{bonus.SpecialDefense}");
            if (bonus.Health > 0) parts.Add($"最大生命值+{bonus.Health}");
            if (parts.Count == 0) return effect;
            string stats = string.Join("，", parts) + "。";
            return item.Effect == None || string.IsNullOrEmpty(effect) ? stats : stats + effect;
        }

        private static string EquipmentText(EquipmentEffect effect, int m) => effect switch
        {
            WolfEye => $"每次攻击向同一目标追加{m}次攻击。",
            ThornPaw => $"开战时获得{10 * m}层荆棘。",
            HeadlessCrown => $"开战时获得{3 * m}层无敌，免疫任何伤害，回合结束时减少1层。",
            CrimsonHourglass => $"每回合结束，全体友方各随机提高两项战斗属性，每项+{m}。",
            StaticPrism => $"目标与装备者共有 n 层状态时，攻击额外造成 {m}n 次雷电伤害，每次 1 点。",
            ThunderEye => $"造成的雷电伤害+{2 * m}。",
            WindChime => $"造成的所有伤害+{m}。",
            EchoChalice => $"能量上限+{2 * m}。",
            IceRing => $"攻击命中后，目标及其前后相邻的单位各获得{m}层寒冷。",
            LifePendant => $"回合结束时，恢复{2 * m}点生命值。",
            ElvenCharm => $"抵挡一次致命伤害，恢复至最大生命值的{Math.Min(100, 50 * m)}%，随后消耗。",
            HealingRing => $"装备者产生的治疗量变为原来的{2 * m}倍。",
            WindGlove when 30 * m >= 100 => "攻击后必定额外攻击1次，并有20%概率再攻击1次。",
            WindGlove => $"攻击后有{30 * m}%概率额外攻击1次。",
            GreedyHand => $"攻击、防御和特防分别变为友方队伍对应属性最高值的{m}倍。",
            GuardianBanner => $"后方每名队友增加相当于装备者防御力{m}倍的防御。",
            ScarletRose => $"装备者的防御和特防归零，每转化1点属性增加{m}点攻击力。",
            ImperialSeal => $"装备者的攻击力变为场上所有同职业角色攻击力总和的{m}倍。",
            VigorPotion => $"获得{3 * m}层盛气。",
            SwiftPotion => $"获得{3 * m}层迅捷。",
            ResolvePotion => $"获得{3 * m}层坚毅。",
            GreedPotion => $"获得{m}层贪婪。",
            ThornsPotion => $"获得{2 * m}层荆棘。",
            PurityPotion => $"获得{2 * m}层纯净。",
            RecruitmentNotice => $"开战时最多召来{m}名援军。成功召来援军后消耗，没有空位则保留。存活的援军在结算时加入队伍。",
            RubyPendant => $"造成物理伤害时，恢复实际物理伤害{50 * m}%的生命值（向下取整）。",
            ArcaneCrystal => $"造成魔法伤害时，恢复实际魔法伤害{50 * m}%的生命值（向下取整）。",
            WitchDoctorDoll => $"场上任意单位受到中毒伤害时，装备者恢复相当于实际毒伤{m}倍的生命值。",
            EagleEye => $"与目标之间每有1个单位，造成的伤害+{2 * m}。",
            FirstFire => $"回合结束时获得{m}层余烬。",
            RitualMask => $"全场回合结束效果额外结算{m}次，包括双方的被动、装备效果、中毒伤害和状态衰减。",
            MurkyWater => $"每瓶喝下的药水额外触发{m}次药效。",
            InsightTotem => $"回合开始时，对1名敌人施加{m}层破绽。",
            Bludgeon => $"对本场战斗的第一个攻击目标施加{m}层受伤。",
            LoneWolf => $"友方每有1个空位，装备者造成的伤害+{50 * m}%。",
            PoisonRecipe => $"施加中毒时，额外施加{2 * m}层中毒。",
            CounterHorn => $"受到攻击时，对攻击者反击{m}次。",
            Bagua => $"奇数站位攻击时对目标施加{m}层寒冷；偶数站位攻击时额外造成{3 * m}点火焰伤害。",
            Megaphone => $"回合结束时随机传给有空装备栏的队友。本场每传递过1次，回合开始时装备者攻击力+{m}，并恢复{m}点生命。",
            TreeRoot => $"无法卸下或调整站位。装备者恢复生命值时，对全体敌人造成相当于实际恢复量{m}倍的雷电伤害。",
            ExecutionMask => $"每回合首次攻击额外造成目标最大生命值{10 * m}%的真实伤害（向下取整，至少1点）。",
            PanaceaBottle => $"喝下药水时有{Math.Min(100, 50 * m)}%概率保留该药水，下回合可再次饮用。",
            LionGoldStatue => $"每拥有1枚金币，相邻队友造成的伤害+{m}%。",
            MoneyTreeBranch => $"每次攻击获得{2 * m}枚金币。",
            HarborWhistle => $"每回合首次攻击时，对最后一名敌人造成{4 * m}点雷电伤害。",
            SunkenFrostChain => $"开战时，对所有敌人施加{2 * m}层寒冷。",
            FacelessCrown => $"开战时获得{5 * m}点护盾。本场首次低于半血时，再获得{5 * m}点护盾和{2 * m}层盛气。",
            ColdSoulReliquary => $"开战时自己获得{5 * m}点护甲，相邻友方各获得{3 * m}点护甲。护盾持续期间，受护者攻击命中时施加{2 * m}层寒冷。",
            StoneArmor => $"每回合开始时获得{2 * m}点护甲。",
            PressureGovernor => $"开战时获得{10 * m}点护盾和{2 * m}层盛气。",
            CelestialGyro => $"每回合开始时获得{m}层盛气和{3 * m}点护盾。",
            CrucibleHeart => $"每回合结束时恢复{4 * m}点生命。",
            ZuixianGourd => $"任意友方（含自身）每触发一次药水效果，装备者本场战斗攻击力+{2 * m}。同一角色装备多个葫芦时，仅最高品质生效。",
            _ => null
        };

        private static string SkillText(SkillBookDefinition book, int m)
        {
            string Attack(int coefficient, int flat) => $"（{coefficient * m}×攻击力+{flat * m}）";
            return book.SkillEffect switch
            {
                SkillEffect.WarCry => $"下一次攻击造成{2 * m}倍伤害。",
                SkillEffect.BlazingFire => $"对所有敌人各造成{Attack(1, 1)}点火焰伤害。",
                SkillEffect.AbsoluteZero => $"对最多{2 * m}名敌人各施加1层冰冻。",
                SkillEffect.Sunshine => $"所有友方各恢复{3 * m}点生命。",
                SkillEffect.StoneGuard => $"免疫接下来{m}次大于7点的伤害。",
                SkillEffect.HealingHands => $"为1名角色恢复{10 * m}点生命。",
                SkillEffect.SweepNextAttack => $"下一次攻击对全体敌人造成{m}倍伤害。",
                SkillEffect.LightningWhip => $"对1名敌人造成{3 * m}点雷电伤害，每有1名敌人存活，重复1次。",
                SkillEffect.ToxicMist => $"对1名敌人施加相当于自身攻击力{m}倍的中毒层数。若有合适的巫医玩偶佩戴者，有30%概率改为对其施毒，可选中自身。",
                SkillEffect.BloodHunt => $"下一次攻击造成伤害时，本场生命上限与当前生命增加伤害的{m}倍。",
                SkillEffect.FuryRiposte => $"下次被攻击时，对来源造成攻击力{3 * m}倍的真实伤害。",
                SkillEffect.ScarletWeb => $"消耗全部剩余能量，对一名敌人施加消耗点数{m}倍的眩晕。",
                SkillEffect.ReturnFromDeath => $"复活一名队友，恢复最多{Math.Min(100,50 * m)}%生命，本场攻击变为{2 * m}倍。",
                SkillEffect.TwinHunt => $"在己方空位召唤最多{m}个自身的分身，持续本场战斗。",
                SkillEffect.DoomProphecy => $"使目标获得终焉诅咒，每回合开始受到最大生命{10 * m}%的真实伤害。",
                SkillEffect.VenomSurge => $"消耗全部剩余能量。每消耗1点，对每名敌人施加{3 * m}层中毒，对自身施加{m}层中毒。至少需要1点能量。",
                SkillEffect.FleshFeast => $"吞食1具敌方尸体，最大生命值永久+{m}，并恢复{3 * m}点生命。",
                SkillEffect.Sidestep => $"获得{2 * m}层迅捷和{2 * m}层盛气。",
                SkillEffect.GoldenBell => $"从本回合起，所有友方免疫攻击伤害，持续{m}个回合。",
                SkillEffect.FieryEyes => $"对全体敌人施加{m}层破绽。",
                SkillEffect.CrimsonReap => $"对1名敌人造成相当于攻击力{m}倍的真实伤害，并恢复等同于实际伤害的生命值。",
                SkillEffect.HeroicAnthem => $"所有友方获得{m}层纯净。",
                SkillEffect.Intimidate => $"对全体敌人施加{m}层眩晕。",
                SkillEffect.Earthquake => $"对目标及相邻敌人各造成{Attack(1, 3)}点物理伤害。",
                SkillEffect.CloudPiercer => $"目标当前生命值每满5点，造成{m}点真实伤害，至少造成{m}点。",
                SkillEffect.HookArrow => $"对最后一名敌人造成{Attack(1, 3)}点物理伤害，若其存活，再施加{m}层破绽。",
                SkillEffect.TwinCover => $"自己和后方队友各获{4 * m}点护盾。队友半血或以下时，其护盾改为{7 * m}点。",
                SkillEffect.FieldMedic => $"清除1名存活友方的中毒和诅咒，恢复{8 * m}点生命，每清除一种状态再恢复{2 * m}点。",
                SkillEffect.ColdTide => $"对全体敌人各造成{Attack(1, 1)}点魔法伤害，再施加{2 * m}层寒冷。",
                SkillEffect.BronzeMirror => $"获得{20 * m}点护盾，护盾减少时，对伤害来源造成等量伤害。",
                SkillEffect.NightWatch => $"全体存活友方立即恢复{3 * m}点生命，接下来2个回合开始时各再恢复{2 * m}点。",
                SkillEffect.SiegeBolt => $"移除目标的护盾，造成{Attack(2, 4)}点物理伤害，对其相邻敌人各造成{Attack(1, 2)}点物理伤害。",
                SkillEffect.Intercept => $"替队友承受接下来的{3 * m}次敌方单体攻击，自身仅受25%伤害，持续2个回合。",
                SkillEffect.BackPay => $"以{Math.Min(100, 40 * m)}%最大生命值复活1名队友，并给予{5 * m}点护盾。其能量归零，当回合不能行动。",
                SkillEffect.ThunderVerdict => $"蓄力至下回合开始。若仍存活且未被眩晕或冰冻，对全体敌人各造成{Attack(2, 6)}点雷电伤害。",
                SkillEffect.BlockadeSalvo => $"对最后两名敌人各造成{Attack(1, 3)}点物理伤害，并对存活目标各施加{m}层破绽。",
                SkillEffect.DeepwaterSurge => $"对1名敌人造成{Attack(1, 3)}点魔法伤害。若其存活，对其施加{3 * m}层寒冷，其余存活敌人各获得{m}层寒冷。",
                SkillEffect.BurialEdict => $"对最前方敌人造成{Attack(2, 2)}点物理伤害，再对所有存活敌人施加{2 * m}层诅咒。",
                SkillEffect.LongNightPrayer => $"清除所有存活友方的负面状态，再各恢复{5 * m}点生命并获得{5 * m}点护盾。",
                SkillEffect.ExpressClearance => $"对最前两名敌人各造成{Attack(1, 4)}点物理伤害，存活目标各获得{2 * m}层破绽。",
                SkillEffect.MeridianTransit => $"对所有敌人各造成{Attack(1, 2)}点魔法伤害。",
                SkillEffect.AnnealingOrder => $"为所有存活友方各恢复{4 * m}点生命并给予{6 * m}点护盾。",
                _ => book.Description
            };
        }
    }
}
