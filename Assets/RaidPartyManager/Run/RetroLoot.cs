using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using static RaidPartyManager.Domain.EquipmentEffect;
using static RaidPartyManager.Domain.SkillEffect;

namespace RaidPartyManager.Run
{
    internal static class RetroLoot
    {
        // Pick the tier before looking at the team. A build never increases its own
        // chances of a rare tier and an off-theme piece is always a possible pivot.
        internal static int Tier(bool elite, double roll) => elite
            ? roll < .06 ? 0 : roll < .58 ? 1 : roll < .90 ? 2 : 3
            : roll < .03 ? 0 : roll < .37 ? 1 : roll < .80 ? 2 : 3;

        [Flags]
        private enum Link
        {
            None = 0, Lightning = 1, Wet = 2, Cold = 4, Poison = 8, Healing = 16, Ward = 32,
            Potion = 64, Spell = 128, Ember = 256, Strikes = 512, Gold = 1024
        }

        // A producer and a payoff may belong to different party members. Two payoffs
        // alone (e.g. Thunder Eye + Thunder Eye) do not turn on a whole loot family.
        private static (Link makes, Link uses) Links(EquipmentDefinition item)
        {
            if (item is SkillBookDefinition book)
            {
                var link = book.SkillEffect switch
                {
                    ToxicMist or VenomSurge => (Link.Poison, Link.Wet),
                    AbsoluteZero or ColdTide or DeepwaterSurge => (Link.Cold, Link.Wet),
                    LightningWhip or ThunderVerdict => (Link.Lightning, Link.Wet),
                    BlazingFire => (Link.None, Link.Cold),
                    StoneGuard or TwinCover or BronzeMirror or HeroicAnthem or DawnPrelude => (Link.Ward, Link.None),
                    ShieldRush => (Link.Ward, Link.Ward),
                    StarChorus => (Link.None, Link.Spell),
                    CometArrow => (Link.None, Link.Strikes),
                    DoubleTime => (Link.Strikes, Link.None),
                    Sunshine or HealingHands or FieldMedic or NightWatch or FleshFeast or CrimsonReap => (Link.Healing, Link.None),
                    _ => (Link.None, Link.None)
                };
                return (link.Item1 | Link.Spell, link.Item2);
            }
            if (item.IsPotion) return (Link.Potion, Link.None);
            return item.Effect switch
            {
                RainStone => (Link.Wet, Link.Lightning | Link.Cold | Link.Poison),
                BeePin => (Link.Poison, Link.Wet),
                PoisonRecipe => (Link.None, Link.Poison),
                WitchDoctorDoll => (Link.Healing, Link.Poison),
                IceRing or Bagua => (Link.Cold, Link.Wet | Link.Strikes),
                FrostHammer => (Link.Lightning, Link.Cold),
                ThunderEye => (Link.None, Link.Lightning),
                LightningRing or StaticPrism => (Link.Lightning, Link.Wet | Link.Strikes),
                FireRing => (Link.None, Link.Cold),
                KindlingLamp => (Link.Ember, Link.Spell),
                FirstFire => (Link.Ember, Link.None),
                EternalFire => (Link.None, Link.Ember),
                WarmBell => (Link.Ward, Link.Healing),
                StoneArmor or RivetedShield => (Link.Ward, Link.None),
                ThornBuckle or ShatterChime => (Link.None, Link.Ward),
                StormFork => (Link.Lightning, Link.Spell),
                DuetScore => (Link.Ward, Link.Spell),
                RelayRing or StarShuttle => (Link.None, Link.Strikes),
                LifePendant or RubyPendant or ArcaneCrystal => (Link.Healing, Link.None),
                HealingRing or RebelEarring or TreeRoot => (Link.None, Link.Healing),
                TrialCask => (Link.Potion, Link.None),
                ZuixianGourd or MurkyWater or PanaceaBottle => (Link.None, Link.Potion),
                ChorusDrum or EchoChalice => (Link.None, Link.Spell),
                WindGlove or CounterHorn => (Link.Strikes, Link.None),
                WindChime => (Link.None, Link.Strikes | Link.Lightning),
                MoneyTreeBranch => (Link.Gold, Link.Strikes),
                LionGoldStatue => (Link.None, Link.Gold),
                _ => default
            };
        }

        private static Link Passive(CharacterTrait trait) => trait switch
        {
            CharacterTrait.PoisonOnHit or CharacterTrait.GravePollen or CharacterTrait.RottenBloom or
                CharacterTrait.PoisonOpponentsAndPreservePoison => Link.Poison,
            CharacterTrait.DoubleShot or CharacterTrait.ArcherVolley => Link.Strikes,
            CharacterTrait.SoakEnemyEachRound => Link.Wet,
            CharacterTrait.GainShieldAtRoundEnd => Link.Ward,
            CharacterTrait.HealAlly or CharacterTrait.HealOnDamage => Link.Healing,
            CharacterTrait.GeneratePotion => Link.Potion,
            CharacterTrait.GainEmberWhenHit => Link.Ember,
            CharacterTrait.LightningChant => Link.Lightning,
            CharacterTrait.AstralCasting => Link.Spell,
            CharacterTrait.GoldAtBattleEnd => Link.Gold,
            _ => Link.None
        };

        internal static EquipmentDefinition Pick(PartyRun party, IReadOnlyList<EquipmentDefinition> pool, Random random)
        {
            var crew = party.Members;
            var team = crew.Where(m => m.Position.HasValue).ToArray();
            Link sources = Link.None, needs = Link.None;
            var equipped = new HashSet<string>();
            foreach (var m in team)
            {
                sources |= Passive(m.Character.Trait);
                foreach (var book in m.LearnedSkills) if (book != null) Include(book);
                foreach (var id in m.EquipmentIds) if (id != null) equipped.Add(id);
            }
            foreach (var item in party.Inventory)
                if (equipped.Contains(item.Id)) Include(item.Definition);

            int total = 0;
            var bounds = new int[pool.Count];
            for (int i = 0; i < pool.Count; i++)
            {
                var item = pool[i];
                var (makes, uses) = Links(item);
                int weight = item is SkillBookDefinition { Cost: > 2 } ? 2 : 4;
                if ((makes & needs) != 0 || (uses & sources) != 0) weight *= 2;
                if (item is SkillBookDefinition book && !crew.Any(m => book.CanLearn(m.Character) &&
                    m.LearnedSkills.Count(b => b != null) < m.SkillSlotCount))
                    weight = 1;
                total += weight;
                bounds[i] = total;
            }
            int roll = random.Next(total);
            for (int i = 0; i < bounds.Length; i++)
                if (roll < bounds[i]) return pool[i];
            throw new InvalidOperationException("No eligible equipment or skill book in the reward pool.");

            void Include(EquipmentDefinition item)
            {
                var pair = Links(item);
                sources |= pair.makes;
                needs |= pair.uses;
            }
        }
    }
}
