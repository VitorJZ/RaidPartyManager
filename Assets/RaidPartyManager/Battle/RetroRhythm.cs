using System.Linq;
using RaidPartyManager.Domain;
using static RaidPartyManager.Domain.EquipmentEffect;
using static RaidPartyManager.Domain.StatusKind;

namespace RaidPartyManager.Battle
{
    public sealed partial class BattleSession
    {
        // Kept for the lifetime of this battle, across turns and even if a caster falls.
        private readonly int[] basicHits = new int[2];
        private readonly int[] lastSpellRound = { -1, -1 };

        private int CometBonus(Unit actor) => basicHits[(int)actor.Input.Side] / 3 * 3;

        private int ChorusBonus(Unit actor) => 3 * units.Count(other => other != actor &&
            other.Input.Side == actor.Input.Side && other.LastBookCast.Count != 0);

        // Offensive procs use Strike, never Hit: no second beat, normal-attack
        // effects or infinite exchange of counterattacks from this damage.
        private void OnThirdHit(Unit wearer, EquipmentDefinition gear)
        {
            if (gear.Effect == RelayRing)
                GrantStatus(wearer, wearer, Vigor, gear.Multiplier, gear.Name, kind: BattleEventKind.Effect, equipment: RelayRing);
            else if (gear.Effect == StarShuttle && DirectOpponents(wearer).LastOrDefault() is { } rear)
                Strike(wearer, rear, gear.Scale(5), DamageType.True, gear.Name, BattleEventKind.Effect, equipment: StarShuttle);
        }

        private void RingBrokenWard(Unit wearer, EquippedItem item)
        {
            var gear = item.Definition;
            if (gear.Effect != ShatterChime || !item.FirstFor(wearer, Round)) return;
            foreach (var enemy in DirectOpponents(wearer).ToArray())
            {
                if (wearer.Health <= 0) break;
                if (enemy.Health > 0)
                    Strike(wearer, enemy, gear.Scale(2), DamageType.True, gear.Name, BattleEventKind.Effect, equipment: ShatterChime);
            }
        }

        private void AfterCasting(Unit actor, bool debut)
        {
            int side = (int)actor.Input.Side;
            bool firstSpellThisRound = lastSpellRound[side] != Round;
            lastSpellRound[side] = Round;
            foreach (var unit in Teammates(actor).ToArray())
            {
                foreach (var (owner, item) in GearEntries(unit).ToArray())
                {
                    if (unit.Health == 0) break;
                    if (!IsActiveGear(unit, owner, item)) continue;
                    var gear = item.Definition;
                    switch (gear.Effect)
                    {
                        case KindlingLamp when unit == actor:
                            GrantStatus(actor, actor, Ember, gear.Scale(2), gear.Name, kind: BattleEventKind.Effect, equipment: KindlingLamp);
                            break;
                        case ChorusDrum when unit == actor && item.FirstFor(actor, -1):
                            BeatDrum(actor, gear);
                            break;
                        case StormFork when firstSpellThisRound:
                            var foe = DirectOpponents(unit).OrderBy(e => e.Health).ThenBy(e => e.Input.Position).FirstOrDefault();
                            if (foe != null)
                                Strike(unit, foe, gear.Scale(3), DamageType.Lightning, gear.Name, BattleEventKind.Effect, equipment: StormFork);
                            break;
                        case DuetScore when debut:
                            GrantStatus(unit, unit, Vigor, gear.Multiplier, gear.Name, kind: BattleEventKind.Effect, equipment: DuetScore);
                            ShieldAlly(unit, unit, gear.Scale(2), gear.Name, equipment: DuetScore);
                            break;
                    }
                }
            }
        }
    }
}
