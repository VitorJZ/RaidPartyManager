using System;
using System.Collections.Generic;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Presentation
{
    // Only displayed events reach this buffer. It never looks ahead at a battle
    // result and cannot add a wait, trigger damage or consume a gameplay roll.
    internal sealed class RetroProcs
    {
        internal readonly struct Cue
        {
            internal readonly string Recipient, Item;
            internal readonly EquipmentEffect Gear;
            internal readonly SkillEffect Skill;
            internal readonly RetroPassive Specialty;
            internal readonly StatusKind? Status;
            internal readonly double Start;
            internal readonly int Lane;
            internal Cue(string recipient, string item, EquipmentEffect gear, SkillEffect skill,
                StatusKind? status, double start, int lane, RetroPassive specialty = RetroPassive.None)
            {
                Recipient = recipient; Item = item; Gear = gear; Skill = skill;
                Status = status; Start = start; Lane = lane; Specialty = specialty;
            }
            internal int Priority => Skill != SkillEffect.None ? 3 :
                Gear != EquipmentEffect.None || Specialty != RetroPassive.None ? 2 : 1;
        }

        internal const double Duration = .56;
        private const int Capacity = Rules.Positions * 2 * 3;
        private readonly Dictionary<EquipmentEffect, string> icons = new();
        private readonly Dictionary<string, SkillEffect> skills = new();
        private readonly List<Cue> list = new(Capacity);
        internal IReadOnlyList<Cue> Visible => list;

        internal RetroProcs(EncounterData data)
        {
            foreach (var gear in data.StartingEquipment)
                if (gear.Effect != EquipmentEffect.None && gear.Quality == ItemQuality.Standard)
                    icons[gear.Effect] = gear.Name;
            foreach (var book in data.SkillBooks) skills[book.Id] = book.SkillEffect;
        }

        internal void Advance(double now)
        {
            for (int i = list.Count - 1; i >= 0; i--)
                if (now - list[i].Start >= Duration) list.RemoveAt(i);
        }

        internal void Equipment(BattleEvent e, double now)
        {
            string target = e.Equipment == EquipmentEffect.WindGlove ? e.ActorId : e.TargetId ?? e.ActorId;
            if (e.Equipment != EquipmentEffect.None && e.Detail != "未命中")
                Add(target, now, gear: e.Equipment);
        }

        internal void Spell(BattleEvent e, double now)
        {
            if (e.SkillBookId != null && skills.TryGetValue(EquipmentDefinition.ArtworkId(e.SkillBookId), out var spell) &&
                spell != SkillEffect.None)
                Add(e.TargetId, now, skill: spell);
        }

        // A finishing blow also produces a Defeated record with the same name.
        // Share the live trigger filter with the narrator so it is called once.
        internal static RetroPassive SpecialtyOf(BattleEvent e)
        {
            if (e.Kind != BattleEventKind.Effect || e.Detail is "未命中" or "状态未生效")
                return RetroPassive.None;
            return e.ActionName switch
            {
                "轻装盘缠" => RetroPassive.LightPack, "开市分红" => RetroPassive.Dividends,
                "秘宝余温" => RetroPassive.Relics, "侦破弱点" => RetroPassive.Recon,
                "灵辉分饮" => RetroPassive.SharePotion, "星辉护体" => RetroPassive.Starlight,
                "星火坠落" => RetroPassive.FallingStar, "时序回流" => RetroPassive.Rewind,
                "月蚀催毒" => RetroPassive.MoonVenom, "左右列盾" => RetroPassive.ShieldWall,
                "乘胜追击" => RetroPassive.Pursuit, "碎甲复燃" => RetroPassive.Rekindle,
                "续织命运" => RetroPassive.Weave, "毒花回春" => RetroPassive.Nectar,
                _ => RetroPassive.None
            };
        }

        internal void Changed(BattleEvent e, IReadOnlyList<StatusStack> before, double now)
        {
            if (e.CharmTriggered) Add(e.TargetId, now, gear: EquipmentEffect.ElvenCharm);
            var specialty = SpecialtyOf(e);
            if (specialty != RetroPassive.None) Add(e.TargetId, now, specialty: specialty);
            if (e.StatusStacks == null || e.Detail == "未命中") return;
            for (int i = 0; i < e.StatusStacks.Count; i++)
            {
                var stack = e.StatusStacks[i];
                int previous = 0;
                if (before != null)
                    for (int j = 0; j < before.Count; j++)
                        if (before[j].Kind == stack.Kind) { previous = before[j].Layers; break; }
                if (stack.Layers > previous) Add(e.TargetId, now, status: stack.Kind);
            }
        }

        private void Add(string recipient, double now, EquipmentEffect gear = EquipmentEffect.None,
            SkillEffect skill = SkillEffect.None, StatusKind? status = null, RetroPassive specialty = RetroPassive.None)
        {
            if (string.IsNullOrEmpty(recipient)) return;
            Advance(now);
            int used = 0, lowest = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var other = list[i];
                if (other.Recipient != recipient) continue;
                // One hit can have both a visual and a statistical event.
                if (gear == other.Gear && skill == other.Skill && status == other.Status &&
                    specialty == other.Specialty && now - other.Start < .26)
                    return;
                if (lowest < 0 || other.Priority < list[lowest].Priority) lowest = i;
                used |= 1 << other.Lane;
            }
            int lane = (used & 1) == 0 ? 0 : (used & 2) == 0 ? 1 : (used & 4) == 0 ? 2 : list[lowest].Lane;
            icons.TryGetValue(gear, out string icon);
            var cue = new Cue(recipient, icon, gear, skill, status, now + lane * .075, lane, specialty);
            if (used == 7)
            {
                if (cue.Priority > list[lowest].Priority || now - list[lowest].Start > .30) list[lowest] = cue;
            }
            else
            {
                if (list.Count >= Capacity) list.RemoveAt(0);
                list.Add(cue);
            }
        }
    }
}
