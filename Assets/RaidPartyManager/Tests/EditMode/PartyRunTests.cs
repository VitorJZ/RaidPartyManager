using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RaidPartyManager.Battle;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEditor;

namespace RaidPartyManager.Tests
{
    public sealed class PartyRunTests
    {
        private static readonly EquipmentDefinition Loot = new EquipmentDefinition("mark", "mark", new Stats(3, 0, 0, 0));
        private static readonly EquipmentDefinition Armor = new EquipmentDefinition("armor", "armor", new Stats(0, 1, 1, 2));

        [Test]
        public void EquipmentTransfersAsOneInstanceAndCannotHealThroughReequipping()
        {
            var run = MakeRun();
            var armor = run.Inventory.Single();
            Assert.That(run.TryEquip("a", 0, armor.Id), Is.True);
            Assert.That(run.Members[0].EffectiveStats.Health, Is.EqualTo(12));
            Assert.That(run.Members[0].Health, Is.EqualTo(10));
            Assert.That(run.TryEquip("b", 2, armor.Id), Is.True);
            Assert.That(run.Members[0].EquipmentIds[0], Is.Null);
            Assert.That(run.Members[0].EffectiveStats.Health, Is.EqualTo(10));
            Assert.That(run.Members[1].EquipmentIds[2], Is.EqualTo(armor.Id));
            Assert.That(run.Members[1].EffectiveStats.Defense, Is.EqualTo(3));
            Assert.That(run.Inventory.Single(), Is.SameAs(armor));
            Assert.That(run.TryEquip("b", 2, null), Is.True);
            Assert.That(run.Members[1].EquipmentIds[2], Is.Null);
        }

        [Test]
        public void SwappingEquippedInstancesKeepsBothWearersAndClampsOnlyFinalHealth()
        {
            var run = MakeRun();
            var first = run.Inventory.Single();
            var second = run.AddEquipment(Armor);
            Assert.That(run.TryEquip("a", 0, first.Id), Is.True);
            Assert.That(run.CanSwapEquipment(first.Id, second.Id), Is.False);
            Assert.That(run.TryEquip("b", 2, second.Id), Is.True);
            run.Rest(1);

            Assert.That(run.CanSwapEquipment(first.Id, first.Id), Is.False);
            Assert.That(run.CanSwapEquipment(first.Id, second.Id), Is.True);
            Assert.That(run.TrySwapEquipment(first.Id, second.Id), Is.True);
            Assert.That(run.Members[0].EquipmentIds[0], Is.EqualTo(second.Id));
            Assert.That(run.Members[1].EquipmentIds[2], Is.EqualTo(first.Id));
            Assert.That(run.Members.Select(member => member.Health), Is.EqualTo(new[] { 12, 12 }));
            Assert.That(run.BackpackItems, Is.Empty);

            run.BeginBattle(Enemies(), 20, null);
            Assert.That(run.TrySwapEquipment(first.Id, second.Id), Is.False);
            run.CancelBattle();
            Assert.That(run.TrySendAway("b"), Is.True);
            Assert.That(run.TrySwapEquipment(first.Id, second.Id), Is.False);
            Assert.That(run.Members[1].EquipmentIds[2], Is.EqualTo(first.Id));
        }

        [Test]
        public void FusionPrefersWornCopiesAtBothTiersAndPreservesSlotsUntilConfirmed()
        {
            var run = MakeRun();
            run.AddGold(100);
            int before = run.Gold;
            var first = run.Inventory.Single();
            var second = run.AddEquipment(Armor);
            var worn = run.AddEquipment(Armor);
            Assert.That(run.TryEquip("a", 1, worn.Id), Is.True);
            var preview = run.FusionRecipes().Single().Pair;
            Assert.That(preview.Select(m => m.Item.Id), Is.EqualTo(new[] { worn.Id, first.Id }));
            Assert.That((preview[0].WearerId, preview[0].Slot), Is.EqualTo(("a", 1)));
            Assert.That(run.TryFuseFromWallet(Armor.Id, 19, out _, out _), Is.False);
            Assert.That(run.Members[0].EquipmentIds[1], Is.EqualTo(worn.Id));
            Assert.That(run.TryFuse(Armor.Id, out var wornGold), Is.True);
            Assert.That(run.Gold, Is.EqualTo(before - 20));
            Assert.That(run.Members[0].EquipmentIds[1], Is.EqualTo(wornGold.Id));
            Assert.That(run.BackpackItems.Single().Id, Is.EqualTo(second.Id));

            run.AddEquipment(Armor);
            Assert.That(run.TryFuse(Armor.Id, out _, preview.Select(m => m.Item.Id).ToArray()), Is.False);
            Assert.That(run.TryFuse(Armor.Id, out var looseGold), Is.True);
            Assert.That(run.TryEquip("b", 2, looseGold.Id), Is.True);
            var spare = run.AddEquipment(looseGold.Definition);
            run.Rest(1);
            var selected = run.FusionRecipes().Single().Pair.Select(m => m.Item.Id).ToArray();
            Assert.That(selected, Is.EqualTo(new[] { wornGold.Id, looseGold.Id }));
            Assert.That(run.TryFuse(wornGold.Definition.Id, out var diamond, selected), Is.True);
            Assert.That(run.Members[0].EquipmentIds[1], Is.EqualTo(diamond.Id));
            Assert.That(run.Members[1].EquipmentIds[2], Is.Null);
            Assert.That(run.Members[1].Health, Is.EqualTo(run.Members[1].EffectiveStats.Health));
            Assert.That(run.BackpackItems.Single().Id, Is.EqualTo(spare.Id));
            Assert.That(run.Gold, Is.EqualTo(before - 20 - 20 - 50));
        }

        [Test]
        public void FusionBatchChecksTotalAndSlotsBeforeConsumingAnything()
        {
            var run = MakeRun();
            run.AddGold(100);
            var worn = run.Inventory.Single();
            run.AddEquipment(Armor);
            var book = new SkillBookDefinition("cry", "咆哮", "", SkillRequirement.None, 1, 2, SkillEffect.WarCry)
                .WithQuality(ItemQuality.Gold);
            run.AddEquipment(book);
            run.AddEquipment(book);
            Assert.That(run.TryEquip("a", 0, worn.Id), Is.True);
            var batch = run.FusionRecipes().ToArray();
            var before = run.Inventory.Concat(run.SkillBooks).ToArray();
            int balance = run.Gold;
            Assert.That(run.TryFuseBatchFromWallet(batch, 69, out var rejected, out var fee), Is.False);
            Assert.That(rejected, Is.Empty);
            Assert.That(fee, Is.Zero);
            Assert.That(run.TryFuseBatch(new[] { batch[0], batch[0] }, out _), Is.False);
            Assert.That(run.TryEquip("b", 1, worn.Id), Is.True);
            Assert.That(run.TryFuseBatch(batch.Reverse().ToArray(), out _), Is.False);
            Assert.That(run.Inventory.Concat(run.SkillBooks), Is.EqualTo(before));
            Assert.That(run.Gold, Is.EqualTo(balance));

            var fresh = run.FusionRecipes().ToArray();
            Assert.That(run.TryFuseBatch(fresh, out var products), Is.True);
            Assert.That(products.Select(p => p.Definition.Id), Is.EqualTo(fresh.Select(r => r.Product.Id)));
            Assert.That(products.Select(p => p.Definition.Quality), Is.EqualTo(new[] { ItemQuality.Gold, ItemQuality.Diamond }));
            Assert.That(run.Members[1].EquipmentIds[1], Is.EqualTo(products[0].Id));
            Assert.That(run.BackpackItems.Single(), Is.SameAs(products[1]));
            Assert.That(run.Gold, Is.EqualTo(balance - 70));
            Assert.That(run.TryFuseBatch(fresh, out _), Is.False);
            Assert.That(run.Gold, Is.EqualTo(balance - 70));
        }

        [Test]
        public void FusionBatchRejectsTwoUsesOfSilkAndKeepsUnrelatedPairs()
        {
            var run = MakeRun();
            run.AddGold(100);
            run.AddEquipment(Loot);
            var silk = run.AddEquipment(new EquipmentDefinition("silk", "血丝囊", default, effect: EquipmentEffect.SilkSac));
            var gear = new EquipmentDefinition("third", "third", new Stats(0, 1, 0, 0));
            run.AddEquipment(gear);
            run.AddEquipment(gear);
            var recipes = run.FusionRecipes().ToArray();
            var pair = recipes.Single(r => r.Pair[1].Item.Definition == gear);
            var substitutions = recipes.Where(r => r.Pair[1].Item == silk && r.Pair[0].Item.Definition != gear).ToArray();
            var before = run.Inventory.ToArray();
            Assert.That(substitutions, Has.Length.EqualTo(2));
            Assert.That(run.TryFuseBatch(substitutions, out _), Is.False);
            Assert.That(run.Inventory, Is.EqualTo(before));
            Assert.That(run.TryFuseBatch(new[] { pair, substitutions[1] }, out var products), Is.True);
            Assert.That(products.Length, Is.EqualTo(2));
            Assert.That(run.Inventory.Contains(silk), Is.False);
            Assert.That(run.Inventory.Contains(substitutions[0].Pair[0].Item), Is.True);
        }

        [Test]
        public void FusionOrdersEquippedCopiesByFormationThenSlotBeforeReservesAndBackpack()
        {
            var run = MakeRun();
            var loose = run.Inventory.Single();
            var laterSlot = run.AddEquipment(Armor);
            var earlierSlot = run.AddEquipment(Armor);
            var front = run.AddEquipment(Armor);
            Assert.That(run.TryEquip("a", 1, laterSlot.Id), Is.True);
            Assert.That(run.TryEquip("a", 0, earlierSlot.Id), Is.True);
            Assert.That(run.TryEquip("b", 1, front.Id), Is.True);
            Assert.That(run.TryPlace("b", 1), Is.True);
            Assert.That(run.FusionMaterials().Select(m => m.Item.Id),
                Is.EqualTo(new[] { front.Id, earlierSlot.Id, laterSlot.Id, loose.Id }));
            Assert.That(run.TryPlace("b", null), Is.True);
            Assert.That(run.FusionMaterials().Select(m => m.Item.Id),
                Is.EqualTo(new[] { earlierSlot.Id, laterSlot.Id, front.Id, loose.Id }));
        }

        [Test]
        public void SelectedCatalystRecipeUsesWornTargetAndCatalystInStandaloneShop()
        {
            var run = MakeRun();
            var looseArmor = run.Inventory.Single();
            var silk = new EquipmentDefinition("silk", "silk", default, effect: EquipmentEffect.SilkSac);
            var looseSilk = run.AddEquipment(silk);
            var target = run.AddEquipment(Armor);
            var catalyst = run.AddEquipment(silk);
            Assert.That(run.TryEquip("a", 1, target.Id), Is.True);
            Assert.That(run.TryEquip("b", 0, catalyst.Id), Is.True);
            var recipe = run.FusionRecipes().Single(r => r.Pair[0].Item.Definition.Id == Armor.Id &&
                r.Pair[1].Item.Definition.Id == silk.Id);
            var selected = recipe.Pair.Select(m => m.Item.Id).ToArray();
            Assert.That(selected, Is.EqualTo(new[] { target.Id, catalyst.Id }));
            Assert.That(run.TryFuseFromWallet(Armor.Id, 20, out var product, out int fee, selected), Is.True);
            Assert.That(fee, Is.EqualTo(20));
            Assert.That(run.Members[0].EquipmentIds[1], Is.EqualTo(product.Id));
            Assert.That(run.Members[1].EquipmentIds[0], Is.Null);
            Assert.That(run.BackpackItems.Select(m => m.Id), Is.EqualTo(new[] { looseArmor.Id, looseSilk.Id }));
        }

        [TestCase(ItemQuality.Gold, 3, 2)]
        [TestCase(ItemQuality.Diamond, 8, 4)]
        public void FusedPricesScaleSeparatelyFromEffectStrength(ItemQuality quality, int priceFactor, int power)
        {
            var book = new SkillBookDefinition("test", "test", "", SkillRequirement.None, 1, 2, SkillEffect.WarCry);
            var boss = new EquipmentDefinition("boss", "boss", default, effect: EquipmentEffect.FacelessCrown, price: 150, rewardBossId: "king");
            foreach (var original in new EquipmentDefinition[] { Armor, book, boss })
            {
                var upgraded = original.WithQuality(ItemQuality.Gold).WithQuality(quality);
                Assert.That(upgraded.Price, Is.EqualTo(original.Price * priceFactor));
                Assert.That(upgraded.Multiplier, Is.EqualTo(power));
                Assert.That(AdventureShopOffer.ResalePrice(upgraded), Is.EqualTo(original.BossExclusive ? 100 * priceFactor : upgraded.Price / 2));
            }
        }

        [Test]
        public void EveryPersonalityHasItsOwnFirstPersonLineForEveryThought()
        {
            var personalities = (Personality[])Enum.GetValues(typeof(Personality));
            Assert.That(personalities.Length, Is.EqualTo(10));
            foreach (EmployeeThought topic in Enum.GetValues(typeof(EmployeeThought)))
            {
                if (topic == EmployeeThought.None) continue;
                var lines = personalities.Select(p => EmployeeVoice.For(p).Say(topic, "甲", "乙")).ToArray();
                Assert.That(lines.All(line => line.Contains("我")), Is.True, topic.ToString());
                Assert.That(lines.Distinct().Count(), Is.EqualTo(personalities.Length), topic.ToString());
            }
        }

        [Test]
        public void GearWishCountsOnlyBattlesStartedByItsOwnerWhileWearingTheRequestedItem()
        {
            var party = MakeRun();
            var armor = party.Inventory.Single();
            EmployeeGoal Wish() => party.EmployeeProfileFor("a").Goals.Single(g => g.Kind == EmployeeGoalKind.Equipment);
            int wanted = Wish().Target;
            Assert.That(wanted, Is.InRange(1, 3));
            void Fight()
            {
                var battle = party.BeginBattle(Enemies(), 20, null);
                var done = Result(battle.Id, BattleOutcome.Victory, 10, 10, 0);
                Assert.That(party.TryFinishBattle(done, out _), Is.True);
                Assert.That(party.TryFinishBattle(done, out _), Is.False);
            }
            Assert.That(party.TryEquip("b", 0, armor.Id), Is.True);
            Fight();
            Assert.That(Wish().Progress, Is.Zero);
            Assert.That(party.TryEquip("a", 0, armor.Id), Is.True);
            for (int i = 0; i < wanted; i++)
            {
                Assert.That(Wish().Progress, Is.EqualTo(i));
                Fight();
            }
            Assert.That(party.EmployeeProfileFor("a").Career.EquipmentWishFulfilled, Is.True);
            var ratings = party.Members[0].EmployeeAttributes;
            Assert.That(ratings.Loyalty + ratings.Obedience + ratings.PlayingTime + ratings.Hardiness + ratings.PayPreference + ratings.Satisfaction,
                Is.EqualTo(18 + party.EmployeeProfileFor("a").Career.Appearances + party.EmployeeProfileFor("a").Career.GoalsCompleted));
            Assert.That(party.EmployeeProfileFor("a").Goals.Count, Is.EqualTo(2));
        }

        [Test]
        public void EmployeeDossierAccumulatesActualContributionsAndCompletesGoalsOnce()
        {
            var run = MakeRun();
            var initial = run.EmployeeProfileFor("a");
            Assert.That(initial.Goals.Select(goal => goal.Kind),
                Is.EquivalentTo(new[] { EmployeeGoalKind.Appearances, EmployeeGoalKind.Equipment }));
            var armor = run.Inventory.Single();
            Assert.That(run.TryEquip("a", 0, armor.Id), Is.True);
            Assert.That(run.Members[0].EmployeeAttributes.Satisfaction, Is.EqualTo(3));
            Assert.That(run.TryEquip("a", 0, armor.Id), Is.True);
            Assert.That(run.EmployeeProfileFor("a").Career.GoalsCompleted, Is.Zero);

            for (int i = 0; i < 2; i++)
            {
                var request = run.BeginBattle(Enemies(), 20, null);
                var events = new[]
                {
                    new BattleEvent(1, BattleEventKind.Action, "enemy", "a", shieldAbsorbed: 4),
                    new BattleEvent(2, BattleEventKind.Action, "a", "enemy", amount: 7, targetHealth: 3),
                    new BattleEvent(3, BattleEventKind.Action, "a", "b", actionKind: ActionKind.Heal, amount: 2),
                    new BattleEvent(4, BattleEventKind.Action, "b", "enemy", amount: 3, targetHealth: 0),
                    new BattleEvent(4, BattleEventKind.Defeated, "b", "enemy")
                };
                var result = new BattleResult(request.Id, BattleOutcome.Victory,
                    new Dictionary<string, int> { ["a"] = 10, ["b"] = 10, ["enemy"] = 0 }, events);
                Assert.That(run.TryFinishBattle(result, out _), Is.True);
                Assert.That(run.TryFinishBattle(result, out _), Is.False);
            }

            var profile = run.EmployeeProfileFor("a");
            Assert.That(profile.Career.Damage, Is.EqualTo(14));
            Assert.That(profile.Career.Blocked, Is.EqualTo(8));
            Assert.That(profile.Career.Healed, Is.EqualTo(4));
            Assert.That(profile.Career.Appearances, Is.EqualTo(2));
            Assert.That(run.EmployeeProfileFor("b").Career.Kills, Is.EqualTo(2));
            Assert.That(profile.Career.WorkGoalsCompleted, Is.EqualTo(1));
            Assert.That(profile.Goals.Any(goal => goal.Kind == EmployeeGoalKind.SeparateLineups && goal.SubjectId == "b"), Is.True);
            Assert.That(profile.Thoughts.Any(thought => thought.Contains("分开上阵")), Is.True);

            Assert.That(run.TrySendAway("b"), Is.True);
            for (int i = 0; i < 2; i++)
            {
                var request = run.BeginBattle(Enemies(), 20, null);
                var result = new BattleResult(request.Id, BattleOutcome.Victory,
                    new Dictionary<string, int> { ["a"] = 10, ["enemy"] = 0 }, Array.Empty<BattleEvent>());
                Assert.That(run.TryFinishBattle(result, out _), Is.True);
            }
            profile = run.EmployeeProfileFor("a");
            Assert.That(profile.Career.LastCompleted.Kind, Is.EqualTo(EmployeeGoalKind.SeparateLineups));
            Assert.That(profile.Thoughts.Any(thought => thought.Contains("分开上阵")), Is.False);
        }

        [Test]
        public void EditorSuppliesRefillTheBackpackAndKeepEquippedGearAndLearnedSkills()
        {
            var run = MakeRun();
            var original = run.Inventory.Single();
            Assert.That(run.TryEquip("a", 0, original.Id), Is.True);
            var book = new SkillBookDefinition("roar", "战争咆哮", "", SkillRequirement.None, 1, 2);
            var catalog = new EquipmentDefinition[] { Armor, Armor, book };

            var release = run.SupplyEditorBackpack(catalog, 4);
            Assert.That(run.Inventory.Count, Is.EqualTo(4));
            Assert.That(run.SkillBooks.Count, Is.EqualTo(4));
            var borrowed = run.Inventory.First(item => item.Id != original.Id);
            Assert.That(run.TryEquip("b", 0, borrowed.Id), Is.True);
            Assert.That(run.TryLearnSkill("b", 0, run.SkillBooks[0].Id), Is.True);
            release();

            Assert.That(run.Inventory, Is.EquivalentTo(new[] { original, borrowed }));
            Assert.That(run.SkillBooks, Is.Empty);
            Assert.That(run.Members.Single(member => member.Id == "b").EquipmentIds[0], Is.EqualTo(borrowed.Id));
            Assert.That(run.Members.Single(member => member.Id == "b").LearnedSkills[0], Is.SameAs(book));

            release = run.SupplyEditorBackpack(catalog, 4);
            Assert.That(run.Inventory.Count, Is.EqualTo(4));
            Assert.That(run.SkillBooks.Count, Is.EqualTo(4));
            release();
            Assert.That(run.Inventory, Is.EquivalentTo(new[] { original, borrowed }));
        }

        [Test]
        public void FormationSwapsAndRequiresAllLivingMembersToBePlaced()
        {
            var run = MakeRun();
            Assert.That(run.TryPlace("a", 2), Is.True);
            Assert.That(run.Members.Select(member => member.Position), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(run.TryPlace("b", null), Is.True);
            Assert.That(run.CanStartBattle, Is.False);
            Assert.Throws<InvalidOperationException>(() => run.BeginBattle(Enemies(), 10, Loot));
            Assert.That(run.TryPlace("b", 4), Is.True);
            Assert.That(run.CanStartBattle, Is.True);
        }

        [Test]
        public void VictoryWritesHealthAndGrantsLootOnlyOnceWithoutRaisingBaseStats()
        {
            var run = MakeRun();
            var character = run.Members[0].Character;
            var armor = run.Inventory.Single();
            Assert.That(run.TryEquip("b", 0, armor.Id), Is.True);
            var battle = run.BeginBattle(Enemies(), 10, Loot);
            Assert.That(run.TryEquip("a", 0, armor.Id), Is.False);
            Assert.That(run.TryPlace("a", 3), Is.False);
            var result = new BattleResult(battle.Id, BattleOutcome.Victory,
                new Dictionary<string, int> { { "a", 7 }, { "b", 0 }, { "enemy", 0 } }, Array.Empty<BattleEvent>(),
                new Dictionary<string, int> { { "a", 2 }, { "b", 1 } });
            Assert.That(run.TrySettle(result, out var reward), Is.True);
            Assert.That(reward.Definition, Is.SameAs(Loot));
            Assert.That(run.TrySettle(result, out _), Is.False);
            Assert.That(run.Inventory.Count, Is.EqualTo(2));
            Assert.That(run.Members[0].Character, Is.SameAs(character));
            Assert.That(run.Members[0].EffectiveStats.Attack, Is.EqualTo(character.BaseStats.Attack));
            Assert.That(run.Members[0].Health, Is.EqualTo(7));
            Assert.That(run.Members[1].Health, Is.EqualTo(1));
            Assert.That(run.Members[1].Position, Is.EqualTo(1));
            Assert.That(run.Members[1].EquipmentIds[0], Is.EqualTo(armor.Id));
            Assert.That(result.HealthById["b"], Is.Zero);

            var next = run.BeginBattle(Enemies(), 10, Loot);
            Assert.That(next.Combatants.Single(unit => unit.Id == "a").Health, Is.EqualTo(7));
            Assert.That(next.Combatants.Single(unit => unit.Id == "b").Health, Is.EqualTo(1));
            Assert.That(run.TrySettle(result, out _), Is.False);
        }

        [Test]
        public void CombatPreservesTheDeploymentForTheNextBattle()
        {
            var run = MakeRun();
            var simulator = new BattleSimulator();
            var session = simulator.Start(run.BeginBattle(Enemies(), 10, Loot));
            session.AdvanceRound();
            session.AdvanceRound();

            Assert.That(session.Result.Outcome, Is.EqualTo(BattleOutcome.Victory));
            Assert.That(run.TrySettle(session.Result, out _), Is.True);
            Assert.That(run.Members.Select(member => member.Position), Is.EqualTo(new[] { 1, 2 }));

            var next = run.BeginBattle(Enemies(), 10, Loot);
            Assert.That(next.Combatants.Single(unit => unit.Id == "b").Position, Is.EqualTo(2));
        }

        [Test]
        public void InvalidSettlementDoesNotConsumeTheBattleAndDefeatGrantsNothing()
        {
            var run = MakeRun();
            var battle = run.BeginBattle(Enemies(), 10, Loot);
            Assert.That(run.TrySettle(Result(battle.Id, BattleOutcome.Victory, 99, 0, 0), out _), Is.False);
            Assert.That(run.Members[0].Health, Is.EqualTo(10));
            Assert.That(run.TrySettle(Result(battle.Id, BattleOutcome.PartyDefeated, 0, 0, 1), out var reward), Is.True);
            Assert.That(reward, Is.Null);
            Assert.That(run.Inventory.Count, Is.EqualTo(1));
            Assert.That(run.Members.Select(member => member.Health), Is.EqualTo(new[] { 1, 1 }));
            Assert.That(run.Members.Select(member => member.Position), Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void SkillBooksCanOverwriteKnownSkillsAndTheNewSkillsSurviveEvolution()
        {
            var run = MakeRun();
            var roar = new SkillBookDefinition("roar", "战争咆哮", "", SkillRequirement.None, 1, 2);
            var guard = new SkillBookDefinition("shield", "坚如磐石", "", SkillRequirement.Warrior, 1, 3);
            var fire = new SkillBookDefinition("fire", "熊熊烈火", "", SkillRequirement.Mage, 2, 1);
            var first = run.AddEquipment(roar);
            var duplicate = run.AddEquipment(roar);
            var second = run.AddEquipment(guard);
            var restricted = run.AddEquipment(fire);
            Assert.That(run.Inventory.Count, Is.EqualTo(1));
            Assert.That(run.Members[0].SkillSlotCount, Is.EqualTo(1));
            Assert.That(run.TryEquip("a", 0, first.Id), Is.False);
            Assert.That(run.TryConsumeItems(new[] { first.Id }), Is.False);
            Assert.That(run.TryLearnSkill("a", 1, first.Id), Is.False);
            Assert.That(run.TryLearnSkill("a", 0, restricted.Id), Is.False);
            Assert.That(run.SkillBooks.Count, Is.EqualTo(4));
            var battle = run.BeginBattle(Enemies(), 10, Loot);
            Assert.That(run.TryLearnSkill("a", 0, first.Id), Is.False);
            Assert.That(run.TrySettle(Result(battle.Id, BattleOutcome.Victory, 7, 0, 0), out _), Is.True);
            Assert.That(run.TryLearnSkill("a", 0, first.Id), Is.True);
            Assert.That(run.TryLearnSkill("b", 0, first.Id), Is.False);
            Assert.That(run.TryLearnSkill("a", 0, restricted.Id), Is.False);
            Assert.That(run.TryLearnSkill("a", 0, duplicate.Id), Is.False);
            Assert.That(run.TryLearnSkill("a", 0, second.Id), Is.True);
            Assert.That(run.Members[0].LearnedSkills[0], Is.SameAs(guard));
            Assert.That(run.SkillBooks.Select(book => book.Id), Is.EquivalentTo(new[] { duplicate.Id, restricted.Id }));

            var basic = run.Members[0].Character.BasicAttack;
            var evolved = new CharacterDefinition("evolved", "evolved", Profession.Warrior, Personality.Curious,
                new Stats(8, 1, 1, 12), 1, basic, stage: 2);
            var voice = EmployeeVoice.For(run.Members[0].Personality);
            Assert.That(run.TryChangeForm("a", evolved), Is.True);
            Assert.That(EmployeeVoice.For(run.Members[0].Personality), Is.SameAs(voice));
            Assert.That(run.EmployeeProfileFor("a").Thoughts, Does.Contain(voice.Say(EmployeeThought.Promotion, evolved.Name)));
            Assert.That(run.Members[0].SkillSlotCount, Is.EqualTo(2));
            var extraGuard = run.AddEquipment(guard);
            Assert.That(run.TryLearnSkill("a", 1, extraGuard.Id), Is.False);
            Assert.That(run.TryLearnSkill("a", 1, duplicate.Id), Is.True);
            run.ResetEncounter();
            Assert.That(run.Members[0].LearnedSkills, Is.EqualTo(new[] { guard, roar }));
            Assert.That(run.SkillBooks, Is.EquivalentTo(new[] { restricted, extraGuard }));
        }

        [TestCase(1, 10)]
        [TestCase(2, 14)]
        public void FormChangeRetainsIdentityAndEquipmentAndRefillsHealthOnPromotion(int stage, int expectedHealth)
        {
            var run = MakeRun();
            var armor = run.Inventory.Single();
            run.TryEquip("a", 0, armor.Id);
            var form = Character("evolved", new Stats(8, 1, 1, 12), stage);
            Assert.That(run.TryChangeForm("a", form), Is.True);
            var evolved = run.Members.First();
            Assert.That(evolved.Id, Is.EqualTo("a"));
            Assert.That(evolved.Character, Is.SameAs(form));
            Assert.That(evolved.EffectiveStats.Health, Is.EqualTo(14));
            Assert.That(evolved.Health, Is.EqualTo(expectedHealth));
            Assert.That(evolved.EquipmentIds[0], Is.EqualTo(armor.Id));
        }

        [Test]
        public void AuthoredEncounterDemonstratesDifferentFirstRearHitAndWinsWithDefaultFormation()
        {
            var asset = AssetDatabase.LoadAssetAtPath<EncounterAsset>("Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset");
            Assert.That(asset, Is.Not.Null);
            var encounter = asset.ToData();
            var results = new[] { false, true }.Select(swap =>
            {
                var run = new PartyRun(encounter.Party.Select(unit =>
                    new PartyMemberStart(unit.Id, unit.Character, unit.Position, unit.Health)), encounter.StartingEquipment);
                if (swap)
                    Assert.That(run.TryPlace("guard", 4), Is.True);
                var request = run.BeginBattle(encounter.Enemies, encounter.TickLimit, encounter.VictoryReward);
                return new BattleSimulator().Simulate(request);
            }).ToArray();

            Assert.That(results[0].Outcome, Is.EqualTo(BattleOutcome.Victory));
            Assert.That(results.Select(result => result.Events.First(entry => entry.ActorId == "flanker").TargetId),
                Is.EqualTo(new[] { "archer", "guard" }));
            Assert.That(results[0].Events.Any(entry => entry.ActionKind == ActionKind.Heal), Is.True);
            Assert.That(results[0].Events.Any(entry => entry.ActionKind == ActionKind.Shield), Is.True);
        }

        private static PartyRun MakeRun()
        {
            var hero = Character("hero", new Stats(5, 2, 2, 10));
            return new PartyRun(new[] { new PartyMemberStart("a", hero, 1, 10), new PartyMemberStart("b", hero, 2, 10) },
                new[] { Armor });
        }

        private static Combatant[] Enemies()
        {
            var enemy = Character("enemy", new Stats(5, 2, 2, 10));
            return new[] { new Combatant("enemy", enemy, Side.Enemy, 1, enemy.BaseStats, 10) };
        }

        private static CharacterDefinition Character(string id, Stats stats, int stage = 1) => new CharacterDefinition(
            id, id, Profession.Warrior, Personality.Frank, stats, 1,
            new ActionDefinition("basic", "basic", ActionKind.Attack, TargetRule.FrontEnemy, 0), stage: stage);

        private static BattleResult Result(string id, BattleOutcome outcome, int a, int b, int enemy) =>
            new BattleResult(id, outcome, new Dictionary<string, int> { {"a", a}, {"b", b}, {"enemy", enemy} },
                Array.Empty<BattleEvent>());
    }
}
