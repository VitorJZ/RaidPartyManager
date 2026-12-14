using System;
using System.Linq;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Battle
{
    public sealed partial class BattleSession
    {
        private bool TryEnemyTurn(Unit actor)
        {
            if (TryConfiguredEnemyTurn(actor)) return true;
            switch (actor.Trait)
            {
                case CharacterTrait.EnemyWarCry when random.NextDouble() < 0.5:
                    var cry = actor.Input.Character.Id == "EnemyForkFisher" ? BattleVisualCue.DockWarCry : BattleVisualCue.WarCry;
                    GrantStatus(actor, actor, StatusKind.Vigor, 3, "盛气咆哮", cry);
                    return true;
                case CharacterTrait.EnemyResolve when random.NextDouble() < 0.5:
                    GrantStatus(actor, actor, StatusKind.Resolve, 1, "扎盾坚毅", BattleVisualCue.ResolveGuard);
                    return true;
                case CharacterTrait.EnemyCeramicPierce:
                    if (CanMakeAttack(actor))
                    {
                        var target = FrontAttackTargets(actor).FirstOrDefault();
                        if (target == null) return true;
                        int defense = target.Defense;
                        var behind = Opponents(actor).FirstOrDefault(unit => unit.Input.Position > target.Input.Position);
                        if (Hit(actor, target, actor.Input.Character.BasicAttack, BattleEventKind.Action, DecisionReason.Default,
                            "裂陶穿击", visual: BattleVisualCue.CeramicPierce) && defense > 0 &&
                            behind is { Health: > 0, CanBeTargeted: true })
                            Strike(actor, behind, defense, DamageType.True, "陶片溅射", BattleEventKind.Effect,
                                visual: BattleVisualCue.CeramicSplash);
                        EnemyBasicFollowUps(actor);
                    }
                    return true;
                case CharacterTrait.EnemyBell when actor.BellRings < 3 && random.NextDouble() < 0.5:
                    RingBell(actor);
                    return true;
                case CharacterTrait.EnemyRearAmbush when random.NextDouble() < 0.7:
                    EnemyHits(actor, () => TargetableOpponents(actor).LastOrDefault(), "绕后突袭", BattleVisualCue.RearAmbush);
                    return true;
                case CharacterTrait.EnemyCrossbow:
                    CrossbowTurn(actor);
                    return true;
                case CharacterTrait.EnemyQuack:
                    QuackTurn(actor);
                    return true;
                default:
                    return TryDockEnemyTurn(actor);
            }
        }

        private void RingBell(Unit actor)
        {
            actor.BellRings++;
            Report(BattleEventKind.Action, actor, actor, "敲钟", ActionKind.Shield,
                detail: $"第 {actor.BellRings} 声", visual: BattleVisualCue.BellRing);
            if (actor.BellRings != 3)
                return;
            int missingLife = actor.Stats.Health - actor.Health;
            foreach (var target in DirectOpponents(actor).ToArray())
                Strike(actor, target, missingLife, DamageType.Magic, "第三声钟波", BattleEventKind.Effect,
                    visual: BattleVisualCue.BellWave);
            EnemyBasicFollowUps(actor);
        }

        private void CrossbowTurn(Unit actor)
        {
            if (random.NextDouble() >= 0.5)
            {
                Report(BattleEventKind.Effect, actor, actor, "待机", ActionKind.Shield, detail: "本回合未射击");
                return;
            }
            bool critical = random.NextDouble() < 0.2;
            EnemyHits(actor, () => IsRanged(actor) ? RandomTarget(TargetableOpponents(actor)) : FrontAttackTargets(actor).FirstOrDefault(),
                critical ? "重弩暴击" : "普攻",
                critical ? BattleVisualCue.CrossbowCritical : BattleVisualCue.None, critical ? 2 : 1);
        }

        private void QuackTurn(Unit actor)
        {
            if (random.NextDouble() < 0.5)
            {
                var target = units.Where(unit => unit.Input.Side == actor.Input.Side &&
                    unit.Health > 0 && unit.Health < unit.Stats.Health && unit.CanReceiveHealing)
                    .OrderBy(unit => (double)unit.Health / unit.Stats.Health).FirstOrDefault();
                if (target != null)
                {
                    Heal(actor, target, actor.TraitPower, "摇铃治疗", BattleEventKind.Action, visual: BattleVisualCue.QuackHeal);
                    return;
                }
            }
            EnemyHits(actor, () => FrontAttackTargets(actor).FirstOrDefault(), "真伤刺击", BattleVisualCue.QuackStrike);
        }

        // One slot pays for the whole opening attack, even when it misses or only one target is left.
        // A false result means there was no legal target, not a miss.
        private void PerformAttacks(Unit actor, Func<int, bool> tryAttack)
        {
            int count = actor.Input.Side == Side.Enemy ? actor.Input.Character.PositionSlots : 1;
            bool plainFollowUps = count > 1 && (actor.SweepSkill != null ||
                Rules.UsesBasicFollowUps(actor.Input.Character, actor.Trait));
            if (!CanMakeAttack(actor) || !tryAttack(0)) return;
            if (plainFollowUps)
            {
                EnemyBasicFollowUps(actor);
                return;
            }
            for (int i = 1; i < count && CanMakeAttack(actor); i++)
                if (!tryAttack(i)) break;
        }

        private void EnemyBasicFollowUps(Unit actor)
        {
            var enemy = actor.Input.Character;
            if (actor.Input.Side != Side.Enemy || enemy.PositionSlots <= 1) return;
            var basic = enemy.BasicAttack;
            // Configured enemies use their first authored attack for their normal damage type.
            if (enemy.EnemyBehavior?.Actions[0] is { Kind: EnemyActionKind.Attack } opening)
                basic = new ActionDefinition("enemy-basic", "普攻", ActionKind.Attack, TargetRule.AnyEnemy,
                    phasedEnemies.Contains(actor) ? enemy.EnemyBehavior.PhaseAttackBonus : 0, damageType: HuntDamage(actor, opening.DamageType));
            for (int i = 1; i < enemy.PositionSlots && CanMakeAttack(actor); i++)
            {
                var target = IsRanged(actor) ? RandomTarget(TargetableOpponents(actor)) : FrontAttackTargets(actor).FirstOrDefault();
                if (target == null) break;
                Hit(actor, target, basic, BattleEventKind.Action, DecisionReason.Default, slotFollowUp: true);
            }
        }

        private void EnemyHits(Unit actor, Func<Unit> select, string name, BattleVisualCue cue, int multiplier = 1,
            Action<Unit> onHit = null)
        {
            PerformAttacks(actor, _ =>
            {
                var target = select();
                if (target == null) return false;
                Hit(actor, target, actor.Input.Character.BasicAttack, BattleEventKind.Action, DecisionReason.Default,
                    name, visual: cue, multiplier: multiplier, onHit: onHit);
                return true;
            });
        }
    }
}
