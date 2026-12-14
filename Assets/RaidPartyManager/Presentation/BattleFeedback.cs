using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // A secondary spark belongs to a settled result. It never starts an action
    // or contributes to the round's wait time.
    internal static class BattleFeedback
    {
        internal static string Select(BattleEvent entry, int beforeShield, IReadOnlyList<StatusStack> before)
        {
            if (entry.Kind is not (BattleEventKind.Action or BattleEventKind.Effect) ||
                entry.SkillBookId != null || entry.Equipment != EquipmentEffect.None || entry.CharmTriggered ||
                entry.VisualCue != BattleVisualCue.None || entry.Detail is "未命中" or "状态未生效")
                return null;
            if (entry.ActionKind == ActionKind.Heal && entry.Amount > 0)
                return entry.ActionName is "噬月汲血" or "残晖汲取" ? "drain" : "heal";
            if (entry.ActionKind == ActionKind.Shield)
            {
                if (entry.TargetShield > beforeShield) return "shield";
                if (entry.StatusStacks != null && before != null &&
                    entry.StatusStacks.Any(s => s.Kind == StatusKind.Purity && s.Layers > 0) &&
                    before.Any(s => StatusRules.For(s.Kind).Negative && s.Layers > 0 &&
                        !entry.StatusStacks.Any(next => next.Kind == s.Kind && next.Layers > 0)))
                    return "cleanse";
                return null;
            }
            if (entry.ActionKind != ActionKind.Attack) return null;
            if (entry.ShieldAbsorbed > 0 || beforeShield > entry.TargetShield) return "shield";
            if (entry.Amount <= 0 || entry.AttackReach != AttackReach.Unspecified) return null;
            return entry.DamageForDisplay.Any(part =>
                part.Type is DamageType.Magic or DamageType.Fire or DamageType.Lightning) ? "magic" : "physical";
        }
    }

    // Paint in the existing effect element, behind the caption, so the owner's
    // normal removal and playback-speed handling also cover the illustrated cue.
    internal sealed class PaintedCue : Image
    {
        private int current = -1;

        private PaintedCue(BattleVisualCue cue, Texture2D atlas)
        {
            name = "painted-" + cue;
            image = atlas;
            pickingMode = PickingMode.Ignore;
            scaleMode = ScaleMode.StretchToFill;
            style.position = Position.Absolute;
        }

        internal static PaintedCue Create(VisualElement owner, BattleVisualCue cue)
        {
            var atlas = Resources.Load<Texture2D>("CombatCues/" + cue);
            if (atlas == null) return null;
            var art = new PaintedCue(cue, atlas);
            owner.Insert(0, art);
            return art;
        }

        internal void Place(Vector2 center, float size, float progress)
        {
            int next = Mathf.Clamp(Mathf.RoundToInt(progress * (AnimationCels.Count - 1)), 0, AnimationCels.Count - 1);
            if (next != current)
            {
                current = next;
                sourceRect = AnimationCels.RectFor(image, next);
                MarkDirtyRepaint();
            }
            style.left = center.x - size * .5f;
            style.top = center.y - size * .5f;
            style.width = style.height = size;
        }
    }
}
