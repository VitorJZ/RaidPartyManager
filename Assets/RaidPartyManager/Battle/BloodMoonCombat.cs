using System;
using System.Linq;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Battle
{
    public sealed partial class BattleSession
    {
        private int reinforcementCount;

        private void FillEnemyVacancies(Unit owner, CharacterDefinition reinforcement)
        {
            var living = units.Where(unit => unit.Input.Side == Side.Enemy && unit.Health > 0).ToArray();
            var slots = Enumerable.Range(1, Rules.Positions).Where(position => living.All(unit =>
                !Rules.Overlaps(position, 1, unit.Input.Position, unit.Input.Character.PositionSlots))).ToArray();
            if (slots.Length == 0) return;

            var summoned = new Unit[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                string id;
                do id = $"{owner.Input.Id}-reinforcement-{++reinforcementCount}";
                while (unitsById.ContainsKey(id));
                var unit = new Unit(new Combatant(id, reinforcement, Side.Enemy, slots[i],
                    reinforcement.BaseStats, reinforcement.BaseStats.Health))
                {
                    IsEnemyReinforcement = true,
                    BlockedRound = Round,
                    AttackBlockedRound = Round
                };
                units.Add(unit);
                unitsById.Add(id, unit);
                summoned[i] = unit;
            }
            UpdateFormation();
            foreach (var unit in summoned)
                Report(BattleEventKind.Summoned, owner, unit, BloodMoonHunt.Hatch, ActionKind.Shield,
                    detail: "本回合不能行动", form: reinforcement);
        }

        private static bool AreHuntTwins(Unit a, Unit b) => a != b && a.Input.Side == b.Input.Side &&
            !a.HuntBondBroken && !b.HuntBondBroken &&
            a.Input.Character.Id == BloodMoonHunt.Twins && b.Input.Character.Id == BloodMoonHunt.Twins;

        private void HuntBossOnHit(Unit actor, Unit target, int damage)
        {
            switch (actor.Input.Character.Id)
            {
                case BloodMoonHunt.Spider when target.Health > 0:
                    GrantStatus(actor, target, StatusKind.Stunned, 1, "蛛毒麻痹", kind: BattleEventKind.Effect, delayDecay: true);
                    break;
                case BloodMoonHunt.Prophet when target.Health > 0:
                    GrantStatus(actor, target, StatusKind.Cursed, 3, "血月咒印", kind: BattleEventKind.Effect);
                    break;
                case BloodMoonHunt.Knight when damage > 0:
                    foreach (var other in DirectOpponents(actor).Where(u => u != target).ToArray())
                        Strike(actor, other, damage, DamageType.Fixed, "无首冲阵", BattleEventKind.Effect);
                    break;
                case BloodMoonHunt.Knight when actor.HasHuntRule && actor.Health > 0:
                    StaggerHunter(actor, "冲锋受阻");
                    break;
            }
        }

        private void BloodMoonHit(Unit actor, Unit target, int damage)
        {
            if (actor.HuntGrowth > 0 && actor.Health > 0 && damage > 0)
            {
                int gain = damage * actor.HuntGrowth;
                actor.HuntGrowth = 0;
                actor.HuntHealth += gain;
                UpdateEquipment();
                actor.Health += gain;
                Report(BattleEventKind.Effect, actor, actor, "嗜血追猎", ActionKind.Heal, gain,
                    detail: $"本场生命上限 +{gain}", form: actor.Input.Character);
            }
            if (target.Riposte > 0 && actor.Health > 0)
            {
                int power = CurrentAttack(target) * 3 * target.Riposte;
                target.Riposte = 0;
                Strike(target, actor, power, DamageType.True, "狂怒反扑", BattleEventKind.Effect);
            }
        }

        private void TurnHourglass(Unit owner, EquipmentDefinition hourglass)
        {
            foreach (var ally in Teammates(owner).ToArray())
            {
                int omitted = random.Next(3), bonus = hourglass.Multiplier;
                if (omitted != 0) ally.AttackGrowth += bonus;
                if (omitted != 1) ally.HuntDefense += bonus;
                if (omitted != 2) ally.HuntSpecialDefense += bonus;
                UpdateEquipment();
                string stats = omitted == 0 ? "防御、特防" : omitted == 1 ? "攻击、特防" : "攻击、防御";
                Report(BattleEventKind.Effect, owner, ally, hourglass.Name, ActionKind.Shield,
                    detail: $"{stats}各 +{bonus}", equipment: hourglass.Effect);
            }
        }

        private int HuntCloneSlot(Unit owner) => Enumerable.Range(1, Rules.Positions).FirstOrDefault(position =>
            Rules.Fits(position, owner.Input.Character.PositionSlots) && units.All(u => u.Input.Side != owner.Input.Side ||
                position + owner.Input.Character.PositionSlots <= u.Input.Position ||
                u.Input.Position + u.Input.Character.PositionSlots <= position));

        private void SummonHuntClone(Unit owner, SkillBookDefinition book)
        {
            int position = HuntCloneSlot(owner);
            if (position == 0 || owner.IsHuntClone) return;
            string id = owner.Input.Id + "-shadow-" + position;
            var clone = new Unit(new Combatant(id, owner.Input.Character, owner.Input.Side, position, owner.Input.Stats,
                Math.Min(owner.Health, owner.Input.Stats.Health), owner.Equipped.Select(item => item.Definition),
                startingStatuses: owner.Statuses, learnedSkills: owner.Original.LearnedSkills, talent: owner.Talent,
                bonusEnergy: owner.Original.BonusEnergy, extraEquipmentSlot: owner.Original.ExtraEquipmentSlot,
                secondTalent: owner.Original.SecondTalent))
            {
                IsHuntClone = true, CopiedTraitSource = owner.CopiedTraitSource,
                AttackGrowth = owner.AttackGrowth, GourdAttack = owner.GourdAttack,
                BorrowedAttack = owner.BorrowedAttack, HuntDefense = owner.HuntDefense, HuntSpecialDefense = owner.HuntSpecialDefense,
                HuntHealth = owner.HuntHealth + owner.BonusMaximumHealth, ReviveAttack = owner.ReviveAttack,
                PermanentAttack = owner.PermanentAttack, Revived = owner.Revived, Health = owner.Health, Shield = owner.Shield,
                HuntGrowth = owner.HuntGrowth, Riposte = owner.Riposte, NextAttackMultiplier = owner.NextAttackMultiplier,
                CrownTriggered = owner.CrownTriggered, ReliquaryWard = owner.ReliquaryWard, SkillReadyAt = owner.SkillReadyAt
            };
            clone.CopyEnergyFrom(owner);
            if (owner.DelayStatusDecay != null)
                clone.DelayStatusDecay = owner.DelayStatusDecay.ToHashSet();
            units.Add(clone);
            unitsById.Add(id, clone);
            UpdateFormation();
            Report(BattleEventKind.Effect, owner, clone, book.Name, ActionKind.Shield,
                detail: $"分身加入第{position}位", form: clone.Input.Character, skillBookId: book.Id);
        }
    }
}
