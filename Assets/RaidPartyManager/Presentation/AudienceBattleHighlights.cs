using System;
using System.Collections.Generic;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Presentation
{
    internal readonly struct AudienceHighlight
    {
        internal readonly AudienceTopic Topic;
        internal readonly string Actor, Target, Partner;
        internal readonly int Amount, Hits;

        internal AudienceHighlight(AudienceTopic topic, string actor, string target, int amount = 0, int hits = 0, string partner = null)
        {
            Topic = topic;
            Actor = actor;
            Target = target;
            Amount = amount;
            Hits = hits;
            Partner = partner;
        }
    }

    // Watch resolved impacts in playback order. Mixed damage uses the same positive parts as the floating numbers.
    internal sealed class AudienceBattleHighlights
    {
        private int tick = -1, hits, damage;
        private string lastActorId, lastActorName, lastTargetId;

        internal AudienceHighlight? Read(BattleEvent e, string actor, string target, bool partyActor, bool partyTarget,
            int maximumHealth, IReadOnlyList<StatusStack> before)
        {
            if (e.Kind == BattleEventKind.Action) hits = damage = 0;
            if (e.Tick != tick || (!partyActor && (e.Kind == BattleEventKind.Action || e.DamageTaken.Count > 0)) ||
                (e.Kind == BattleEventKind.Action && e.ActionKind == ActionKind.Attack && e.Amount == 0 && !e.ActorEnergy.HasValue))
            {
                tick = e.Tick;
                lastActorId = lastTargetId = null;
            }
            if (partyTarget || e.Kind is not (BattleEventKind.Action or BattleEventKind.Effect)) return null;
            if (e.PoisonDamage)
                return e.Amount >= 6 ? new AudienceHighlight(AudienceTopic.PoisonTick, null, target, e.Amount) : null;
            if (!partyActor || actor == null) return null;

            if (e.ActionKind == ActionKind.Shield)
            {
                if (Layers(e.StatusStacks, StatusKind.Frozen) > Layers(before, StatusKind.Frozen))
                {
                    if (e.Detail == "潮湿遇寒冷") return new AudienceHighlight(AudienceTopic.WetFreeze, actor, target);
                    if (e.Detail == "寒冷达到 3 层") return new AudienceHighlight(AudienceTopic.ChillFreeze, actor, target);
                }
                if (e.ActionName == "蒸发" && Layers(e.StatusStacks, StatusKind.Evaporation) > Layers(before, StatusKind.Evaporation))
                    return new AudienceHighlight(AudienceTopic.Steam, actor, target);
                int poison = Layers(e.StatusStacks, StatusKind.Poison);
                if (poison >= 5 && poison > Layers(before, StatusKind.Poison))
                    return new AudienceHighlight(AudienceTopic.PoisonStack, actor, target, poison);
                return null;
            }
            if (e.ActionKind != ActionKind.Attack || e.Amount <= 0 || e.DamageTaken.Count == 0) return null;

            string partner = lastTargetId == e.TargetId && lastActorId != e.ActorId ? lastActorName : null;
            if (e.ActorId != lastActorId || e.TargetId != lastTargetId)
                hits = damage = 0;
            lastActorId = e.ActorId;
            lastActorName = actor;
            lastTargetId = e.TargetId;
            bool lightning = false;
            int largest = 0;
            foreach (var part in e.DamageTaken)
            {
                if (part.Amount <= 0) continue;
                lightning |= part.Type == DamageType.Lightning;
                largest = Math.Max(largest, part.Amount);
                hits++;
            }
            damage = (int)Math.Min(int.MaxValue, (long)damage + e.Amount);
            if (Layers(before, StatusKind.Frozen) > 0 && Layers(e.StatusStacks, StatusKind.Frozen) == 0)
                return new AudienceHighlight(AudienceTopic.Shatter, actor, target, e.Amount);
            if (hits >= 3)
                return new AudienceHighlight(AudienceTopic.Flurry, actor, target, damage, hits);
            if (largest >= 15 || (largest >= 8 && maximumHealth > 0 && (long)largest * 2 >= maximumHealth))
                return new AudienceHighlight(AudienceTopic.Burst, actor, target, largest);
            if (partner != null && e.TargetHealth == 0)
                return new AudienceHighlight(AudienceTopic.Assist, actor, target, partner: partner);
            if (lightning && Layers(before, StatusKind.Wet) > 0)
                return new AudienceHighlight(AudienceTopic.WetShock, actor, target);
            if (Layers(before, StatusKind.Exposed) > Layers(e.StatusStacks, StatusKind.Exposed))
                return new AudienceHighlight(AudienceTopic.ExposedHit, actor, target, e.Amount);
            return null;
        }

        private static int Layers(IReadOnlyList<StatusStack> stacks, StatusKind kind)
        {
            if (stacks != null)
                foreach (var stack in stacks)
                    if (stack.Kind == kind) return stack.Layers;
            return 0;
        }
    }
}
