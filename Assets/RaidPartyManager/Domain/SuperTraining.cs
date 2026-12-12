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
                CharacterTrait.GainEmberWhenHit => $"受到生命伤害且存活时，获得{power}层余烬。",
                CharacterTrait.PoisonOnHit => $"攻击造成生命伤害时，对目标施加{power}层中毒。",
                CharacterTrait.ForestMarkOnAttack => $"每次攻击前施加{power}层森之印，每层使森语巡猎对其造成的伤害+1。",
                CharacterTrait.SoakEnemyEachRound => $"回合开始时，对一名随机敌人施加{power}层潮湿。",
                CharacterTrait.PoisonOpponentsAndPreservePoison => $"回合开始时，对所有敌人施加{power}层中毒。存活时，全场中毒不会随回合递减。",
                CharacterTrait.LightningChant => $"每3回合结束时，对所有敌人发动{power}次雷击，每次造成等同于当前攻击力的雷电伤害。",
                CharacterTrait.EscalatingAttack => $"回合结束时攻击力+{power}，此后每次增幅再加{power}。",
                CharacterTrait.PermanentAttackOnKill => $"每击杀1名敌人，攻击力永久+{power}。",
                CharacterTrait.FirstDamageToTarget => $"本场首次对每个目标造成生命伤害的武器攻击，攻击力+{power}。",
                CharacterTrait.ExposeMeleeAttacker => $"受到近战武器攻击并损失生命后，对攻击者施加{power}层破绽。",
                CharacterTrait.DamageLimit => $"单次受到的伤害不超过{power}点。",
                CharacterTrait.MissingHealthDamage => "武器攻击时，本次攻击力增加自身已损失生命值的2倍。",
                CharacterTrait.BorrowAllyAttack => "回合开始时借用最近后方队友攻击力的2倍，该队友本回合无法攻击。自身武器攻击造成4倍伤害。",
                CharacterTrait.ChorusArmory => "出战时全队额外获得2个装备栏。倒下时，其他参战队友各有最多2件随机装备失效至战斗结束。",
                CharacterTrait.ArcherVolley => "每有1名其他存活友方射手，额外攻击2次，后备也计入。",
                CharacterTrait.HealAlly => "有可治疗的队友时，用治疗替代普攻，基础治疗量等于自身攻击力的2倍。",
                CharacterTrait.HealOnDamage => "造成生命伤害后，恢复等同于该伤害的生命。",
                CharacterTrait.Rebirth => "首次受到致命伤害时恢复全部生命。此后本场攻击力、防御力和特防变为4倍。",
                CharacterTrait.EvolveAlly => "开战时随机使最多2名可进阶的存活队友各进阶一次，持续至战斗结束。",
                CharacterTrait.CopyAdvancedTrait => "开战时随机复制一名二阶角色的被动，并获得该被动的超级效果，持续本场。",
                CharacterTrait.PiercingArrow => "箭矢以最前方的敌人为攻击目标，并穿透后方敌人。每名敌人只命中一次，每次命中造成两段伤害。每命中一名敌人，后续伤害降低1点。",
                CharacterTrait.ShopDiscount => "在队伍池中，商店所有商品打6折。",
                CharacterTrait.AccessoryOnSurvival => "战斗结束时若仍然存活，获得2件随机装备，后备也生效。",
                CharacterTrait.AstralCasting => "有能量时，行动改为随机施放最多两次法师法术，合计消耗1点能量。",
                CharacterTrait.RottenBloom => "敌方单位发动攻击后获得4层中毒。中毒单位死亡时，将剩余中毒转移给最近的存活敌人，同距随机。",
                _ when source.Id == "VoidWeaver" => "普攻造成4段伤害，物理和法术各2段。",
                _ => source.TraitText
            };
            return new CharacterDefinition(source.Id, "超级" + source.Name, source.Profession, source.Personality,
                stats, source.ActionInterval, attack, source.Skill, source.RosterNumber, 3, source.Reach,
                source.Trait, power, text, positionSlots: source.PositionSlots, innateSpells: source.InnateSpells);
        }
    }
}
