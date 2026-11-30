using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using static RaidPartyManager.Domain.StatusKind;

namespace RaidPartyManager.Battle
{
    public sealed partial class BattleSession
    {
        private readonly List<(Unit Caster, int Until, SkillBookDefinition Book)> nightWatches = new();
        private IEnumerable<Unit> Teammates(Unit unit) =>
            units.Where(u => u.Input.Side == unit.Input.Side && u.Health > 0).OrderBy(u => u.Input.Position);
        private Unit Behind(Unit unit) => Teammates(unit).FirstOrDefault(u => u.Input.Position > unit.Input.Position);

        private static int GiveShield(Unit unit, int amount)
        {
            if (amount > 0 && unit.FirstTrigger(PlayerTrait.LeakyShield)) amount = Math.Max(0, amount - 2 * unit.TalentCount(PlayerTrait.LeakyShield));
            unit.Shield += amount;
            return amount;
        }

        private int ShieldAlly(Unit actor, Unit target, int amount, string name, string book = null,
            EquipmentEffect equipment = EquipmentEffect.None)
        {
            int gained = GiveShield(target, amount);
            Report(BattleEventKind.Effect, actor, target, name, ActionKind.Shield, gained, skillBookId: book,
                equipment: gained > 0 ? equipment : EquipmentEffect.None);
            return gained;
        }

        private void RefundHardFight(Unit actor)
        {
            if (request.HardFight && actor.FirstTrigger(PlayerTrait.BigMatch))
            {
                actor.SpendEnergy(-actor.TalentCount(PlayerTrait.BigMatch));
                Report(BattleEventKind.Effect, actor, actor, "硬仗奖金", ActionKind.Shield, actorEnergy: actor.Energy);
            }
        }

        private void StartPlayerTraits()
        {
            foreach (var unit in units.Where(u => u.Health > 0).ToArray())
                foreach (var talent in new[] { unit.Talent, unit.Original.SecondTalent })
                switch (talent)
                {
                    case PlayerTrait.Vanguard when unit.Input.Position == 1:
                        ShieldAlly(unit, unit, 3, "前排担当"); break;
                    case PlayerTrait.RearGuard when unit.Input.Position == 4:
                        var front = Teammates(unit).LastOrDefault(u => u.Input.Position < unit.Input.Position);
                        if (front != null) ShieldAlly(unit, front, 2, "压阵护卫");
                        break;
                    case PlayerTrait.ExposedStart: GrantStatus(unit, unit, Exposed, 1, "开场露怯"); break;
                    case PlayerTrait.RecklessStart:
                        if (unit.Health > 1)
                        {
                            unit.Health--;
                            Report(BattleEventKind.Effect, unit, unit, "豁命开场", ActionKind.Attack, 1,
                                damageTaken: new[] { (DamageType.Fixed, 1) });
                        }
                        GrantStatus(unit, unit, Vigor, 1, "豁命开场");
                        break;
                    case PlayerTrait.Distracted:
                        unit.SpendEnergy(1);
                        Report(BattleEventKind.Effect, unit, unit, "开场走神", ActionKind.Shield, targetEnergy: unit.Energy); break;
                }
        }

        private void StartPlayerRound()
        {
            foreach (var unit in units.Where(u => u.Health > 0).ToArray())
            {
                if (unit.Health == 0) continue;
                if (Round > 1 && unit.Charge())
                    Report(BattleEventKind.Effect, unit, unit, "蓄能", ActionKind.Shield, targetEnergy: unit.Energy);
                if (Round == 2 && unit.TalentCount(PlayerTrait.HelpingHand) > 0 && Behind(unit) is {} rear)
                    Heal(unit, rear, 2 * unit.TalentCount(PlayerTrait.HelpingHand), "搭把手", BattleEventKind.Effect);
                if (Round == 2 && unit.TalentCount(PlayerTrait.Warmup) > 0)
                    GrantStatus(unit, unit, Swift, unit.TalentCount(PlayerTrait.Warmup));
                if (unit.ThunderRound == Round && CanAttackThisRound(unit) && unit.Layers(Stunned) == 0 && unit.Layers(Frozen) == 0)
                    foreach (var enemy in DirectOpponents(unit).ToArray())
                        Strike(unit, enemy, unit.ThunderSkill.Scale(2 * CurrentAttack(unit) + 6), DamageType.Lightning,
                            unit.ThunderSkill.Name, BattleEventKind.Effect, skillBookId: unit.ThunderSkill.Id);
            }
            foreach (var watch in nightWatches)
                foreach (var ally in Teammates(watch.Caster).ToArray())
                    Heal(watch.Caster, ally, watch.Book.Scale(2), "守夜灯火", BattleEventKind.Effect, skillBookId: watch.Book.Id);
            nightWatches.RemoveAll(w => w.Until <= Round);
        }

        private void FallenTraits(Unit fallen)
        {
            if (fallen.Trait == CharacterTrait.ChorusArmory)
            {
                foreach (var ally in Teammates(fallen).Where(unit => unit != fallen).ToArray())
                for (int i = 0; i < fallen.PassiveMultiplier; i++)
                {
                    var candidates = ally.Equipped.ToArray();
                    if (candidates.Length == 0) continue;
                    var item = candidates[random.Next(candidates.Length)];
                    item.Disabled = true;
                    ally.ApplySlotChanges();
                    RefreshFormationEquipment();
                    var loadout = ally.Input.Side == Side.Party && item.Id != null ? currentLoadout = CaptureLoadout() : null;
                    Report(BattleEventKind.Effect, fallen, ally, "颂歌落幕", ActionKind.Shield,
                        detail: $"{item.Definition.Name}本场失效", loadout: loadout, targetEnergy: ally.Energy);
                }
            }
            fallen.ThunderRound = 0;
            fallen.Intercepts = 0;
            bool compensation = fallen.FirstTrigger(PlayerTrait.Compensation);
            foreach (var ally in Teammates(fallen).ToArray())
            {
                if (compensation) ShieldAlly(fallen, ally, 2 * fallen.TalentCount(PlayerTrait.Compensation), "工伤赔偿");
                if (ally.Input.Position > fallen.Input.Position && ally.FirstTrigger(PlayerTrait.Successor))
                {
                    GrantStatus(ally, ally, Vigor, ally.TalentCount(PlayerTrait.Successor), "接班人");
                    ShieldAlly(ally, ally, 2 * ally.TalentCount(PlayerTrait.Successor), "接班人");
                }
            }
        }
    }
}
