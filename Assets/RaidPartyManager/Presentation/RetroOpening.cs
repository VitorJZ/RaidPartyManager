using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using static RaidPartyManager.Domain.EquipmentEffect;

namespace RaidPartyManager.Presentation
{
    // The two pieces shown on the packing screen replace the random starting pair.
    // The simulation, item prices, inventory slots and save format stay unchanged.
    internal sealed class RetroOpening
    {
        internal readonly string Name, Pitch;
        internal readonly EquipmentDefinition[] Items;
        internal readonly int[] Owners;

        private RetroOpening(string name, string pitch, EquipmentDefinition a, int first,
            EquipmentDefinition b, int second)
        {
            Name = name;
            Pitch = pitch;
            Items = new[] { a, b };
            Owners = new[] { first, second };
        }

        internal static IReadOnlyList<RetroOpening> Plans(EncounterData content, IReadOnlyList<CharacterDefinition> pair)
        {
            var plans = new List<RetroOpening>();
            int attack = RateAttacker(pair[1]) >= RateAttacker(pair[0]) ? 1 : 0;
            int archer = pair[0].Trait == CharacterTrait.PoisonOnHit ? 0 : pair[1].Trait == CharacterTrait.PoisonOnHit ? 1 : -1;
            if (archer >= 0)
                Add("毒箭连发", "叠毒+2，普攻30%追击", PoisonRecipe, archer, WindGlove, archer);
            else
                Add("引雷破甲", "普攻无视双防，雷伤+2", LightningRing, attack, ThunderEye, attack);
            Add("寒潮夹击", "合力叠寒冷，满3层冰冻", Bagua, 0, IceRing, 1);
            Add("边打边赚", "每击赚2金，前排能回血", MoneyTreeBranch, attack, LifePendant, 0);
            return plans;

            void Add(string name, string pitch, EquipmentEffect a, int left, EquipmentEffect b, int right)
            {
                EquipmentDefinition Piece(EquipmentEffect effect) => content.StartingEquipment.FirstOrDefault(
                    e => e.Effect == effect && e.AvailableInRegularPool && !e.IsPotion && e.Tier is 1 or 2);
                var first = Piece(a);
                var second = Piece(b);
                if (first != null && second != null) plans.Add(new RetroOpening(name, pitch, first, left, second, right));
            }
            static int RateAttacker(CharacterDefinition hero) => hero.Trait switch
            {
                CharacterTrait.DoubleShot => 30,
                CharacterTrait.HealAlly => -1,
                _ => hero.BaseStats.Attack
            };
        }

        internal void Equip(PartyRun party)
        {
            var members = party.Members.OrderBy(m => m.Position).ToArray();
            var equipment = party.Inventory.ToDictionary(item => item.Definition.Id);
            for (int i = 0; i < Items.Length; i++)
            {
                int slot = i == 1 && Owners[0] == Owners[1] ? 1 : 0;
                if (!party.TryEquip(members[Owners[i]].Id, slot, equipment[Items[i].Id].Id))
                    throw new InvalidOperationException("Starting equipment could not be assigned.");
            }
        }
    }
}
