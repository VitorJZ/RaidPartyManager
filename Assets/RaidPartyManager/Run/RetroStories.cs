using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using static RaidPartyManager.Run.AdventureEventKind;

namespace RaidPartyManager.Run
{
    public sealed partial class AdventureRun
    {
        // Persist promises rather than rolling the reward again after a reload.
        // The parcel is an ordinary catalogue ID, never a boss or a quest object.
        private string gullParcel;
        private bool returnedPurse, cargoIntact;
        private int cargoWins;
        public bool RetroStories => retro;

        // Two stops between the towns offer a trade, never free recovery.
        // Consult the score sheet, not the post-battle formation or summons.
        public const int DressingPerMember = 7;
        public int HuntDressingGain => retro && InBloodMoon &&
            BloodMoonHunt.BossAt(Stage) is BloodMoonHunt.Bear or BloodMoonHunt.Twins &&
            Current?.Battle is { Kind: NodeKind.Boss, Settled: true, RegularEquipment: { PicksRemaining: > 0 } } ticket
                ? Party.DressWounds(ticket.Ratings, false) : 0;

        public bool TradeEquipmentForDressing()
        {
            if (HuntDressingGain == 0) return false;
            var ticket = Current.Battle;
            ticket.RegularEquipment.ForgoEquipment();
            Party.DressWounds(ticket.Ratings, true);
            return true;
        }

        // Only suppress the escape sign if there is a playable, cost-free way
        // forward. Re-evaluate after roster edits and at every sub-step.
        public bool OfferFarewell
        {
            get
            {
                if (Current?.Event is not { } kind || Current.Resolved || Current.Battle != null ||
                    Current.PendingRecruit != null || kind is LockedChest or GraveSeed || GraveStories.Contains(kind))
                    return false;
                if (!retro) return true;
                if (CapitalStories.Contains(kind))
                    return !CapitalStories.For(kind).Choices.Any(c => c.Cost == 0 && c.Chance == 100 && CanTakeCapitalChoice(c));
                return kind switch
                {
                    FoundCoins => false,
                    HatTrick => Current.HatRewards.Count != 3,
                    Alchemist => Current.Potions.Count == 0,
                    AscensionTrial => Current.TrialGift == null,
                    LostTraveler => Party.ContractsEnabled || Party.Members.Count >= PartyRun.RosterLimit ||
                        !Current.Recruits.Any(c => Party.Members.All(m => m.Character.Id != c.Id)),
                    _ => true
                };
            }
        }
        public string DeliveryNotice { get; private set; }
        public string CourierStatus =>
            (string.IsNullOrEmpty(gullParcel) ? "" : "海鸥将在下次胜利后送来装备。") +
            (cargoWins > 0 ? $"货船还差{cargoWins}胜返航，预计收回{(cargoIntact ? 28 : 20)}金币。" : "");

        // Reading a sign must never advance a random stream. Old saves without
        // story seeds keep their original roll on entry until the next floor.
        public AdventureEventKind? StoryAt(RouteStop stop)
        {
            if (!retro || stop.Kind != NodeKind.Event || stop.Number < 1 || stop.Number > DockRoute.Stages)
                return null;
            if (PactAhead && Route.Nodes[stop.Number - 1].Kind == NodeKind.Town) return TidePact;
            if (InGraveyard && stop.Number == graveSeedStage) return GraveSeed;
            var node = Route.Nodes[stop.Number - 1];
            if (node.AdvertisedStory.HasValue) return node.AdvertisedStory;
            int seed = node.StorySeed;
            if (seed <= 0) return null;
            var pool = AvailableEventsAt(stop.Number);
            return pool.Count > 0 ? pool[seed % pool.Count] : null;
        }

        private IReadOnlyList<AdventureEventKind> RetroEvents(int number)
        {
            bool Early() => number <= 3;
            var choices = InCapital ? CapitalStories.Kinds.Where(kind =>
                CapitalStories.For(kind).Choices.Any(CanTakeCapitalChoice) &&
                (kind != ClinicQueue || Present.Any(m => m.Health < m.EffectiveStats.Health))) :
                InGraveyard ? GraveStories.Kinds.Where(kind => GraveEligible(kind) &&
                    (kind != Auction || Party.Gold >= AuctionPrices.Min())) : Harbour();
            var fresh = choices.Where(k => !seenEvents.Contains(k)).ToList();
            if ((InGraveyard || InCapital || !Early()) && !seenEvents.Contains(RecruitmentWheel) &&
                Party.Gold >= shopRecruitPrice && Party.Members.Count < PartyRun.RosterLimit)
                fresh.Add(RecruitmentWheel);
            // A matching token offers a callback, even if the event the player
            // skipped at the previous fork was from the very same chapter.
            if (InGraveyard && returnedPurse && fresh.Contains(Ravens) && number <= 6)
                return new[] { Ravens };
            if (fresh.Count > 0) return fresh;
            return new[] { InCapital ? GoldStandard : InGraveyard ? Ravens : FoundCoins };

            IEnumerable<AdventureEventKind> Harbour()
            {
                if (Early())
                {
                    if (Party.Members.Count < PartyRun.RosterLimit && RecruitCandidates().Any()) yield return LostTraveler;
                    yield return FoundCoins;
                    yield return HatTrick;
                    yield break;
                }
                if (Party.CanStartBattle) yield return Ambush;
                if (!InvestmentPaid && !InvestorVisitedThisFloor && Party.Gold >= 10 && number <= 7) yield return Investor;
                if (number <= 6)
                {
                    if (ForgeInputs.Count >= 2 && equipment.Any(e => e.Tier == 0 && e.CanDropInBattle &&
                        !Party.Inventory.Any(i => i.Definition.Id == e.Id))) yield return AdventureEventKind.Forge;
                    if (Present.Any(m => Party.CanSendAway(m.Id))) yield return LockedChest;
                }
                else
                {
                    yield return AscensionTrial;
                    if (equipment.Any(e => e.IsPotion)) yield return Alchemist;
                }
            }
        }

        public EquipmentDefinition PreviewForge(string firstId, string secondId)
        {
            if (!retro || !At(AdventureEventKind.Forge) || firstId == secondId) return null;
            var inputs = ForgeInputs.Where(i => i.Id == firstId || i.Id == secondId)
                .OrderBy(i => i.Definition.Id, StringComparer.Ordinal).ToArray();
            if (inputs.Length != 2) return null;
            int tier = inputs.Min(i => i.Definition.Tier);
            var owned = Party.Inventory.Select(i => i.Definition.Id).ToHashSet();
            var pool = equipment.Where(e => e.CanDropInBattle && e.Tier < tier && !owned.Contains(e.Id)).ToArray();
            if (pool.Length == 0) return null;
            // Identical items can trade places in the backpack. Use stable base
            // IDs, not slot order, transient instance IDs, or string.GetHashCode.
            int code = Route.Nodes[Stage - 1].StorySeed;
            foreach (var input in inputs)
                foreach (char ch in input.Definition.Id) code = unchecked(code * 31 + ch);
            return pool[new Random(code).Next(pool.Length)];
        }

        public bool ReturnPurse()
        {
            if (!retro || !At(FoundCoins) || returnedPurse) return false;
            var pool = equipment.Where(e => e.CanDropInBattle && !e.IsPotion && e.Tier == 2).ToArray();
            if (pool.Length == 0) return false;
            var unseen = pool.Where(e => !Party.Inventory.Any(i => i.Definition.Id == e.Id)).ToArray();
            gullParcel = RetroLoot.Pick(Party, unseen.Length > 0 ? unseen : pool, random).Id;
            returnedPurse = true;
            Finish("海鸥把钱袋送回失主的渔船。船童挥了挥包裹，下次打赢，它会把一件 T2 装备送来。");
            return true;
        }

        private bool BackShip(int gold)
        {
            if (!At(Investor) || !Current.InvestorAvailable || InvestmentPaid ||
                gold is not (10 or 50) || Party.Gold < gold) return false;
            var pool = equipment.Where(e => e.CanDropInBattle && !e.IsPotion && e.Tier == 1).ToArray();
            if (gold == 50 && pool.Length < 2) return false;
            if (!Party.TrySpendGold(gold, "渔船出港")) return false;
            Investment += gold;
            InvestmentPaid = true;
            investorFloors.Add(Floor);
            Party.RememberRoadEvent(EmployeeThought.Investment, gold.ToString());
            if (gold == 10)
            {
                cargoWins = 2;
                cargoIntact = true;
                Finish("船主敲了两下舷窗。再赢两场，连本带利收回20金币。两场结束时出战队员都活着，再拿8金币！");
            }
            else
            {
                var a = RetroLoot.Pick(Party, pool, random);
                var b = RetroLoot.Pick(Party, pool.Where(item => item.Id != a.Id).ToArray(), random);
                Party.AddEquipment(a);
                Party.AddEquipment(b);
                Finish($"起锚了！船主把第一网捞上来的{a.Name}和{b.Name}都交给了讨伐队。");
            }
            return true;
        }

        // Called once per victorious ticket. Gold actually received from the boat
        // is separate from the battle's normal gold and the claimable drops.
        private void DeliverCargo(BattleResult result)
        {
            DeliveryNotice = null;
            if (!string.IsNullOrEmpty(gullParcel))
            {
                var parcel = equipment.FirstOrDefault(e => e.Id == gullParcel && e.CanDropInBattle && e.Tier == 2);
                gullParcel = null;
                if (parcel != null)
                {
                    Party.AddEquipment(parcel);
                    DeliveryNotice = $"海鸥送来{parcel.Name}！";
                }
            }
            if (cargoWins > 0)
            {
                if (Party.Members.Any(m => result.HealthById.TryGetValue(m.Id, out int hp) && hp <= 0))
                    cargoIntact = false;
                if (--cargoWins == 0)
                {
                    int gold = cargoIntact ? 28 : 20;
                    Party.AddGold(Math.Min(gold, int.MaxValue - Party.Gold));
                    DeliveryNotice += $"货船返航，收到{gold}金币！";
                }
                else DeliveryNotice += $"再赢一场货船就能返航。";
            }
            Current.Message += DeliveryNotice;
        }

        // Existing party gear is a template. Never remove it, duplicate an enhanced
        // instance or put an exclusive reward into the ordinary event pool.
        public IEnumerable<EquipmentDefinition> WorkshopPatterns()
        {
            if (!retro || !At(SpareHands)) return Array.Empty<EquipmentDefinition>();
            var owned = Party.EquippedItems().Select(slot => slot.Item).Concat(Party.Inventory)
                .Where(i => i.Definition.Quality == ItemQuality.Standard).Select(i => i.Definition.Id).Distinct();
            return owned.Select(id => equipment.FirstOrDefault(e => e.Id == id && e.CanDropInBattle &&
                e.CanFuse && e.Tier is >= 1 and <= 3 && !e.IsPotion)).Where(e => e != null);
        }

        public bool CopyPattern(string id)
        {
            var item = WorkshopPatterns().FirstOrDefault(e => e.Id == id);
            if (item == null || !Party.TrySpendGold(15, "维修台翻模")) return false;
            Party.AddEquipment(item);
            Finish($"机械手照着{item.Name}又造了一件。原件还在，下次去商店就能合成。");
            return true;
        }

        public bool BottlePair()
        {
            if (!retro || !At(SeedArchive)) return false;
            var stock = equipment.Where(e => e.IsPotion).ToArray();
            if (stock.Length < 2 || !Party.TrySpendGold(8, "培养两瓶药水")) return false;
            var a = stock[random.Next(stock.Length)];
            var remaining = stock.Where(e => e.Id != a.Id).ToArray();
            var b = remaining[random.Next(remaining.Length)];
            Party.AddEquipment(a);
            Party.AddEquipment(b);
            Finish($"培养床吐出{a.Name}和{b.Name}。玻璃上又亮起一行小字，「请不要连瓶子一起吃。」");
            return true;
        }
    }

    public sealed partial class PartyRun
    {
        internal int DressWounds(IReadOnlyList<BattleRating> ratings, bool apply)
        {
            if (activeBattle != null) return 0;
            int total = 0;
            foreach (var member in members)
            {
                if (member.IsAway || member.Health <= 0 ||
                    !ratings.Any(r => r.Side == Side.Party && r.UnitId == member.Id)) continue;
                int missing = PersonalStats(member).Health - member.Health;
                int gain = Math.Clamp(missing, 0, AdventureRun.DressingPerMember);
                if (apply) member.Health += gain;
                total += gain;
            }
            return total;
        }

        internal EquipmentInstance[] SmithMaterials()
        {
            if (activeBattle != null) return Array.Empty<EquipmentInstance>();
            var unavailable = members.Where(m => m.IsAway).SelectMany(m => m.Slots).ToHashSet();
            return Inventory.Where(i => i.Definition.CanDropInBattle && i.Definition.Tier > 0 &&
                i.Definition.Quality == ItemQuality.Standard && i.Definition.Effect != EquipmentEffect.TreeRoot &&
                !editorSupplies.Contains(i.Id) && !unavailable.Contains(i.Id)).OrderBy(i => i.AcquisitionOrder).ToArray();
        }

        internal bool ReforgePair(string a, string b, EquipmentDefinition result)
        {
            if (a == b || result == null || SmithMaterials().Count(i => i.Id == a || i.Id == b) != 2) return false;
            var worn = EquippedItems().Where(w => w.Item.Id == a || w.Item.Id == b).ToArray();
            var changed = worn.Select(w => FindMember(w.WearerId)).Distinct().ToArray();
            foreach (var piece in worn) FindMember(piece.WearerId).Slots[piece.Slot] = null;
            inventory.Remove(a);
            inventory.Remove(b);
            if (changed.Length > 0) FinishEquipmentChange(changed);
            AddEquipment(result);
            return true;
        }
    }
}
