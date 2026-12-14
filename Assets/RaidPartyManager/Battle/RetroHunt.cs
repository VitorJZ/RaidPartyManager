using System;
using System.Linq;
using RaidPartyManager.Domain;
using static RaidPartyManager.Domain.BloodMoonHunt;
using static RaidPartyManager.Domain.StatusKind;

namespace RaidPartyManager.Battle
{
    public sealed partial class BattleSession
    {
        private static DamageType HuntDamage(Unit actor, DamageType type) =>
            actor.HasHuntRule && actor.Input.Character.Id == Twins && actor.Input.Position == 1
                ? DamageType.Physical : type;

        private void HuntRound()
        {
            foreach (var hunter in units)
            {
                if (!hunter.HasHuntRule || hunter.Health <= 0) continue;
                switch (hunter.Input.Character.Id)
                {
                    case Bat:
                        if (Round % 2 == 1) MarkHunter(hunter, Resolve, "蝠翼蔽日");
                        else
                        {
                            MarkHunter(hunter, Cursed, "黎明禁疗");
                            MarkHunter(hunter, Exposed, "蝠翼张开");
                        }
                        break;
                    case Prophet:
                        int voices = units.Count(u => u.Health > 0 && u.Input.Side == Side.Enemy && u.Input.Character.Id == Envoy);
                        if (voices > 0) MarkHunter(hunter, Resolve, "使者护法");
                        if (Round != HuntTactics.ForetellingRound) break;
                        if (voices == 0) MarkHunter(hunter, Exposed, "预言落空");
                        else
                            foreach (var victim in DirectOpponents(hunter))
                                GrantStatus(hunter, victim, Doom, voices, "预言应验", kind: BattleEventKind.Effect);
                        break;
                }
            }
        }

        private void MarkHunter(Unit hunter, StatusKind status, string text) =>
            GrantStatus(hunter, hunter, status, 1, text, kind: BattleEventKind.Effect);

        private void StaggerHunter(Unit hunter, string name)
        {
            if (chargedEnemyActions.Remove(hunter)) ReportCountdown(hunter, BattleCountdownKind.EnemyCharge, 0);
            MarkHunter(hunter, Stunned, name);
            MarkHunter(hunter, Exposed, "弱点显露");
        }

        private void HunterLostWard(Unit target)
        {
            if (target.HasHuntRule && target.Input.Character.Id == Bear && target.Health > 0)
                StaggerHunter(target, "棘甲崩裂");
        }

        private void HunterLostEscort(Unit escort)
        {
            if (escort.Input.Side != Side.Enemy || escort.Input.Character.Id is not (SilkGuard or Envoy)) return;
            string leader = escort.Input.Character.Id == SilkGuard ? Spider : Wolf;
            var boss = units.FirstOrDefault(u => u.HasHuntRule && u.Input.Character.Id == leader && u.Health > 0);
            if (boss == null) return;
            if (leader == Wolf) MarkHunter(boss, Vigor, "狼群悲嗥");
            MarkHunter(boss, Exposed, leader == Wolf ? "猎阵生隙" : "血丝断裂");
        }

        // Only the mirrored hit stops at half. The primary target can still die.
        private static int BondDamage(Unit target, Unit partner, int incoming)
        {
            if (!partner.HasHuntRule || !AreHuntTwins(target, partner)) return incoming;
            return Math.Min(incoming, Math.Max(0, partner.Health - partner.Stats.Health / 2));
        }

        private void SeverBond(Unit target)
        {
            if (target.HuntBondBroken || target.Input.Character.Id != Twins) return;
            var other = units.FirstOrDefault(u => AreHuntTwins(target, u));
            if (other == null || (target.Health * 2L > target.Stats.Health && other.Health * 2L > other.Stats.Health)) return;
            target.HuntBondBroken = other.HuntBondBroken = true;
            var survivor = target.Health > 0 ? target : other;
            Report(BattleEventKind.Effect, survivor, survivor, "双生断契", ActionKind.Shield,
                detail: "两人的生命值从此独立结算");
            foreach (var twin in new[] { target, other })
                if (twin.Health > 0) MarkHunter(twin, Exposed, "断契破绽");
        }

        private static int CrownLimit(Unit target, int incoming, out bool broken)
        {
            broken = target.HasHuntRule && target.Input.Character.Id == King && !target.CrownBroken &&
                2L * target.Health >= target.Stats.Health && 2L * (target.Health - incoming) < target.Stats.Health;
            if (!broken) return incoming;
            target.CrownBroken = true;
            return target.Health - (target.Stats.Health - 1) / 2;
        }

        private void ShatterCrown(Unit king)
        {
            foreach (var status in king.Statuses.Keys.Where(s => StatusRules.For(s).Negative).ToArray())
                RemoveLayers(king, status, int.MaxValue);
            // Spend a turn winding up unless already charging. No free extra turn.
            king.MustCharge = !chargedEnemyActions.ContainsKey(king);
            Report(BattleEventKind.Effect, king, king, "王冠碎裂", ActionKind.Shield,
                detail: "清除负面状态，攻击力、双防翻倍。赤月坠地即将来临");
        }
    }
}
