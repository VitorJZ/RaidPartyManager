using System;
using System.Linq;

namespace RaidPartyManager.Domain
{
    public static class SuperTraining
    {
        public const int Fee = 50;

        public static CharacterDefinition Form(CharacterDefinition source, Stats stats)
        {
            if (source.Stage is not (1 or 2) || source.RosterNumber <= 0) throw new ArgumentException("A first or second tier party member is required.");
            int power = source.Trait switch
            {
                CharacterTrait.DamageLimit => Math.Max(1, source.TraitPower / 2),
                CharacterTrait.DrawAttacks => source.TraitPower,
                _ => source.TraitPower * 2
            };
            var attack = source.BasicAttack;
            if (source.Id == "VoidWeaver")
                attack = new ActionDefinition(attack.Id, attack.Name, attack.Kind, attack.Target, attack.Power,
                    attack.Cooldown, attack.DamageType, attack.HealingScalesWithAttack, attack.AdditionalDamage
                        .Concat(new[] { new DamageComponent(attack.DamageType, attack.Power) }).Concat(attack.AdditionalDamage));
            string text = source.Trait switch
            {
                CharacterTrait.GainEmberWhenHit => $"损失生命值后，若自身存活，获得{power}层余烬。",
                CharacterTrait.PoisonOnHit => $"攻击使目标损失生命值时，对其施加{power}层中毒。",
                CharacterTrait.ForestMarkOnAttack => $"攻击时，先对目标施加{power}层森之印。每层使森语巡猎对该目标造成的伤害+1，层数不随回合减少。",
                CharacterTrait.SoakEnemyEachRound => $"回合开始时，对随机1名敌人施加{power}层潮湿。",
                CharacterTrait.PoisonOpponentsAndPreservePoison => $"回合开始时，对全体敌人各施加{power}层中毒。自身存活时，场上所有单位的中毒层数不随回合减少。",
                CharacterTrait.LightningChant => $"每隔3回合，在回合结束时对全体敌人各造成{power}次雷电伤害，每次伤害等于自身攻击力。",
                CharacterTrait.EscalatingAttack => $"回合结束时，攻击力+{power}。此后每次触发时，增加的攻击力比上次多{power}点。",
                CharacterTrait.PermanentAttackOnKill => $"每击杀1名敌人，攻击力永久+{power}。",
                CharacterTrait.FirstDamageToTarget => $"攻击时，若本场战斗中自身尚未使该目标损失过生命值，本次攻击力+{power}。",
                CharacterTrait.RepeatTargetDamage => $"攻击上一次命中的目标时，本次攻击力+{power}。",
                CharacterTrait.ExposeMeleeAttacker => $"受到近战攻击并损失生命值后，若自身存活，对攻击者施加{power}层破绽。",
                CharacterTrait.DamageLimit => $"每次受到的伤害最多为{power}点。",
                CharacterTrait.GainShieldAtRoundEnd => $"回合结束时，自身获得{power}点护盾。",
                CharacterTrait.GoldAtBattleEnd => $"在队伍中时，战斗结束后额外获得{power}金币。作为替补也生效。",
                CharacterTrait.MissingHealthDamage => "攻击时，自身已损失的生命值每有1点，本次攻击力+2。",
                CharacterTrait.BorrowAllyAttack => "回合开始时，额外获得身后最近的存活队友攻击力的2倍。该队友本回合无法攻击。自身攻击造成4倍伤害。",
                CharacterTrait.ChorusArmory => "出战时，全队每人额外获得2个装备栏，包括自身。倒下时，其他存活的出战队友各有最多2件随机装备失效，持续至战斗结束。",
                CharacterTrait.ArcherVolley => "队伍中每有1名其他存活的射手，额外攻击2次。替补射手也计入，出战射手倒下后立即减少攻击次数。",
                CharacterTrait.HealAlly => "有受伤且可被治疗的友方时，治疗其中1名友方，代替普攻。基础治疗量等于自身攻击力的2倍。",
                CharacterTrait.HealOnDamage => "造成伤害时，恢复等同于目标实际损失的生命值。",
                CharacterTrait.Rebirth => "每场战斗首次受到致命伤害时，恢复全部生命值。自身攻击力、防御力和特防变为原来的4倍，持续至战斗结束。",
                CharacterTrait.EvolveAlly => "战斗开始时，随机使最多2名可升阶的队友升至2阶，持续至战斗结束。",
                CharacterTrait.CopyAdvancedTrait => "战斗开始时，随机复制1名2阶角色的被动。若该角色可升至3阶，获得强化后的被动。效果持续至战斗结束。",
                CharacterTrait.PiercingArrow => "攻击最前方的敌人，箭矢穿透其后的敌人。每名敌人只命中1次，每次造成2段伤害。每命中1名敌人，后续伤害减少1点。",
                CharacterTrait.ShopDiscount => "在队伍中时，商店所有商品打6折。作为替补也生效。",
                CharacterTrait.AccessoryOnSurvival => "战斗结束时，若自身存活，获得2件随机装备。作为替补也生效。",
                CharacterTrait.AstralCasting => "有能量时，行动改为随机施放最多2个法师技能，合计消耗1点能量。",
                CharacterTrait.RottenBloom => "敌人攻击后，攻击者获得4层中毒。中毒的单位倒下时，将其剩余的中毒层数转移给离它最近的敌人。若距离相同，随机选择1名。",
                CharacterTrait.GravePollen => "敌人攻击后，攻击者获得4层中毒。",
                _ when source.Id == "VoidWeaver" => "普攻造成4段伤害，其中2段为物理伤害，2段为魔法伤害。",
                _ => source.CoreTraitText
            };
            return new CharacterDefinition(source.Id, "超级" + source.Name, source.Profession, source.Personality,
                stats, source.ActionInterval, attack, source.Skill, source.RosterNumber, 3, source.Reach,
                source.Trait, power, text, positionSlots: source.PositionSlots, innateSpells: source.InnateSpells,
                specialty: source.Specialty);
        }
    }
}
