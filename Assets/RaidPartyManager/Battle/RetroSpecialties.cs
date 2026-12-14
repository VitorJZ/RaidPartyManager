using System;
using System.Linq;
using RaidPartyManager.Domain;
using static RaidPartyManager.Domain.StatusKind;

namespace RaidPartyManager.Battle
{
    public sealed partial class BattleSession
    {
        private void OpeningSpecialty(Unit actor)
        {
            int scale = actor.PassiveMultiplier;
            switch (actor.Specialty)
            {
                case RetroPassive.LightPack:
                    foreach (var ally in Teammates(actor))
                        if (ally.Equipped.Count() <= 1)
                            ShieldAlly(actor, ally, 3 * scale, "轻装盘缠");
                    break;
                case RetroPassive.Dividends:
                    int shares = Math.Min(RetroPassives.DividendLimit, request.PartyGold / RetroPassives.DividendPrice);
                    if (shares <= 0) break;
                    var front = Teammates(actor).FirstOrDefault(u => u != actor);
                    GrantStatus(actor, actor, Vigor, shares * scale, "开市分红", kind: BattleEventKind.Effect);
                    if (front != null)
                        GrantStatus(actor, front, Vigor, shares * scale, "开市分红", kind: BattleEventKind.Effect);
                    break;
                case RetroPassive.Relics:
                    int relics = actor.Equipped.Count(i => i.Definition.Quality != ItemQuality.Standard);
                    if (relics > 0)
                        GrantStatus(actor, actor, Ember, relics * scale, "秘宝余温", kind: BattleEventKind.Effect);
                    break;
                case RetroPassive.Recon:
                    var threat = DirectOpponents(actor).OrderByDescending(CurrentAttack)
                        .ThenBy(enemy => enemy.Input.Position).FirstOrDefault();
                    if (threat == null) break;
                    GrantStatus(actor, threat, Weakened, scale, "侦破弱点", kind: BattleEventKind.Effect);
                    GrantStatus(actor, threat, Exposed, scale, "侦破弱点", kind: BattleEventKind.Effect);
                    break;
                case RetroPassive.Starlight:
                    if (actor.Stats.SpecialDefense > 0)
                        ShieldAlly(actor, actor, actor.Stats.SpecialDefense, "星辉护体");
                    break;
            }
        }

        private void ShareFirstPotion(Unit drinker, StatusKind status, int layers)
        {
            // Copy only the granted status. A shared dose must never consume a bottle,
            // roll retention again, trigger a second share, or charge a gourd.
            foreach (var mixer in Teammates(drinker))
            {
                if (mixer.Specialty != RetroPassive.SharePotion || mixer.LastSpecialtyRound == Round) continue;
                mixer.LastSpecialtyRound = Round;
                var recipient = Teammates(drinker).FirstOrDefault(ally => ally != drinker);
                if (recipient != null)
                    GrantStatus(mixer, recipient, status, layers, "灵辉分饮", kind: BattleEventKind.Effect);
            }
        }

        private void HarvestNectar(Unit target, int lost)
        {
            // Trigger off the settled hit, before dolls. An early poison tick
            // without a patient leaves this round's chance available.
            foreach (var source in Opponents(target).Where(u => u.Specialty == RetroPassive.Nectar)
                         .OrderBy(u => u.Input.Position))
            {
                if (source.Health == 0 || source.LastSpecialtyRound == Round) continue;
                var patient = Teammates(source).Where(u => u.CanReceiveHealing && u.Health < u.Stats.Health)
                    .OrderBy(u => u.Health).FirstOrDefault();
                if (patient == null) continue;
                source.LastSpecialtyRound = Round;
                int power = (int)Math.Min(int.MaxValue, (long)lost * source.PassiveMultiplier);
                Heal(source, patient, power, "毒花回春", BattleEventKind.Effect,
                    hostileTarget: target, visual: BattleVisualCue.RoundEndPoisonHeal);
            }
        }

        private void Pursue(Unit actor, ActionDefinition action, DecisionReason reason)
        {
            for (int n = 0; n < actor.PassiveMultiplier && CanMakeAttack(actor); n++)
            {
                var next = AttackTargets(actor, action).OrderBy(o => o.Input.Position).FirstOrDefault();
                if (next == null) break;
                Hit(actor, next, action, BattleEventKind.Effect, reason, "乘胜追击");
            }
        }
    }
}
