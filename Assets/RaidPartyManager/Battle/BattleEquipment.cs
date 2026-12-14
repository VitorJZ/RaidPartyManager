using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using static RaidPartyManager.Domain.EquipmentEffect;
using static RaidPartyManager.Domain.StatusKind;

namespace RaidPartyManager.Battle
{
    public sealed partial class BattleSession
    {
        private static readonly Dictionary<EquipmentEffect, (StatusKind Status, int Layers)> Potions =
            new Dictionary<EquipmentEffect, (StatusKind, int)>
            {
                { VigorPotion, (Vigor, 3) }, { SwiftPotion, (Swift, 3) }, { ResolvePotion, (Resolve, 3) },
                { GreedPotion, (Greed, 1) }, { ThornsPotion, (Thorns, 2) }, { PurityPotion, (Purity, 2) }
            };

        private static readonly StatusKind[] DecayingStatuses =
        {
            Swift, Resolve, Purity, Poison, Weakened, Thorns, Stunned, Cursed, Invincible
        };

        private BattleEvent EquipmentVisual(Unit actor, Unit target, EquipmentEffect equipment) =>
            new BattleEvent(Tick, BattleEventKind.EquipmentVisual, actor?.Input.Id, target.Input.Id,
                actionKind: ActionKind.Shield, equipment: equipment);

        private static string StatusText(Unit unit) => string.Join("  ", unit.Statuses
            .OrderBy(status => status.Key).Select(status => $"{StatusRules.For(status.Key).Name} {status.Value}"));

        private void StartBattle()
        {
            SetOpeningEnemyShields();
            SetConfiguredEnemyOpeningShields();
            ApplyBattleStartTraits();
            foreach (var bear in units.Where(u => u.Input.Character.Id == BloodMoonHunt.Bear && u.Health > 0))
                GrantStatus(bear, bear, Thorns, bear.HasHuntRule ? HuntTactics.BearThorns : 99,
                    "荆棘披甲", kind: BattleEventKind.Effect);
            StartPlayerTraits();
            UpdateEquipment();
            var usedNotices = new HashSet<EquippedItem>();
            foreach (var actor in InEquipmentOrder(units).Where(unit => unit.Health > 0).ToArray())
                ResolveOpeningGear(actor, usedNotices);
            foreach (var recruit in recruits)
                ResolveOpeningGear(recruit, null);
            RemoveOpeningNotices(usedNotices);
            if (request.RavenMark)
                foreach (var enemy in units.Where(u => u.Health > 0 && u.Input.Side == Side.Enemy))
                    GrantStatus(enemy, enemy, Exposed, 1, "渡鸦引路");
            if (request.GraveBell != 0)
            {
                foreach (var side in units.Where(unit => unit.Health > 0).GroupBy(unit => unit.Input.Side))
                {
                    var line = side.OrderBy(unit => unit.Input.Position);
                    if (request.GraveBell == 2)
                    {
                        foreach (var unit in line) GrantStatus(unit, unit, Wet, 1, "墓钟 · 夜雨");
                        continue;
                    }
                    var target = request.GraveBell == 1 ? line.First() : line.Last();
                    if (request.GraveBell == 1) ShieldAlly(target, target, 3, "墓钟 · 守夜");
                    else GrantStatus(target, target, Vigor, 1, "墓钟 · 三响");
                }
            }
        }

        private void ResolveOpeningGear(Unit actor, HashSet<EquippedItem> usedNotices)
        {
            bool crownTriggered = false;
            foreach (var (_, item) in GearEntries(actor).ToArray())
            {
                if (item.Definition.Effect == RecruitmentNotice && usedNotices != null && !usedNotices.Contains(item))
                {
                    for (int recruit = 0; recruit < item.Definition.Multiplier && Summon(actor); recruit++)
                        usedNotices.Add(item);
                }
                else if (item.Definition.Effect == RainStone)
                {
                    foreach (var enemy in DirectOpponents(actor).OrderBy(u => u.Input.Position).Take(item.Definition.Multiplier))
                        GrantStatus(actor, enemy, Wet, 1, item.Definition.Name, kind: BattleEventKind.Effect, equipment: RainStone);
                }
                else if (item.Definition.Effect == ChorusDrum)
                    BeatDrum(actor, item.Definition);
                else if (item.Definition.Effect == RivetedShield)
                    ShieldAlly(actor, actor, item.Definition.Scale(5), item.Definition.Name, equipment: RivetedShield);
                else if (item.Definition.Effect is ThornPaw or HeadlessCrown)
                {
                    bool crown = item.Definition.Effect == HeadlessCrown;
                    GrantStatus(actor, actor, crown ? Invincible : Thorns, item.Definition.Scale(crown ? 3 : 10),
                        item.Definition.Name, kind: BattleEventKind.Effect, equipment: item.Definition.Effect);
                }
                else if (item.Definition.Effect == SunkenFrostChain)
                {
                    foreach (var enemy in Opponents(actor))
                        GrantStatus(actor, enemy, Chill, item.Definition.Scale(2), "沉灯霜链", kind: BattleEventKind.Effect, equipment: SunkenFrostChain);
                }
                else if (item.Definition.Effect == PressureGovernor)
                {
                    ShieldAlly(actor, actor, item.Definition.Scale(10), "末班调压阀", equipment: PressureGovernor);
                    GrantStatus(actor, actor, Vigor, item.Definition.Scale(2), "末班调压阀");
                }
                else if (item.Definition.Effect == FacelessCrown)
                {
                    ShieldAlly(actor, actor, item.Definition.Scale(5), "无面王冠", equipment: FacelessCrown);
                    TriggerCrown(actor, item.Definition.Multiplier, ref crownTriggered);
                }
                else if (item.Definition.Effect == ColdSoulReliquary)
                {
                    foreach (var ally in Teammates(actor))
                    {
                        if (ally != actor && ally.Input.Position + ally.Input.Character.PositionSlots != actor.Input.Position &&
                            actor.Input.Position + actor.Input.Character.PositionSlots != ally.Input.Position) continue;
                        if (ShieldAlly(actor, ally, item.Definition.Scale(ally == actor ? 5 : 3), "冷魂圣匣", equipment: ColdSoulReliquary) > 0)
                            ally.ReliquaryWard = Math.Max(ally.ReliquaryWard, item.Definition.Multiplier);
                    }
                }
            }

            if (actor.Statuses.Count > 0)
                Report(BattleEventKind.Effect, actor, actor, "开战状态", ActionKind.Shield, detail: StatusText(actor));
        }

        private void TriggerCrown(Unit unit, int power, ref bool triggeredThisHit)
        {
            if (unit.Health <= 0 || 2L * unit.Health >= unit.Stats.Health) return;
            if (unit.CrownTriggered && !triggeredThisHit) return;
            triggeredThisHit = unit.CrownTriggered = true;
            ShieldAlly(unit, unit, 5 * power, "无面王冠", equipment: FacelessCrown);
            GrantStatus(unit, unit, Vigor, 2 * power, "无面王冠", kind: BattleEventKind.Effect);
        }

        private void RemoveOpeningNotices(HashSet<EquippedItem> usedNotices)
        {
            if (usedNotices.Count == 0) return;
            var spent = new List<(Unit Unit, EquippedItem[] Items)>();
            foreach (var unit in InEquipmentOrder(units).Where(unit => unit.Health > 0))
            {
                var consumed = unit.Equipped.Where(usedNotices.Contains).ToArray();
                if (consumed.Length == 0)
                    continue;

                for (int slot = 0; slot < unit.Slots.Length; slot++)
                    if (consumed.Contains(unit.Slots[slot]))
                        unit.Slots[slot] = null;
                unit.ApplySlotChanges();
                spent.Add((unit, consumed));
                foreach (var item in consumed)
                    if (unit.Input.Side == Side.Party && item.Id != null)
                        consumedEquipment.Add(item.Id);
            }

            if (spent.Count == 0)
                return;
            UpdateFormation();
            if (consumedEquipment.Count > 0)
                OpeningLoadout = currentLoadout = CaptureLoadout();
            foreach (var (unit, used) in spent)
                Report(BattleEventKind.Effect, unit, unit, "消耗随身物品", ActionKind.Shield,
                    detail: string.Join("、", used.Select(item => item.Definition.Name)),
                    form: unit.Stats.Health != unit.Original.Stats.Health ? unit.Input.Character : null);
        }

        private bool Summon(Unit actor)
        {
            if (recruits.Count >= request.RecruitLimit || request.RecruitmentPool.Count == 0 || actor.Input.Side != Side.Party)
                return false;
            int slot = Enumerable.Range(1, Rules.Positions)
                .FirstOrDefault(position => units.All(unit => unit.Input.Side != Side.Party || unit.Input.Position != position));
            if (slot == 0)
                return false;

            string id = $"recruit-{request.Id}-{recruits.Count + 1}";
            while (unitsById.ContainsKey(id))
                id += "-ally";
            var character = request.RecruitmentPool[random.Next(request.RecruitmentPool.Count)];
            var recruit = new Unit(new Combatant(id, character, Side.Party, slot, character.BaseStats, character.BaseStats.Health));
            units.Add(recruit);
            recruits.Add(recruit);
            GrantChorusSlots();
            unitsById.Add(id, recruit);
            UpdateFormation();
            Report(BattleEventKind.Effect, actor, recruit, "寻人启事", ActionKind.Heal, detail: $"加入 {slot} 号位", form: character, equipment: RecruitmentNotice);
            return true;
        }

        private void StartRound()
        {
            HuntRound();
            foreach (var doomed in InEquipmentOrder(units).Where(u => u.Health > 0 && u.Layers(Doom) > 0).ToArray())
                Strike(null, doomed, (int)Math.Ceiling(doomed.Stats.Health * .1 * doomed.Layers(Doom)),
                    DamageType.True, "终焉诅咒", BattleEventKind.Effect);
            ApplyRoundStartTraits();
            StartPlayerRound();
            var actors = InEquipmentOrder(units).Where(unit => unit.Health > 0).ToArray();
            var usedPotions = new HashSet<EquippedItem>();
            foreach (var actor in actors)
            {
                foreach (var (owner, item) in GearEntries(actor).ToArray())
                {
                    if (actor.Health == 0) break;
                    if (!IsActiveGear(actor, owner, item)) continue;
                    switch (item.Definition.Effect)
                    {
                        case InsightTotem when TargetableOpponents(actor).FirstOrDefault() is { } target:
                            GrantStatus(actor, target, Exposed, item.Definition.Scale(1), "洞察图腾",
                                BattleVisualCue.RoundStartExposed, BattleEventKind.Effect, equipment: InsightTotem);
                            break;
                        case CelestialGyro:
                            GrantStatus(actor, actor, Vigor, item.Definition.Scale(1), "摄政星仪");
                            ShieldAlly(actor, actor, item.Definition.Scale(3), "摄政星仪", equipment: CelestialGyro);
                            break;
                        case StoneArmor:
                            ShieldAlly(actor, actor, item.Definition.Scale(2), "岩石铠甲", equipment: StoneArmor);
                            break;
                        case ThornBuckle when actor.Shield > 0:
                            GrantStatus(actor, actor, Thorns, item.Definition.Multiplier, item.Definition.Name,
                                kind: BattleEventKind.Effect, equipment: ThornBuckle);
                            break;
                        case TrialCask when Round == 1 && Opponents(actor).Any():
                            events.Add(EquipmentVisual(actor, actor, TrialCask));
                            for (int dose = 0; dose < item.Definition.Multiplier; dose++)
                                DrinkRoundPotion(actor, SampleDose);
                            break;
                        case Megaphone when owner == actor && item.Transfers > 0 && Opponents(actor).Any():
                            ApplyMegaphoneBonus(actor, item.Definition.Scale(item.Transfers));
                            break;
                        case var _ when item.Definition.IsPotion && Opponents(actor).Any():
                            usedPotions.Add(item);
                            DrinkRoundPotion(actor, item.Definition);
                            break;
                    }
                }
            }

            // Red Cord can share each dose with the front ally. Settle each original bottle once.
            foreach (var owner in actors)
                foreach (var potion in owner.Equipped.Where(usedPotions.Contains).ToArray())
                    SettleRoundPotion(owner, potion);
            UpdateEquipment();
        }

        // A tasting activates the same potion hooks without adding a bottle to the
        // inventory or the set of consumed/preserved items.
        private static readonly EquipmentDefinition SampleDose =
            new("cask-dose", "盛气药水", default, effect: VigorPotion, canDropInBattle: false);

        private void BeatDrum(Unit actor, EquipmentDefinition drum)
        {
            foreach (var ally in Teammates(actor))
                GrantStatus(actor, ally, Vigor, drum.Multiplier, drum.Name, kind: BattleEventKind.Effect, equipment: ChorusDrum);
        }

        private void DrinkRoundPotion(Unit drinker, EquipmentDefinition definition)
        {
            var potion = Potions[definition.Effect];
            int uses = 1 + drinker.EffectPower(MurkyWater);
            for (int use = 0; use < uses; use++)
            {
                int dose = events.Count;
                if (!GrantStatus(drinker, drinker, potion.Status, definition.Scale(potion.Layers), definition.Name,
                    BattleVisualCue.RoundStartBlessing, BattleEventKind.Effect, equipment: definition.Effect)) continue;
                ShareFirstPotion(drinker, potion.Status, definition.Scale(potion.Layers));
                if (use > 0)
                    events.Insert(dose, EquipmentVisual(drinker, drinker, MurkyWater));

                foreach (var wearer in Teammates(drinker))
                {
                    int power = wearer.EffectPower(ZuixianGourd);
                    if (power == 0) continue;
                    int gain = 2 * power;
                    wearer.GourdAttack += gain;
                    UpdateEquipment();
                    Report(BattleEventKind.Effect, wearer, wearer, "醉仙葫芦", ActionKind.Shield,
                        detail: $"攻击力+{gain} · 本场累计+{wearer.GourdAttack}", visual: BattleVisualCue.RoundStartBonus, equipment: ZuixianGourd);
                }
            }
        }

        private void SettleRoundPotion(Unit owner, EquippedItem potion)
        {
            int slot = Array.IndexOf(owner.Slots, potion);
            if (slot < 0) return;
            int panacea = owner.EffectPower(PanaceaBottle);
            if (panacea >= 2 || (panacea == 1 && random.NextDouble() < 0.5))
            {
                Report(BattleEventKind.Effect, owner, owner, "万能药瓶", ActionKind.Shield, detail: $"保留 {potion.Definition.Name}", equipment: PanaceaBottle);
                return;
            }

            owner.Slots[slot] = null;
            owner.ApplySlotChanges();
            RefreshFormationEquipment();
            BattleLoadout loadout = null;
            if (owner.Input.Side == Side.Party && potion.Id != null)
            {
                consumedEquipment.Add(potion.Id);
                loadout = currentLoadout = CaptureLoadout();
            }
            Report(BattleEventKind.Effect, owner, owner, "消耗药水", ActionKind.Shield, detail: potion.Definition.Name, loadout: loadout,
                form: owner.Stats.Health != owner.Original.Stats.Health ? owner.Input.Character : null);
        }

        private void EndRound(List<Unit> frozenTurns)
        {
            ResolveRoundEndEffects(frozenTurns);

            // Schedule each physical mask once. A shared mask or an echo cannot schedule another echo.
            var masks = InEquipmentOrder(units).Where(unit => unit.Health > 0)
                .SelectMany(unit => unit.Equipped.Where(item => item.Definition.Effect == RitualMask)
                    .Select(item => (Wearer: unit, Item: item))).ToArray();
            foreach (var (wearer, mask) in masks)
            {
                for (int echo = 0; echo < mask.Definition.Multiplier; echo++)
                {
                    if (!IsActiveGear(wearer, wearer, mask) || !Opponents(wearer).Any()) break;
                    int firstEvent = events.Count;
                    ResolveRoundEndEffects(frozenTurns);
                    if (events.Count > firstEvent)
                        events.Insert(firstEvent, EquipmentVisual(wearer, wearer, RitualMask));
                }
            }
        }

        private void ResolveRoundEndEffects(List<Unit> frozenTurns)
        {
            ApplyRoundEndTraits();
            ResolveScavengerEscapes();
            var passed = new HashSet<EquippedItem>();
            foreach (var unit in InEquipmentOrder(units).ToArray())
            {
                if (unit.Health == 0) continue;
                if (!Opponents(unit).Any()) return;
                foreach (var (owner, item) in GearEntries(unit).ToArray())
                {
                    if (unit.Health == 0 || !Opponents(unit).Any()) break;
                    if (!IsActiveGear(unit, owner, item)) continue;
                    var effect = item.Definition.Effect;
                    if (effect == CrimsonHourglass)
                        TurnHourglass(unit, item.Definition);
                    else if (effect == CrucibleHeart)
                        Heal(unit, unit, item.Definition.Scale(4), "余热炉心", BattleEventKind.Effect, visual: BattleVisualCue.RoundEndHeal, equipment: CrucibleHeart);
                    else if (effect == LifePendant)
                        Heal(unit, unit, item.Definition.Scale(2), "生命吊坠", BattleEventKind.Effect, visual: BattleVisualCue.RoundEndHeal, equipment: LifePendant);
                    else if (effect == FirstFire)
                        GrantStatus(unit, unit, Ember, item.Definition.Scale(1), "初始之火", BattleVisualCue.RoundEndEmber, BattleEventKind.Effect, equipment: FirstFire);
                    else if (effect == Megaphone && owner == unit && passed.Add(item))
                        PassMegaphone(unit, item);
                }

                int poison = unit.Layers(Poison);
                if (unit.Health > 0 && poison > 0 && Opponents(unit).Any())
                    SettlePoison(unit, poison);
                if (!Opponents(unit).Any() || (unit.Health == 0 && !units.Any(ally => ally.Input.Side == unit.Input.Side && ally.Health > 0)))
                    return;
            }

            PlayThawedTurns(frozenTurns);
            bool preservePoison = units.Any(unit => unit.Health > 0 &&
                unit.Trait == CharacterTrait.PoisonOpponentsAndPreservePoison);
            foreach (var unit in units.Where(unit => unit.Health > 0))
            {
                bool changed = false;
                foreach (var status in DecayingStatuses)
                    if (unit.DelayStatusDecay?.Remove(status) != true && (status != Poison || !preservePoison))
                        changed |= RemoveLayers(unit, status, 1);
                if (changed)
                    Report(BattleEventKind.Effect, unit, unit, "回合状态递减", ActionKind.Shield, detail: "状态层数 −1");
            }
        }

        private void SettlePoison(Unit target, int layers)
        {
            int firstEvent = events.Count;
            Strike(null, target, layers, DamageType.True, "中毒", BattleEventKind.Effect,
                visual: BattleVisualCue.RoundEndPoison);

            // Hit records include actual health lost through protection and equipment links.
            int lost = SumDamage(events.Skip(firstEvent).Where(entry => entry.PoisonDamage).Select(entry => entry.Amount));
            if (lost == 0) return;

            HarvestNectar(target, lost);
            foreach (var wearer in InEquipmentOrder(units).ToArray())
                foreach (var (owner, item) in GearEntries(wearer).ToArray())
                {
                    if (wearer.Health == 0) break;
                    if (item.Definition.Effect != WitchDoctorDoll || !IsActiveGear(wearer, owner, item)) continue;
                    Heal(wearer, wearer, item.Definition.Scale(lost), "巫医玩偶", BattleEventKind.Effect, hostileTarget: target,
                        visual: BattleVisualCue.RoundEndPoisonHeal, equipment: WitchDoctorDoll);
                }
        }

        private bool GrantStatus(Unit actor, Unit target, StatusKind status, int layers,
            string actionName = null, BattleVisualCue visual = BattleVisualCue.None, BattleEventKind? kind = null,
            string skillBookId = null, bool delayDecay = false, bool transfer = false, EquipmentEffect equipment = None)
        {
            var eventKind = kind ?? (actionName == null ? BattleEventKind.Effect : BattleEventKind.Action);
            if (target.Health == 0 || (status != Purity && target.Layers(Purity) > 0) ||
                (status == Chill && target.Layers(Frozen) > 0))
            {
                if (actionName != null)
                    Report(eventKind, actor, target, actionName, ActionKind.Shield, detail: "状态未生效", visual: visual);
                return false;
            }

            int recipeBonus = status == Poison && !transfer ? 2 * (actor?.EffectPower(PoisonRecipe) ?? 0) : 0;
            int bonus = recipeBonus + (status == Poison && !transfer && target.Layers(Wet) > 0 ? 1 : 0);
            if (StatusRules.For(status).Negative && target.FirstTrigger(PlayerTrait.Unshaken)) return false;
            if (status == Cursed && target.Energy.Remaining > 0 && target.FirstTrigger(PlayerTrait.CurseWard))
            {
                target.SpendEnergy(1);
                Report(BattleEventKind.Effect, target, target, "硬扛诅咒", ActionKind.Shield, targetEnergy: target.Energy);
                return false;
            }
            if (status == Chill && target.FirstTrigger(PlayerTrait.ColdSensitive)) layers += target.TalentCount(PlayerTrait.ColdSensitive);
            if (!transfer && status == Poison && target.FirstTrigger(PlayerTrait.IronGut)) layers -= target.TalentCount(PlayerTrait.IronGut);
            int added = layers + bonus + (transfer || status == Greed ? 0 : target.Layers(Greed));
            if (added <= 0) return false;
            int previous = target.Layers(status);
            int total = status == Doom ? Math.Max(previous, layers) : previous + added;
            if (status == Purity)
            {
                if (actor != null && actor.Input.Side == target.Input.Side)
                    actor.Rating.CleansedLayers += target.Statuses.Where(s => StatusRules.For(s.Key).Negative).Sum(s => (long)s.Value);
                target.PoisonSources.Clear();
                target.Statuses.Clear();
                target.DelayStatusDecay?.Clear();
            }
            bool wetAndCold = (status == Chill && target.Layers(Wet) > 0) || (status == Wet && target.Layers(Chill) > 0);
            if (wetAndCold || (status == Chill && total >= 3))
            {
                RemoveLayers(target, Wet, target.Layers(Wet));
                RemoveLayers(target, Chill, target.Layers(Chill));
                ScoreStatus(actor, target, Frozen, Math.Max(0, 1 - target.Layers(Frozen)));
                target.Statuses[Frozen] = 1;
                Report(eventKind, actor, target, "冰冻", ActionKind.Shield, detail: wetAndCold ? "潮湿遇寒冷" : "寒冷达到 3 层",
                    visual: visual, skillBookId: skillBookId, equipment: equipment);
                return true;
            }

            if (status == Frozen)
                RemoveLayers(target, Chill, target.Layers(Chill));
            target.Statuses[status] = total;
            ScoreStatus(actor, target, status, added);
            if (delayDecay && previous == 0)
                (target.DelayStatusDecay ??= new HashSet<StatusKind>()).Add(status);
            var statusName = StatusRules.For(status).Name;
            Report(eventKind, actor, target, actionName ?? statusName, ActionKind.Shield,
                detail: $"{(actionName == null ? "" : statusName + " ")}达到 {total} 层", visual: visual,
                skillBookId: skillBookId, equipment: equipment);
            if (recipeBonus > 0) events.Add(EquipmentVisual(actor, target, PoisonRecipe));
            return true;
        }

        private static bool RemoveLayers(Unit unit, StatusKind status, int amount, Unit cleanser = null)
        {
            int prior = unit.Layers(status);
            if (prior == 0)
                return false;
            if (status == Poison) unit.PoisonSources.Spend(amount);
            if (cleanser != null && cleanser.Input.Side == unit.Input.Side && StatusRules.For(status).Negative)
                cleanser.Rating.CleansedLayers += Math.Min(amount, prior);
            if (prior <= amount)
            {
                unit.Statuses.Remove(status);
                unit.DelayStatusDecay?.Remove(status);
            }
            else
                unit.Statuses[status] = prior - amount;
            return true;
        }

        private static int CurrentAttack(Unit actor) =>
            EffectiveAttack(actor, actor.Stats.Attack);

        private static int EffectiveAttack(Unit unit, int attack)
        {
            int weakenedPenalty = unit.Health > 0 && unit.Layers(Weakened) > 0 ? 2 : 0;
            return unit.StatAfterRebirth(Math.Max(0L, (long)attack + unit.Layers(Vigor) - weakenedPenalty) * unit.ReviveAttack);
        }

        private static int WeaponDamageMultiplier(Unit actor) =>
            actor.Trait == CharacterTrait.BorrowAllyAttack ? 2 * actor.PassiveMultiplier : 1;

        private static int BaseHealing(Unit actor, ActionDefinition action) =>
            action.HealingScalesWithAttack ? CurrentAttack(actor) * (actor.Trait == CharacterTrait.HealAlly ? actor.PassiveMultiplier : 1) : action.Power;

        private static EquipmentEffect ElementalRing(Unit actor) =>
            actor.Gear.FirstOrDefault(item => item.Effect is FireRing or LightningRing)?.Effect ?? None;

        private List<(DamageType Type, int Power)> AttackComponents(Unit actor, Unit target, ActionDefinition action,
            int falloff = 0, bool slotFollowUp = false)
        {
            var components = new List<(DamageType Type, int Power)>();
            int attack = CurrentAttack(actor) - falloff;
            if (actor.Trait == CharacterTrait.RepeatTargetDamage && actor.LastHitTarget == target.Input.Id)
                attack += actor.TraitPower;
            if (actor.Trait == CharacterTrait.FirstDamageToTarget && !actor.DamagedTargets.Contains(target.Input.Id))
                attack += actor.TraitPower;
            if (actor.Trait == CharacterTrait.MissingHealthDamage)
                attack += (actor.Stats.Health - actor.Health) * actor.PassiveMultiplier;
            int eagleEyes = actor.EffectPower(EagleEye);
            if (eagleEyes > 0)
            {
                int between = units.Count(unit => unit.Health > 0 &&
                    ((unit.Input.Side == actor.Input.Side && unit.Input.Position < actor.Input.Position) ||
                     (unit.Input.Side == target.Input.Side && unit.Input.Position < target.Input.Position)));
                attack += 2 * eagleEyes * between;
            }

            DamageType fallback = actor.Input.Character.Profession == Profession.Mage ? DamageType.Magic : DamageType.Physical;
            var ring = actor.Gear.FirstOrDefault(item => item.Effect is FireRing or LightningRing);
            DamageType? element = ring?.Effect switch
            {
                FireRing => DamageType.Fire,
                LightningRing => DamageType.Lightning,
                _ => null
            };

            DamageType ResolveType(DamageType type) => element ?? (type == DamageType.Default ? fallback : type);
            components.Add((ResolveType(action.DamageType), ring?.Scale(attack + action.Power) ?? attack + action.Power));
            if (!slotFollowUp)
            {
                foreach (var part in action.AdditionalDamage)
                {
                    int power = part.Power + (part.ScalesWithAttack ? attack : 0);
                    components.Add((ResolveType(part.Type), ring?.Scale(power) ?? power));
                }
                if (actor.Trait == CharacterTrait.PiercingArrow && actor.PassiveMultiplier > 1 && !UsesShortbow(actor))
                    components.AddRange(components.ToArray());
                if (actor.Trait == CharacterTrait.EnemyFogSignalGunner && target.Layers(Chill) > 0)
                    components.Add((DamageType.Fire, 2));
            }

            int ember = actor.Layers(Ember);
            if (ember > 0)
                components.Add((DamageType.Fire, 3 * ember));
            int bagua = actor.Input.Position % 2 == 0 ? actor.EffectPower(Bagua) : 0;
            if (bagua > 0)
                components.Add((DamageType.Fire, 3 * bagua));
            int sparks = actor.EffectPower(StaticPrism) * (actor.Statuses.Values.Sum() + target.Statuses.Values.Sum());
            for (int spark = 0; spark < sparks; spark++)
                components.Add((DamageType.Lightning, 1));
            if (actor.LastAttackRound != Round && actor.Has(ExecutionMask))
                components.Add((DamageType.True, (int)Math.Max(1, (long)target.Stats.Health * actor.StrongestEffect(ExecutionMask) / 10)));
            return components;
        }

        private void Attack(Unit actor, Unit target, ActionDefinition action, DecisionReason reason)
        {
            if (!actor.HasAttacked)
            {
                actor.HasAttacked = true;
                foreach (var item in actor.Gear)
                    if (item.Effect == Bludgeon)
                        GrantStatus(actor, target, Injured, item.Scale(1), equipment: Bludgeon);
            }

            bool evaporated = SpendEvaporation(actor);
            if (actor.SweepSkill is { } sweep)
            {
                int multiplier = Math.Max(1, actor.NextAttackMultiplier) * sweep.Multiplier;
                actor.NextAttackMultiplier = 0;
                actor.SweepSkill = null;
                var sweepKind = BattleEventKind.Action;
                // All sweep hits belong to one release. Resolve retaliation and bonus attacks afterward.
                var reactions = new List<Action>();
                foreach (var enemy in DirectOpponents(actor).ToArray())
                {
                    if (actor.Health == 0)
                        break;
                    if (enemy.Health == 0)
                        continue;
                    Hit(actor, enemy, action, sweepKind, reason, sweep.Name, multiplier: multiplier,
                        evaporated: evaporated, firstTarget: sweepKind == BattleEventKind.Action, skillBookId: sweep.Id, reactions: reactions);
                    sweepKind = BattleEventKind.Effect;
                }
                foreach (var reaction in reactions)
                    reaction();
                FollowUpShot(actor, target, action, reason);
                return;
            }

            if (actor.Trait == CharacterTrait.PiercingArrow && !UsesShortbow(actor))
            {
                int falloff = 0;
                var kind = BattleEventKind.Action;
                // One hit per enemy. Only the front enemy counts as the attack target.
                var reactions = new List<Action>();
                foreach (var enemy in DirectOpponents(actor).OrderBy(unit => unit.Input.Position).ToArray())
                {
                    if (enemy.Health == 0)
                        continue;
                    if (Hit(actor, enemy, action, kind, reason, falloff: falloff, visual: BattleVisualCue.PiercingArrow,
                        evaporated: evaporated, firstTarget: kind == BattleEventKind.Action, reactions: reactions,
                        singleTarget: false, countsAsAttack: kind == BattleEventKind.Action))
                        falloff++;
                    kind = BattleEventKind.Effect;
                }
                foreach (var reaction in reactions)
                    reaction();
                return;
            }

            Hit(actor, target, action, BattleEventKind.Action, reason, evaporated: evaporated);
            FollowUpShot(actor, target, action, reason);
            if (actor.Trait == CharacterTrait.ArcherVolley)
            {
                int reserveArchers = actor.Input.Side == Side.Party ? request.ReserveArcherCount : 0;
                int LivingArchers() => reserveArchers + units.Count(unit => unit != actor && unit.Health > 0 &&
                    unit.Input.Side == actor.Input.Side && unit.Input.Character.Profession == Profession.Archer);
                for (int shot = 0; actor.Health > 0 && actor.Layers(Frozen) == 0 && shot < LivingArchers() * actor.PassiveMultiplier; shot++)
                {
                    var visible = TargetableOpponents(actor);
                    var next = visible.Contains(target) ? target : visible.FirstOrDefault();
                    if (next == null)
                        break;
                    Hit(actor, next, action, BattleEventKind.Effect, reason, "逐星连射");
                }
            }
        }

        private void FollowUpShot(Unit actor, Unit target, ActionDefinition action, DecisionReason reason)
        {
            if (actor.Trait != CharacterTrait.DoubleShot || action != actor.Input.Character.BasicAttack || !CanActThisRound(actor))
                return;

            var targets = AttackTargets(actor, action);
            var next = targets.Contains(target) ? target : targets.FirstOrDefault();
            if (next == null)
                return;

            int attack = CurrentAttack(actor);
            Hit(actor, next, action, BattleEventKind.Action, reason, "白羽追射", falloff: attack - attack / 2);
        }

        private bool SpendEvaporation(Unit actor)
        {
            if (!RemoveLayers(actor, Evaporation, 1)) return false;
            Report(BattleEventKind.Effect, actor, actor, "蒸发", ActionKind.Shield, detail: "本次攻击伤害减半");
            return true;
        }

        private bool Hit(Unit actor, Unit target, ActionDefinition action, BattleEventKind kind,
            DecisionReason reason, string equipmentName = null, int falloff = 0, bool canCounter = true,
            BattleVisualCue visual = BattleVisualCue.None, int multiplier = 1, bool firstTarget = true, string skillBookId = null,
            List<Action> reactions = null, bool singleTarget = true, bool? evaporated = null,
            Action<Unit> onHit = null, EquipmentEffect equipment = None, bool countsAsAttack = true, bool slotFollowUp = false)
        {
            if (!CanAttackThisRound(actor) || !target.CanBeTargeted) return false;
            bool halfDamage = evaporated ?? SpendEvaporation(actor);
            bool intercepted = false;
            if (singleTarget && actor.Input.Side != target.Input.Side && (reactions == null || action.Id == "enemy-configured"))
            {
                var guard = DirectOpponents(actor).FirstOrDefault(u => u != target && u.Intercepts > 0 && u.InterceptUntil >= Round);
                if (guard != null) { guard.Intercepts--; target = guard; intercepted = true; }
            }
            string name = equipmentName ?? action.Name;
            if (actor.NextAttackMultiplier > 0)
            {
                multiplier *= actor.NextAttackMultiplier;
                actor.NextAttackMultiplier = 0;
            }
            bool missed = (actor.Layers(Injured) > 0 && random.NextDouble() < 0.20) ||
                (target.Layers(Swift) > 0 && random.NextDouble() < 0.20);
            var whistleTarget = actor.LastAttackRound != Round ? DirectOpponents(actor).LastOrDefault() : null;
            if (IsForestMarkSource(actor, target))
                GrantStatus(actor, target, ForestMark, actor.TraitPower);
            var element = ElementalRing(actor);
            bool execution = actor.LastAttackRound != Round && actor.Has(ExecutionMask);
            bool fireTrigram = actor.Input.Position % 2 == 0 && actor.Has(Bagua);
            bool chargedPrism = actor.Has(StaticPrism) && (actor.Statuses.Count != 0 || target.Statuses.Count != 0);
            var parts = AttackComponents(actor, target, action, falloff, slotFollowUp);
            actor.LastAttackRound = Round;
            int thorns = target.Layers(Thorns);
            int ember = actor.Layers(Ember);
            int priorPoison = actor.Specialty == RetroPassive.MoonVenom ? target.Layers(Poison) : 0;
            // Fire and other hits can consume these statuses before gear settles.
            bool hitCold = target.Layers(Chill) > 0 || target.Layers(Frozen) > 0;
            if (missed)
            {
                Report(kind, actor, target, name, ActionKind.Attack, reason: reason, detail: "未命中", weaponAttack: true,
                    visual: visual, skillBookId: skillBookId, equipment: equipment, intercepted: intercepted);
                AfterPassives(target, 0, 0, 0, Array.Empty<Unit>(), false);
            }
            else
            {
                if (intercepted) target.Rating.Interceptions++;
                if (actor.Input.Side != target.Input.Side && action.Id == actor.Input.Character.BasicAttack.Id)
                {
                    int bonus = actor.FirstTrigger(PlayerTrait.Opener) ? 2 * actor.TalentCount(PlayerTrait.Opener) : 0;
                    if (actor.TalentCount(PlayerTrait.Watchful) > 0 && actor.WatchRound != Round && Opponents(actor).Last() == target)
                    { actor.WatchRound = Round; bonus += actor.TalentCount(PlayerTrait.Watchful); }
                    bonus += actor.TalentCount(PlayerTrait.Finisher) * (target.Health * 2 <= target.Stats.Health ? 1 : -1);
                    if (bonus != 0) parts[0] = (parts[0].Type, Math.Max(1, parts[0].Power + bonus));
                }
                ResolveStrike(actor, target, parts, name, kind, reason,
                    ignoreDefense: UsesShortbow(actor), weaponAttack: true, visual: visual, multiplier: multiplier,
                    skillBookId: skillBookId, intercepted: intercepted, halfDamage: halfDamage, afterPassives: AfterPassives, equipment: equipment);
                if (actor.Trait == CharacterTrait.RepeatTargetDamage)
                    actor.LastHitTarget = target.Input.Id;
            }
            return !missed;

            void AfterPassives(Unit defender, int dealt, int physical, int magic, IReadOnlyCollection<Unit> wounded, bool wardBroken)
            {
                bool beat = !missed && countsAsAttack && firstTarget && action == actor.Input.Character.BasicAttack &&
                    ++basicHits[(int)actor.Input.Side] % 3 == 0;
                if (!missed)
                {
                    if (countsAsAttack)
                    {
                        onHit?.Invoke(defender);
                        if (!slotFollowUp) HuntBossOnHit(actor, defender, dealt);
                        BloodMoonHit(actor, defender, dealt);
                    }
                    if (element != None) events.Add(EquipmentVisual(actor, defender, element));
                    if (execution) events.Add(EquipmentVisual(actor, defender, ExecutionMask));
                    if (fireTrigram)
                        events.Add(EquipmentVisual(actor, defender, Bagua));
                    if (chargedPrism)
                        events.Add(EquipmentVisual(actor, defender, StaticPrism));
                    if (countsAsAttack && thorns > 0)
                        React(() =>
                        {
                            if (actor.Health > 0)
                                Strike(defender, actor, 3, DamageType.True, "荆棘", BattleEventKind.Effect);
                        });
                    if (actor.Health > 0 && ember > 0)
                    {
                        if (actor.Has(EternalFire))
                            events.Add(EquipmentVisual(actor, actor, EternalFire));
                        else
                        {
                            RemoveLayers(actor, Ember, ember);
                            Report(BattleEventKind.Effect, actor, actor, "余烬", ActionKind.Shield, detail: "消耗余烬");
                        }
                    }
                }

                bool pursuit = false;
                if (!missed && countsAsAttack && firstTarget && actor.Health > 0 &&
                    action == actor.Input.Character.BasicAttack && actor.Input.Side != defender.Input.Side &&
                    actor.LastSpecialtyRound != Round)
                {
                    if (actor.Specialty == RetroPassive.MoonVenom && priorPoison > 0 && defender.Health > 0)
                    {
                        actor.LastSpecialtyRound = Round;
                        int dose = Math.Min(priorPoison, RetroPassives.VenomLimit * actor.PassiveMultiplier);
                        Report(BattleEventKind.Effect, actor, defender, "月蚀催毒", ActionKind.Shield, detail: $"引发{dose}层中毒");
                        SettlePoison(defender, dose);
                    }
                    else if (actor.Specialty == RetroPassive.Pursuit && (wardBroken || defender.Health == 0))
                    {
                        // Reserve it now. Item follow-ups and the chase itself also pass through Hit.
                        actor.LastSpecialtyRound = Round;
                        pursuit = true;
                    }
                }
                React(() => SettleGear(defender, physical, magic, wounded, wardBroken, beat));
                if (pursuit) React(() => Pursue(actor, action, reason));
            }

            void SettleGear(Unit defender, int physical, int magic, IReadOnlyCollection<Unit> wounded, bool wardBroken, bool beat)
            {
                // The reliquary ward belongs to its recipient, including an adjacent ally without a reliquary.
                bool attackConnected = countsAsAttack && !missed;
                int ward = attackConnected && actor.Shield > 0 ? actor.ReliquaryWard : 0;
                var candidates = wounded.Append(actor).Append(defender);
                if (beat) candidates = candidates.Concat(Teammates(actor));
                foreach (var unit in InEquipmentOrder(candidates.Distinct()))
                {
                    bool crownTriggered = false;
                    foreach (var (owner, item) in GearEntries(unit).ToArray())
                    {
                        if (unit.Health == 0) break;
                        if (!IsActiveGear(unit, owner, item)) continue;

                        if (item.Definition.Effect == FacelessCrown && wounded.Contains(unit))
                            TriggerCrown(unit, item.Definition.Multiplier, ref crownTriggered);
                        if (unit == defender && attackConnected && canCounter && item.Definition.Effect == CounterHorn)
                            CounterHit(defender, actor, item.Definition.Multiplier);
                        if (unit == defender && wardBroken)
                            RingBrokenWard(unit, item);
                        if (beat && unit.Input.Side == actor.Input.Side)
                            OnThirdHit(unit, item.Definition);
                        if (unit != actor) continue;
                        switch (item.Definition.Effect)
                        {
                            case ArcaneCrystal:
                                TriggerCrystal(actor, defender, item.Definition.Scale(magic));
                                break;
                            case RubyPendant when physical > 0:
                                Heal(actor, actor, item.Definition.Scale(physical) / 2, "红水晶吊坠", BattleEventKind.Effect, hostileTarget: defender, equipment: RubyPendant);
                                break;
                            case ColdSoulReliquary when ward > 0:
                                GrantStatus(actor, defender, Chill, 2 * ward, "冷魂圣匣", kind: BattleEventKind.Effect, equipment: ColdSoulReliquary);
                                ward = 0;
                                break;
                            case HarborWhistle when whistleTarget?.Health > 0:
                                Strike(actor, whistleTarget, item.Definition.Scale(4), DamageType.Lightning, "封港信笛", BattleEventKind.Effect, equipment: HarborWhistle);
                                break;
                            case MoneyTreeBranch when firstTarget && actor.Input.Side == Side.Party:
                                int gain = Math.Min(item.Definition.Scale(2), int.MaxValue - request.PartyGold - equipmentGold);
                                if (gain > 0)
                                {
                                    equipmentGold += gain;
                                    Report(BattleEventKind.Effect, actor, actor, "摇钱树枝", ActionKind.Shield, detail: $"金币 +{gain}", equipment: MoneyTreeBranch);
                                }
                                break;
                            case BeePin when attackConnected && defender.Health > 0 && item.FirstFor(actor, Round):
                                GrantStatus(actor, defender, Poison, item.Definition.Multiplier, item.Definition.Name,
                                    kind: BattleEventKind.Effect, equipment: BeePin);
                                break;
                            case FrostHammer when attackConnected && hitCold && defender.Health > 0 && item.FirstFor(actor, Round):
                                Strike(actor, defender, item.Definition.Scale(4), DamageType.Lightning,
                                    item.Definition.Name, BattleEventKind.Effect, equipment: FrostHammer);
                                break;
                            case IceRing when attackConnected:
                                GrantStatus(actor, defender, Chill, item.Definition.Scale(1), equipment: IceRing);
                                foreach (var neighbor in units.Where(unit => unit.Input.Side == defender.Input.Side &&
                                    (unit.Input.Position + unit.Input.Character.PositionSlots == defender.Input.Position ||
                                     defender.Input.Position + defender.Input.Character.PositionSlots == unit.Input.Position)))
                                    GrantStatus(actor, neighbor, Chill, item.Definition.Scale(1), equipment: IceRing);
                                break;
                            case Bagua when attackConnected && actor.Input.Position % 2 != 0:
                                GrantStatus(actor, defender, Chill, item.Definition.Scale(1), equipment: Bagua);
                                break;
                            case WolfEye when !slotFollowUp && countsAsAttack && equipment != WolfEye && !actor.RepeatingWolfEye:
                                actor.RepeatingWolfEye = true;
                                try
                                {
                                    for (int repeat = 0; repeat < item.Definition.Multiplier && actor.Health > 0 && defender.Health > 0; repeat++)
                                        Hit(actor, defender, action, BattleEventKind.Effect, reason, item.Definition.Name,
                                            falloff, canCounter, multiplier: multiplier, equipment: WolfEye);
                                }
                                finally { actor.RepeatingWolfEye = false; }
                                break;
                            case WindGlove when !slotFollowUp && kind == BattleEventKind.Action && actor.Layers(Frozen) == 0:
                                for (double chance = .30 * item.Definition.Multiplier; chance > 0 && actor.Health > 0; chance -= 1)
                                {
                                    if (chance < 1 && random.NextDouble() >= chance) break;
                                    var targets = TargetableOpponents(actor);
                                    var next = targets.Contains(defender) ? defender :
                                        action.Target == TargetRule.RearEnemy ? targets.LastOrDefault() : targets.FirstOrDefault();
                                    if (next != null)
                                    {
                                        events.Add(EquipmentVisual(actor, next, WindGlove));
                                        Hit(actor, next, action, BattleEventKind.Effect, reason, "疾风手套", falloff, canCounter, equipment: WindGlove);
                                    }
                                }
                                break;
                        }
                    }
                    if (unit == actor && ward > 0 && actor.Health > 0 && actor.Shield > 0)
                        GrantStatus(actor, defender, Chill, 2 * ward, "冷魂圣匣", kind: BattleEventKind.Effect, equipment: ColdSoulReliquary);
                }
            }

            void React(Action reaction)
            {
                if (reactions == null) reaction();
                else reactions.Add(reaction);
            }
        }

        private void CounterAttack(Unit defender, Unit attacker)
        {
            foreach (var (owner, item) in GearEntries(defender).ToArray())
                if (item.Definition.Effect == CounterHorn && IsActiveGear(defender, owner, item))
                    CounterHit(defender, attacker, item.Definition.Multiplier);
        }

        private void CounterHit(Unit defender, Unit attacker, int strikes)
        {
            for (int i = 0; i < strikes && defender.Health > 0 && attacker.Health > 0 && attacker.CanBeTargeted &&
                defender.LastSkillRound != Round && defender.Layers(Frozen) == 0; i++)
                Hit(defender, attacker, defender.Input.Character.BasicAttack, BattleEventKind.Effect,
                    DecisionReason.Default, "反击的号角", canCounter: false, equipment: CounterHorn);
        }

        private static DamageType FinalDamageType(Unit actor, DamageType type)
        {
            if (type != DamageType.Fire && type != DamageType.Lightning || actor == null || actor.Count(ElementalQuartz) % 2 == 0)
                return type;
            return type == DamageType.Fire ? DamageType.Lightning : DamageType.Fire;
        }

        private int Damage(Unit actor, Unit target, int power, DamageType type, bool ignoreDefense)
        {
            int amount = UnscaledDamage(actor, target, power, type, ignoreDefense);
            return request.CapitalField && type != DamageType.Magic && amount > 0 ? Math.Max(1, amount / 2) : amount;
        }

        private static int Resistance(Unit actor, Unit target, DamageType type) => type switch
        {
            DamageType.Physical => target.Defense,
            DamageType.Magic when actor?.Trait != CharacterTrait.IgnoreMagicDefense => target.SpecialDefense,
            DamageType.Fire => Math.Min(target.Defense, target.SpecialDefense),
            _ => 0
        };

        private static bool BlocksDamageType(Unit target, DamageType type) =>
            target.Layers(Invincible) > 0 || (type == DamageType.Fire && target.Trait == CharacterTrait.ImmuneToFire) ||
            (type != DamageType.Physical && target.Has(InsulatingOrb));

        private int UnscaledDamage(Unit actor, Unit target, int power, DamageType type, bool ignoreDefense)
        {
            if (BlocksDamageType(target, type))
                return 0;
            if (type == DamageType.Fixed)
                return (int)Math.Min(int.MaxValue, (long)power + (actor?.EffectPower(WindChime) ?? 0));
            int defense = ignoreDefense ? 0 : Resistance(actor, target, type);
            if (type == DamageType.Lightning && actor != null)
                power += 2 * actor.EffectPower(ThunderEye);
            decimal amount = Math.Max(1, power - defense);
            if (actor != null)
            {
                if (actor.Input.Side == Side.Party && (request.PartyGold > 0 || equipmentGold > 0))
                {
                    int statues = units.Where(ally => ally.Health > 0 && ally.Input.Side == actor.Input.Side &&
                        Math.Abs(ally.Input.Position - actor.Input.Position) == 1).Sum(ally => ally.EffectPower(LionGoldStatue));
                    amount *= 1m + (request.PartyGold + equipmentGold) * (decimal)statues / 100;
                }
                int wolves = actor.EffectPower(LoneWolf);
                if (wolves > 0)
                {
                    int open = Rules.Positions - units.Count(unit => unit.Input.Side == actor.Input.Side && unit.Health > 0);
                    amount *= 1m + 0.5m * open * wolves;
                }
            }
            if (target.Layers(Resolve) > 0)
                amount *= 0.5m;
            if (target.Layers(Exposed) > 0)
                amount *= 1.5m;
            if (target.Layers(Frozen) > 0)
                amount *= (type == DamageType.Fire ? 3 : 2) * (1m + .5m * (actor?.TalentCount(PlayerTrait.FrostAffinity) ?? 0));
            if (type == DamageType.Fire)
                amount *= 1m + 0.5m * target.Layers(Chill);
            return (int)Math.Clamp(decimal.Floor(amount) + (actor?.EffectPower(WindChime) ?? 0) +
                (type == DamageType.Lightning && target.Layers(Wet) > 0 ? 2 : 0), 1, int.MaxValue);
        }

        private static bool IsForestMarkSource(Unit actor, Unit target) =>
            actor?.Trait == CharacterTrait.ForestMarkOnAttack && actor.Input.Side != target.Input.Side;

        private int ProjectedDamage(Unit actor, Unit target, IReadOnlyList<(DamageType Type, int Power)> parts,
            bool ignoreDefense = false, bool weaponAttack = false, int multiplier = 1)
        {
            int damage = SumDamage(parts.Select(part =>
                Damage(actor, target, part.Power, FinalDamageType(actor, part.Type), ignoreDefense)));
            if (weaponAttack)
                damage = (int)Math.Min(int.MaxValue, (long)damage * WeaponDamageMultiplier(actor) * multiplier);
            damage = DamageAfterGuard(target, damage);
            if (weaponAttack && actor.Layers(Evaporation) > 0)
                damage /= 2;
            if (damage > 0 && IsForestMarkSource(actor, target))
            {
                long bonus = target.Layers(ForestMark);
                if (weaponAttack && target.Layers(Purity) == 0 && !target.AvailableTalent(PlayerTrait.Unshaken))
                    bonus += (long)actor.TraitPower + target.Layers(Greed);
                damage = (int)Math.Min(int.MaxValue, damage + bonus);
            }
            int shield = actor?.TalentCount(PlayerTrait.ShieldPiercer) > 0 && actor.Input.Side != target.Input.Side ? 0 : target.Shield;
            int loss = LimitDamage(target, Math.Max(0, damage - shield));
            return AbyssGuardian(target, loss) != null ? 0 : loss;
        }

        private int DamageAfterGuard(Unit target, int damage) =>
            damage > 0 ? Math.Max(1, damage - DockGuardReduction(target)) : 0;

        private static int LimitDamage(Unit target, int damage) =>
            target.Trait == CharacterTrait.DamageLimit ? Math.Min(damage, target.TraitPower) : damage;

        private static int SumDamage(IEnumerable<int> amounts) =>
            (int)Math.Min(int.MaxValue, amounts.Sum(amount => (long)amount));

        private void Strike(Unit actor, Unit target, int power, DamageType type, string name, BattleEventKind kind,
            DecisionReason reason = DecisionReason.Default, BattleVisualCue visual = BattleVisualCue.None,
            string skillBookId = null, EquipmentEffect equipment = None) =>
            ResolveStrike(actor, target, new[] { (type, power) }, name, kind, reason,
                visual: visual, skillBookId: skillBookId, equipment: equipment);

        private (int Total, int Physical) ResolveStrike(Unit actor, Unit target,
            IReadOnlyList<(DamageType Type, int Power)> parts, string name, BattleEventKind kind, DecisionReason reason,
            bool ignoreDefense = false, bool weaponAttack = false, BattleVisualCue visual = BattleVisualCue.None,
            int multiplier = 1, string skillBookId = null, bool intercepted = false, bool halfDamage = false,
            Action<Unit, int, int, int, IReadOnlyCollection<Unit>, bool> afterPassives = null, EquipmentEffect equipment = None)
        {
            // Poison ticks have no attacker. Lethal damage redirected by Abyss Ward resolves separately.
            if (!target.CanBeTargeted && actor != null && actor.Input.Side != target.Input.Side)
                return default;

            if (weaponAttack)
                multiplier *= WeaponDamageMultiplier(actor);

            // All components read the same defensive state before the combined hit consumes it.
            int remainder = 0, beforeResistanceRemainder = 0;
            long beforeResistanceTotal = 0;
            int ScaleComponent(int amount, ref int carry)
            {
                amount = (int)Math.Min(int.MaxValue, (long)amount * multiplier);
                if (halfDamage)
                {
                    // Carry odd points between elements of the same hit.
                    long combined = (long)amount + carry;
                    carry = (int)(combined % 2);
                    amount = (int)(combined / 2);
                }
                return intercepted && amount > 0 ? (int)Math.Ceiling(amount * .25) : amount;
            }

            var resolved = parts.Select(part =>
            {
                var type = FinalDamageType(actor, part.Type);
                int amount = Damage(actor, target, part.Power, type, ignoreDefense);
                int beforeResistance = !ignoreDefense && Resistance(actor, target, type) > 0
                    ? Damage(actor, target, part.Power, type, ignoreDefense: true)
                    : amount;
                beforeResistanceTotal += ScaleComponent(beforeResistance, ref beforeResistanceRemainder);
                return (Type: type, Amount: ScaleComponent(amount, ref remainder));
            }).ToArray();
            bool transmuted = actor != null && Enumerable.Range(0, resolved.Length)
                .Any(i => resolved[i].Type != parts[i].Type && resolved[i].Amount > 0);
            bool insulated = target.Has(InsulatingOrb) && parts.Any(part => part.Type != DamageType.Physical &&
                (part.Type != DamageType.Fixed || part.Power > 0));
            // Keep the skill identity for the log, but use the converted element for the impact art.
            if (skillBookId != null && visual == BattleVisualCue.None && resolved.Length == 1 &&
                resolved[0].Type != parts[0].Type)
                visual = resolved[0].Type == DamageType.Lightning
                    ? BattleVisualCue.SkillLightningImpact : BattleVisualCue.SkillFireImpact;
            int total = SumDamage(resolved.Select(part => part.Amount));
            if (total > 0 && IsForestMarkSource(actor, target) && target.Layers(ForestMark) > 0)
            {
                // Add the mark once per hit, even when that hit has several damage types.
                int bonus = Math.Min(int.MaxValue - total, target.Layers(ForestMark));
                resolved[Array.FindIndex(resolved, part => part.Amount > 0)].Amount += bonus;
                total += bonus;
                beforeResistanceTotal += bonus;
            }
            int guarded = DamageAfterGuard(target, total);
            if (guarded < total)
            {
                int first = Array.FindIndex(resolved, part => part.Amount > 0);
                resolved[first].Amount -= total - guarded;
            }
            bool belled = actor != null && actor.Input.Side != target.Input.Side && Round > 0 && target.ProtectedRound >= Round;
            if (belled && guarded > 0) target.BellCaster.Rating.SkillBlocks++;
            int damage = belled ? 0 : guarded;
            int resistancePrevented = belled ? 0 :
                Math.Max(0, DamageAfterGuard(target, (int)Math.Min(int.MaxValue, beforeResistanceTotal)) - guarded);
            bool evaporates = false;
            if (damage > 0)
            {
                RemoveLayers(target, Exposed, 1);
                RemoveLayers(target, Frozen, target.Layers(Frozen));
                if (resolved.Any(part => part.Type == DamageType.Fire && part.Amount > 0))
                {
                    RemoveLayers(target, Chill, target.Layers(Chill));
                    evaporates = RemoveLayers(target, Wet, target.Layers(Wet));
                }
            }

            bool poisonDamage = visual == BattleVisualCue.RoundEndPoison;
            int absorbed = poisonDamage || actor?.TalentCount(PlayerTrait.ShieldPiercer) > 0 && actor.Input.Side != target.Input.Side
                ? 0 : Math.Min(target.Shield, damage);
            target.Shield -= absorbed;
            bool wardBroken = absorbed > 0 && target.Shield == 0 && actor != null && actor.Input.Side != target.Input.Side;
            if (target.Shield == 0) target.ReliquaryWard = 0;
            int reflected = Math.Min(target.MirrorShield, absorbed);
            target.MirrorShield -= reflected;
            int healthDamage = damage - absorbed;
            var linked = healthDamage > 0 ? LinkedAllies(target) : new List<Unit>();
            int incoming = CrownLimit(target, LimitDamage(target, healthDamage), out bool crownBroken);
            int dealt = LoseHealth(target, incoming, out string protection, out var loadout, out bool charmTriggered, out var guardian);
            var lifeLost = LifeLossByType(resolved, absorbed, dealt);
            int physicalLost = lifeLost.Where(part => part.Type == DamageType.Physical).Sum(part => part.Amount);
            var poisonShares = poisonDamage ? target.PoisonSources.PoisonShares() : null;
            ScoreHit(actor, target, dealt, absorbed, poisonShares, resistancePrevented);
            bool fireImmune = total == 0 && target.Trait == CharacterTrait.ImmuneToFire &&
                resolved.Any(part => part.Type == DamageType.Fire);
            string detail = protection ?? (belled && guarded > 0 ? GoldenBellBlocked :
                fireImmune ? "免疫火焰伤害" : DamageDetail(resolved));
            Report(kind, actor, target, name, ActionKind.Attack, dealt, reason, detail, weaponAttack: weaponAttack,
                loadout: loadout, visual: visual, skillBookId: skillBookId, damageTaken: lifeLost, poisonDamage: poisonDamage, shieldAbsorbed: absorbed,
                charmTriggered: charmTriggered, equipment: equipment, intercepted: intercepted,
                damageForDisplay: OverkillByType(target, resolved, absorbed, incoming, dealt));
            if (guardian != null)
                TakeAbyssDamage(actor, target, guardian, LifeLossByType(resolved, absorbed, incoming), poisonShares);

            // Reported after the hit so the badge stays up until the blow it stopped has landed.
            if (protection == StoneGuardBlocked)
            {
                if (actor == null || actor.Input.Side != target.Input.Side) target.Rating.SkillBlocks++;
                ReportCountdown(target, BattleCountdownKind.StoneGuard, target.StoneGuardCharges);
            }
            if (transmuted) events.Add(EquipmentVisual(actor, target, ElementalQuartz));
            if (insulated) events.Add(EquipmentVisual(actor, target, InsulatingOrb));
            if (evaporates && target.Health > 0)
            {
                int steam = target.Statuses[Evaporation] = target.Layers(Evaporation) + 1;
                ScoreStatus(actor, target, Evaporation, 1);
                Report(BattleEventKind.Effect, actor, target, "蒸发", ActionKind.Shield, detail: $"潮湿遇火，蒸发达到 {steam} 层");
            }
            if (crownBroken) ShatterCrown(target);
            if (target.Health == 0)
            {
                Report(BattleEventKind.Defeated, actor, target, name, ActionKind.Attack);
                HunterLostEscort(target);
            }
            if (target.Health > 0 && absorbed > 0 && target.Shield == 0)
            {
                BreakAnchorArmor(target);
                HunterLostWard(target);
            }
            if (reflected > 0 && actor?.Health > 0 && actor.Input.Side != target.Input.Side && name != "铜墙反震")
                Strike(target, actor, reflected, DamageType.Fixed, "铜墙反震", BattleEventKind.Effect);
            if (target.Health > 0 && physicalLost > 0 && actor != null && target.Input.Side != actor.Input.Side && target.FirstTrigger(PlayerTrait.OldWound))
            {
                int lost = Math.Min(target.Health - 1, target.TalentCount(PlayerTrait.OldWound));
                target.Health -= lost;
                Report(BattleEventKind.Effect, target, target, "旧伤复发", ActionKind.Attack, lost,
                    damageTaken: new[] { (DamageType.Fixed, lost) });
            }
            ReactToEnemyHealthLoss(target, dealt, physicalLost);
            OnLifeLost(actor, target, dealt);
            if (wardBroken && target.Health > 0 && target.Specialty == RetroPassive.Rekindle)
                GrantStatus(target, target, Ember, 2 * target.PassiveMultiplier, "碎甲复燃", kind: BattleEventKind.Effect);
            if (dealt > 0 && weaponAttack && actor.Input.Side != target.Input.Side &&
                target.Trait == CharacterTrait.ExposeMeleeAttacker && IsMeleeStrike(actor))
                GrantStatus(target, actor, Exposed, target.TraitPower);

            if (dealt > 0 && weaponAttack && actor.Trait == CharacterTrait.PoisonOnHit)
                GrantStatus(actor, target, Poison, actor.TraitPower);

            var wounded = new List<Unit>();
            if (dealt > 0 && target.Health > 0) wounded.Add(target);
            foreach (var ally in InEquipmentOrder(linked))
            {
                if (dealt <= 0)
                    break;
                if (ally.Health == 0) continue;
                bool physicalOnly = ally.Has(InsulatingOrb);
                var mirroredParts = lifeLost.Where(part => !BlocksDamageType(ally, part.Type)).ToArray();
                int linkedDamage = SumDamage(mirroredParts.Select(part => part.Amount));
                if (actor != null && actor.Input.Side != ally.Input.Side && Round > 0 && ally.ProtectedRound >= Round)
                {
                    if (linkedDamage > 0) ally.BellCaster.Rating.SkillBlocks++;
                    continue;
                }
                if (physicalOnly && linkedDamage < dealt)
                    events.Add(EquipmentVisual(target, ally, InsulatingOrb));
                if (linkedDamage == 0)
                    continue;
                int incomingMirror = BondDamage(target, ally, LimitDamage(ally, linkedDamage));
                int mirrored = LoseHealth(ally, incomingMirror, out string allyProtection, out var allyLoadout,
                    out bool allyCharm, out var mirrorGuardian);
                ScoreHit(actor, ally, mirrored, 0, poisonShares);
                Report(BattleEventKind.Effect, target, ally, AreHuntTwins(target, ally) ? "双生共命" : "红绳", ActionKind.Attack, mirrored,
                    detail: allyProtection, loadout: allyLoadout, damageTaken: LifeLossByType(mirroredParts, 0, mirrored),
                    poisonDamage: poisonDamage, charmTriggered: allyCharm, equipment: AreHuntTwins(target, ally) ? None : RedCord,
                    damageForDisplay: OverkillByType(ally, mirroredParts, 0, incomingMirror, mirrored));
                if (mirrorGuardian != null)
                    TakeAbyssDamage(actor, ally, mirrorGuardian, LifeLossByType(mirroredParts, 0, incomingMirror), poisonShares);
                if (allyProtection == StoneGuardBlocked)
                {
                    if (actor == null || actor.Input.Side != ally.Input.Side) ally.Rating.SkillBlocks++;
                    ReportCountdown(ally, BattleCountdownKind.StoneGuard, ally.StoneGuardCharges);
                }
                if (ally.Health == 0)
                    Report(BattleEventKind.Defeated, target, ally, AreHuntTwins(target, ally) ? "双生共命" : "红绳", ActionKind.Attack);
                ReactToEnemyHealthLoss(ally, mirrored, physicalOnly ? mirrored : Math.Min(mirrored, physicalLost));
                OnLifeLost(actor, ally, mirrored);
                if (mirrored > 0 && ally.Health > 0) wounded.Add(ally);
            }

            if (target.HasHuntRule) SeverBond(target);
            if (target.Health == 0 || linked.Any(ally => ally.Health == 0))
                UpdateEquipment();
            int magicLost = lifeLost.Where(part => part.Type == DamageType.Magic).Sum(part => part.Amount);
            if (afterPassives != null)
                afterPassives(target, dealt, physicalLost, magicLost, wounded, wardBroken);
            else
            {
                var candidates = actor != null && magicLost > 0 && !actor.ResolvingCrystalHeal
                    ? wounded.Append(actor).Distinct() : wounded;
                if (wardBroken && target.Health > 0 && !wounded.Contains(target))
                    candidates = candidates.Append(target);
                foreach (var unit in InEquipmentOrder(candidates))
                {
                    bool crownTriggered = false;
                    foreach (var (owner, item) in GearEntries(unit).ToArray())
                    {
                        if (unit.Health == 0) break;
                        if (!IsActiveGear(unit, owner, item)) continue;
                        if (item.Definition.Effect == FacelessCrown && wounded.Contains(unit))
                            TriggerCrown(unit, item.Definition.Multiplier, ref crownTriggered);
                        else if (item.Definition.Effect == ArcaneCrystal && unit == actor)
                            TriggerCrystal(unit, target, item.Definition.Scale(magicLost));
                        else if (unit == target && wardBroken)
                            RingBrokenWard(unit, item);
                    }
                }
            }
            return (dealt, physicalLost);
        }

        private void TriggerCrystal(Unit actor, Unit target, int magicLost)
        {
            if (magicLost < 2 || actor.ResolvingCrystalHeal) return;
            actor.ResolvingCrystalHeal = true;
            try
            {
                // A converted heal may damage an enemy, but cannot re-trigger this lifesteal chain.
                Heal(actor, actor, magicLost / 2, "魔导水晶", BattleEventKind.Effect, hostileTarget: target, equipment: ArcaneCrystal);
            }
            finally
            {
                actor.ResolvingCrystalHeal = false;
            }
        }

        private static bool IsMeleeStrike(Unit actor) => UsesShortbow(actor) ||
            actor.Input.Character.Reach == AttackReach.Melee ||
            (actor.Input.Character.Reach == AttackReach.Unspecified && actor.Input.Character.Profession == Profession.Warrior);

        private static IReadOnlyList<(DamageType Type, int Amount)> OverkillByType(Unit target,
            IReadOnlyList<(DamageType Type, int Amount)> parts, int absorbed, int incoming, int lost) =>
            target.Health == 0 && lost > 0 && incoming > lost ? LifeLossByType(parts, absorbed, incoming) : null;

        private static IReadOnlyList<(DamageType Type, int Amount)> LifeLossByType(
            IEnumerable<(DamageType Type, int Amount)> parts, int shield, int healthLoss)
        {
            if (healthLoss == 0)
                return Array.Empty<(DamageType Type, int Amount)>();

            var loss = new List<(DamageType Type, int Amount)>();
            foreach (var part in parts)
            {
                if (healthLoss == 0)
                    break;
                int absorbed = Math.Min(shield, part.Amount);
                shield -= absorbed;
                int applied = Math.Min(healthLoss, part.Amount - absorbed);
                healthLoss -= applied;
                if (applied > 0)
                    loss.Add((part.Type, applied));
            }
            return loss.AsReadOnly();
        }

        private static string DamageDetail(IReadOnlyList<(DamageType Type, int Amount)> parts)
        {
            if (parts.Count > 1)
                return string.Join(" + ", parts.Select(part => $"{DamageName(part.Type)} {part.Amount}"));
            var type = parts[0].Type;
            return type is DamageType.Magic or DamageType.Fire or DamageType.Lightning or DamageType.Fixed
                ? DamageName(type) : null;
        }

        private static string DamageName(DamageType type) => type switch
        {
            DamageType.Physical => "物理",
            DamageType.Magic => "魔法",
            DamageType.Fire => "火焰",
            DamageType.Lightning => "雷电",
            DamageType.Fixed => "固定",
            _ => "真实"
        };

        private List<Unit> LinkedAllies(Unit target)
        {
            var linked = new List<Unit> { target };
            for (int index = 0; index < linked.Count; index++)
            {
                var unit = linked[index];
                foreach (var ally in units.Where(ally => ally.Health > 0 &&
                    (ally == unit.LinkedFront || ally.LinkedFront == unit || AreHuntTwins(unit, ally))))
                    if (!linked.Contains(ally))
                        linked.Add(ally);
            }
            linked.RemoveAt(0);
            return linked;
        }

        public const string StoneGuardBlocked = "坚如磐石抵挡了伤害";
        public const string GoldenBellBlocked = "金钟罩挡下了攻击";

        private const string AbyssProtection = "冥渊代伤";
        private const string RebirthProtection = "堕落神侍复活";

        private Unit AbyssGuardian(Unit target, int damage) =>
            target.Trait != CharacterTrait.AbyssWard && target.Health > 0 && damage >= target.Health && target.Layers(Undying) == 0
                ? units.FirstOrDefault(ally => ally.Health > 0 && ally.Input.Side == target.Input.Side && ally.Trait == CharacterTrait.AbyssWard)
                : null;

        private void TakeAbyssDamage(Unit source, Unit protectedAlly, Unit guardian,
            IReadOnlyList<(DamageType Type, int Amount)> parts, (Unit Source, int Amount)[] poison = null)
        {
            // The original hit already applied its damage modifiers. Only the guardian's own protection can absorb it now.
            int damage = guardian.Layers(Invincible) > 0 ? 0 : SumDamage(parts.Select(part => part.Amount));
            int absorbed = poison != null || source?.TalentCount(PlayerTrait.ShieldPiercer) > 0 && source.Input.Side != guardian.Input.Side
                ? 0 : Math.Min(guardian.Shield, damage);
            guardian.Shield -= absorbed;
            guardian.MirrorShield = Math.Max(0, guardian.MirrorShield - absorbed);
            if (guardian.Shield == 0) guardian.ReliquaryWard = 0;
            int lost = LoseHealth(guardian, damage - absorbed, out var protection, out var loadout, out var charm, out _);
            guardian.Rating.Saves++;
            ScoreHit(source, guardian, lost, absorbed, poison);
            var lifeLoss = LifeLossByType(parts, absorbed, lost);
            Report(BattleEventKind.Effect, source, guardian, AbyssProtection, ActionKind.Attack, lost,
                detail: protection ?? $"替{protectedAlly.Input.Character.Name}挡下致命伤害", loadout: loadout,
                damageTaken: lifeLoss, poisonDamage: poison != null, shieldAbsorbed: absorbed, charmTriggered: charm,
                damageForDisplay: OverkillByType(guardian, parts, absorbed, damage - absorbed, lost));
            if (protection == StoneGuardBlocked)
            {
                if (source == null || source.Input.Side != guardian.Input.Side) guardian.Rating.SkillBlocks++;
                ReportCountdown(guardian, BattleCountdownKind.StoneGuard, guardian.StoneGuardCharges);
            }
            if (guardian.Health == 0)
            {
                Report(BattleEventKind.Defeated, source, guardian, AbyssProtection, ActionKind.Attack);
                UpdateEquipment();
            }
            OnLifeLost(source, guardian, lost);
        }

        private int LoseHealth(Unit target, int damage, out string protection, out BattleLoadout loadout,
            out bool charmTriggered, out Unit guardian)
        {
            guardian = null;
            charmTriggered = false;
            protection = null;
            loadout = null;
            if (damage <= 0)
                return 0;

            if (target.StoneGuardCharges > 0 && damage > 7)
            {
                target.StoneGuardCharges--;
                protection = StoneGuardBlocked;
                return 0;
            }

            int before = target.Health;
            int minimum = target.Layers(Undying) > 0 ? 1 : 0;
            if ((guardian = AbyssGuardian(target, damage)) != null)
            {
                protection = AbyssProtection;
                return 0;
            }
            int remaining = Math.Max(minimum, before - damage);
            if (remaining == 0)
            {
                if (target.Trait == CharacterTrait.Rebirth && !target.Revived)
                {
                    target.Revived = true;
                    target.Health = target.Stats.Health;
                    target.Rating.Healing += Math.Max(0, target.Health - before);
                    protection = RebirthProtection;
                    return 0;
                }
                var (owner, charm) = GearEntries(target).FirstOrDefault(entry => entry.Item.Definition.Effect == ElvenCharm);
                if (charm != null)
                {
                    if (owner != target) owner.Rating.Saves++;
                    owner.Slots[Array.IndexOf(owner.Slots, charm)] = null;
                    owner.ApplySlotChanges();
                    RefreshFormationEquipment();
                    if (owner.Input.Side == Side.Party && charm.Id != null)
                    {
                        consumedEquipment.Add(charm.Id);
                        loadout = currentLoadout = CaptureLoadout();
                    }
                    target.Health = !target.CanReceiveHealing ? 1 : Math.Max(1, (int)Math.Min(target.Stats.Health, (long)target.Stats.Health * charm.Definition.Multiplier / 2));
                    int restored = target.Health - before;
                    if (restored > 0)
                        Report(BattleEventKind.Effect, owner, target, "精灵护符", ActionKind.Heal, restored);
                    charmTriggered = true;
                    protection = "精灵护符抵挡致命伤害";
                    return 0;
                }
            }

            target.Health = remaining;
            if (remaining == 0) target.ReliquaryWard = 0;
            return before - remaining;
        }

        private static int HealingPower(Unit target, int power)
        {
            if (!target.CanReceiveHealing) return 0;
            foreach (var ring in target.Gear.Where(item => item.Effect == HealingRing))
                power = (int)Math.Min(int.MaxValue, (long)power * ring.Scale(2));
            return power;
        }

        private void Heal(Unit actor, Unit target, int power, string name, BattleEventKind kind,
            DecisionReason reason = DecisionReason.Default, Unit hostileTarget = null, BattleVisualCue visual = BattleVisualCue.None,
            string skillBookId = null, EquipmentEffect equipment = None)
        {
            if (actor.Has(RebelEarring))
            {
                if (!CanAttackThisRound(actor)) return;
                var enemy = hostileTarget ?? target;
                if (enemy.Input.Side == actor.Input.Side || enemy.Health == 0 || !enemy.CanBeTargeted)
                    enemy = TargetableOpponents(actor).FirstOrDefault();
                if (enemy != null && power > 0)
                {
                    Strike(actor, enemy, (int)Math.Min(int.MaxValue, (long)power * actor.StrongestEffect(RebelEarring)), DamageType.Magic, name, kind, reason, visual, skillBookId, equipment);
                    events.Add(EquipmentVisual(actor, enemy, RebelEarring));
                    if (kind == BattleEventKind.Action)
                        CounterAttack(enemy, actor);
                }
                return;
            }

            if (target.Health == 0) return;
            if (actor.TalentCount(PlayerTrait.Selfless) > 0 && (skillBookId != null || kind == BattleEventKind.Action))
                power = Math.Max(0, power + actor.TalentCount(PlayerTrait.Selfless) * (target == actor ? -1 : 1));
            int healingForDisplay = HealingPower(target, power);
            int amount = Math.Min(healingForDisplay, target.Stats.Health - target.Health);
            if (amount > 0 && target.FirstTrigger(PlayerTrait.SlowHealing))
            {
                int reduction = 2 * target.TalentCount(PlayerTrait.SlowHealing);
                amount = Math.Max(0, amount - reduction);
                healingForDisplay = Math.Max(0, healingForDisplay - reduction);
            }
            target.Health += amount;
            if (healingForDisplay > 0 || kind == BattleEventKind.Action)
                Report(kind, actor, target, name, ActionKind.Heal, amount, reason, visual: visual,
                    skillBookId: skillBookId, equipment: equipment, healingForDisplay: healingForDisplay);
            if (amount > power && target.Has(HealingRing))
                events.Add(EquipmentVisual(target, target, HealingRing));
            if (amount > 0 && actor.Health > 0 && actor.Input.Side == target.Input.Side && actor.Has(WarmBell))
                foreach (var (owner, item) in GearEntries(actor))
                    if (item.Definition.Effect == WarmBell && IsActiveGear(actor, owner, item) && item.FirstFor(actor, Round))
                        ShieldAlly(actor, target, item.Definition.Scale(3), item.Definition.Name, equipment: WarmBell);
            int roots = target.EffectPower(TreeRoot);
            if (amount > 0 && roots > 0)
                foreach (var enemy in Opponents(target).ToArray())
                    if (enemy.Health > 0)
                        Strike(target, enemy, amount * roots, DamageType.Lightning, "古树根茎", BattleEventKind.Effect,
                            visual: visual is BattleVisualCue.RoundEndHeal or BattleVisualCue.RoundEndPoisonHeal
                                ? BattleVisualCue.RoundEndLightning : BattleVisualCue.None, equipment: TreeRoot);
        }
    }
}
